using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PcMonitor
{
    public enum DriverPrompt { None, Faceit, StillLoaded }

    /// <summary>What the banner shows. Nothing is ever unloaded without the user clicking.</summary>
    public static class DriverBanner
    {
        public static DriverPrompt Choose(Snapshot s, bool dismissed)
        {
            if (!s.DriverInstalled || !s.DriverLoaded) return DriverPrompt.None;
            if (s.UnloadFailed) return DriverPrompt.StillLoaded; // stays until it is solved
            return s.AntiCheat && !dismissed ? DriverPrompt.Faceit : DriverPrompt.None;
        }

        public static string Text(DriverPrompt p)
        {
            return p == DriverPrompt.Faceit ? "FACEIT Anti-Cheat was detected. Would you like to unload PawnIO now so it doesn't conflict?"
                : p == DriverPrompt.StillLoaded ? "PawnIO is STILL LOADED in Windows, most likely because another program is using it. FACEIT may still block launch." : "";
        }
    }

    /// <summary>
    /// Programs known to use PawnIO. Matching is by name only: looking into other programs' open handles would be more exact,
    /// but is the kind of thing an anti-cheat has good reason to object to.
    /// </summary>
    public static class PawnUsers
    {
        private static readonly Dictionary<string, string> Known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "HWiNFO64", "HWiNFO" }, { "HWiNFO32", "HWiNFO" }, { "FanControl", "Fan Control" }, { "LibreHardwareMonitor", "LibreHardwareMonitor" },
            { "OpenHardwareMonitor", "OpenHardwareMonitor" }, { "OCCT", "OCCT" }, { "OpenRGB", "OpenRGB" }
        };

        public static string[] Names(IEnumerable<string> processNames)
        {
            return processNames.Where(Known.ContainsKey).Select(p => Known[p]).Distinct().OrderBy(n => n).ToArray();
        }

        public static string Join(IList<string> names)
        {
            return names.Count < 2 ? string.Concat(names) : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
        }

        public static List<Process> Running()
        {
            var hits = new List<Process>();
            foreach (Process p in Process.GetProcesses()) { if (Known.ContainsKey(p.ProcessName)) hits.Add(p); else p.Dispose(); }
            return hits;
        }

        /// <summary>Asks each program to close normally, so tools like Fan Control can give fans back first. Returns those still open.</summary>
        public static List<Process> AskToClose(List<Process> programs, int waitMs)
        {
            foreach (Process p in programs)
            {
                // Programs hidden in the tray have no main window, so ask their other windows.
                try { if (!p.HasExited && !p.CloseMainWindow()) CloseWindows(p.Id); }
                catch (Exception e) { Log.Write("Closing " + p.ProcessName + ": " + e.Message); }
            }
            var clock = Stopwatch.StartNew();
            return programs.Where(p => { try { return !p.WaitForExit((int)Math.Max(0, waitMs - clock.ElapsedMilliseconds)); } catch { return true; } }).ToList();
        }

        public static void ForceClose(List<Process> programs)
        {
            foreach (Process p in programs)
                try { p.Kill(); p.WaitForExit(2000); } catch (Exception e) { Log.Write("Force closing: " + e.Message); }
        }

        private static void CloseWindows(int processId)
        {
            EnumWindows((window, x) =>
            {
                uint owner;
                GetWindowThreadProcessId(window, out owner);
                if (owner == processId) PostMessage(window, 0x10, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE
                return true;
            }, IntPtr.Zero);
        }

        private delegate bool WindowCallback(IntPtr window, IntPtr x);
        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr x);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);
    }

    /// <summary>A question with named buttons. Closing it or pressing Esc or Enter picks the safe answer.</summary>
    public sealed class ChoiceDialog : ScaledForm
    {
        private readonly Label _label;
        private readonly Button _a, _b;

        public ChoiceDialog(string text, string yes, string no)
        {
            Text = "VanePilot"; BackColor = Look.Back; ForeColor = Look.Text; Font = Look.F(13); AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            _label = new Label { Text = text, UseMnemonic = false }; _a = Look.Btn(yes, 100); _b = Look.Btn(no, 100);
            _a.DialogResult = DialogResult.Yes; _b.DialogResult = DialogResult.No;
            Rescaled(1);
            Controls.AddRange(new Control[] { _label, _a, _b });
            AcceptButton = _b; CancelButton = _b; ActiveControl = _b;
        }

        /// <summary>Fits everything to the text, which can wrap differently at another scale.</summary>
        protected override void Rescaled(float from)
        {
            int m = Look.S(20), w = Look.S(460);
            int h = TextRenderer.MeasureText(_label.Text, Font, new Size(w, 0), TextFormatFlags.WordBreak).Height + Look.S(8);
            _label.Bounds = new Rectangle(m, m, w, h);
            foreach (Button x in new[] { _a, _b }) x.Width = Math.Max(Look.S(100), TextRenderer.MeasureText(x.Text, x.Font).Width + Look.S(24));
            _b.Location = new Point(m + w - _b.Width, m + h + Look.S(16)); _a.Location = new Point(_b.Left - _a.Width - Look.S(8), _b.Top);
            ClientSize = new Size(w + 2 * m, _b.Bottom + m);
        }

        public static bool Ask(IWin32Window owner, string text, string yes, string no)
        {
            using (var d = new ChoiceDialog(text, yes, no)) return d.ShowDialog(owner) == DialogResult.Yes;
        }
    }
}
