using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PcMonitor
{
    /// <summary>Dark menu to match the window.</summary>
    public sealed class MenuLook : ToolStripProfessionalRenderer
    {
        private sealed class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Look.Panel; } }
            public override Color MenuBorder { get { return Look.Line; } }
            public override Color MenuItemBorder { get { return Look.Line; } }
            public override Color MenuItemSelected { get { return Look.Line; } }
            public override Color MenuItemSelectedGradientBegin { get { return Look.Line; } }
            public override Color MenuItemSelectedGradientEnd { get { return Look.Line; } }
            public override Color ImageMarginGradientBegin { get { return Look.Panel; } }
            public override Color ImageMarginGradientMiddle { get { return Look.Panel; } }
            public override Color ImageMarginGradientEnd { get { return Look.Panel; } }
        }
        public MenuLook() : base(new Colors()) { RoundedEdges = false; }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Look.Dim; base.OnRenderArrow(e); }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (var p = new Pen(Look.Line)) e.Graphics.DrawLine(p, Look.S(10), e.Item.Height / 2, e.Item.Width - Look.S(10), e.Item.Height / 2); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            TextRenderer.DrawText(e.Graphics, "\u2713", Look.F(15, true), new Rectangle(e.ImageRectangle.X - Look.S(4), 0, e.ImageRectangle.Width + Look.S(8), e.Item.Height), Look.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>Explains the option under the mouse, next to the menu. Windows' own tips cover the options below, and hide behind submenus.</summary>
    public sealed class MenuTips : IDisposable
    {
        private readonly Form _owner; private ToolStripItem _item;
        private readonly Timer _delay = new Timer { Interval = 450 };
        private readonly ToolTip _tip = new ToolTip { OwnerDraw = true, ShowAlways = true, UseAnimation = false, UseFading = false };
        private const TextFormatFlags Flags = TextFormatFlags.NoPrefix;

        public MenuTips(Form owner)
        {
            _owner = owner;
            _delay.Tick += (a, b) => { _delay.Stop(); Show(); };
            _tip.Popup += (a, b) => b.ToolTipSize = Measure();
            _tip.Draw += (a, b) =>
            {
                using (var back = new SolidBrush(Look.Back)) b.Graphics.FillRectangle(back, b.Bounds);
                using (var pen = new Pen(Look.Line)) b.Graphics.DrawRectangle(pen, 0, 0, b.Bounds.Width - 1, b.Bounds.Height - 1);
                TextRenderer.DrawText(b.Graphics, b.ToolTipText, Look.F(12), new Point(Look.S(8), Look.S(6)), Look.Text, Flags);
            };
        }

        public void Add(ToolStripDropDownMenu m)
        {
            m.ShowItemToolTips = false;
            foreach (ToolStripMenuItem i in m.Items.OfType<ToolStripMenuItem>())
            {
                ToolStripMenuItem item = i;
                item.MouseEnter += (a, b) => { Hide(); _item = item; _delay.Start(); };
                item.MouseLeave += (a, b) => { if (_item == item) Hide(); };
            }
            m.Closed += (a, b) => { if (_item != null && _item.Owner == m) Hide(); };
        }

        private Size Measure() { return _item == null ? Size.Empty : TextRenderer.MeasureText(_item.ToolTipText, Look.F(12), Size.Empty, Flags) + new Size(Look.S(16), Look.S(12)); }

        private void Show()
        {
            if (_item == null || _item.Owner == null || !_item.Owner.Visible) return;
            Size s = Measure(); Rectangle area = Screen.FromControl(_item.Owner).WorkingArea, menu = _item.Owner.Bounds;
            var sub = ((ToolStripMenuItem)_item).HasDropDownItems ? ((ToolStripMenuItem)_item).DropDown : null;
            _tip.Show(_item.ToolTipText, _owner, Place(menu, menu.Top + _item.Bounds.Top, sub != null && sub.Visible ? sub.Bounds : Rectangle.Empty, s, area, Look.S(6)) - new Size(_owner.Location), 30000); // a form's tips count from its corner, title bar included
        }

        /// <summary>Right of the menu at the option's height, or left if there is no room. Above the submenu when one is open.</summary>
        public static Point Place(Rectangle menu, int top, Rectangle sub, Size tip, Rectangle area, int gap)
        {
            int x = menu.Right + gap, y = top;
            if (!sub.IsEmpty) { x = sub.Left; y = sub.Top - tip.Height - gap; if (y < area.Top) y = sub.Bottom + gap; if (x + tip.Width > area.Right) x = area.Right - tip.Width; }
            else if (x + tip.Width > area.Right) x = menu.Left - gap - tip.Width;
            return new Point(Math.Max(area.Left, x), Math.Max(area.Top, Math.Min(y, area.Bottom - tip.Height)));
        }

        private void Hide() { _delay.Stop(); _item = null; if (_owner.IsHandleCreated && !_owner.IsDisposed) _tip.Hide(_owner); }
        public void Dispose() { _delay.Dispose(); _tip.Dispose(); }
    }

    public static class Look
    {
        public static float Scale = 1f;
        public static int S(float v) { return (int)Math.Round(v * Scale); }
        public static readonly Color Back = Color.FromArgb(20, 23, 28), Panel = Color.FromArgb(30, 34, 41), Line = Color.FromArgb(54, 60, 71),
            Text = Color.FromArgb(236, 239, 244), Dim = Color.FromArgb(160, 168, 181), Accent = Color.FromArgb(71, 197, 230),
            Good = Color.FromArgb(104, 196, 140), Warm = Color.FromArgb(236, 180, 84), Hot = Color.FromArgb(240, 108, 100);
        private static readonly Dictionary<string, Font> Cache = new Dictionary<string, Font>();
        public static Font F(float px, bool bold = false)
        {
            string k = S(px) + "|" + bold; Font f;
            if (!Cache.TryGetValue(k, out f)) Cache[k] = f = new Font("Segoe UI", S(px), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            return f;
        }
        // The same sizes at the current scale, for something laid out at another one. Sizes are whole numbers at 100%, so nothing drifts.
        public static int Again(int v, float from) { return S((float)Math.Round(v / from)); }
        public static Size Again(Size v, float from) { return new Size(Again(v.Width, from), Again(v.Height, from)); }
        public static Padding Again(Padding v, float from) { return new Padding(Again(v.Left, from), Again(v.Top, from), Again(v.Right, from), Again(v.Bottom, from)); }
        public static Font Again(Font v, float from) { return F((float)Math.Round(v.Size / from), v.Bold); }
        public static GraphicsPath Round(RectangleF r, float d)
        {
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
        public static Color ForTemp(float? t, int warm, int hot) { return t == null ? Dim : t >= hot ? Hot : t >= warm ? Warm : Good; }
        public static void Txt(Graphics g, string s, Font f, Color c, Rectangle r, TextFormatFlags a = TextFormatFlags.Left)
        {
            TextRenderer.DrawText(g, s ?? "", f, r, c, a | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
        public static Button Btn(string text, int w)
        {
            var b = new Button { Text = text, Width = S(w), Height = S(30), FlatStyle = FlatStyle.Flat, ForeColor = Text, BackColor = Panel, Font = F(13), Cursor = Cursors.Hand, UseMnemonic = false };
            b.FlatAppearance.BorderColor = Line; b.FlatAppearance.MouseOverBackColor = Line;
            return b;
        }
    }

    public class Canvas : Control
    {
        public Canvas() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Look.Back; }

        /// <summary>Draws and reacts at the scale of the window it is in. See ScaledForm.</summary>
        protected override void WndProc(ref Message m)
        {
            var f = FindForm() as ScaledForm; float was = Look.Scale;
            if (f == null || f.UiScale == was) { base.WndProc(ref m); return; }
            Look.Scale = f.UiScale;
            try { base.WndProc(ref m); } finally { Look.Scale = was; }
        }
    }

    public class TempCard : Canvas
    {
        private readonly List<float> _past = new List<float>();
        public TempReading Reading;
        public TempCard() { Size = new Size(Look.S(256), Look.S(158)); Margin = new Padding(0, 0, Look.S(12), Look.S(12)); }

        public void Show(TempReading r)
        {
            Reading = r;
            if (r.Paused) _past.Clear();
            if (r.Temp != null) { _past.Add(r.Temp.Value); if (_past.Count > 200) _past.RemoveAt(0); }
            AccessibleName = r.Title + " " + r.Name + " " + (r.Paused ? "paused" : r.Temp == null ? "no reading" : r.Temp.Value.ToString("0") + " degrees");
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Look.Back);
            TempReading r = Reading; if (r == null) return;
            var box = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color c = Look.ForTemp(r.Temp, r.Warm, r.Hot);
            int m = Look.S(14), w = Width - 2 * m;
            using (GraphicsPath p = Look.Round(box, Look.S(14))) using (var b = new SolidBrush(Look.Panel)) g.FillPath(b, p);
            if (_past.Count > 1)
            {
                float lo = Math.Min(_past.Min() - 2, _past.Max() - 12), hi = _past.Max() + 2, top = Look.S(66), bottom = Height - Look.S(54), step = (float)w / 199;
                PointF[] pts = _past.Select((v, i) => new PointF(m + w - (_past.Count - 1 - i) * step, bottom - (v - lo) / (hi - lo) * (bottom - top))).ToArray();
                using (var pen = new Pen(Color.FromArgb(120, c), Math.Max(1.5f, Look.S(2)))) g.DrawLines(pen, pts);
            }
            string state = r.Paused ? "" : r.Temp == null ? r.NoSensor ? "No temp sensor" : "No reading" : r.Temp >= r.Hot ? "Hot" : r.Temp >= r.Warm ? "Warm" : "Normal";
            Look.Txt(g, r.Title, Look.F(15, true), Look.Text, new Rectangle(m, Look.S(11), w - Look.S(r.NoSensor ? 104 : r.Temp == null ? 76 : 54), Look.S(22))); // leaves room for the state
            Look.Txt(g, state, Look.F(13), c, new Rectangle(m, Look.S(12), w, Look.S(20)), TextFormatFlags.Right);
            Look.Txt(g, r.Name, Look.F(12), Look.Dim, new Rectangle(m, Look.S(32), w, Look.S(18)));
            Look.Txt(g, r.Paused ? "Paused" : r.NoSensor && r.Temp == null ? "N/A" : r.Temp == null ? "--" : r.Temp.Value.ToString("0") + "°C", Look.F(r.Paused || r.NoSensor ? 30 : 40, true), r.Paused || r.NoSensor ? Look.Dim : Look.Text, new Rectangle(m, Look.S(54), w, Look.S(56)));
            string[] lines = (r.Detail ?? "").Split('\n');
            for (int i = 0; i < lines.Length; i++) Look.Txt(g, lines[i], Look.F(12), Look.Dim, new Rectangle(m, Height - Look.S(46) + i * Look.S(18), w, Look.S(18)));
        }
    }

    public class DarkSlider : Canvas
    {
        private int _v; public int Min = 0;
        public event Action<int> Moved; public event Action<int> Dropped;
        public DarkSlider() { Height = Look.S(28); SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; BackColor = Look.Panel; AccessibleRole = AccessibleRole.Slider; }
        public int Value { get { return _v; } set { value = FanLogic.Clamp(value, Min, 100); if (value != _v) { _v = value; Invalidate(); } } }
        private int Pad { get { return Look.S(9); } }
        private void At(int x) { Value = Min + (int)Math.Round((x - Pad) * (100.0 - Min) / Math.Max(1, Width - 2 * Pad)); if (Moved != null) Moved(_v); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); Capture = true; At(e.X); }
        protected override void OnMouseMove(MouseEventArgs e) { if (Capture && e.Button == MouseButtons.Left) At(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { Capture = false; if (Dropped != null) Dropped(_v); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Value--; else if (e.KeyCode == Keys.Right) Value++; else return;
            if (Moved != null) Moved(_v); if (Dropped != null) Dropped(_v);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(BackColor);
            float y = Height / 2f, x = Pad + (Width - 2f * Pad) * (_v - Min) / Math.Max(1f, 100f - Min), r = Look.S(7);
            using (var p = new Pen(Look.Line, Look.S(4))) g.DrawLine(p, Pad, y, Width - Pad, y);
            using (var p = new Pen(Look.Accent, Look.S(4))) g.DrawLine(p, Pad, y, x, y);
            using (var b = new SolidBrush(Look.Text)) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
            if (Focused) using (var p = new Pen(Look.Accent, 2)) g.DrawEllipse(p, x - r - 2, y - r - 2, 2 * r + 4, 2 * r + 4);
        }
    }

    public class DarkCombo : ComboBox
    {
        public DarkCombo()
        {
            DropDownStyle = ComboBoxStyle.DropDownList; FlatStyle = FlatStyle.Flat; DrawMode = DrawMode.OwnerDrawFixed;
            BackColor = Look.Line; ForeColor = Look.Text; Font = Look.F(13); ItemHeight = Look.S(22);
        }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool on = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var b = new SolidBrush(on ? Color.FromArgb(48, 94, 117) : Look.Line)) e.Graphics.FillRectangle(b, e.Bounds);
            var r = e.Bounds; r.X += Look.S(6); r.Width -= Look.S(6);
            Look.Txt(e.Graphics, Items[e.Index].ToString(), Font, Look.Text, r, TextFormatFlags.VerticalCenter);
        }
        protected override void OnMouseWheel(MouseEventArgs e) { ((HandledMouseEventArgs)e).Handled = true; } // scrolling the page must not change a fan
    }

    public class FanRow : Canvas
    {
        private static readonly FanMode[] BoardModes = { FanMode.Untouched, FanMode.Fixed, FanMode.Curve };
        private static readonly FanMode[] HubModes = { FanMode.Untouched, FanMode.Auto, FanMode.Fixed, FanMode.Curve };
        private readonly DarkCombo _mode = new DarkCombo();
        private readonly DarkSlider _slider = new DarkSlider();
        private readonly Button _curve = Look.Btn("Edit curve", 104), _rename = Look.Btn("", 76);
        private readonly FanMode[] _modes;
        private readonly ToolTip _tip = new ToolTip();
        private readonly Engine _engine;
        private FanReading _r; private FanSettings _s; private bool _filling; private DateTime _edited;

        public FanRow(Engine engine, FanReading first)
        {
            _engine = engine; Height = Look.S(70); Margin = new Padding(0, 0, 0, Look.S(8));
            _modes = first.Kind == FanKind.Hub ? HubModes : BoardModes;
            foreach (FanMode m in _modes)
                _mode.Items.Add(m == FanMode.Fixed ? "Fixed speed" : m == FanMode.Curve ? "Follow temperature" : m == FanMode.Auto ? "Follow motherboard" : first.Kind == FanKind.Hub ? "Not controlled" : "BIOS controls it");
            _rename.Text = first.Kind == FanKind.Motherboard ? "Set up" : "Rename";
            _mode.AccessibleName = "Control mode"; _slider.AccessibleName = "Fan speed percent";
            Controls.AddRange(new Control[] { _mode, _slider, _curve, _rename });
            _mode.SelectedIndexChanged += (a, b) => { if (!_filling) ChangeMode(_modes[_mode.SelectedIndex]); };
            _slider.Moved += v => { _s.Fixed = v; _edited = DateTime.UtcNow; Invalidate(); };
            _slider.Dropped += v => { _s.Fixed = v; Commit(); };
            _curve.Click += (a, b) => { using (var d = new CurveDialog(_s, _r.Kind, Label())) if (d.ShowDialog(FindForm()) == DialogResult.OK) { _s = d.Result; Commit(); } };
            _rename.Click += (a, b) => { if (_r.Kind == FanKind.Motherboard) { SetUp(); return; } string n = NameDialog.Ask(FindForm(), Label()); if (n != null) { _s.Label = n.Length == 0 ? null : n; Commit(); } };
            Show(first);
        }

        private void ChangeMode(FanMode mode)
        {
            // Ask what is plugged in before the app first controls a motherboard header, because it could be a pump.
            if (_r.Kind == FanKind.Motherboard && _s.Device == Device.NotSet && !FanLogic.Managed(_s) && (mode == FanMode.Fixed || mode == FanMode.Curve))
            {
                _edited = DateTime.UtcNow.AddHours(1); // keep snapshots from changing the row while the question is open
                BeginInvoke((Action)(() =>
                {
                    FanSettings n = SetupDialog.Ask(FindForm(), _s, _r.DefaultName);
                    if (IsDisposed) return;
                    if (n != null) { n.Mode = mode; _s = FanLogic.Allowed(n, _r.Kind); Commit(); } else _edited = DateTime.MinValue;
                    Fill();
                }));
                return;
            }
            _s.Mode = mode; Commit(); Arrange();
        }

        private void SetUp()
        {
            FanSettings n = SetupDialog.Ask(FindForm(), _s, _r.DefaultName);
            if (n != null && !IsDisposed) { _s = n; Commit(); Fill(); }
        }

        /// <summary>What is plugged in and its limit if set up, otherwise what the curve follows or the header's own name.</summary>
        private string Info()
        {
            string set = HeaderText.Summary(_s, _r.Kind);
            return set.Length > 0 ? set : _s.Mode == FanMode.Curve ? HeaderText.Follows(_s) : string.IsNullOrEmpty(_s.Label) ? "" : _r.DefaultName;
        }

        private string Label() { return string.IsNullOrEmpty(_s.Label) ? _r.DefaultName : _s.Label; }
        private void Commit() { _edited = DateTime.UtcNow; _engine.ChangeFan(_s); Invalidate(); }

        public void Show(FanReading r)
        {
            _r = r;
            // Don't let a snapshot taken before the last click undo that click.
            if (_s == null || (DateTime.UtcNow - _edited).TotalSeconds > 4) _s = FanLogic.Allowed(r.Settings, r.Kind).Copy();
            Fill();
        }

        private void Fill()
        {
            _filling = true;
            int i = Array.IndexOf(_modes, _s.Mode); if (_mode.SelectedIndex != i && !_mode.DroppedDown) _mode.SelectedIndex = Math.Max(0, i);
            _slider.Min = FanLogic.Floor(_s, _r.Kind); _slider.Value = _s.Fixed;
            _filling = false;
            AccessibleName = Label();
            string tip = _r.DefaultName + (Info().Length > 0 && Info() != _r.DefaultName ? "\n" + Info() : ""); // in full, for narrow windows
            if (_tip.GetToolTip(this) != tip) _tip.SetToolTip(this, tip);
            Arrange(); Invalidate();
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (_s != null) Arrange(); }
        protected override void Dispose(bool disposing) { if (disposing) _tip.Dispose(); base.Dispose(disposing); }
        private void Arrange()
        {
            int right = Width - Look.S(14), y = Look.S(20);
            _rename.Location = new Point(right - _rename.Width, y);
            int x = _rename.Left - Look.S(200);
            _slider.SetBounds(x, Look.S(21), Look.S(188), Look.S(28));
            _curve.Location = new Point(x, y);
            _mode.SetBounds(x - Look.S(186), Look.S(21), Look.S(172), Look.S(28));
            _mode.Visible = !FanLogic.BiosOnly(_s, _r.Kind); // no choices for a cooler that needs 100%, see OnPaint
            _slider.Visible = _s.Mode == FanMode.Fixed; _curve.Visible = _s.Mode == FanMode.Curve;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Look.Back);
            using (GraphicsPath p = Look.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Look.S(14))) using (var b = new SolidBrush(Look.Panel)) g.FillPath(b, p);
            int m = Look.S(14), nums = _mode.Left - Look.S(196);
            Look.Txt(g, Label(), Look.F(15, true), Look.Text, new Rectangle(m, Look.S(14), nums - m - Look.S(8), Look.S(22)));
            bool note = !string.IsNullOrEmpty(_r.Note);
            string sub = note ? _r.Note : Info();
            Look.Txt(g, sub, Look.F(12), note ? Look.Warm : Look.Dim, new Rectangle(m, Look.S(38), nums - m - Look.S(8), Look.S(18)));
            Look.Txt(g, _r.Rpm == null ? "--" : _r.Rpm.Value.ToString("0"), Look.F(22, true), Look.Text, new Rectangle(nums, Look.S(12), Look.S(74), Look.S(30)), TextFormatFlags.Right);
            Look.Txt(g, "RPM", Look.F(12), Look.Dim, new Rectangle(nums, Look.S(42), Look.S(74), Look.S(18)), TextFormatFlags.Right);
            if (FanLogic.BiosOnly(_s, _r.Kind)) Look.Txt(g, "BIOS controls it", Look.F(13), Look.Dim, new Rectangle(_mode.Left + Look.S(6), _mode.Top, _mode.Width, _mode.Height), TextFormatFlags.VerticalCenter);
            float? duty = _s.Mode == FanMode.Fixed && string.IsNullOrEmpty(_r.Note) ? _s.Fixed : _r.Target ?? _r.ReportedDuty;
            Look.Txt(g, duty == null ? "--" : duty.Value.ToString("0") + "%", Look.F(22, true), Look.Text, new Rectangle(nums + Look.S(84), Look.S(12), Look.S(76), Look.S(30)), TextFormatFlags.Right);
            Look.Txt(g, "power", Look.F(12), Look.Dim, new Rectangle(nums + Look.S(84), Look.S(42), Look.S(76), Look.S(18)), TextFormatFlags.Right);
        }
    }

    public class DarkDialog : ScaledForm
    {
        public DarkDialog(string title, int w, int h)
        {
            Text = title; ClientSize = new Size(Look.S(w), Look.S(h)); BackColor = Look.Back; ForeColor = Look.Text; Font = Look.F(13);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
        }
    }

    public static class NameDialog
    {
        public static string Ask(IWin32Window owner, string now)
        {
            using (var d = new DarkDialog("Rename fan", 360, 120))
            {
                var t = new TextBox { Text = now, MaxLength = 40, BackColor = Look.Panel, ForeColor = Look.Text, BorderStyle = BorderStyle.FixedSingle, Font = Look.F(15), AccessibleName = "Fan name" };
                t.SetBounds(Look.S(16), Look.S(20), Look.S(328), Look.S(28));
                Button ok = Look.Btn("Save", 90), no = Look.Btn("Cancel", 90);
                ok.Location = new Point(Look.S(254), Look.S(72)); no.Location = new Point(Look.S(156), Look.S(72));
                ok.DialogResult = DialogResult.OK; no.DialogResult = DialogResult.Cancel; d.AcceptButton = ok; d.CancelButton = no;
                d.Controls.AddRange(new Control[] { t, no, ok }); t.SelectAll();
                return d.ShowDialog(owner) == DialogResult.OK ? t.Text.Trim() : null;
            }
        }
    }

    public class CurveEditor : Canvas
    {
        public const int T0 = 20, T1 = 100;
        public List<CurvePoint> Points; public int Floor; private CurvePoint _drag;
        private Rectangle Plot { get { return new Rectangle(Look.S(46), Look.S(14), Width - Look.S(62), Height - Look.S(48)); } }
        private PointF Px(float t, float d) { Rectangle r = Plot; return new PointF(r.Left + (t - T0) * r.Width / (T1 - T0), r.Bottom - d * r.Height / 100f); }
        private CurvePoint Near(Point m) { return Points.FirstOrDefault(p => { PointF q = Px(p.T, p.D); return Math.Abs(q.X - m.X) < Look.S(12) && Math.Abs(q.Y - m.Y) < Look.S(12); }); }

        public void MovePoint(CurvePoint p, int t, int d)
        {
            int i = Points.IndexOf(p), lo = i == 0 ? T0 : Points[i - 1].T + 1, hi = i == Points.Count - 1 ? T1 : Points[i + 1].T - 1;
            p.T = FanLogic.Clamp(t, lo, hi);
            // Hotter never means slower.
            p.D = FanLogic.Clamp(d, i == 0 ? Floor : Points[i - 1].D, i == Points.Count - 1 ? 100 : Points[i + 1].D);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            CurvePoint hit = Near(e.Location);
            if (e.Button == MouseButtons.Right) { if (hit != null && Points.Count > 2) { Points.Remove(hit); Invalidate(); } return; }
            if (hit == null && Points.Count < 8)
            {
                Rectangle r = Plot;
                int t = T0 + (int)Math.Round((e.X - r.Left) * (double)(T1 - T0) / r.Width);
                if (t < T0 || t > T1 || Points.Any(p => p.T == t)) return;
                hit = new CurvePoint(t, FanLogic.Clamp((int)Math.Round(FanLogic.Evaluate(Points, t)), Floor, 100));
                Points.Add(hit); Points.Sort((a, b) => a.T.CompareTo(b.T));
            }
            _drag = hit; Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_drag == null) { Cursor = Near(e.Location) != null ? Cursors.Hand : Cursors.Default; return; }
            Rectangle r = Plot;
            MovePoint(_drag, T0 + (int)Math.Round((e.X - r.Left) * (double)(T1 - T0) / r.Width), (int)Math.Round((r.Bottom - e.Y) * 100.0 / r.Height));
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e) { _drag = null; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Look.Back); Rectangle r = Plot;
            using (var pen = new Pen(Look.Line))
            {
                for (int d = 0; d <= 100; d += 25) { PointF p = Px(T0, d); g.DrawLine(pen, r.Left, p.Y, r.Right, p.Y); Look.Txt(g, d + "%", Look.F(12), Look.Dim, new Rectangle(0, (int)p.Y - Look.S(9), Look.S(40), Look.S(18)), TextFormatFlags.Right); }
                for (int t = T0; t <= T1; t += 20) { PointF p = Px(t, 0); g.DrawLine(pen, p.X, r.Top, p.X, r.Bottom); Look.Txt(g, t + "°C", Look.F(12), Look.Dim, new Rectangle((int)p.X - Look.S(25), r.Bottom + Look.S(8), Look.S(50), Look.S(18)), TextFormatFlags.HorizontalCenter); }
            }
            var line = new List<PointF> { Px(T0, Points[0].D) }; line.AddRange(Points.Select(p => Px(p.T, p.D))); line.Add(Px(T1, Points[Points.Count - 1].D));
            using (var pen = new Pen(Look.Accent, Look.S(3))) g.DrawLines(pen, line.ToArray());
            foreach (CurvePoint p in Points)
            {
                PointF q = Px(p.T, p.D); float s = Look.S(p == _drag ? 8 : 6);
                using (var b = new SolidBrush(Look.Text)) g.FillEllipse(b, q.X - s, q.Y - s, 2 * s, 2 * s);
                if (p == _drag) Look.Txt(g, p.T + "°C, " + p.D + "%", Look.F(13, true), Look.Text, new Rectangle((int)Math.Min(q.X + Look.S(12), r.Right - Look.S(86)), (int)Math.Max(q.Y - Look.S(28), 0), Look.S(90), Look.S(20)));
            }
        }
    }

    public class CurveDialog : DarkDialog
    {
        public FanSettings Result;
        public CurveDialog(FanSettings s, FanKind kind, string name) : base("Fan curve: " + name, 620, 470)
        {
            Result = s.Copy();
            if (Result.Points.Count < 2) Result.Points = FanSettings.DefaultCurve(kind);
            var lab = new Label { Text = "Temperature to follow", AutoSize = true, ForeColor = Look.Dim, Location = new Point(Look.S(16), Look.S(20)) };
            var src = new DarkCombo { AccessibleName = "Temperature to follow" }; src.Items.AddRange(new object[] { "Hotter of CPU and GPU", "CPU", "GPU" });
            src.SelectedIndex = (int)Result.Source; src.SetBounds(Look.S(170), Look.S(15), Look.S(200), Look.S(28));
            src.SelectedIndexChanged += (a, b) => Result.Source = (TempSource)src.SelectedIndex;
            int floor = FanLogic.Floor(s, kind);
            foreach (CurvePoint p in Result.Points) p.D = Math.Max(p.D, floor);
            var ed = new CurveEditor { Points = Result.Points, Floor = floor }; ed.SetBounds(Look.S(16), Look.S(56), Look.S(588), Look.S(320));
            var help = new Label { Text = "Drag a point to move it. Click empty space to add one, right-click to remove. Lowest allowed speed is " + floor + "%.", ForeColor = Look.Dim };
            help.SetBounds(Look.S(16), Look.S(380), Look.S(588), Look.S(40));
            Button ok = Look.Btn("Save", 100), no = Look.Btn("Cancel", 100), reset = Look.Btn("Reset curve", 110);
            ok.Location = new Point(Look.S(504), Look.S(424)); no.Location = new Point(Look.S(396), Look.S(424)); reset.Location = new Point(Look.S(16), Look.S(424));
            ok.DialogResult = DialogResult.OK; no.DialogResult = DialogResult.Cancel; AcceptButton = ok; CancelButton = no;
            reset.Click += (a, b) => { Result.Points = ed.Points = FanSettings.DefaultCurve(kind); foreach (CurvePoint p in ed.Points) p.D = Math.Max(p.D, floor); ed.Invalidate(); };
            Controls.AddRange(new Control[] { lab, src, ed, help, reset, no, ok });
        }
    }

    /// <summary>The user guide. The pages are Markdown, which GitHub shows properly, so they open there. README.txt is the copy that works offline.</summary>
    public static class Guide
    {
        public const string Site = "https://github.com/PolarTowers/vanepilot/blob/main/", Start = "README.md", Settings = "docs/settings.md", Questions = "docs/faq.md", Offline = "README.txt";
        public static readonly string[] Pages = { Start, Settings, Questions };

        /// <summary>Through Explorer, so the browser or text editor doesn't get this app's administrator rights.</summary>
        public static bool Open(string page)
        {
            string at = page == Offline ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, page) : Site + page;
            if (page == Offline && !File.Exists(at)) return false;
            try { using (Process.Start("explorer.exe", "\"" + at + "\"")) return true; } catch { return false; }
        }
    }

    public class MainWindow : ScaledForm
    {
        private readonly Engine _engine; private readonly Settings _settings; private readonly bool _demo; private readonly string _version;
        private readonly Label _warn = new Label(), _foot = new Label(), _none = new Label();
        private readonly Panel _scroll = new Panel(), _banner = new Panel();
        private readonly Label _ask = new Label();
        private readonly Button _yes = Look.Btn("", 130), _no = Look.Btn("Keep active", 110);
        private DriverPrompt _prompt; private bool _dismissed, _busy;
        private readonly FlowLayoutPanel _cards = new FlowLayoutPanel();
        private readonly Panel _fans = new Panel();
        private readonly Button _driver = Look.Btn("", 270), _report = Look.Btn("Save report", 110);
        private readonly ToolStripMenuItem _boot = Item("Start with Windows", "Opens VanePilot when you sign in, hidden in the\ntray by the clock, so your fan curves start by themselves."),
            _empty = Item("Show empty fan ports", "Also lists fan ports with nothing plugged in,\nor whose fan isn't spinning."),
            _toTray = Item("Minimize to the hidden icons tray", "Hides the window from the taskbar. Find its icon by the clock,\nsometimes behind the small ^ arrow, and double-click it to come back."),
            _shrink = Item("Shrink to fit the screen", "On a monitor with large scaling, draws VanePilot a bit smaller\nso everything stays visible. Turn it off for the full text size."),
            _perMonitor = Item("Remember size per monitor", "Resize the window on a monitor and it gets that size back there,\nfor up to 3 monitors. Only for monitors at 100% scaling."),
            _reset = Item("Reset window size", "Goes back to the standard size in the middle of this monitor,\nand forgets the size you chose for it."),
            _export = Item("Export settings...", "Saves a copy of your fan settings and options\nto a file you choose."),
            _import = Item("Import settings...", "Loads fan settings and options from a file.\nIt shows what will change and asks first."),
            _windowMenu = Item("Window", "How the window behaves and how big it is."), _fileMenu = Item("Settings file", "Keep a copy of your settings, or load one."),
            _helpMenu = Item("Help", "Where to find what you need."),
            _guide = Item("User guide", "Start here. Shows what VanePilot does and where each topic is.\nOpens in your browser."),
            _aboutSettings = Item("Saving and restoring settings", "How to save a copy, import it, or start over.\nOpens in your browser."),
            _questions = Item("Common questions", "Missing fans, paused cards, warnings and anti-cheat.\nOpens in your browser."),
            _offline = Item("Quick start (offline)", "A short version in README.txt, for when you have no internet.");
        private static ToolStripMenuItem Item(string text, string about) { return new ToolStripMenuItem(text) { ToolTipText = about }; }
        private readonly MenuTips _menuTips;
        private readonly List<MonitorSize> _sizes; private bool _byHand;
        private readonly Dictionary<string, Size> _seen = new Dictionary<string, Size>(); // what the window last had on each monitor at 100%, this run
        private readonly ContextMenuStrip _menu = new ContextMenuStrip();
        private readonly Button _options = Look.Btn("Options", 90);
        private DateTime _menuClosed;
        private readonly Timer _settle = new Timer { Interval = 800 }; // saves the window's place once it stops moving
        private bool _maximized, _tidying;
        /// <summary>Where the window is, or was before it was minimized or maximized. Null until it is known.</summary>
        public WindowPlace LastPlace { get; private set; }
        private readonly Dictionary<string, TempCard> _card = new Dictionary<string, TempCard>();
        private readonly Dictionary<string, FanRow> _row = new Dictionary<string, FanRow>();
        private readonly ToolTip _tip = new ToolTip { AutoPopDelay = 20000 };
        private readonly Icon _trayIcon;
        private readonly NotifyIcon _tray = new NotifyIcon();
        private bool _startHidden; private Snapshot _last;
        private readonly HashSet<string> _spun = new HashSet<string>();

        public MainWindow(Engine engine, Settings settings, bool demo, bool hidden, string driverVersion)
        {
            Rectangle? saved = WindowFit.Restore(settings.Window, Screen.AllScreens.Select(s => s.WorkingArea).ToList(), a => WindowFit.StartDpi(settings.Window, a, settings.ShrinkToFit));
            _sizes = MonitorSizes.Clean(settings.Sizes); _perMonitor.Checked = settings.SizePerMonitor;
            Rectangle home = saved == null ? Screen.PrimaryScreen.WorkingArea : Screen.FromRectangle(saved.Value).WorkingArea;
            IsMain = true; MonitorScale = Dpi.Scale(Dpi.At(home));
            if (saved != null && settings.Window.MonitorDpi != (int)Math.Round(MonitorScale * 96)) Shown += (a, b) => { if (WindowState == FormWindowState.Normal) Landed(true, true); }; // the scaling was changed while the app was closed
            if (saved == null) Shown += (a, b) => { if (WindowState == FormWindowState.Normal) Landed(false, true); }; // its monitor is gone, so use the size for this one
            _engine = engine; _settings = settings; _demo = demo; _startHidden = hidden; _version = driverVersion;
            Text = "VanePilot" + (demo ? " (demo, made-up numbers)" : ""); BackColor = Look.Back; ForeColor = Look.Text; Font = Look.F(13);
            AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(Math.Min(Look.S(900), home.Width), Math.Min(Look.S(520), home.Height));
            if (saved != null) Bounds = saved.Value; else UsePreset(home);
            if (saved != null && settings.Window.WantWidth >= 200 && settings.Window.WantHeight >= 100 && settings.Window.WantWidth <= 30000 && settings.Window.WantHeight <= 30000)
                _wanted = new Size(settings.Window.WantWidth, settings.Window.WantHeight);
            _fitted = WindowFit.Plain(Size, UiScale);
            if (saved != null && settings.Window.Maximized) { _maximized = true; WindowState = FormWindowState.Maximized; }
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { Icon = SystemIcons.Application; }

            var top = new Panel { Dock = DockStyle.Top, Height = Look.S(56) };
            var h1 = new Label { Text = "Temperatures", Font = Look.F(20, true), AutoSize = true, Location = new Point(Look.S(16), Look.S(14)) };
            top.Controls.AddRange(new Control[] { h1, _driver, _report });
            top.Resize += (a, b) => { _driver.Location = new Point(top.Width - _driver.Width - Look.S(20), Look.S(13)); _report.Location = new Point(_driver.Left - _report.Width - Look.S(8), Look.S(13)); };
            _driver.Click += (a, b) => ToggleDriver();
            _tip.SetToolTip(_driver, "On: loads PawnIO and reads CPU, RAM and AIO.\nOff: gives the AIO back to the BIOS and unloads PawnIO from Windows,\nalso after a restart, until you turn it on again.\nOther programs that use PawnIO lose it too.");
            _report.Click += (a, b) => _engine.SaveReport(p => Post(() => MessageBox.Show(this, p == null ? "The report could not be saved." : "Saved to " + p, "VanePilot")));

            _warn.Dock = DockStyle.Top; _warn.AutoSize = false; _warn.Visible = false; _warn.ForeColor = Look.Warm; _warn.Padding = new Padding(Look.S(16), 0, Look.S(16), 0); _warn.UseMnemonic = false;
            _banner.Dock = DockStyle.Top; _banner.Height = Look.S(50); _banner.Visible = false; _banner.BackColor = Look.Panel;
            _ask.ForeColor = Look.Warm; _ask.TextAlign = ContentAlignment.MiddleLeft; _ask.UseMnemonic = false;
            _banner.Controls.AddRange(new Control[] { _ask, _yes, _no });
            _banner.Resize += (a, b) => PlaceBanner();
            _yes.Click += (a, b) => Unload();
            _no.Click += (a, b) => { _dismissed = true; if (_last != null) Render(_last); };
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = Look.S(40) };
            _options.Location = new Point(Look.S(16), Look.S(5));
            // Clicking the button while the menu is open closes the menu first, so don't open it straight again.
            _options.Click += (a, b) => { if ((DateTime.UtcNow - _menuClosed).TotalMilliseconds > 250) _menu.Show(_options, new Point(0, -Look.S(4)), ToolStripDropDownDirection.AboveRight); };
            _menu.Items.AddRange(new ToolStripItem[] { _boot, _empty, new ToolStripSeparator(), _windowMenu, _fileMenu, new ToolStripSeparator(), _helpMenu });
            _windowMenu.DropDownItems.AddRange(new ToolStripItem[] { _shrink, _perMonitor, _toTray, new ToolStripSeparator(), _reset });
            _fileMenu.DropDownItems.AddRange(new ToolStripItem[] { _export, _import });
            _helpMenu.DropDownItems.AddRange(new ToolStripItem[] { _guide, _aboutSettings, _questions, new ToolStripSeparator(), _offline });
            _menuTips = new MenuTips(this);
            foreach (ToolStripDropDownMenu m in Menus())
            {
                _menuTips.Add(m); m.Renderer = new MenuLook(); m.Font = Look.F(13); m.ShowImageMargin = false; m.ShowCheckMargin = m != _fileMenu.DropDown && m != _helpMenu.DropDown;
                foreach (ToolStripItem i in m.Items) { i.ForeColor = Look.Text; if (i is ToolStripMenuItem) i.Padding = new Padding(0, Look.S(4), Look.S(8), Look.S(4)); }
                m.Closing += (a, b) => { b.Cancel = b.CloseReason == ToolStripDropDownCloseReason.ItemClicked; }; // stays open to change several
            }
            foreach (ToolStripMenuItem i in new[] { _boot, _empty, _shrink, _perMonitor, _toTray }) i.CheckOnClick = true;
            _menu.Closed += (a, b) => { _menuClosed = DateTime.UtcNow; };
            _export.Click += (a, b) => { _menu.Close(); Export(); };
            _import.Click += (a, b) => { _menu.Close(); Import(); };
            _guide.Click += (a, b) => Help(Guide.Start); _aboutSettings.Click += (a, b) => Help(Guide.Settings); _questions.Click += (a, b) => Help(Guide.Questions); _offline.Click += (a, b) => Help(Guide.Offline);
            _reset.Click += (a, b) => { _menu.Close(); WindowState = FormWindowState.Normal; Rectangle at = Screen.FromControl(this).WorkingArea; Rescale(FitTo(MonitorScale, at, WindowFit.Wide)); UsePreset(at); _byHand = false; if (MonitorScale == 1f && _sizes.RemoveAll(x => x.Id == Here()) > 0) SaveSizes(); };
            _shrink.Checked = settings.ShrinkToFit;
            _shrink.CheckedChanged += (a, b) =>
            {
                _engine.ShrinkToFit(_shrink.Checked); NotePlace();
                Rescale(FitTo(MonitorScale, Screen.FromControl(this).WorkingArea));
                if (WindowState == FormWindowState.Normal) Landed(true, false);
            };
            _perMonitor.CheckedChanged += (a, b) => _engine.SizePerMonitor(_perMonitor.Checked);
            _toTray.Checked = settings.MinimizeToTray;
            _toTray.CheckedChanged += (a, b) => _engine.MinimizeToTray(_toTray.Checked);
            _empty.Checked = settings.ShowEmpty;
            _foot.AutoSize = false; _foot.ForeColor = Look.Dim; _foot.TextAlign = ContentAlignment.MiddleRight; _foot.UseMnemonic = false;
            bottom.Controls.AddRange(new Control[] { _options, _foot });
            bottom.Resize += (a, b) => _foot.SetBounds(Look.S(120), 0, bottom.Width - Look.S(140), bottom.Height);
            _empty.CheckedChanged += (a, b) => { _engine.ShowEmpty(_empty.Checked); if (_last != null) Render(_last); };
            _boot.Checked = !demo && Startup.IsOn();
            _boot.Click += (a, b) => { string err = _demo ? null : Startup.Set(_boot.Checked); if (err != null) { _boot.Checked = !_boot.Checked; MessageBox.Show(this, err, "VanePilot"); } };

            _scroll.Dock = DockStyle.Fill; _scroll.AutoScroll = true;
            _cards.WrapContents = true; _cards.Margin = Padding.Empty;
            var h2 = new Label { Name = "h2", Text = "Fans and AIO", Font = Look.F(20, true), AutoSize = true };
            _none.ForeColor = Look.Dim; _none.Text = "Looking for fans…";
            _scroll.Controls.AddRange(new Control[] { _cards, h2, _none, _fans });
            _scroll.Resize += (a, b) =>
            {
                Arrange();
                // Windows is still laying out the panel here and ignores part of it, so finish the job afterwards.
                if (!_tidying && IsHandleCreated) { _tidying = true; Post(() => { _tidying = false; Arrange(); }); }
            };
            Controls.Add(_scroll); Controls.Add(_warn); Controls.Add(_banner); Controls.Add(top); Controls.Add(bottom);

            using (var stream = typeof(MainWindow).Assembly.GetManifestResourceStream("VanePilot.tray.ico"))
                _trayIcon = new Icon(stream, SystemInformation.SmallIconSize);
            _tray.Icon = _trayIcon; _tray.Text = "VanePilot"; _tray.Visible = true;
            _tray.DoubleClick += (a, b) => Restore();
            _tray.BalloonTipClicked += (a, b) => Restore();
            _tray.ContextMenuStrip = new ContextMenuStrip();
            _tray.ContextMenuStrip.Items.Add("Open", null, (a, b) => Restore());
            _tray.ContextMenuStrip.Items.Add("Exit", null, (a, b) => Close());
            Resize += (a, b) => { if (WindowState != FormWindowState.Minimized) _maximized = WindowState == FormWindowState.Maximized; else if (_toTray.Checked) Hide(); _settle.Stop(); _settle.Start(); };
            Move += (a, b) => { _settle.Stop(); _settle.Start(); };
            _settle.Tick += (a, b) => { _settle.Stop(); NotePlace(); if (!LastPlace.Same(_settings.Window)) _engine.RememberWindow(LastPlace); };
            FormClosing += (a, b) => { _tray.Visible = false; _settle.Stop(); NotePlace(); };
            _engine.Updated += s => Post(() => Render(s));
            _engine.Alert += m => Post(() => _tray.ShowBalloonTip(10000, "VanePilot", m, ToolTipIcon.Warning));
            SetDriverText(settings.UseDriver);
        }

        protected override void SetVisibleCore(bool v)
        {
            if (_startHidden) { _startHidden = false; if (!IsHandleCreated) CreateHandle(); v = false; }
            base.SetVisibleCore(v);
        }

        private void Help(string page)
        {
            _menu.Close();
            if (!Guide.Open(page)) MessageBox.Show(this, page == Guide.Offline ? "README.txt isn't in VanePilot's folder." : "The page could not be opened. You can visit it yourself:\n\n" + Guide.Site + page, "VanePilot");
        }

        private void Post(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { } }

        /// <summary>For a second launch, from any thread. done runs once the window is up.</summary>
        public void ComeForward(Action done) { Post(() => { Restore(); done(); }); }

        /// <summary>Shows the window from the taskbar or the tray, maximized if it was, with any open question on top.</summary>
        private void Restore()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) ShowWindow(Handle, 9); // SW_RESTORE
            IntPtr front = GetLastActivePopup(Handle);
            SetForegroundWindow(front);
            if (GetForegroundWindow() == front) return;
            // Windows can refuse the focus. Put the window on top of the others anyway.
            foreach (int layer in new[] { -1, -2 }) SetWindowPos(front, new IntPtr(layer), 0, 0, 0, 0, 0x13); // topmost and back, without moving or sizing
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr w, int how);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr w);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr w);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);

        protected override void Dispose(bool disposing) { if (disposing) { _tray.Dispose(); if (_trayIcon != null) _trayIcon.Dispose(); _settle.Dispose(); _menuTips.Dispose(); } base.Dispose(disposing); }

        private Size _wanted, _fitted; // see WindowFit.Land
        protected override Size Chosen { get { return _wanted.IsEmpty ? _fitted : _wanted; } }
        protected override void OnResizeBegin(EventArgs e) { NotePlace(); base.OnResizeBegin(e); } // the size before a drag

        protected override float FitTo(float monitor, Rectangle area) { return FitTo(monitor, area, Chosen.IsEmpty ? WindowFit.Wide : Chosen); }
        private float FitTo(float monitor, Rectangle area, Size chosen)
        {
            if (!_shrink.Checked) return monitor;
            int dpi = (int)Math.Round(monitor * 96); // before the first reading: the usual six cards and three fans
            return WindowFit.FitDpi(dpi, area.Size, Dpi.Frame(dpi), chosen, _card.Count == 0 ? 6 : _card.Count, _row.Count == 0 ? 3 : _row.Count) / 96f;
        }

        /// <summary>Empty unless the user chose a size for this monitor, it is at 100% and the option is on.</summary>
        private Size SizeOn(string monitor, int dpi) { return dpi == 96 && _perMonitor.Checked ? MonitorSizes.Get(_sizes, monitor) : Size.Empty; }
        protected override Size ChosenOn(Screen there, int dpi) { Size s = SizeOn(MonitorSizes.IdOf(there), dpi); return s.IsEmpty ? Chosen : s; }
        protected override void Resized() { _byHand = true; } // noted once it is clear that the window didn't snap
        private void SaveSizes() { _engine.RememberSizes(MonitorSizes.Clean(_sizes)); }

        /// <summary>A size the user chose by hand. Monitors at more than 100% never get one: there, the window is fitted.</summary>
        private void KeepSize(Size s)
        {
            if (!_perMonitor.Checked) return;
            string here = Here(); int had = _sizes.Count;
            // The other monitors keep what the window had there. Otherwise this size would come along to them.
            foreach (var other in _seen) if (other.Key != here && _sizes.Count < MonitorSizes.Max && MonitorSizes.Get(_sizes, other.Key).IsEmpty) _sizes.Insert(0, new MonitorSize { Id = other.Key, Width = other.Value.Width, Height = other.Value.Height });
            if (MonitorScale == 1f) MonitorSizes.Keep(_sizes, here, s, Screen.AllScreens.Select(x => MonitorSizes.IdOf(x)).ToList());
            else if (_sizes.Count == had) return;
            SaveSizes();
        }

        /// <summary>A window that fits one monitor can be too big for one with larger scaling. Going back gives the old size again.</summary>
        protected override void Landed(bool scaled, bool moved)
        {
            string on = Here(); Size own = moved ? SizeOn(on, (int)Math.Round(MonitorScale * 96)) : Size.Empty;
            if (!scaled && own.IsEmpty && (!_perMonitor.Checked || _wanted.IsEmpty)) return; // the same scaling and nothing saved: leave it as it is
            if (!own.IsEmpty) { _wanted = _fitted = own; if (MonitorSizes.Use(_sizes, on)) SaveSizes(); }
            Rectangle a = Screen.FromControl(this).WorkingArea; bool scrolled = _scroll.VerticalScroll.Visible;
            Size was = Chosen;
            if (was.IsEmpty) was = WindowFit.Plain(Size, UiScale);
            Size to = WindowFit.Land(new Size((int)Math.Round(was.Width * UiScale), (int)Math.Round(was.Height * UiScale)), UiScale, a.Size, ref _wanted, _fitted);
            Size = to;
            if (!_wanted.IsEmpty && !scrolled) // narrower can mean more rows of cards, so use the height there is
            {
                Arrange();
                int more = _scroll.DisplayRectangle.Height + Look.S(12) - _scroll.ClientSize.Height;
                if (_scroll.VerticalScroll.Visible && more > 0) Height = Math.Min(Height + more, a.Height + WindowFit.Border / 2);
            }
            _fitted = WindowFit.Plain(Size, UiScale);
            if (_wanted.IsEmpty && Size == to && a.Contains(Location)) { if (Right <= a.Right + WindowFit.Border && Bottom <= a.Bottom + WindowFit.Border) return; }
            int side = WindowFit.Border / 2;
            Location = new Point(Math.Max(a.X - side, Math.Min(Left, a.Right + side - Width)), Math.Max(a.Y, Math.Min(Top, a.Bottom + side - Height)));
        }

        private void Export()
        {
            using (var d = new SaveFileDialog { Title = "Export settings", Filter = "VanePilot settings (*.json)|*.json", FileName = "VanePilot settings " + DateTime.Now.ToString("yyyy-MM-dd") + ".json" })
                if (d.ShowDialog(this) == DialogResult.OK)
                    _engine.ExportSettings(d.FileName, bad => Post(() => { if (bad != null) MessageBox.Show(this, "The settings could not be exported. " + bad, "VanePilot"); }));
        }

        private void Import()
        {
            string file;
            using (var d = new OpenFileDialog { Title = "Import settings", Filter = "VanePilot settings (*.json)|*.json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                file = d.FileName;
            }
            _engine.PlanImport(file, p => Post(() =>
            {
                if (p.Problem != null) { MessageBox.Show(this, p.Problem + " Nothing was changed.", "VanePilot"); return; }
                if (!ChoiceDialog.Ask(this, p.Question(_last != null && _last.DriverActive), "Import", "Cancel")) return;
                _engine.UseImport(p, saved => Post(() =>
                {
                    _empty.Checked = p.Result.ShowEmpty; _toTray.Checked = p.Result.MinimizeToTray; _shrink.Checked = p.Result.ShrinkToFit; _perMonitor.Checked = p.Result.SizePerMonitor;
                    if (!saved) MessageBox.Show(this, "The imported settings are in use, but they could not be saved. They are gone when VanePilot closes.", "VanePilot");
                }));
            }));
        }

        private void UsePreset(Rectangle area)
        {
            Size s = WindowFit.Preset(area.Size, Look.Scale); _wanted = Size.Empty;
            ClientSize = new Size(Look.S(s.Width), Look.S(s.Height));
            Location = new Point(area.X + (area.Width - Width) / 2, area.Y + Math.Max(0, (area.Height - Height) / 2));
        }

        private void NotePlace()
        {
            Rectangle b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            LastPlace = new WindowPlace { X = b.X, Y = b.Y, Width = b.Width, Height = b.Height, Dpi = (int)Math.Round(UiScale * 96), MonitorDpi = (int)Math.Round(MonitorScale * 96), Maximized = _maximized };
            bool settled = Settled;
            if (settled && !WindowFit.Near(WindowFit.Plain(b.Size, UiScale), _fitted)) _wanted = Size.Empty; // resized by hand
            if (settled && _wanted.IsEmpty) _fitted = WindowFit.Plain(b.Size, UiScale);
            if (_byHand && settled) KeepSize(b.Size);
            _byHand = false;
            if (settled && MonitorScale == 1f) _seen[Here()] = Chosen;
            LastPlace.WantWidth = _wanted.Width; LastPlace.WantHeight = _wanted.Height;
        }

        protected override void Rescaled(float from)
        {
            foreach (ToolStripDropDownMenu m in Menus())
            {
                m.Font = Look.Again(m.Font, from);
                foreach (ToolStripMenuItem i in m.Items.OfType<ToolStripMenuItem>()) { i.Font = m.Font; i.Padding = Look.Again(i.Padding, from); }
            }
            PlaceBanner();
            Arrange(); PerformLayout();
        }

        private ToolStripDropDownMenu[] Menus() { return new[] { _menu, (ToolStripDropDownMenu)_windowMenu.DropDown, (ToolStripDropDownMenu)_fileMenu.DropDown, (ToolStripDropDownMenu)_helpMenu.DropDown }; }

        private void SetDriverText(bool on, bool failed = false)
        {
            string text = DriverText(on, failed);
            if (_driver.Text != text) _driver.Text = text;
            _driver.ForeColor = on && !failed ? Look.Good : Look.Warm;
        }
        internal static string DriverText(bool on, bool failed) { return "CPU, RAM and AIO sensors: " + (!on ? "off" : failed ? "try again" : "on"); }

        private void ToggleDriver()
        {
            if (_busy) return;
            if (_settings.UseDriver && (_last == null || !_last.LoadFailed)) { Unload(); return; } // after a failed load, a click tries again
            Version v; Version.TryParse(_version ?? "", out v);
            if (v == null && !_demo)
            {
                if (MessageBox.Show(this, "CPU and RAM temperature and AIO speed need PawnIO, a signed driver made by namazso. It isn't installed.\n\nIf you play on FACEIT, get version 2.2.0 or newer. FACEIT has blocked older ones. If FACEIT still names PawnIO.sys, uninstall it and restart Windows.\n\nOpen pawnio.eu to download it? Restart VanePilot afterwards.", "VanePilot", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                    try { Process.Start("explorer.exe", "https://pawnio.eu/"); } catch { }
                return;
            }
            if (v != null && v < new Version(2, 2) &&
                MessageBox.Show(this, "PawnIO " + v + " is installed. FACEIT has blocked versions older than 2.2.0, so updating first is safer.\n\nTurn the sensors on anyway?", "VanePilot", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            if (_last != null && _last.AntiCheat && !ChoiceDialog.Ask(this, "FACEIT is running. Turning the sensors on loads PawnIO, and FACEIT may block it or your game.\n\nIt's better to wait until FACEIT is closed.", "Turn on anyway", "Keep off")) return;
            Busy(true);
            _engine.UseDriver(true, problem => Post(() => Busy(false))); SetDriverText(true);
        }

        private void Busy(bool on) { _busy = on; _driver.Enabled = _yes.Enabled = _no.Enabled = !on; }

        /// <summary>The one way PawnIO gets unloaded: the engine closes our own sensors first, then Windows has to confirm it.</summary>
        private void Unload()
        {
            if (_busy) return;
            Busy(true); SetDriverText(false);
            _engine.UseDriver(false, problem => Post(() => { Busy(false); if (problem != null) StillLoaded(); }));
        }

        private void StillLoaded()
        {
            List<Process> users = PawnUsers.Running();
            string names = PawnUsers.Join(PawnUsers.Names(users.Select(p => p.ProcessName)));
            if (users.Count == 0)
            {
                if (ChoiceDialog.Ask(this, "PawnIO is still in use by another program, but VanePilot can't tell which. FACEIT may still block launch until it closes.\n\nClose other fan, lighting or sensor programs and try again, or restart Windows to finish.", "Try again", "Cancel")) Unload();
                return;
            }
            if (!ChoiceDialog.Ask(this, "PawnIO is still in use, most likely by " + names + ". FACEIT may still block launch until it closes.\n\nPrograms that control fans get a chance to give them back first.", "Close " + names + " and unload PawnIO", "Keep open")) return;
            Busy(true);
            System.Threading.ThreadPool.QueueUserWorkItem(x =>
            {
                List<Process> open = PawnUsers.AskToClose(users, 3000);
                Post(() =>
                {
                    Busy(false);
                    if (open.Count > 0)
                    {
                        string left = PawnUsers.Join(PawnUsers.Names(open.Select(p => p.ProcessName)));
                        if (!ChoiceDialog.Ask(this, left + " didn't close. It may be asking you something, or have gone to the hidden icons tray. Exiting it there yourself is safest.\n\nForcing it can lose unsaved work and leave fans at their last speed.", "Force close", "Cancel")) return;
                        PawnUsers.ForceClose(open);
                    }
                    Unload();
                });
            });
        }

        private void PlaceBanner()
        {
            int y = (_banner.Height - _yes.Height) / 2;
            _no.Location = new Point(_banner.Width - _no.Width - Look.S(20), y);
            _yes.Location = new Point((_no.Visible ? _no.Left - Look.S(8) : _banner.Width - Look.S(20)) - _yes.Width, y);
            _ask.SetBounds(Look.S(16), 0, _yes.Left - Look.S(28), _banner.Height);
        }

        private void ShowBanner(Snapshot s)
        {
            if (!s.AntiCheat) _dismissed = false; // ask again the next time FACEIT starts
            DriverPrompt p = _busy ? _prompt : DriverBanner.Choose(s, _dismissed);
            if (p == _prompt) return;
            _prompt = p; _ask.Text = DriverBanner.Text(p);
            _yes.Text = p == DriverPrompt.StillLoaded ? "Try again" : "Unload PawnIO";
            _no.Visible = p == DriverPrompt.Faceit; _banner.Visible = p != DriverPrompt.None;
            PlaceBanner();
        }

        public void Render(Snapshot s)
        {
            _last = s; bool layout = false;
            ShowBanner(s);
            if (!_busy) SetDriverText(_settings.UseDriver, s.LoadFailed);
            foreach (string gone in _card.Keys.Where(k => s.Temps.All(t => t.Id != k)).ToList()) { _cards.Controls.Remove(_card[gone]); _card[gone].Dispose(); _card.Remove(gone); layout = true; }
            for (int i = 0; i < s.Temps.Count; i++)
            {
                TempCard c;
                if (!_card.TryGetValue(s.Temps[i].Id, out c)) { _card[s.Temps[i].Id] = c = new TempCard(); _cards.Controls.Add(c); layout = true; }
                if (_cards.Controls.GetChildIndex(c) != i) _cards.Controls.SetChildIndex(c, i);
                c.Show(s.Temps[i]);
            }
            foreach (FanReading f in s.Fans) if (f.Rpm > 0) _spun.Add(f.Id);
            List<FanReading> fans = s.Fans.Where(f => _empty.Checked || _spun.Contains(f.Id) || FanLogic.Managed(f.Settings)).ToList();
            foreach (string gone in _row.Keys.Where(k => fans.All(f => f.Id != k)).ToList()) { _fans.Controls.Remove(_row[gone]); _row[gone].Dispose(); _row.Remove(gone); layout = true; }
            foreach (FanReading f in fans)
            {
                FanRow r;
                if (_row.TryGetValue(f.Id, out r)) r.Show(f);
                else { _row[f.Id] = r = new FanRow(_engine, f); _fans.Controls.Add(r); layout = true; }
                r.Tag = fans.IndexOf(f);
            }
            _none.Text = s.Fans.Count == 0 ? "No controllable fans found yet." : "Fans were found, but none report a speed. Turn on \"Show empty fan ports\" in Options to see them all.";
            _none.Visible = fans.Count == 0;
            string w = string.Join("\n", (s.Overheat ? new[] { "Running hot. Every fan this app controls is at 100% until it cools down." } : new string[0]).Concat(s.Warnings));
            if (_warn.Text != w) { _warn.Text = w; layout = true; }
            _warn.Visible = w.Length > 0;
            _foot.Text = s.Status();
            string tip = "VanePilot | CPU " + (!s.DriverActive ? "paused" : s.Cpu == null ? "--" : s.Cpu.Value.ToString("0") + "°") + "  GPU " + (s.Gpu == null ? "--" : s.Gpu.Value.ToString("0") + "°"); _tray.Text = tip;
            if (layout) { Arrange(); PerformLayout(); } // the warning line can change height while the window is being laid out
        }

        private void Arrange()
        {
            int before = _scroll.ClientSize.Width;
            Place();
            if (_scroll.ClientSize.Width != before) Place(); // the vertical scrollbar came or went
            _scroll.PerformLayout(); // otherwise a stale width can leave a sideways scrollbar
        }

        private void Place()
        {
            if (_scroll.ClientSize.Width < 50) return;
            Point at = _scroll.AutoScrollPosition; int m = Look.S(16), w = _scroll.ClientSize.Width - 2 * m, y = at.Y;
            if (_warn.Text.Length > 0) _warn.Height = TextRenderer.MeasureText(_warn.Text, _warn.Font, new Size(ClientSize.Width - 3 * m, 0), TextFormatFlags.WordBreak).Height + Look.S(12);
            int gap = Look.S(12), per = Math.Max(1, Math.Min(Math.Max(1, _card.Count), (w + gap) / Look.S(268)));
            if (_card.Count > 0 && w + gap >= _card.Count * Look.S(250)) per = _card.Count; // slightly narrower cards to keep them all in one row
            if (per > 3 && _card.Count % per == 1) per--; // no single card on a row of its own
            int rows = (_card.Count + per - 1) / per;
            foreach (TempCard c in _card.Values) c.Width = Math.Min(Look.S(340), (w + gap) / per - gap);
            _cards.SetBounds(m, y, w + gap + 2, rows * Look.S(170)); y += rows * Look.S(170) + Look.S(8);
            Control h2 = _scroll.Controls["h2"]; h2.Location = new Point(m, y); y += Look.S(42);
            _none.SetBounds(m, y, w, Look.S(24));
            _fans.SetBounds(m, y, w, Math.Max(1, _row.Count * Look.S(78)));
            foreach (FanRow r in _row.Values) r.SetBounds(0, (int)(r.Tag ?? 0) * Look.S(78), w, Look.S(70));
        }
    }
}
