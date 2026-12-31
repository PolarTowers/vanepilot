using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace PcMonitor
{
    /// <summary>
    /// Keeps VanePilot to one copy. A second launch asks the running copy to come forward and waits for its answer.
    /// If the running copy was just closing, the second launch takes over instead.
    /// </summary>
    public sealed class SingleInstance : IDisposable
    {
        private readonly Mutex _mutex;
        private readonly EventWaitHandle _show, _shown;
        private RegisteredWaitHandle _wait;
        public bool First { get; private set; }

        public SingleInstance(string name)
        {
            bool made;
            _show = new EventWaitHandle(false, EventResetMode.AutoReset, name + "Show");
            _shown = new EventWaitHandle(false, EventResetMode.AutoReset, name + "Shown");
            _mutex = new Mutex(true, name, out made);
            First = made;
        }

        /// <summary>True when the running copy says its window is in front. Check First afterwards: that copy may have closed.</summary>
        public bool AskToShow(int timeoutMs)
        {
            _shown.Reset();
            AllowSetForegroundWindow(-1); // Windows only lets the program the user just started pass on the focus
            _show.Set();
            int hit;
            try { hit = WaitHandle.WaitAny(new WaitHandle[] { _shown, _mutex }, timeoutMs); }
            catch (AbandonedMutexException e) { hit = e.MutexIndex; }
            if (hit == 1) { First = true; _show.Reset(); }
            return hit == 0;
        }

        /// <summary>show runs on a background thread. A request that came in during startup is still answered.</summary>
        public void Listen(Action show) { _wait = ThreadPool.RegisterWaitForSingleObject(_show, (s, t) => show(), null, -1, false); }
        public void Confirm() { _shown.Set(); }

        /// <summary>Only shown when the running copy doesn't answer.</summary>
        public static string NoAnswer(bool toTray)
        {
            return "VanePilot is already running, but it didn't answer.\n\n" + (toTray
                ? "Look for its window, or for its icon by the clock, sometimes behind the small ^ arrow."
                : "Look for its window or its button on the taskbar.") + " If it is stuck, end it in Task Manager and open it again.";
        }

        public void Dispose()
        {
            if (_wait != null) _wait.Unregister(null);
            if (First) { try { _mutex.ReleaseMutex(); } catch (ApplicationException) { } }
            _mutex.Dispose(); _show.Dispose(); _shown.Dispose();
        }

        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int process);
    }

    /// <summary>Where the window was, in screen pixels, and the monitor scaling it was sized for.</summary>
    public class WindowPlace
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int Dpi { get; set; } // what the window was drawn at, see WindowFit.Dpi
        public int MonitorDpi { get; set; } // what Windows had set
        public bool Maximized { get; set; }
        /// <summary>The size the user chose, at 100% scaling, while the window is smaller only to fit its monitor. Otherwise 0.</summary>
        public int WantWidth { get; set; }
        public int WantHeight { get; set; }
        public bool Same(WindowPlace o) { return o != null && X == o.X && Y == o.Y && Width == o.Width && Height == o.Height && Dpi == o.Dpi && MonitorDpi == o.MonitorDpi && Maximized == o.Maximized && WantWidth == o.WantWidth && WantHeight == o.WantHeight; }
    }

    /// <summary>The size the user gave the window on one monitor, while that monitor was at 100% scaling. With its frame.</summary>
    public class MonitorSize
    {
        public string Id { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
    }

    /// <summary>The list of those sizes. The monitor used last is at the end.</summary>
    public static class MonitorSizes
    {
        public const int Max = 3;

        public static List<MonitorSize> Clean(List<MonitorSize> l)
        {
            var seen = new HashSet<string>();
            List<MonitorSize> good = (l ?? new List<MonitorSize>()).Where(m => m != null && !string.IsNullOrEmpty(m.Id) && m.Width >= 200 && m.Height >= 100 && m.Width <= 30000 && m.Height <= 30000)
                .Reverse().Where(m => seen.Add(m.Id)).Take(Max).Reverse().ToList();
            return good.Select(m => new MonitorSize { Id = m.Id, Width = m.Width, Height = m.Height }).ToList(); // copies, because the engine and the window each have a list
        }

        /// <summary>Empty if there is none.</summary>
        public static Size Get(List<MonitorSize> l, string id) { MonitorSize m = l.FirstOrDefault(x => x.Id == id); return m == null ? Size.Empty : new Size(m.Width, m.Height); }

        /// <summary>With no room left, drops the one not used for the longest time, first among monitors that aren't connected.</summary>
        public static void Keep(List<MonitorSize> l, string id, Size s, ICollection<string> connected)
        {
            l.RemoveAll(x => x.Id == id);
            while (l.Count >= Max) l.Remove(l.FirstOrDefault(x => !connected.Contains(x.Id)) ?? l[0]);
            l.Add(new MonitorSize { Id = id, Width = s.Width, Height = s.Height });
        }

        /// <summary>Marks it as used last. False if nothing changed.</summary>
        public static bool Use(List<MonitorSize> l, string id)
        {
            int i = l.FindIndex(x => x.Id == id);
            if (i < 0 || i == l.Count - 1) return false;
            MonitorSize m = l[i]; l.RemoveAt(i); l.Add(m); return true;
        }

        /// <summary>Windows' ID for the monitor itself. "DISPLAY1" can become another monitor after a restart or unplugging.</summary>
        public static string IdOf(Screen s)
        {
            try { var d = new Device { Size = Marshal.SizeOf(typeof(Device)) }; if (EnumDisplayDevices(s.DeviceName, 0, ref d, 1) && !string.IsNullOrEmpty(d.Id)) return d.Id; }
            catch (EntryPointNotFoundException) { }
            return s.DeviceName;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct Device
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
            public int State;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string name, uint index, ref Device d, uint flags);
    }

    public static class WindowFit
    {
        public const int Border = 14; // Windows counts an invisible border as part of a window

        public static readonly Size Wide = new Size(1756, 679); // the preset, with its frame

        /// <summary>
        /// The scaling to draw at: the monitor's, or less if the chosen layout wouldn't fit then. Never below 100%.
        /// Tries the cards in one row first, then in more rows, but never in fewer than the user chose. All sizes but workArea and frame are at 100%.
        /// </summary>
        public static int FitDpi(int monitor, Size workArea, Size frame, Size chosen, int cards, int fans)
        {
            int inW = chosen.Width - 16, inH = chosen.Height - 39; // without the frame at 100%
            bool own = true; // the first that fits the chosen width is what the user sees now, perhaps scrolling on purpose
            for (int rows = 1; rows <= cards; rows++)
            {
                int per = (cards + rows - 1) / rows, w = rows == 1 ? cards * 250 + 22 : per * 268 + 22; // see MainWindow.Place
                if (inW < w && per > 1) continue;
                int h = 96 + rows * 170 + 50 + fans * 78;
                if (own) h = Math.Min(inH, h);
                own = false;
                int dpi = Math.Min(monitor, Math.Min(96 * (workArea.Width + Border - frame.Width) / Math.Min(w, inW), 96 * (workArea.Height + Border / 2 - frame.Height) / Math.Max(1, h)));
                if (dpi >= 96) return dpi;
            }
            return Math.Min(monitor, 96);
        }

        /// <summary>The scaling to start with. The same monitor setting as last time gives the same result as last time.</summary>
        public static int StartDpi(WindowPlace p, Rectangle area, bool shrink)
        {
            int monitor = Math.Max(96, PcMonitor.Dpi.At(area));
            if (!shrink) return monitor;
            if (p != null && p.Dpi >= 96 && p.Dpi <= monitor && p.MonitorDpi == monitor) return p.Dpi;
            Size chosen = p == null || p.Dpi < 96 ? Wide : p.WantWidth > 0 ? new Size(p.WantWidth, p.WantHeight) : Plain(new Size(p.Width, p.Height), p.Dpi / 96f);
            return FitDpi(monitor, area.Size, PcMonitor.Dpi.Frame(monitor), chosen, 6, 3);
        }

        public static Size Plain(Size px, float scale) { return new Size((int)Math.Round(px.Width / scale), (int)Math.Round(px.Height / scale)); }
        public static bool Near(Size a, Size b) { return Math.Abs(a.Width - b.Width) <= 12 && Math.Abs(a.Height - b.Height) <= 12; } // restoring a window can shift it a few pixels

        /// <summary>
        /// The size in pixels on a monitor the window just arrived on: the size the user chose, or as much of it as fits.
        /// wanted and fitted are at 100% scaling; wanted stays empty while the window has its chosen size.
        /// </summary>
        public static Size Land(Size now, float scale, Size workArea, ref Size wanted, Size fitted)
        {
            Size plain = Plain(now, scale);
            if (wanted.IsEmpty || !Near(plain, fitted)) wanted = plain; // resized by hand since, so that is the chosen size now
            var full = new Size((int)Math.Round(wanted.Width * scale), (int)Math.Round(wanted.Height * scale));
            var fit = new Size(Math.Min(full.Width, workArea.Width + Border), Math.Min(full.Height, workArea.Height + Border / 2));
            if (Plain(fit, scale) == Plain(full, scale)) wanted = Size.Empty;
            return fit;
        }

        /// <summary>
        /// Size of the window's contents before scaling. Six cards in one row with three fan rows below, or 3 x 2 cards on smaller screens.
        /// </summary>
        public static Size Preset(Size workArea, float scale)
        {
            int w = (int)(workArea.Width / scale), h = (int)(workArea.Height / scale) - 48; // room for the title bar
            return w >= 1526 ? new Size(Math.Min(1740, w - 4), Math.Min(640, h)) : new Size(Math.Min(1080, w - 20), Math.Min(780, h));
        }

        /// <summary>The saved place, or null if its title bar can't be reached any more, for example after unplugging a monitor.</summary>
        public static Rectangle? Restore(WindowPlace p, IList<Rectangle> workAreas, Func<Rectangle, int> dpiAt)
        {
            if (p == null || p.Width < 200 || p.Height < 100 || p.Width > 30000 || p.Height > 30000 || Math.Abs((long)p.X) > 60000 || Math.Abs((long)p.Y) > 60000) return null;
            var title = new Rectangle(p.X, p.Y, p.Width, 32);
            Func<Rectangle, int> seen = a => { Rectangle r = Rectangle.Intersect(a, title); return r.Height < 16 ? 0 : r.Width; };
            if (workAreas.Count == 0) return null;
            Rectangle area = workAreas.OrderByDescending(seen).First();
            if (seen(area) < 160) return null;
            float change = p.Dpi < 96 ? 1f : (float)dpiAt(area) / p.Dpi; // the scaling was changed since
            return new Rectangle(p.X, p.Y, Math.Min((int)Math.Round(p.Width * change), area.Width + Border), Math.Min((int)Math.Round(p.Height * change), area.Height + Border / 2));
        }
    }

    /// <summary>Scaling of single monitors. Falls back to 100% where Windows can't say.</summary>
    public static class Dpi
    {
        public static int At(Rectangle r)
        {
            try
            {
                uint x, y; var b = new Box { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };
                return GetDpiForMonitor(MonitorFromRect(ref b, 2), 0, out x, out y) == 0 ? (int)x : 96;
            }
            catch (Exception) { return 96; }
        }

        /// <summary>Title bar and borders, which Windows always draws at the monitor's own scaling.</summary>
        public static Size Frame(int dpi)
        {
            try { int edge = GetSystemMetricsForDpi(92, (uint)dpi); return new Size(2 * (GetSystemMetricsForDpi(32, (uint)dpi) + edge), GetSystemMetricsForDpi(4, (uint)dpi) + 2 * (GetSystemMetricsForDpi(33, (uint)dpi) + edge)); }
            catch (EntryPointNotFoundException) { return new Size(16 * dpi / 96, 39 * dpi / 96); }
        }
        [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int what, uint dpi);

        public static float Scale(int dpi) { return Math.Max(1f, dpi / 96f); }

        /// <summary>0 when Windows itself stretches this window, so its scaling is not ours to follow.</summary>
        public static int Of(IntPtr window)
        {
            try { return AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(window), new IntPtr(-4)) ? (int)GetDpiForWindow(window) : 0; }
            catch (EntryPointNotFoundException) { return 0; }
        }

        [StructLayout(LayoutKind.Sequential)] public struct Box { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromRect(ref Box r, uint flags);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
        [DllImport("user32.dll")] private static extern bool AreDpiAwarenessContextsEqual(IntPtr a, IntPtr b);
    }

    /// <summary>
    /// A window that follows the scaling of the monitor it is on. Look.Scale is one shared number, but a dialog can be on another monitor
    /// than the main window, so each window (and each Canvas in it) sets its own scale while it handles a message.
    /// </summary>
    public class ScaledForm : Form
    {
        public float UiScale = Look.Scale;
        /// <summary>The main window's scale is also the one in effect outside of any window's messages.</summary>
        protected bool IsMain;
        /// <summary>The scaling Windows has set for this window's monitor. UiScale can be lower to fit the screen. 0 until known.</summary>
        protected float MonitorScale;
        /// <summary>The scale to draw at on that monitor. A dialog looks like the window it belongs to.</summary>
        protected virtual float FitTo(float monitor, Rectangle workArea)
        {
            var o = Owner as ScaledForm;
            return o != null && o.MonitorScale == monitor ? o.UiScale : monitor;
        }

        protected override void WndProc(ref Message m)
        {
            float was = Look.Scale; Look.Scale = UiScale;
            try
            {
                if (m.Msg == 0x02E0) // WM_DPICHANGED
                {
                    var b = (Dpi.Box)Marshal.PtrToStructure(m.LParam, typeof(Dpi.Box));
                    MoveTo(Dpi.Scale((int)(m.WParam.ToInt64() & 0xFFFF)), Rectangle.FromLTRB(b.Left, b.Top, b.Right, b.Bottom));
                    m.Result = IntPtr.Zero;
                    return;
                }
                if (m.Msg == 0x02E4 && !Chosen.IsEmpty) // WM_GETDPISCALEDSIZE: Windows would scale the current size, and again on every change during one drag
                {
                    int dpi = (int)m.WParam.ToInt64();
                    Screen there = Screen.AllScreens.OrderByDescending(x => x.Bounds.Contains(Cursor.Position)).FirstOrDefault(x => Dpi.At(x.WorkingArea) == dpi) ?? Screen.FromControl(this);
                    Size size = ChosenOn(there, dpi);
                    float s = FitTo(Dpi.Scale(dpi), there.WorkingArea);
                    Marshal.WriteInt32(m.LParam, (int)Math.Round(size.Width * s)); Marshal.WriteInt32(m.LParam, 4, (int)Math.Round(size.Height * s));
                    m.Result = new IntPtr(1);
                    return;
                }
                if (m.Msg == 0x0214) _sizing = true; // WM_SIZING: only while the user pulls an edge
                base.WndProc(ref m);
            }
            finally { Look.Scale = IsMain ? UiScale : was; }
        }

        private void MoveTo(float monitor, Rectangle suggested)
        {
            if (monitor == MonitorScale) return;
            MonitorScale = monitor;
            Rescale(FitTo(monitor, Screen.FromRectangle(suggested).WorkingArea));
            if (monitor != MonitorScale) return; // changed again meanwhile, and that change has placed the window
            if (WindowState != FormWindowState.Normal) { } // Windows sizes it now. It lands once it is a normal window again.
            else if (FormBorderStyle == FormBorderStyle.Sizable) Bounds = suggested;
            else Location = suggested.Location; // dialogs know their own size
            _landing = _scaled = true; WaitToLand();
        }

        private bool _dragging, _landing, _scaled, _sizing;
        private string _on; // the monitor the window last settled on
        /// <summary>The size the user chose, at 100% scaling, or empty.</summary>
        protected virtual Size Chosen { get { return Size.Empty; } }
        /// <summary>The size to use on that monitor. The one place where it can differ from Chosen is a monitor with its own saved size.</summary>
        protected virtual Size ChosenOn(Screen there, int dpi) { return Chosen; }
        /// <summary>Only then is the current size one the user could have chosen.</summary>
        protected bool Settled { get { return !_landing && !_dragging && WindowState == FormWindowState.Normal && !Snapped(); } }
        private System.Windows.Forms.Timer _wait;
        /// <summary>Windows can still move and size the window for a moment, for example after Win+Shift+arrow.</summary>
        private void WaitToLand()
        {
            if (_dragging) return;
            if (_wait == null) { _wait = new System.Windows.Forms.Timer { Interval = 200 }; _wait.Tick += (a, b) => { _wait.Stop(); Land(); }; }
            _wait.Stop(); _wait.Start();
        }
        protected override void OnResizeBegin(EventArgs e) { _dragging = true; base.OnResizeBegin(e); }
        protected override void OnResizeEnd(EventArgs e)
        {
            _dragging = false; base.OnResizeEnd(e);
            if (_sizing && !_scaled) { _sizing = false; _on = Here(); Resized(); } // pulling an edge onto another monitor isn't moving there
            else if (_on != Here()) _landing = true;
            Land(); _sizing = false;
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (_on == null) _on = Here(); }
        // Windows' own moves between monitors: Win+Shift+arrow, restoring, or a monitor that was unplugged.
        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (_dragging || _landing || _on == null || !IsHandleCreated || WindowState != FormWindowState.Normal || _on == Here()) return;
            _landing = true; WaitToLand();
        }
        /// <summary>Which monitor the window is on.</summary>
        protected string Here() { return MonitorSizes.IdOf(Screen.FromControl(this)); }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (_landing) WaitToLand(); }
        protected override void Dispose(bool disposing) { if (disposing && _wait != null) _wait.Dispose(); base.Dispose(disposing); }
        private void Land()
        {
            if (!_landing || _dragging || WindowState != FormWindowState.Normal) return;
            bool scaled = _scaled, moved = _on != Here(), sizing = _sizing; _landing = _scaled = false;
            if (Snapped() || !scaled && !moved) return; // a snapped window arrives once it is pulled loose
            _on = Here(); Scoped(() => Landed(scaled, !sizing));
        }
        /// <summary>Snapped to a half or corner of the screen, which is what the user wants then.</summary>
        private bool Snapped() { try { return IsHandleCreated && IsWindowArranged(Handle); } catch (EntryPointNotFoundException) { return false; } }
        [DllImport("user32.dll")] private static extern bool IsWindowArranged(IntPtr window);
        /// <summary>After arriving on another monitor, once the mouse let go. scaled: with other scaling. moved: false if an edge was pulled there.</summary>
        protected virtual void Landed(bool scaled, bool moved) { }
        /// <summary>The user pulled an edge and let go.</summary>
        protected virtual void Resized() { }

        /// <summary>For code that Windows calls outside this window's own messages, such as a number box.</summary>
        protected void Scoped(Action a)
        {
            float was = Look.Scale; Look.Scale = UiScale;
            try { a(); } finally { Look.Scale = was; }
        }

        protected override void OnShown(EventArgs e)
        {
            int dpi = Dpi.Of(Handle);
            if (dpi > 0 && Dpi.Scale(dpi) != MonitorScale) // a dialog, or it opened on another monitor than expected
            {
                MonitorScale = Dpi.Scale(dpi);
                Rescale(FitTo(MonitorScale, Screen.FromControl(this).WorkingArea));
            }
            base.OnShown(e);
        }

        private bool _rescaling;
        private float _next;

        /// <summary>
        /// Resizing the window can make Windows change the scaling again before the first change is done. The second one then waits:
        /// inside the first, it would scale the controls that were already done twice.
        /// </summary>
        public void Rescale(float scale)
        {
            _next = scale;
            if (_rescaling) return;
            _rescaling = true;
            try { while (_next != UiScale) RescaleOnce(_next); }
            finally { _rescaling = false; }
        }

        private void RescaleOnce(float scale)
        {
            float from = UiScale;
            Look.Scale = UiScale = scale;
            SuspendLayout();
            Size inside = ClientSize;
            if (!MinimumSize.IsEmpty) MinimumSize = Look.Again(MinimumSize, from);
            var fonts = new Dictionary<Control, Font>(); // read first: a control without its own font follows its parent, and would grow twice
            Fonts(this, fonts);
            Font = Look.Again(Font, from);
            foreach (Control c in Controls) Rescale(c, from, fonts);
            if (FormBorderStyle != FormBorderStyle.Sizable) ClientSize = Look.Again(inside, from);
            ResumeLayout(true);
            Rescaled(from);
            Invalidate(true);
        }

        /// <summary>For what isn't a plain child control.</summary>
        protected virtual void Rescaled(float from) { }

        private static void Fonts(Control c, Dictionary<Control, Font> all) { all[c] = c.Font; foreach (Control inner in c.Controls) Fonts(inner, all); }

        private static void Rescale(Control c, float from, Dictionary<Control, Font> fonts)
        {
            // From the inside out: resizing a panel can make it place its children, which must already have their new size.
            if (c is Panel || c is Canvas) foreach (Control inner in c.Controls) Rescale(inner, from, fonts);
            Rectangle b = c.Bounds;
            c.Font = Look.Again(fonts[c], from);
            c.Margin = Look.Again(c.Margin, from); c.Padding = Look.Again(c.Padding, from);
            var combo = c as ComboBox;
            if (combo != null) combo.ItemHeight = Look.Again(combo.ItemHeight, from);
            c.Location = new Point(Look.Again(b.X, from), Look.Again(b.Y, from));
            if (!c.AutoSize || c is TextBoxBase || c is UpDownBase) c.Size = Look.Again(b.Size, from);
        }
    }
}
