using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PcMonitor
{
    /// <summary>What the user says is plugged into a motherboard header. The motherboard itself can't tell a pump from a fan. Saved as numbers.</summary>
    public enum Device { NotSet = 0, Fan = 1, Aio = 2, Air = 3 }

    /// <summary>
    /// Lowest speeds for known coolers and fans, from the research in PRESETS.md. A preset can raise the 30% motherboard limit, never lower it.
    /// An AIO is only below 100% with a source for it. A fan only needs more than 30% if it stops on purpose at low settings.
    /// </summary>
    public sealed class CoolerModel
    {
        public Device Kind;
        public string Name, Note, Source;
        public int Min;
        public override string ToString() { return Name; }

        public const string OtherAio = "Another AIO", OtherAir = "Another air cooler", OtherFan = "Another fan";
        private const string OneSpeed = "The maker gives only one speed for this pump and no lower limit, so it needs 100%.", ThreePin = "This pump has a 3-pin plug and no published lower speed, so it needs 100%.",
            Usual = "The maker gives no minimum setting for this model, so it uses the normal 30%. Raise it if the manual gives a higher one.";

        /// <summary>Only models with figures on the maker's own page or datasheet (Source). By name within each kind, with the "Another" entry last.</summary>
        public static readonly CoolerModel[] All =
        {
            Aio("Antec Luna", 100, ThreePin, "antec.com/product/cooling/luna360-argb"),
            Aio("Arctic Liquid Freezer III Pro 240 / 360", 30, "Arctic's own test shows this pump turning at every setting, at about 1570 RPM at 30%.", "support.arctic.de/products/liquid-freezer-iii-pro-360-argb/techdocs/LF3"),
            Aio("be quiet! Silent Loop 3", 50, "be quiet! gives 1700 to 3500 RPM for this pump. The lowest is about half, so it stays at 50% or higher.", "bequiet.com/en-us/products/silent-loop-3-360mm"),
            Aio("Cooler Master Elite Liquid", 100, OneSpeed, "coolermaster.com/en-global/products/elite-liquid-series"),
            Aio("DeepCool LS720", 100, ThreePin, "deepcool.com/products/Cooling/cpuliquidcoolers/LS720-High-Performance-360mm-Liquid-CPU-Cooler-1851-1700-AM5/2024/15826.shtml"),
            Aio("Gamdias Aura GL360 V2", 100, ThreePin, "gamdias.com/en/aura/component/cooler/AURA_GL360_V2"),
            Aio("MSI MAG Coreliquid A13", 100, ThreePin, "storage-asset.msi.com/datasheet/liquid-cooling/mx/MAG-CORELIQUID-A13-360.pdf"),
            Aio("MSI MAG Coreliquid A15", 100, OneSpeed, "storage-asset.msi.com/datasheet/liquid-cooling/it/MAG-CORELIQUID-A15-360.pdf"),
            Aio("MSI MAG Coreliquid E360", 100, OneSpeed, "storage-asset.msi.com/datasheet/liquid-cooling/au/MAG-CORELIQUID-E360.pdf"),
            Aio("MSI MAG Coreliquid I360", 100, OneSpeed, "storage-asset.msi.com/datasheet/liquid-cooling/us/MAG-CORELIQUID-I360.pdf"),
            Aio("Phanteks Glacier One M25 LCD", 100, OneSpeed, "phanteks.com/product/glacier-one-360m25-lcd-black"),
            Aio("Phanteks Glacier One S25-SE", 100, OneSpeed, "phanteks.com/product/glacier-one-360s25-se-black"),
            Aio("TRYX Panorama SE 360", 80, "TRYX gives 2800 to 3600 RPM for this pump, so it stays at 80% or higher. This is not for the SE V2, which has another pump.", "tryx.com/en/products/cooling/panorama/panorama-se/black-360"),
            Aio(OtherAio, 100, "Enter the lowest pump speed from your cooler's manual. If it doesn't give one, keep 100%: VanePilot then leaves the AIO to the BIOS.", null),

            Air("be quiet! Dark Rock 6 / Pro 6, switch on P", 30, Usual, "bequiet.com/en-us/products/dark-rock-pro-6"),
            Air("be quiet! Dark Rock 6 / Pro 6, switch on Q", 45, "With the switch on Q its fans stop below 40%, so it stays at 45% or higher.", "bequiet.com/en-us/products/dark-rock-pro-6"),
            Air("be quiet! Pure Rock 3", 30, Usual, "bequiet.com/en-us/products/pure-rock-3-black"),
            Air("be quiet! Pure Rock Pro 3", 30, Usual, "bequiet.com/en-us/products/pure-rock-pro-3"),
            Air("Cooler Master Hyper 212 Black", 30, Usual, "coolermaster.com/en-global/products/hyper-212-black"),
            Air("Cooler Master V4 Alpha 3DHP", 30, "Its fans can stop at low settings, but the maker doesn't say where. If VanePilot warns that it stopped, raise this.", "coolermaster.com/en-global/products/v4-alpha-3dhp-black"),
            Air("Gamdias Boreas M2-51D", 30, Usual, "gamdias.com/en/component/cooler/BOREAS_M2-51D"),
            Air("MSI MAG CoreFrozr AA13", 30, Usual, "storage-asset.msi.com/datasheet/air-cooling/sg/MAG-COREFROZR-AA13.pdf"),
            Air("Thermalright Peerless Assassin 120 SE", 30, Usual, "thermalright.com/product/peerless-assassin-120-se"),
            Air("Thermalright Phantom Spirit 120 EVO", 30, Usual, "thermalright.com/product/phantom-spirit-120-evo"),
            Air("Thermalright Phantom Spirit 120 SE", 30, Usual, "thermalright.com/product/phantom-spirit-120-se"),
            Air(OtherAir, 30, null, null),

            Fan("Arctic P12 PWM PST", 30, "Arctic says this fan stops only below 5%, so the normal 30% is fine.", "arctic.de/en/P12-PWM-PST/ACFAN00120A"),
            Fan("be quiet! Pure Wings 3", 30, Usual, "bequiet.com/en-us/products/pure-wings-3-120mm-pwm"),
            Fan("Corsair RS120 II", 30, "Corsair says this fan runs from 20%, so the normal 30% is fine.", "corsair.com/explorer/diy-builder/fans/corsair-rs-ii-and-rs-ii-argb-fans-everything-you-need-to-know"),
            Fan("Phanteks D30-120", 30, Usual, "phanteks.com/product/d30-120"),
            Fan("Phanteks M25-120 Gen2", 30, Usual, "phanteks.com/product/m25g2-120-black"),
            Fan("Phanteks T30, switch on Hybrid", 55, "With the switch on Hybrid this fan stops below 50%, so it stays at 55% or higher.", "phanteks.com/product/t30-120"),
            Fan("Phanteks T30, switch on Performance or Advanced", 30, Usual, "phanteks.com/product/t30-120"),
            Fan(OtherFan, 30, null, null)
        };

        private static CoolerModel Aio(string name, int min, string note, string source) { return new CoolerModel { Kind = Device.Aio, Name = name, Min = min, Note = note, Source = source }; }
        private static CoolerModel Air(string name, int min, string note, string source) { return new CoolerModel { Kind = Device.Air, Name = name, Min = min, Note = note, Source = source }; }
        private static CoolerModel Fan(string name, int min, string note, string source) { return new CoolerModel { Kind = Device.Fan, Name = name, Min = min, Note = note, Source = source }; }

        public bool Other { get { return Name == OtherAio || Name == OtherAir || Name == OtherFan; } }
        public static CoolerModel[] Of(Device d) { return All.Where(m => m.Kind == d).ToArray(); }
        /// <summary>A listed model, or null for the "Another" entries, unknown names and models of another kind.</summary>
        public static CoolerModel Preset(Device d, string name) { return All.FirstOrDefault(m => m.Kind == d && m.Name == name && !m.Other); }
        /// <summary>The entry to show in the list: "Another ..." for unknown names, null if nothing was chosen as plugged in.</summary>
        public static CoolerModel Find(Device d, string name) { return Preset(d, name) ?? All.FirstOrDefault(m => m.Kind == d && m.Other); }
    }

    /// <summary>The line under a header's name in the main window.</summary>
    public static class HeaderText
    {
        public static string Device(FanSettings s)
        {
            if (CoolerModel.Preset(s.Device, s.Model) != null) return s.Model;
            return !string.IsNullOrEmpty(s.CustomModel) ? s.CustomModel : s.Device == PcMonitor.Device.Aio ? "AIO" : s.Device == PcMonitor.Device.Air ? "CPU cooler" : "Fan";
        }

        /// <summary>Empty if the header isn't set up. "Follows" comes last, because the end is cut off first in a narrow window.</summary>
        public static string Summary(FanSettings s, FanKind kind)
        {
            if (s.Device == PcMonitor.Device.NotSet) return "";
            if (FanLogic.BiosOnly(s, kind)) return Device(s) + "  \u00B7  Controlled by BIOS (needs 100%)";
            string min = FanLogic.Floor(s, kind) + "%", dot = "  \u00B7  ";
            if (!FanLogic.Managed(s)) return Device(s) + dot + "Controlled by BIOS (" + min + " app floor)";
            return Device(s) + dot + "Min " + min + " safety floor" + (s.Mode == FanMode.Curve ? dot + Follows(s) : "");
        }

        public static string Follows(FanSettings s) { return "Follows " + (s.Source == TempSource.Cpu ? "CPU" : s.Source == TempSource.Gpu ? "GPU" : "the hotter of CPU and GPU"); }

        /// <summary>The name for a device: "AIO", or the header's own name. Replaces the old one only if the user hasn't typed their own.</summary>
        public static string AutoName(string current, Device was, Device now, string header)
        {
            current = current.Trim();
            bool typed = current.Length > 0 && current != Auto(was, header);
            return typed ? current : Auto(now, header);
        }

        private static string Auto(Device d, string header) { return d == PcMonitor.Device.Aio ? "AIO" : header; }
    }

    /// <summary>Name, what is plugged in, and the lowest speed for one motherboard header.</summary>
    public sealed class SetupDialog : DarkDialog
    {
        private readonly FanSettings _s;
        private readonly string _header;
        private readonly TextBox _name = Box("Name"), _custom = Box("Model name, optional");
        private readonly DarkCombo _device = new DarkCombo { AccessibleName = "What is plugged in" }, _model = new DarkCombo { AccessibleName = "Model", MaxDropDownItems = 15 };
        private readonly NumericUpDown _min = new NumericUpDown();
        private readonly Label _nameLabel, _deviceLabel, _modelLabel, _customLabel, _minLabel;
        private readonly Label _hint = new Label { ForeColor = Look.Warm, UseMnemonic = false }, _note = new Label { ForeColor = Look.Dim, UseMnemonic = false };
        private readonly Button _ok = Look.Btn("Save", 100), _no = Look.Btn("Cancel", 100);
        private Device _was;
        private bool _listing;
        private int _noteTop;

        public SetupDialog(FanSettings s, string header) : base("Set up: " + header, 500, 316)
        {
            _s = s.Copy(); _header = header;
            _name.Text = string.IsNullOrEmpty(s.Label) ? header : s.Label;
            _custom.Text = s.CustomModel ?? "";
            _device.Items.AddRange(new object[] { "Not sure", "Case or radiator fan", "AIO pump, or AIO with one cable", "CPU air cooler" });
            _min.Minimum = FanLogic.MotherboardFloor; _min.Maximum = 100; _min.BackColor = Look.Panel; _min.ForeColor = Look.Text; _min.BorderStyle = BorderStyle.FixedSingle; _min.Font = Look.F(15); _min.AccessibleName = "Lowest speed percent";
            _hint.Text = "Editable: check your cooler's spec sheet before lowering below 100%.";

            _nameLabel = Row("Name", _name); _deviceLabel = Row("Plugged in here", _device); _modelLabel = Row("Model", _model);
            _customLabel = Row("Model name (optional)", _custom); _minLabel = Row("Lowest speed (%)", _min);
            _ok.DialogResult = DialogResult.OK; _no.DialogResult = DialogResult.Cancel; AcceptButton = _ok; CancelButton = _no;
            Controls.AddRange(new Control[] { _hint, _note, _no, _ok });

            _device.SelectedIndex = (int)_s.Device; _was = _s.Device;
            List(_s.Model);
            Choose();
            if (_min.Enabled && _s.MinDuty > 0) _min.Value = FanLogic.Floor(_s, FanKind.Motherboard);
            Explain(); // for the saved number
            _device.SelectedIndexChanged += (a, b) =>
            {
                var now = (Device)_device.SelectedIndex;
                _name.Text = HeaderText.AutoName(_name.Text, _was, now, _header); _was = now;
                List(null); Scoped(Choose);
            };
            _model.SelectedIndexChanged += (a, b) => { if (!_listing) Scoped(Choose); };
            _min.ValueChanged += (a, b) => Scoped(Explain);
        }

        private static TextBox Box(string name) { return new TextBox { MaxLength = 40, BackColor = Look.Panel, ForeColor = Look.Text, BorderStyle = BorderStyle.FixedSingle, Font = Look.F(15), AccessibleName = name }; }

        private Label Row(string text, Control c)
        {
            var l = new Label { Text = text, AutoSize = true, ForeColor = Look.Dim };
            Controls.AddRange(new[] { l, c });
            return l;
        }

        private CoolerModel Picked { get { return (CoolerModel)_model.SelectedItem; } } // null for "Not sure"
        private bool AsksModel { get { return Picked != null && Picked.Other; } }

        /// <summary>Shows the models for what is plugged in, with one of them chosen.</summary>
        private void List(string model)
        {
            var d = (Device)_device.SelectedIndex;
            _listing = true;
            _model.Items.Clear(); _model.Items.AddRange(CoolerModel.Of(d)); _model.SelectedItem = CoolerModel.Find(d, model);
            _listing = false;
        }

        private void Choose()
        {
            var d = (Device)_device.SelectedIndex;
            // A listed pump's minimum is fixed. A fan's can be raised, but not below what its preset needs.
            int least = Picked == null ? FanLogic.MotherboardFloor : Picked.Min;
            _min.Enabled = d == Device.Aio ? AsksModel : d != Device.NotSet;
            _min.Minimum = d == Device.Aio ? FanLogic.MotherboardFloor : least;
            _min.Value = least;
            Hint(_custom, d == Device.Aio ? "e.g. Corsair iCUE H150i" : d == Device.Air ? "e.g. Noctua NH-D15 G2" : "e.g. Noctua NF-A12x25");
            PlaceAll();
        }

        protected override void Rescaled(float from) { PlaceAll(); }

        private void PlaceAll()
        {
            var d = (Device)_device.SelectedIndex;

            int y = 16;
            y = Place(_nameLabel, _name, true, y);
            y = Place(_deviceLabel, _device, true, y);
            y = Place(_modelLabel, _model, d != Device.NotSet, y);
            y = Place(_customLabel, _custom, AsksModel, y);
            _hint.Visible = d == Device.Aio && AsksModel;
            _hint.SetBounds(Look.S(252), Look.S(y - 3), Look.S(232), Look.S(38));
            y = Place(_minLabel, _min, true, y);
            _min.Width = Look.S(80);
            _noteTop = Look.S(y);
            Explain();
        }

        /// <summary>What the choices mean, and what the main window will offer because of them.</summary>
        private void Explain()
        {
            var d = (Device)_device.SelectedIndex;
            string text = d != Device.NotSet && Picked.Note != null ? Picked.Note
                : d != Device.NotSet ? "Raise this if the fan's manual gives a higher minimum. VanePilot enforces a 30% safety floor on motherboard headers unless your BIOS controls them."
                : "It is treated as a possible pump, so it never goes below 30%. If it is an AIO, choose that instead: some pumps need more.";
            if (d != Device.NotSet && _min.Value >= 100)
                text += "\n\nAt 100% there is nothing to adjust, so VanePilot won't offer a fixed speed or a curve. The BIOS controls it, and you still see its speed. Set this header to full speed in the BIOS, because VanePilot can't do that for you.";
            if (d == Device.Aio && !AsksModel && _min.Value >= 100) text += " If its radiator fans are on another header, set that one up as a fan and VanePilot can control them.";
            else if (d == Device.Aio && _min.Value < 100) text += " VanePilot won't set it lower than " + _min.Value + "%. Below that is only possible while the BIOS controls it.";
            _note.Text = text;
            int height = _note.GetPreferredSize(new Size(Look.S(468), 0)).Height; // the window fits the text
            _note.SetBounds(Look.S(16), _noteTop, Look.S(468), height);
            int y = _noteTop + height + Look.S(18);
            _ok.Location = new Point(Look.S(384), y); _no.Location = new Point(Look.S(276), y);
            ClientSize = new Size(Look.S(500), y + Look.S(48));
        }

        private static int Place(Label l, Control c, bool show, int y)
        {
            l.Visible = c.Visible = show;
            if (!show) return y;
            l.Location = new Point(Look.S(16), Look.S(y + 5));
            c.SetBounds(Look.S(160), Look.S(y), Look.S(324), Look.S(28));
            return y + 44;
        }

        /// <summary>Null if cancelled.</summary>
        public static FanSettings Ask(IWin32Window owner, FanSettings s, string header)
        {
            using (var d = new SetupDialog(s, header)) return d.ShowDialog(owner) == DialogResult.OK ? d.Result() : null;
        }

        public FanSettings Result()
        {
            FanSettings r = _s.Copy();
            string name = _name.Text.Trim(), custom = _custom.Text.Trim();
            r.Label = name.Length == 0 || name == _header ? null : name;
            r.Device = (Device)_device.SelectedIndex;
            r.Model = Picked == null || AsksModel && r.Device != Device.Aio ? null : Picked.Name; // "Another fan" is no model, as in older settings
            r.CustomModel = AsksModel && custom.Length > 0 ? custom : null;
            r.MinDuty = r.Device == Device.NotSet ? 0 : (int)_min.Value;
            r.Fixed = Math.Max(r.Fixed, FanLogic.Floor(r, FanKind.Motherboard));
            return FanLogic.Allowed(r, FanKind.Motherboard);
        }

        // For tests: what a user would do in the window.
        internal string NameText { get { return _name.Text; } set { _name.Text = value; } }
        internal string CustomText { set { _custom.Text = value; } }
        internal string NoteText { get { return _note.Text; } }
        internal void TypeLowest(string text) { _min.Controls[1].Text = text; } // the box inside, as if typed
        internal int Lowest { set { _min.Value = value; } }
        internal void Pick(Device d) { _device.SelectedIndex = (int)d; }
        internal void Pick(string model) { _model.SelectedItem = CoolerModel.Find((Device)_device.SelectedIndex, model); }

        private static void Hint(TextBox t, string text) { SendMessage(t.Handle, 0x1501, IntPtr.Zero, text); } // EM_SETCUEBANNER
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, string l);
    }
}
