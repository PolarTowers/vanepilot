using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace PcMonitor
{
    /// <summary>One background thread owns all hardware. The window only sends requests and gets snapshots.</summary>
    public sealed class Engine : IDisposable
    {
        public const int TickMs = 1500;
        private readonly IHardwareSource _hw;
        private readonly Settings _settings;
        private readonly string _settingsPath, _reportPath;
        private readonly object _gate = new object();
        private readonly Queue<Action> _requests = new Queue<Action>();
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly Dictionary<string, FanState> _states = new Dictionary<string, FanState>();
        private readonly Dictionary<string, FanMode> _applied = new Dictionary<string, FanMode>();
        private readonly HashSet<string> _present = new HashSet<string>(); // every fan seen since the app started
        private readonly OverheatLatch _overheat = new OverheatLatch();
        private readonly Func<bool> _antiCheatRunning;
        private Thread _thread;
        private volatile bool _stop;
        private bool _antiCheat, _told, _opened, _asleep, _reported, _hubSeen;
        private string _driverProblem;
        private int _ticks;

        public event Action<Snapshot> Updated;
        public event Action<string> Alert;

        public Engine(IHardwareSource hw, Settings s, string settingsPath, string reportPath, Func<bool> antiCheatRunning)
        {
            _hw = hw; _settings = s; _settingsPath = settingsPath; _reportPath = reportPath;
            _antiCheatRunning = antiCheatRunning ?? (() => false);
        }

        public static bool FaceitRunning()
        {
            try { return Process.GetProcesses().Any(p => p.ProcessName.StartsWith("faceit", StringComparison.OrdinalIgnoreCase)); }
            catch { return false; }
        }

        public void Start()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "Hardware" };
            _thread.Start();
        }

        private void Ask(Action a) { lock (_gate) _requests.Enqueue(a); _wake.Set(); }

        public void ChangeFan(FanSettings changed)
        {
            FanSettings copy = changed.Copy();
            Ask(() =>
            {
                _settings.Fans.RemoveAll(f => f.Id == copy.Id);
                _settings.Fans.Add(copy);
                _settings.Save(_settingsPath);
            });
        }

        /// <summary>Only ever called for a click. done gets null, or what went wrong.</summary>
        public void UseDriver(bool on, Action<string> done = null)
        {
            Ask(() =>
            {
                _settings.UseDriver = on; _settings.Save(_settingsPath);
                try
                {
                    Reopen(true); // hands the fans back and closes the sensors, which must happen before an unload
                    if (!on) _driverProblem = _hw.LoadDriver(false);
                }
                finally { if (done != null) done(_driverProblem); } // or the window's buttons would stay disabled
            });
        }

        public void MinimizeToTray(bool on) { Ask(() => { _settings.MinimizeToTray = on; _settings.Save(_settingsPath); }); }
        public void ShrinkToFit(bool on) { Ask(() => { _settings.ShrinkToFit = on; _settings.Save(_settingsPath); }); }
        public void SizePerMonitor(bool on) { Ask(() => { _settings.SizePerMonitor = on; _settings.Save(_settingsPath); }); }
        public void RememberSizes(List<MonitorSize> l) { Ask(() => { _settings.Sizes = l; _settings.Save(_settingsPath); }); }
        public void RememberWindow(WindowPlace p) { Ask(() => { _settings.Window = p; _settings.Save(_settingsPath); }); }
        public void ShowEmpty(bool on) { Ask(() => { _settings.ShowEmpty = on; _settings.Save(_settingsPath); }); }
        /// <summary>done gets null, or what went wrong.</summary>
        public void ExportSettings(string path, Action<string> done)
        {
            Ask(() => { string bad = null; try { _settings.Export(path); } catch (Exception e) { Log.Write("Export: " + e.Message); bad = e.Message; } done(bad); });
        }
        /// <summary>Only looks. Nothing changes until UseImport.</summary>
        public void PlanImport(string path, Action<ImportPlan> done)
        {
            Ask(() =>
            {
                ImportPlan p;
                try
                {
                    if (new FileInfo(path).Length > 1000000) throw new FormatException("This isn't a VanePilot settings file.");
                    p = _settings.PlanImport(File.ReadAllText(path), _present);
                }
                catch (Exception e) { Log.Write("Import: " + e.Message); p = new ImportPlan { Problem = e is IOException || e is UnauthorizedAccessException ? e.Message : "This isn't a VanePilot settings file, or it is damaged." }; }
                done(p);
            });
        }
        public void UseImport(ImportPlan p, Action<bool> saved) { Ask(() => { _settings.Use(p); Log.Write("Settings imported"); saved(_settings.Save(_settingsPath)); }); }
        public void SaveReport(Action<string> done) { Ask(() => done(WriteReport())); }
        /// <summary>Called as Windows goes to sleep; waits briefly so the BIOS really has the fans back.</summary>
        public void Sleep()
        {
            var done = new ManualResetEvent(false);
            Ask(() => { _asleep = true; try { _hw.ReleaseAll(); _applied.Clear(); } finally { done.Set(); } });
            done.WaitOne(3000);
        }
        public void Resume() { Ask(() => { _asleep = false; _hw.Reassert(); _applied.Clear(); }); }

        private void Reopen(bool userAsked = false)
        {
            _applied.Clear();
            // Never load PawnIO by ourselves while FACEIT runs. If it is loaded already, only the user decides.
            bool use = _settings.UseDriver && (userAsked || !_antiCheat || _hw.DriverLoaded);
            _driverProblem = use ? _hw.LoadDriver(true) : null;
            _opened = use && _driverProblem == null;
            _hw.Open(_opened);
        }

        private void Run()
        {
            try { _antiCheat = _antiCheatRunning(); Reopen(); } catch (Exception e) { Log.Write("Opening sensors failed: " + e); }
            while (!_stop)
            {
                Pump();
                if (!_asleep) { try { Tick(DateTime.UtcNow); } catch (Exception e) { Log.Write("Tick failed: " + e.Message); } }
                _wake.WaitOne(TickMs);
            }
            try { _hw.Dispose(); } catch (Exception e) { Log.Write("Shutdown: " + e.Message); }
        }

        /// <summary>Runs everything the window asked for.</summary>
        internal void Pump()
        {
            while (true)
            {
                Action a = null;
                lock (_gate) if (_requests.Count > 0) a = _requests.Dequeue();
                if (a == null) break;
                try { a(); } catch (Exception e) { Log.Write("Request failed: " + e.Message); }
            }
        }

        public void Tick(DateTime now)
        {
            if (_ticks++ % 4 == 0)
            {
                bool ac = _antiCheatRunning();
                if (ac != _antiCheat)
                {
                    _antiCheat = ac;
                    Log.Write(ac ? "FACEIT started" : "FACEIT closed");
                    if (!ac && _settings.UseDriver && !_opened) Reopen(); // was waiting for FACEIT to close
                }
            }

            Snapshot snap = _hw.Read();
            snap.Cpu = FanLogic.Real(snap.Cpu); snap.Gpu = FanLogic.Real(snap.Gpu);
            if (!snap.DriverActive) snap.Temps.Insert(0, TempReading.PausedCpu(snap.CpuName, snap.CpuLoad, snap.DriverInstalled, _antiCheat, snap.DriverLoaded));
            if (!_settings.UseDriver && !snap.DriverLoaded) _driverProblem = null; // solved outside the app
            snap.AntiCheat = _antiCheat;
            snap.UnloadFailed = !_settings.UseDriver && _driverProblem != null;
            snap.LoadFailed = _settings.UseDriver && _driverProblem != null;
            if (_driverProblem != null && !snap.UnloadFailed) snap.Warnings.Add(_driverProblem);
            if (!_antiCheat) _told = false;
            else if (!_told && snap.DriverInstalled && snap.DriverLoaded) { _told = true; if (Alert != null) Alert("FACEIT Anti-Cheat was detected and PawnIO is loaded. Click here to choose what to do."); }
            if (_settings.Notice != null) snap.Warnings.Add(_settings.Notice);
            // Many PCs have no hub. It is only a problem if this one had it before.
            bool hub = snap.Fans.Any(f => f.Kind == FanKind.Hub);
            _hubSeen |= hub;
            if (!hub && (_hubSeen || _settings.Fans.Any(f => f.Id.StartsWith("hub")))) snap.Warnings.Add("The Lian Li hub wasn't found over USB, so its case fans can't be shown or controlled. Check its USB cable.");
            snap.Overheat = _overheat.Update(snap.Cpu, snap.Gpu);

            foreach (FanReading f in snap.Fans)
            {
                _present.Add(f.Id);
                FanSettings s = _settings.Fans.FirstOrDefault(x => x.Id == f.Id) ?? FanSettings.Default(f.Id, f.Kind);
                s = FanLogic.Allowed(s, f.Kind);
                int floor = FanLogic.Floor(s, f.Kind);
                FanState st;
                if (!_states.TryGetValue(f.Id, out st)) _states[f.Id] = st = new FanState();
                FanLogic.TrackSpin(st, f.Rpm);
                if (st.StoppedTicks == 5 && FanLogic.Managed(s) && Alert != null) Alert((s.Label ?? f.DefaultName) + " stopped reporting a speed. Now sending 100%.");

                int? duty = FanLogic.Decide(s, f.Kind, st, snap.Cpu, snap.Gpu, snap.Overheat, now);
                try
                {
                    FanMode was; bool known = _applied.TryGetValue(f.Id, out was);
                    if (duty != null) _hw.SetDuty(f.Id, duty.Value, floor);
                    else if (s.Mode == FanMode.Auto && (!known || was != FanMode.Auto)) _hw.Release(f.Id, true, floor);
                    else if (s.Mode == FanMode.Untouched && known && was != FanMode.Untouched) _hw.Release(f.Id, false, floor);
                    _applied[f.Id] = s.Mode;
                }
                catch (Exception e) { st.Note = "Could not set speed"; Log.Write(f.Id + ": " + e.Message); }
                f.Settings = s.Copy(); f.Target = duty; f.Note = st.Note;
            }

            if (!_reported && _ticks == 6) { _reported = true; WriteReport(); }
            Action<Snapshot> u = Updated;
            if (u != null) u(snap);
        }

        private string WriteReport()
        {
            try
            {
                string text = "VanePilot report, " + DateTime.Now + Environment.NewLine + Environment.OSVersion + Environment.NewLine + Environment.NewLine
                    + _hw.Describe() + Environment.NewLine + "LOG" + Environment.NewLine + string.Join(Environment.NewLine, Log.All());
                File.WriteAllText(_reportPath, text);
                return _reportPath;
            }
            catch (Exception e) { Log.Write("Report: " + e.Message); return null; }
        }

        public void Dispose()
        {
            _stop = true; _wake.Set();
            if (_thread != null) _thread.Join(8000);
        }
    }
}
