using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyProduct("VanePilot")]
[assembly: AssemblyTitle("VanePilot")]
[assembly: AssemblyVersion("1.0.1.0")]

namespace PcMonitor
{
    /// <summary>"Start with Windows" as a scheduled task, because a normal startup entry can't ask for administrator rights.</summary>
    public static class Startup
    {
        private const string Task = "VanePilot";
        private static int Run(string args, out string error)
        {
            var i = new ProcessStartInfo("schtasks.exe", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
            using (Process p = Process.Start(i)) { p.StandardOutput.ReadToEnd(); error = p.StandardError.ReadToEnd(); p.WaitForExit(); return p.ExitCode; }
        }
        public static bool IsOn() { try { string e; return Run("/query /tn \"" + Task + "\"", out e) == 0; } catch { return false; } }
        public static string Set(bool on)
        {
            try
            {
                string e;
                int code = on ? Run("/create /f /rl highest /sc onlogon /tn \"" + Task + "\" /tr \"\\\"" + Application.ExecutablePath + "\\\" --tray\"", out e) : Run("/delete /f /tn \"" + Task + "\"", out e);
                return code == 0 ? null : "Windows refused: " + e;
            }
            catch (Exception x) { return x.Message; }
        }
    }

    public static class Program
    {
        private static Engine _engine;

        [STAThread]
        public static void Main(string[] args)
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            // Libraries live in "lib" so the app folder stays tidy.
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string f = Path.Combine(dir, "lib", new AssemblyName(e.Name).Name + ".dll");
                return File.Exists(f) ? Assembly.LoadFrom(f) : null;
            };
            if (!Directory.Exists(Path.Combine(dir, "lib")))
            {
                MessageBox.Show("VanePilot can't find its \"lib\" folder.\n\nIf you opened it from inside the ZIP, extract the whole ZIP to a folder first, then open VanePilot.exe there.", "VanePilot");
                return;
            }
            bool demo = args.Contains("--demo");
            using (var one = new SingleInstance(demo ? "PcMonitorDemo" : "Global\\PcMonitorApp"))
            {
                if (!one.First)
                {
                    if (args.Contains("--tray")) return; // started by Windows, so nobody asked to see a window
                    // Closing can take 8 s while the fans are handed back, so wait a little longer than that.
                    if (one.AskToShow(10000)) return;
                    if (!one.First) { MessageBox.Show(SingleInstance.NoAnswer(ToTray(dir, demo)), "VanePilot"); return; }
                }
                Start(dir, args, demo, one);
            }
        }

        private static string SettingsFile(string dir, bool demo) { return Path.Combine(dir, demo ? "settings-demo.json" : "settings.json"); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool ToTray(string dir, bool demo) { try { return Settings.Parse(File.ReadAllText(SettingsFile(dir, demo))).MinimizeToTray; } catch { return false; } }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Start(string dir, string[] args, bool demo, SingleInstance one)
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            string file = SettingsFile(dir, demo);
            Settings settings = Settings.Load(file);
            Rectangle? place = WindowFit.Restore(settings.Window, Screen.AllScreens.Select(s => s.WorkingArea).ToList(), a => WindowFit.StartDpi(settings.Window, a, settings.ShrinkToFit));
            Look.Scale = Dpi.Scale(WindowFit.StartDpi(place == null ? null : settings.Window, Screen.FromRectangle(place ?? Screen.PrimaryScreen.WorkingArea).WorkingArea, settings.ShrinkToFit)); // before any window is made
            IHardwareSource hw = demo ? new DemoHardware() : Real();
            _engine = new Engine(hw, settings, file, Path.Combine(dir, demo ? "report-demo.txt" : "report.txt"), demo ? (Func<bool>)null : Engine.FaceitRunning);

            // Whatever ends the app, try to give the fans back first.
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Log.Write("Crash: " + e.ExceptionObject); _engine.Dispose(); };
            Application.ThreadException += (s, e) => Log.Write("Window error: " + e.Exception);
            if (!demo) SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Suspend) _engine.Sleep(); else if (e.Mode == PowerModes.Resume) _engine.Resume(); };

            using (var w = new MainWindow(_engine, settings, demo, args.Contains("--tray"), demo ? "2.2.0" : DriverVersion()))
            {
                IntPtr h = w.Handle; // must exist before the first reading arrives
                _engine.Start();
                one.Listen(() => w.ComeForward(one.Confirm));
                Application.Run(w);
                _engine.Dispose(); // its thread is done after this, so the settings are ours to save
                if (w.LastPlace != null && !w.LastPlace.Same(settings.Window)) { settings.Window = w.LastPlace; settings.Save(file); }
            }
            _engine.Dispose();
        }

        [MethodImpl(MethodImplOptions.NoInlining)] private static IHardwareSource Real() { return new RealHardware(); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string DriverVersion() { Version v = LibreHardwareMonitor.PawnIo.PawnIo.Version; return v == null ? null : v.ToString(); }
    }
}
