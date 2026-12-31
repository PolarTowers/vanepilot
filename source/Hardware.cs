using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using HidSharp;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.PawnIo;

namespace PcMonitor
{
    public interface IHardwareSource : IDisposable
    {
        void Open(bool useDriver);
        /// <summary>Loads or unloads PawnIO in Windows. Null when it worked, otherwise a message for the user.</summary>
        string LoadDriver(bool on);
        bool DriverLoaded { get; }
        Snapshot Read();
        /// <summary>floor is the lowest safe speed for this fan. It is remembered for the hand-back to the BIOS.</summary>
        void SetDuty(string fanId, int duty, int floor);
        void Release(string fanId, bool followMotherboard, int floor);
        void ReleaseAll();
        void Reassert();
        string Describe();
    }

    public sealed class RealHardware : IHardwareSource
    {
        private sealed class Visitor : IVisitor
        {
            public bool SkipMemory;
            public void VisitComputer(IComputer c) { c.Traverse(this); }
            public void VisitHardware(IHardware h)
            {
                if (SkipMemory && h.HardwareType == HardwareType.Memory) return;
                try { h.Update(); } catch (Exception e) { Once("Update failed for " + h.Name + ": " + e.Message); }
                foreach (IHardware s in h.SubHardware) s.Accept(this);
            }
            public void VisitSensor(ISensor s) { }
            public void VisitParameter(IParameter p) { }
        }

        private static readonly HashSet<string> Seen = new HashSet<string>();
        private static void Once(string s) { if (Seen.Add(s)) Log.Write(s); }

        private Computer _pc;
        private bool _driver;
        private List<LianLiHub> _hubs = new List<LianLiHub>();
        private DateTime _nextHubScan = DateTime.MinValue;
        private static readonly TimeSpan DriveInterval = TimeSpan.FromSeconds(30);
        private List<DriveTemp> _driveTemps = new List<DriveTemp>();
        private DateTime _nextDriveRead = DateTime.MinValue;
        private List<RamModule> _ram;
        private float? _ramTemp;
        private bool _dimmFound, _dimmSensor;
        private int _reads;
        private readonly CpuInfo _cpu = new CpuInfo();
        private readonly string _cpuName = CpuInfo.Name();
        private readonly Dictionary<string, IControl> _controls = new Dictionary<string, IControl>();
        private readonly Dictionary<string, int> _taken = new Dictionary<string, int>(); // fans the app controls, with their lowest safe speed
        private readonly Dictionary<string, int?[]> _rpm = new Dictionary<string, int?[]>();

        public void Open(bool useDriver)
        {
            CloseComputer();
            _driver = useDriver && PawnIo.IsInstalled;
            // Reading SMART data every tick is pointless and can keep a hard drive awake.
            LibreHardwareMonitor.Hardware.Storage.StorageDevice.ThrottleInterval = DriveInterval;
            // CPU, motherboard and memory temperature are the only parts that need PawnIO. They stay fully closed when it is off.
            _pc = new Computer { IsGpuEnabled = true, IsStorageEnabled = true, IsCpuEnabled = _driver, IsMotherboardEnabled = _driver, IsMemoryEnabled = _driver };
            _reads = 0; _ramTemp = null; _dimmFound = _dimmSensor = false;
            _pc.Open();
            Log.Write("Sensors opened, driver " + (_driver ? "in use, PawnIO " + PawnIo.Version : "not used"));
        }

        public bool DriverLoaded { get { return PawnIo.IsInstalled && (PawnDriver.IsLoaded() ?? true); } }

        public string LoadDriver(bool on)
        {
            if (!PawnIo.IsInstalled) return null; // the card already says it is missing
            return PawnDriver.Set(on);
        }

        private void ReadRam(Snapshot snap)
        {
            if (_ram == null) { try { _ram = RamInfo.Modules(); } catch (Exception e) { _ram = new List<RamModule>(); Log.Write("Memory details: " + e.Message); } }
            double used, total;
            RamInfo.Usage(out used, out total);
            int cpu = snap.Temps.FindIndex(t => t.Id == "cpu");
            snap.Temps.Insert(cpu + 1, RamInfo.Card(_ram, _ramTemp, !_driver, used, total, _dimmFound && !_dimmSensor));
        }

        public Snapshot Read()
        {
            var snap = new Snapshot { DriverActive = _driver, DriverInstalled = PawnIo.IsInstalled, DriverLoaded = DriverLoaded, CpuName = _cpuName, CpuLoad = _cpu.Load() };
            _controls.Clear();
            if (_pc != null)
            {
                // The memory bus is slow and shared, so its temperature is read every 6 s.
                bool memory = _reads++ % 4 == 0;
                if (memory) _ramTemp = null;
                _pc.Accept(new Visitor { SkipMemory = !memory });
                IHardware gpu = _pc.Hardware.Where(h => GpuInfo.IsGpu(h.HardwareType)).OrderBy(h => GpuInfo.Rank(h.HardwareType, h.Name, h.GetType().Name)).FirstOrDefault();
                foreach (IHardware h in _pc.Hardware)
                {
                    if (GpuInfo.IsGpu(h.HardwareType) && h != gpu) continue; // graphics built into the CPU, next to a real card
                    try { ReadPart(h, snap); } catch (Exception e) { Once("Reading " + h.Name + ": " + e.Message); }
                }
            }
            ReadRam(snap);
            snap.DriverText = PawnIo.IsInstalled ? "PawnIO " + PawnIo.Version : "PawnIO not installed";
            if (_driver && snap.Cpu == null) snap.Warnings.Add("PawnIO is on but the CPU sensor gave no reading. Anti-cheat may be blocking it; restart Windows and try again.");
            ReadHubs(snap);
            return snap;
        }

        private static float? Value(IEnumerable<ISensor> s, SensorType t, params string[] names)
        {
            foreach (string n in names)
            {
                ISensor hit = s.FirstOrDefault(x => x.SensorType == t && x.Name == n && x.Value != null && x.Value > 0);
                if (hit != null) return hit.Value;
            }
            return null;
        }

        private void ReadPart(IHardware h, Snapshot snap)
        {
            ISensor[] s = h.Sensors;
            switch (h.HardwareType)
            {
                case HardwareType.Cpu:
                {
                    float? t = Value(s, SensorType.Temperature, "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)", "CPU Package");
                    float? load = s.Where(x => x.SensorType == SensorType.Load && x.Name == "CPU Total").Select(x => x.Value).FirstOrDefault();
                    float? watts = Value(s, SensorType.Power, "Package", "CPU Package");
                    snap.Cpu = t;
                    snap.Temps.Add(new TempReading { Id = "cpu", Title = "CPU", Name = h.Name, Temp = t, Warm = 80, Hot = 90, Detail = Join(Pct("Load", load), Unit("Power", watts, "W")) });
                    break;
                }
                case HardwareType.GpuNvidia:
                case HardwareType.GpuAmd:
                case HardwareType.GpuIntel:
                {
                    TempReading card = GpuInfo.Card(h.Name, GpuInfo.Integrated(h.HardwareType, h.Name, h.GetType().Name), s.Select(x => new GpuSensor(x.SensorType, x.Name, x.Index, x.Value)).ToArray());
                    if (card != null) { snap.Gpu = card.Temp; snap.Temps.Add(card); }
                    break;
                }
                case HardwareType.Storage:
                {
                    DriveTemp win = WindowsDrive(h.Name);
                    float? t = Value(s, SensorType.Temperature, "Composite Temperature", "Temperature") ?? (win == null ? null : win.Temp);
                    float? used = s.Where(x => x.SensorType == SensorType.Load && x.Name == "Used Space").Select(x => x.Value).FirstOrDefault();
                    bool ssd = h.Name.IndexOf("SSD", StringComparison.OrdinalIgnoreCase) >= 0, nvme = h.Identifier.ToString().Contains("nvme") || h.Name.Contains("970");
                    snap.Temps.Add(new TempReading { Id = h.Identifier.ToString(), Temp = t, Warm = nvme ? 60 : ssd ? 55 : 45, Hot = nvme ? 72 : ssd ? 65 : 55 });
                    Describe(snap.Temps[snap.Temps.Count - 1], nvme ? "NVMe SSD" : ssd ? "SATA SSD" : "Hard drive", h.Name, win == null ? null : win.Volumes, Pct("Space used", used));
                    break;
                }
                case HardwareType.Memory:
                    if (s.Any(x => x.Name == "Capacity")) _dimmFound = true; // a real module, not the totals. Many DDR4 modules have no sensor.
                    // "DIMM #n" is the reading. The other temperatures on a module are its limits.
                    foreach (ISensor d in s.Where(x => x.SensorType == SensorType.Temperature && x.Name.StartsWith("DIMM #")))
                    {
                        _dimmSensor = true;
                        float? t = FanLogic.Real(d.Value);
                        if (t != null && (_ramTemp == null || t > _ramTemp)) _ramTemp = t;
                    }
                    break;
                case HardwareType.Motherboard:
                    foreach (IHardware sub in h.SubHardware) ReadBoard(sub, snap);
                    break;
            }
        }

        /// <summary>Titles a drive card with its File Explorer name. Drives without a letter keep the kind of drive as title.</summary>
        internal static void Describe(TempReading r, string kind, string model, IList<DriveVolume> volumes, string used)
        {
            if (volumes == null || volumes.Count == 0) { r.Title = kind; r.Name = model; r.Detail = used ?? ""; return; }
            r.Name = kind + "  \u00B7  " + model;
            r.Title = string.Join(", ", volumes.Select(v => v.Title));
            r.Detail = volumes.Count == 1 ? volumes[0].Space + (used == null ? "" : "\n" + used)
                : string.Join("\n", volumes.Take(2).Select(v => v.Letter + " " + v.Space));
        }

        /// <summary>What Windows knows about a drive: names, space, and a temperature for when LHM has none.</summary>
        private DriveTemp WindowsDrive(string model)
        {
            if (DateTime.UtcNow >= _nextDriveRead)
            {
                _nextDriveRead = DateTime.UtcNow + DriveInterval;
                _driveTemps = new List<DriveTemp>(); // a failed read must not leave an old value on screen
                _driveTemps = DriveTemps.ReadAll();
            }
            return DriveTemps.Find(_driveTemps, model);
        }

        private void ReadBoard(IHardware chip, Snapshot snap)
        {
            foreach (ISensor c in chip.Sensors.Where(x => x.SensorType == SensorType.Control && x.Control != null))
            {
                ISensor rpm = chip.Sensors.FirstOrDefault(x => x.SensorType == SensorType.Fan && x.Name == c.Name);
                string id = "mb" + c.Identifier;
                _controls[id] = c.Control;
                snap.Fans.Add(new FanReading { Id = id, Kind = FanKind.Motherboard, DefaultName = "Motherboard " + c.Name.ToLowerInvariant(), Controllable = true,
                    Rpm = rpm == null ? (float?)null : rpm.Value ?? 0, ReportedDuty = c.Value });
            }
        }

        private void ReadHubs(Snapshot snap)
        {
            if (_hubs.Count == 0 && DateTime.UtcNow >= _nextHubScan)
            {
                _nextHubScan = DateTime.UtcNow.AddSeconds(15);
                try { _hubs = LianLiHub.FindAll(); } catch (Exception e) { Once("Hub search: " + e.Message); }
            }
            foreach (LianLiHub hub in _hubs.ToArray())
            {
                int?[] rpm;
                try { rpm = hub.ReadRpm(); _rpm[hub.Key] = rpm; }
                catch (Exception e)
                {
                    Once("Hub speed read: " + e.Message);
                    if (!StillThere(hub)) { Log.Write("Hub disconnected"); hub.Dispose(); _hubs.Remove(hub); continue; }
                    rpm = new int?[4];
                }
                for (int c = 0; c < 4; c++)
                    snap.Fans.Add(new FanReading { Id = hub.Key + "/" + c, Kind = FanKind.Hub, DefaultName = "Case fans, hub port " + (c + 1), Controllable = true, Rpm = rpm[c] });
            }
            snap.HubText = _hubs.Count == 0 ? "" : "Lian Li " + string.Join(", ", _hubs.Select(h => h.Type.ToString()));
            try
            {
                if (Process.GetProcesses().Any(p => p.ProcessName.StartsWith("L-Connect", StringComparison.OrdinalIgnoreCase)))
                    snap.Warnings.Add("L-Connect is running. Close it, or it will fight this app over the case fans.");
            }
            catch { }
        }

        private static bool StillThere(LianLiHub hub)
        {
            return DeviceList.Local.GetHidDevices().Any(d => HubProtocol.Identify(d.VendorID, d.ProductID) == hub.Type);
        }

        private bool FindHub(string id, out LianLiHub hub, out int channel)
        {
            hub = null; channel = 0;
            int slash = id.LastIndexOf('/');
            if (slash < 0 || !id.StartsWith("hub")) return false;
            hub = _hubs.FirstOrDefault(h => h.Key == id.Substring(0, slash));
            return hub != null && int.TryParse(id.Substring(slash + 1), out channel);
        }

        public void SetDuty(string id, int duty, int floor)
        {
            LianLiHub hub; int ch; IControl c;
            if (FindHub(id, out hub, out ch)) hub.SetDuty(ch, duty);
            else if (_controls.TryGetValue(id, out c))
            {
                // Second lock on the pump floor, right next to the hardware.
                floor = Math.Max(floor, FanLogic.MotherboardFloor);
                BoardFan.Take(c, Math.Max(duty, floor));
                _taken[id] = floor;
            }
        }

        public void Release(string id, bool followMotherboard, int floor)
        {
            LianLiHub hub; int ch, old; IControl c;
            if (FindHub(id, out hub, out ch)) { if (followMotherboard) hub.FollowMotherboard(ch); else hub.Park(ch); }
            else if (_taken.TryGetValue(id, out old)) { _taken.Remove(id); if (_controls.TryGetValue(id, out c)) BoardFan.Release(c, Math.Max(old, floor)); }
        }

        public void ReleaseAll()
        {
            foreach (var t in _taken)
            {
                IControl c;
                try { if (_controls.TryGetValue(t.Key, out c)) BoardFan.Release(c, t.Value); } catch (Exception e) { Log.Write("Giving fan back to BIOS: " + e.Message); }
            }
            _taken.Clear();
            foreach (LianLiHub h in _hubs) for (int c = 0; c < 4; c++) { try { h.Park(c); } catch (Exception e) { Log.Write("Parking hub fan: " + e.Message); } }
        }

        /// <summary>After sleep the chips forget what they were told, so hand back and start fresh.</summary>
        public void Reassert()
        {
            foreach (var t in _taken) { IControl c; if (_controls.TryGetValue(t.Key, out c)) BoardFan.Release(c, t.Value); }
            _taken.Clear();
            foreach (LianLiHub h in _hubs) h.Forget();
        }

        private void CloseComputer()
        {
            if (_pc == null) return;
            foreach (var t in _taken) { IControl c; try { if (_controls.TryGetValue(t.Key, out c)) BoardFan.Release(c, t.Value); } catch { } }
            _taken.Clear(); _controls.Clear();
            try { _pc.Close(); } catch (Exception e) { Log.Write("Closing sensors: " + e.Message); }
            _pc = null;
            // Every time, not only before an unload: see ReleaseMemoryBus. It also stops LHM from finding each module twice.
            if (_driver) { try { PawnDriver.ReleaseMemoryBus(); } catch (Exception e) { Log.Write("Releasing the memory bus: " + e.Message); } }
        }

        public string Describe()
        {
            var b = new StringBuilder();
            b.AppendLine("PawnIO: " + (PawnIo.IsInstalled ? "installed, " + PawnIo.Version : "not installed") + ", loaded in Windows: " + PawnDriver.IsLoaded() + ", used by this app: " + _driver);
            b.AppendLine().AppendLine("SENSORS");
            if (_pc != null) foreach (IHardware h in _pc.Hardware) Dump(h, b, "  ");
            b.AppendLine().AppendLine("MEMORY FROM WINDOWS (speed in use, then rated speed from the part number, 0 if unknown)");
            if (_ram != null) foreach (RamModule m in _ram) b.AppendLine("  " + m.Maker + " " + m.Part + "   " + m.Speed + ", " + RamInfo.Rated(m.Part));
            b.AppendLine().AppendLine("DRIVES FROM WINDOWS (temperature used when a drive above has none)");
            foreach (DriveTemp d in _driveTemps) b.AppendLine("  " + d.Disk + " " + d.Model + " = " + (d.Temp == null ? "none" : d.Temp.Value.ToString("0")) + string.Concat(d.Volumes.Select(v => "   " + v.Title + " " + v.Space)));
            b.AppendLine().AppendLine("USB HID DEVICES (vendor:product, output/input report size, name)");
            foreach (HidDevice d in DeviceList.Local.GetHidDevices())
            {
                string name = "?";
                try { name = d.GetProductName(); } catch { }
                int o = -1, i = -1;
                try { o = d.GetMaxOutputReportLength(); i = d.GetMaxInputReportLength(); } catch { }
                b.AppendLine("  " + d.VendorID.ToString("X4") + ":" + d.ProductID.ToString("X4") + "  " + o + "/" + i + "  " + name);
            }
            b.AppendLine().AppendLine("HUBS");
            if (_hubs.Count == 0) b.AppendLine("  no supported Lian Li hub found");
            foreach (LianLiHub h in _hubs)
            {
                int?[] r; _rpm.TryGetValue(h.Key, out r);
                b.AppendLine("  " + h.Key + " " + h.Type + " rpm: " + (r == null ? "unread" : string.Join(", ", r.Select(x => x == null ? "-" : x.ToString()))));
            }
            return b.ToString();
        }

        private static void Dump(IHardware h, StringBuilder b, string pad)
        {
            b.AppendLine(pad + "[" + h.HardwareType + "] " + h.Name);
            foreach (ISensor s in h.Sensors.Where(x => x.SensorType == SensorType.Temperature || x.SensorType == SensorType.Fan || x.SensorType == SensorType.Control))
                b.AppendLine(pad + "    " + s.SensorType + "  " + s.Name + " = " + (s.Value == null ? "none" : s.Value.Value.ToString("0.#")));
            foreach (IHardware c in h.SubHardware) Dump(c, b, pad + "  ");
        }

        internal static string Pct(string n, float? v) { return v == null ? null : n + " " + v.Value.ToString("0") + "%"; }
        internal static string Unit(string n, float? v, string u) { return v == null ? null : n + " " + v.Value.ToString("0") + u; }
        /// <summary>"Fan 1480 RPM" for one fan, "Fans 1480, 1500 RPM" for several, "-" for one that gives no reading.</summary>
        internal static string FanText(params float?[] rpm)
        {
            if (rpm.All(x => x == null)) return null;
            return (rpm.Length == 1 ? "Fan " : "Fans ") + string.Join(", ", rpm.Select(x => x == null ? "-" : x.Value.ToString("0"))) + " RPM";
        }
        internal static string Join(params string[] p) { return string.Join("   ", p.Where(x => x != null)); }

        public void Dispose()
        {
            ReleaseAll();
            CloseComputer();
            foreach (LianLiHub h in _hubs) h.Dispose();
            _hubs.Clear();
        }
    }

    /// <summary>Made-up numbers for looking at the window without touching any hardware (--demo).</summary>
    public sealed class DemoHardware : IHardwareSource
    {
        private readonly Dictionary<string, int> _duty = new Dictionary<string, int>();
        private bool _driver; private int _n;
        public void Open(bool useDriver) { _driver = useDriver; }
        public string LoadDriver(bool on) { return null; }
        public bool DriverLoaded { get { return _driver; } }
        public Snapshot Read()
        {
            _n++;
            float w = (float)Math.Sin(_n / 6.0);
            var s = new Snapshot { DriverActive = _driver, DriverInstalled = true, DriverLoaded = _driver, CpuName = "AMD Ryzen 9 9900X", CpuLoad = 34, Gpu = 58 + 7 * w, DriverText = "PawnIO 2.2.0", HubText = "Lian Li SLInfinity" };
            if (_driver) { s.Cpu = 61 + 9 * w; s.Temps.Add(new TempReading { Id = "cpu", Title = "CPU", Name = "AMD Ryzen 9 9900X", Temp = s.Cpu, Warm = 80, Hot = 90, Detail = "Load 34%   Power 96W" }); }
            s.Temps.Add(RamInfo.Card(new[] { new RamModule { Part = "CMK64GX5M2B5600C40", Maker = "", Bytes = 32L << 30, Speed = 5600, Type = 34 }, new RamModule { Part = "CMK64GX5M2B5600C40", Maker = "", Bytes = 32L << 30, Speed = 5600, Type = 34 } }, 44 + w, !_driver, 26.3, 63.2));
            s.Temps.Add(new TempReading { Id = "gpu", Title = "GPU", Name = "NVIDIA GeForce RTX 3090 Ti", Temp = s.Gpu, Warm = 75, Hot = 84, Detail = "Hot spot 71°   Memory 78°\nLoad 62%   " + RealHardware.FanText(1480, 1500) });
            s.Temps.Add(new TempReading { Id = "d0", Title = "Local Disk (C:)", Name = "NVMe SSD  \u00B7  Samsung SSD 970 EVO Plus 2TB", Temp = 63 + w, Warm = 60, Hot = 72, Detail = "344 GB free of 1.81 TB\nSpace used 81%" });
            s.Temps.Add(new TempReading { Id = "d1", Title = "Games (F:)", Name = "SATA SSD  \u00B7  Samsung SSD 870 EVO 4TB", Temp = 34, Warm = 55, Hot = 65, Detail = "1.56 TB free of 3.63 TB\nSpace used 57%" });
            s.Temps.Add(new TempReading { Id = "d2", Title = "Storage (D:)", Name = "Hard drive  \u00B7  ST4000NE001-2MA101", Temp = 37, Warm = 45, Hot = 55, Detail = "2.03 TB free of 3.63 TB\nSpace used 44%" });
            if (_driver) for (int i = 1; i <= 7; i++) s.Fans.Add(Fan("mb" + i, FanKind.Motherboard, "Motherboard fan #" + i, i == 2 ? 2800 : 0));
            for (int i = 0; i < 4; i++) s.Fans.Add(Fan("hub0-a102/" + i, FanKind.Hub, "Case fans, hub port " + (i + 1), i < 3 ? 2100 : 0));
            return s;
        }
        private FanReading Fan(string id, FanKind k, string n, int max)
        {
            int d; if (!_duty.TryGetValue(id, out d)) d = 45;
            return new FanReading { Id = id, Kind = k, DefaultName = n, Controllable = true, Rpm = max * d / 100, ReportedDuty = k == FanKind.Motherboard ? (float?)d : null };
        }
        public void SetDuty(string id, int duty, int floor) { _duty[id] = duty; }
        public void Release(string id, bool f, int floor) { _duty.Remove(id); }
        public void ReleaseAll() { _duty.Clear(); }
        public void Reassert() { }
        public string Describe() { return "Demo mode"; }
        public void Dispose() { }
    }
}
