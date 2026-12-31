using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace PcMonitor
{
    public enum FanMode { Untouched, Auto, Fixed, Curve }
    public enum TempSource { Hottest, Cpu, Gpu }
    public enum FanKind { Motherboard, Hub }

    public class CurvePoint
    {
        public int T { get; set; }
        public int D { get; set; }
        public CurvePoint() { }
        public CurvePoint(int t, int d) { T = t; D = d; }
    }

    /// <summary>What the user chose for one fan channel. Saved to settings.json.</summary>
    public class FanSettings
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public FanMode Mode { get; set; }
        public int Fixed { get; set; }
        public TempSource Source { get; set; }
        public Device Device { get; set; }
        public string Model { get; set; }       // a preset, see CoolerModel
        public string CustomModel { get; set; } // typed by the user, only shown
        /// <summary>Lowest speed the user or a preset asks for. 0 means the normal limit. See FanLogic.Floor.</summary>
        public int MinDuty { get; set; }
        public List<CurvePoint> Points { get; set; }

        public static FanSettings Default(string id, FanKind kind)
        {
            return new FanSettings
            {
                Id = id, Mode = FanMode.Untouched, Fixed = 60,
                Source = kind == FanKind.Motherboard ? TempSource.Cpu : TempSource.Hottest,
                Points = DefaultCurve(kind)
            };
        }

        public static List<CurvePoint> DefaultCurve(FanKind kind)
        {
            return kind == FanKind.Motherboard
                ? new List<CurvePoint> { new CurvePoint(40, 35), new CurvePoint(60, 50), new CurvePoint(75, 75), new CurvePoint(85, 100) }
                : new List<CurvePoint> { new CurvePoint(40, 25), new CurvePoint(60, 45), new CurvePoint(75, 70), new CurvePoint(85, 100) };
        }

        /// <summary>Makes values from a file edited by hand, or by another version, safe to use. An unknown mode means hands off.</summary>
        public void Repair()
        {
            FanKind kind = Id.StartsWith("hub") ? FanKind.Hub : FanKind.Motherboard;
            FanSettings normal = Default(Id, kind);
            if (!Enum.IsDefined(typeof(FanMode), Mode) || (Mode == FanMode.Auto && kind == FanKind.Motherboard)) Mode = FanMode.Untouched;
            if (!Enum.IsDefined(typeof(TempSource), Source)) Source = normal.Source;
            if (!Enum.IsDefined(typeof(Device), Device)) Device = Device.NotSet;
            Fixed = FanLogic.Clamp(Fixed, 0, 100); MinDuty = FanLogic.Clamp(MinDuty, 0, 100); // the fan's own limit is applied when it is used
            Points = (Points ?? new List<CurvePoint>()).Where(p => p != null && p.T >= 20 && p.T <= 100).GroupBy(p => p.T).Select(g => g.Last()).OrderBy(p => p.T).ToList();
            if (Points.Count < 2) Points = normal.Points;
            int lowest = 0;
            foreach (CurvePoint p in Points) p.D = lowest = Math.Max(lowest, FanLogic.Clamp(p.D, 0, 100)); // hotter never means slower
        }

        public FanSettings Copy()
        {
            return new FanSettings
            {
                Id = Id, Label = Label, Mode = Mode, Fixed = Fixed, Source = Source, Device = Device, Model = Model, CustomModel = CustomModel, MinDuty = MinDuty,
                Points = (Points ?? new List<CurvePoint>()).Select(p => new CurvePoint(p.T, p.D)).ToList()
            };
        }
    }

    public class Settings
    {
        public bool UseDriver { get; set; }
        public bool ShowEmpty { get; set; }
        /// <summary>Off by default: a window that vanishes from the taskbar looks like it closed.</summary>
        public bool MinimizeToTray { get; set; }
        /// <summary>Draw smaller than Windows asks when the layout wouldn't fit the monitor otherwise.</summary>
        public bool ShrinkToFit { get; set; }
        /// <summary>Each monitor at 100% scaling gets the size back that the window had there.</summary>
        public bool SizePerMonitor { get; set; }
        public List<MonitorSize> Sizes { get; set; }
        public WindowPlace Window { get; set; } // null until the window was first moved or closed
        public List<FanSettings> Fans { get; set; }
        /// <summary>Something the user should know about how these settings were loaded. Not saved.</summary>
        internal string Notice;
        private bool _keepFile, _keepBackup;
        public Settings() { ShrinkToFit = SizePerMonitor = true; Sizes = new List<MonitorSize>(); Fans = new List<FanSettings>(); }

        /// <summary>
        /// Never fails. Uses the settings file, then the backup of the last good one, then the defaults, which are part of the program
        /// and leave every fan alone. A damaged file is kept next to it as "settings.broken.json".
        /// </summary>
        public static Settings Load(string path)
        {
            string text, backup = Beside(path, "backup"), kept = Beside(path, "broken"), why = "missing"; Exception problem;
            bool locked = !Read(path, out text, out problem), damaged = false;
            if (locked) Log.Write("Settings could not be opened: " + problem.Message);
            else if (text != null)
            {
                try
                {
                    Settings good = Parse(text);
                    if (!File.Exists(backup)) good.Save(path); // first start of a version that keeps backups
                    return good;
                }
                catch (Exception e)
                {
                    Log.Write("Settings were damaged: " + e.Message); damaged = true; why = "damaged";
                    try { File.Copy(path, kept, true); why += " (kept as \"" + Path.GetFileName(kept) + "\")"; }
                    catch (Exception x) { Log.Write("The damaged settings could not be copied: " + x.Message); }
                }
            }

            Settings s = null; bool backupLocked = !Read(backup, out text, out problem);
            if (backupLocked) Log.Write("The settings backup could not be opened: " + problem.Message);
            else if (text != null) { try { s = Parse(text); } catch (Exception e) { Log.Write("The settings backup was damaged too: " + e.Message); damaged = true; } }
            bool restored = s != null;
            if (!restored) s = new Settings();
            s._keepFile = locked; s._keepBackup = backupLocked; // what can't be read now may still be good
            Log.Write(restored ? "Using the settings backup" : "Using the default settings");
            if (locked) s.Notice = "Windows won't let VanePilot open its settings file, so it is using " + (restored ? "the backup" : "the defaults, which leave the fans alone,") + " and won't save changes. Close other programs that use the file, then restart VanePilot.";
            else if (restored) s.Notice = "The settings file was " + why + ", so VanePilot restored its backup. Check that your fans are set as you want them.";
            else if (damaged || backupLocked) s.Notice = "The settings file was " + why + " and there was no usable backup, so VanePilot started with the defaults and isn't controlling any fans. Set them up again, or use Options, Import settings.";
            s.Save(path);
            return s;
        }

        private static string Beside(string path, string what) { return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFileNameWithoutExtension(path) + "." + what + ".json"); }

        /// <summary>False when the file is there but can't be opened. A missing file is no problem and gives null.</summary>
        private static bool Read(string path, out string text, out Exception problem)
        {
            text = null; problem = null;
            for (int i = 0; i < 5 && File.Exists(path); i++)
            {
                try { text = File.ReadAllText(path); problem = null; break; }
                catch (Exception e) { problem = e; System.Threading.Thread.Sleep(100); } // a virus scan can hold it for a moment
            }
            return problem == null;
        }

        /// <summary>Throws if the text isn't settings. Single values that make no sense are repaired, because the rest is still good.</summary>
        public static Settings Parse(string text)
        {
            var s = new JavaScriptSerializer().Deserialize<Settings>(text);
            if (s == null) throw new FormatException("The file is empty.");
            var seen = new HashSet<string>();
            // The newest entry for a fan is the last one.
            s.Fans = (s.Fans ?? new List<FanSettings>()).Where(f => f != null && !string.IsNullOrEmpty(f.Id)).Reverse().Where(f => seen.Add(f.Id)).Reverse().ToList();
            foreach (FanSettings f in s.Fans) f.Repair();
            s.Sizes = MonitorSizes.Clean(s.Sizes);
            return s;
        }

        /// <summary>The backup is only touched after the settings file was read back and is good. False if the settings weren't saved.</summary>
        public bool Save(string path)
        {
            if (_keepFile) return false;
            string text = new JavaScriptSerializer().Serialize(this);
            try
            {
                Write(path, text);
                string back = File.ReadAllText(path); Parse(back);
                if (back != text) throw new IOException("the file doesn't contain what was written");
            }
            catch (Exception e) { Log.Write("Settings could not be saved: " + e.Message); return false; }
            if (!_keepBackup) { try { Write(Beside(path, "backup"), text); } catch (Exception e) { Log.Write("The settings backup could not be saved: " + e.Message); } }
            return true;
        }

        /// <summary>Replaces the file in one step, so a power cut can't leave half a file or none.</summary>
        private static void Write(string path, string text)
        {
            string tmp = path + ".tmp"; byte[] bytes = new System.Text.UTF8Encoding(false).GetBytes(text);
            using (var f = new FileStream(tmp, FileMode.Create)) { f.Write(bytes, 0, bytes.Length); f.Flush(true); }
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }

        /// <summary>A copy the user keeps. Throws if it can't be written.</summary>
        public void Export(string path)
        {
            Settings s = Parse(new JavaScriptSerializer().Serialize(this)); s.Window = null; s.Sizes.Clear(); // they belong to this PC
            Write(path, new JavaScriptSerializer().Serialize(s));
        }

        /// <summary>
        /// What importing a file would do here, without doing it. present: fans seen on this PC. Fans it doesn't know are left out, because
        /// another PC's cooler can need another minimum. Never turns the sensors on or off, and keeps the window where it is.
        /// </summary>
        public ImportPlan PlanImport(string text, ICollection<string> present)
        {
            var raw = new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>;
            if (raw == null || !raw.ContainsKey("Fans") || !(raw["Fans"] is object[])) throw new FormatException("This isn't a VanePilot settings file.");
            Settings s = Parse(text); var plan = new ImportPlan { Result = s };
            Func<string, FanSettings> here = id => Fans.FirstOrDefault(f => f.Id == id);
            plan.Skipped = s.Fans.RemoveAll(f => !present.Contains(f.Id) && here(f.Id) == null);
            foreach (FanSettings f in s.Fans)
            {
                FanSettings old = here(f.Id);
                if (old != null && old.Device != Device.NotSet && (old.Device != f.Device || old.Model != f.Model || FanLogic.Floor(f, FanKind.Motherboard) < FanLogic.Floor(old, FanKind.Motherboard))) plan.Coolers.Add(old.Label ?? f.Label ?? "a motherboard header");
            }
            foreach (FanSettings old in Fans.Where(o => s.Fans.All(f => f.Id != o.Id)).ToList())
            {
                FanSettings idle = old.Copy(); idle.Mode = FanMode.Untouched; s.Fans.Add(idle); // not in the file: hands off, but its cooler stays set up
            }
            s.UseDriver = UseDriver; s.Window = Window; s.Sizes = MonitorSizes.Clean(Sizes);
            return plan;
        }

        /// <summary>Takes over an import the user agreed to.</summary>
        public void Use(ImportPlan plan) { Fans = plan.Result.Fans; ShowEmpty = plan.Result.ShowEmpty; MinimizeToTray = plan.Result.MinimizeToTray; ShrinkToFit = plan.Result.ShrinkToFit; SizePerMonitor = plan.Result.SizePerMonitor; }
    }

    public sealed class ImportPlan
    {
        public Settings Result; public int Skipped; public string Problem;
        public readonly List<string> Coolers = new List<string>();

        public string Question(bool sensorsOn)
        {
            int on = Result.Fans.Count(FanLogic.Managed);
            string q = "Replace your fan settings with the ones from this file? VanePilot will then control " + (on == 0 ? "no fans." : on == 1 ? "1 fan." : on + " fans.") + " Fans that aren't in the file are left alone.";
            if (Coolers.Count > 0) q += "\n\nCareful: the file has another cooler or a lower minimum speed for " + string.Join(", ", Coolers) + ". Only continue if the file fits what is plugged in on this PC.";
            if (Skipped > 0) q += "\n\nLeft out: " + (Skipped == 1 ? "1 fan" : Skipped + " fans") + " not found on this PC." + (sensorsOn ? "" : " Motherboard fans can only be found while the sensors are on. To include them, choose Cancel and turn the sensors on first.");
            return q;
        }
    }

    /// <summary>Per-channel memory between ticks.</summary>
    public class FanState
    {
        public float? Eased;
        public int? LastDuty;
        public DateTime? MissingSince;
        public bool SpunBefore;
        public int StoppedTicks;
        public string Note = "";
    }

    /// <summary>All decisions about fan speed. No hardware access, so it can be tested on its own.</summary>
    public static class FanLogic
    {
        // A motherboard header may be feeding the AIO pump, so it never goes below 30%.
        public const int MotherboardFloor = 30;
        public const int HubFloor = 20;
        public const int SafeDuty = 70;      // used when the temperature a curve follows disappears
        public const int ExitDuty = 50;      // minimum speed left on the hub when the app closes
        public const float Hysteresis = 3f;
        public const int MaxDropPerTick = 4;
        public const float CpuHot = 92f, CpuCool = 82f, GpuHot = 88f, GpuCool = 80f;

        public static int Floor(FanKind k) { return k == FanKind.Motherboard ? MotherboardFloor : HubFloor; }
        /// <summary>The user's own minimum can only raise the built-in limit, also if settings.json was edited by hand.</summary>
        public static int Floor(FanSettings s, FanKind k)
        {
            CoolerModel preset = CoolerModel.Preset(s.Device, s.Model); // read every time, so a corrected preset reaches old settings
            return Clamp(Math.Max(s.MinDuty, preset == null ? 0 : preset.Min), Floor(k), 100);
        }
        /// <summary>A cooler that needs 100% leaves nothing to control, so the app never drives it.</summary>
        public static bool BiosOnly(FanSettings s, FanKind k) { return k == FanKind.Motherboard && Floor(s, k) >= 100; }
        /// <summary>The settings to act on: a copy left to the BIOS if the cooler needs 100%, whatever mode was saved.</summary>
        public static FanSettings Allowed(FanSettings s, FanKind k)
        {
            if (!BiosOnly(s, k) || !Managed(s)) return s;
            FanSettings c = s.Copy(); c.Mode = FanMode.Untouched; return c;
        }
        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
        public static bool Managed(FanSettings s) { return s.Mode == FanMode.Fixed || s.Mode == FanMode.Curve; }

        /// <summary>Null for readings that can't be real: 0 or less, NaN, infinity. High values are kept, so a hot part always counts.</summary>
        public static float? Real(float? t)
        {
            return t == null || float.IsNaN(t.Value) || float.IsInfinity(t.Value) || t.Value <= 0 ? null : t;
        }

        /// <summary>"Hottest" uses whichever of the two has a real reading, so it follows the GPU alone while the CPU sensor is off.</summary>
        public static float? Pick(TempSource s, float? cpu, float? gpu)
        {
            cpu = Real(cpu); gpu = Real(gpu);
            if (s == TempSource.Cpu) return cpu;
            if (s == TempSource.Gpu) return gpu;
            if (cpu == null) return gpu;
            if (gpu == null) return cpu;
            return Math.Max(cpu.Value, gpu.Value);
        }

        public static float Evaluate(List<CurvePoint> points, float t)
        {
            if (points == null || points.Count == 0) return SafeDuty;
            var p = points.OrderBy(x => x.T).ToList();
            if (t <= p[0].T) return p[0].D;
            for (int i = 1; i < p.Count; i++)
            {
                if (t > p[i].T) continue;
                float span = p[i].T - p[i - 1].T;
                if (span <= 0) return Math.Max(p[i].D, p[i - 1].D);
                return p[i - 1].D + (p[i].D - p[i - 1].D) * (t - p[i - 1].T) / span;
            }
            return p[p.Count - 1].D;
        }

        /// <summary>Speed to set, or null when the app should not be driving this channel.</summary>
        public static int? Decide(FanSettings s, FanKind kind, FanState st, float? cpu, float? gpu, bool emergency, DateTime now)
        {
            st.Note = "";
            if (!Managed(s) || BiosOnly(s, kind)) { st.Eased = null; st.LastDuty = null; st.MissingSince = null; return null; }

            int floor = Floor(s, kind), duty;
            if (s.Mode == FanMode.Fixed) duty = Clamp(s.Fixed, floor, 100);
            else
            {
                float? t = Pick(s.Source, cpu, gpu);
                if (t == null)
                {
                    if (st.MissingSince == null) st.MissingSince = now;
                    bool brief = (now - st.MissingSince.Value).TotalSeconds < 6;
                    duty = brief && st.LastDuty != null ? st.LastDuty.Value : SafeDuty;
                    if (!brief || st.LastDuty == null) st.Note = "No " + (s.Source == TempSource.Cpu ? "CPU" : s.Source == TempSource.Gpu ? "GPU" : "") + " temperature, holding " + SafeDuty + "%";
                    st.Eased = null;
                }
                else
                {
                    st.MissingSince = null;
                    if (st.Eased == null || t.Value > st.Eased.Value) st.Eased = t;
                    else if (t.Value < st.Eased.Value - Hysteresis) st.Eased = t.Value + Hysteresis;
                    duty = Clamp((int)Math.Round(Evaluate(s.Points, st.Eased.Value)), floor, 100);
                    if (st.LastDuty != null && duty < st.LastDuty.Value - MaxDropPerTick) duty = st.LastDuty.Value - MaxDropPerTick;
                }
            }
            duty = Math.Max(duty, floor); // the holding speeds above can be lower than a pump's minimum
            if (st.StoppedTicks >= 5) { duty = 100; st.Note = "No RPM reading, running at 100%. Check this fan or pump"; }
            if (emergency) { duty = 100; st.Note = "Too hot, running at 100%"; }
            st.LastDuty = duty;
            return duty;
        }

        /// <summary>Spots a fan or pump that was turning and has stopped.</summary>
        public static void TrackSpin(FanState st, float? rpm)
        {
            if (rpm == null) return;
            if (rpm.Value > 0) { st.SpunBefore = true; st.StoppedTicks = 0; }
            else if (st.SpunBefore) st.StoppedTicks++;
        }
    }

    public class OverheatLatch
    {
        private int _hot;
        public bool Active { get; private set; }
        public bool Update(float? cpu, float? gpu)
        {
            cpu = FanLogic.Real(cpu); gpu = FanLogic.Real(gpu);
            bool hot = (cpu ?? 0) >= FanLogic.CpuHot || (gpu ?? 0) >= FanLogic.GpuHot;
            bool cool = (cpu ?? 0) < FanLogic.CpuCool && (gpu ?? 0) < FanLogic.GpuCool;
            _hot = hot ? _hot + 1 : 0;
            if (_hot >= 3) Active = true;
            else if (cool) Active = false;
            return Active;
        }
    }

    public class TempReading
    {
        public string Id, Title, Name, Detail;
        public float? Temp;
        public int Warm, Hot;
        public bool Paused; // switched off on purpose, as opposed to failing to read
        public bool NoSensor; // the part has no temperature sensor, so a missing reading is not a fault

        /// <summary>The CPU card while PawnIO is not in use. It says why, and still shows the load.</summary>
        public static TempReading PausedCpu(string name, float? load, bool installed, bool antiCheat, bool loaded)
        {
            string why = !installed ? "Temperature needs PawnIO" : (antiCheat ? "FACEIT running, PawnIO " : "Sensor off, PawnIO ") + (loaded ? "still loaded" : antiCheat ? "not in use" : "unloaded");
            return new TempReading { Id = "cpu", Title = "CPU", Name = name, Paused = true, Warm = 80, Hot = 90, Detail = (load == null ? "Load --" : "Load " + load.Value.ToString("0") + "%") + "\n" + why };
        }
    }

    public class FanReading
    {
        public string Id, DefaultName;
        public FanKind Kind;
        public float? Rpm;
        public float? ReportedDuty;
        public bool Controllable;
        // filled in by the engine
        public FanSettings Settings;
        public int? Target;
        public string Note;
    }

    public class Snapshot
    {
        public List<TempReading> Temps = new List<TempReading>();
        public List<FanReading> Fans = new List<FanReading>();
        public float? Cpu, Gpu, CpuLoad; // CpuLoad comes from Windows and works without PawnIO
        public string CpuName = "";
        public bool DriverActive, DriverInstalled, DriverLoaded, Overheat;
        public bool AntiCheat, UnloadFailed, LoadFailed; // filled in by the engine
        public string DriverText = "", HubText = "";
        public List<string> Warnings = new List<string>();

        /// <summary>The status line, without a separator for parts that don't exist on this PC.</summary>
        public string Status()
        {
            string driver = DriverText + (DriverActive ? " in use" : !DriverInstalled ? "" : DriverLoaded ? ", still loaded but not in use" : ", unloaded");
            return string.Join("   \u00B7   ", new[] { HubText, driver }.Where(x => !string.IsNullOrEmpty(x)));
        }
    }

    public static class Log
    {
        private static readonly object Gate = new object();
        private static readonly List<string> Lines = new List<string>();
        public static void Write(string s)
        {
            lock (Gate)
            {
                Lines.Add(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "  " + s);
                if (Lines.Count > 400) Lines.RemoveRange(0, 100);
            }
        }
        public static string[] All() { lock (Gate) return Lines.ToArray(); }
    }
}
