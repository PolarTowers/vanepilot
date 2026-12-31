using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace PcMonitor
{
    public sealed class RamModule
    {
        public string Maker, Part;
        public long Bytes;
        public int Speed, Type;
    }

    /// <summary>Memory name, size, speed and load straight from Windows. Only the temperature needs PawnIO.</summary>
    public static class RamInfo
    {
        private const double GB = 1024.0 * 1024 * 1024;

        public static List<RamModule> Modules()
        {
            var all = new List<RamModule>();
            using (var q = new ManagementObjectSearcher("SELECT Manufacturer, PartNumber, Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
            using (ManagementObjectCollection found = q.Get())
                foreach (ManagementBaseObject m in found)
                {
                    all.Add(new RamModule { Maker = (m["Manufacturer"] as string ?? "").Trim(), Part = (m["PartNumber"] as string ?? "").Trim(), Bytes = Convert.ToInt64(m["Capacity"] ?? 0),
                        Speed = Live(Convert.ToInt32(m["ConfiguredClockSpeed"] ?? 0), Convert.ToInt32(m["Speed"] ?? 0)), Type = Convert.ToInt32(m["SMBIOSMemoryType"] ?? 0) });
                }
            return all;
        }

        /// <summary>The speed the BIOS set at startup. The module's own base speed is only a stand-in if that is missing.</summary>
        public static int Live(int configured, int moduleBase) { return configured > 0 ? configured : moduleBase; }

        /// <summary>
        /// The speed the kit is sold as (its XMP or EXPO speed), from the part number. 0 if the number isn't in a known format.
        /// Windows doesn't report this speed, and reading it from the module would need PawnIO.
        /// </summary>
        public static int Rated(string part)
        {
            part = (part ?? "").Trim().ToUpperInvariant();
            Match m = Regex.Match(part, @"^CM.*[A-Z](\d{4})[CZ]\d{2}");             // Corsair    CMK64GX5M2B5600C40
            if (!m.Success) m = Regex.Match(part, @"^F[45]-(\d{4})[A-Z]");          // G.Skill    F5-6000J3038F16G
            if (!m.Success) m = Regex.Match(part, @"^(?:KF|HX)[45](\d{2})[CRS]\d{2}"); // Kingston  KF560C36, HX432C16, in hundreds
            if (!m.Success) m = Regex.Match(part, @"^(?:C[TP]|BL).*G(\d{2})C\d{2}");  // Crucial    CP32G60C40U5B, BL8G32C16U4B, in hundreds
            if (!m.Success) return 0;
            int v = int.Parse(m.Groups[1].Value);
            if (v < 100) v = v == 21 ? 2133 : v == 26 ? 2666 : v == 29 ? 2933 : v == 37 ? 3733 : v * 100; // DDR4 speeds that aren't round
            return v >= 2133 && v <= 12000 ? v : 0;
        }

        /// <summary>The card. Temp is the hottest module, and paused means PawnIO is not in use.</summary>
        public static TempReading Card(IList<RamModule> modules, float? temp, bool paused, double usedGb, double totalGb, bool noSensor = false)
        {
            string load = totalGb <= 0 ? "Load --" : "Load " + (100 * usedGb / totalGb).ToString("0") + "%   " + usedGb.ToString("0.0") + " of " + totalGb.ToString("0.0") + " GB";
            string spec = Spec(modules);
            return new TempReading { Id = "ram", Title = "RAM", Name = Name(modules), Temp = paused ? null : FanLogic.Real(temp), Paused = paused, NoSensor = noSensor && !paused, Warm = 60, Hot = 75, Detail = spec.Length == 0 ? load : spec + "\n" + load };
        }

        public static string Name(IList<RamModule> modules)
        {
            string[] names = modules.Select(m => (Maker(m) + " " + m.Part).Trim()).Where(x => x.Length > 0).Distinct().ToArray();
            return names.Length == 0 ? "Memory" : names.Length == 1 ? names[0] : "Mixed modules";
        }

        /// <summary>"64 GB (2 x 32 GB)   DDR5-4800 (5600 max)". The first speed is the one it runs at. The rated one is added only when it is higher.</summary>
        public static string Spec(IList<RamModule> modules)
        {
            if (modules.Count == 0) return "";
            string each = modules.Select(m => m.Bytes).Distinct().Count() == 1 ? modules.Count + " x " + Size(modules[0].Bytes) : modules.Count + " modules";
            string kind = modules[0].Type == 34 || modules[0].Type == 35 ? "DDR5" : modules[0].Type == 26 || modules[0].Type == 30 ? "DDR4" : modules[0].Type == 24 ? "DDR3" : "RAM";
            int speed = modules.Min(m => m.Speed), rated = modules.Min(m => Rated(m.Part)); // the slowest module limits them all
            return Size(modules.Sum(m => m.Bytes)) + " (" + each + ")   " + kind + (speed > 0 ? "-" + speed : "") + (speed > 0 && rated >= speed + 100 ? " (" + rated + " max)" : ""); // 100: ignores rounding
        }

        private static string Size(long bytes) { return (bytes / GB).ToString("0.#") + " GB"; }

        // Many boards report the maker as "Unknown" or a number, so fall back to well-known part number prefixes.
        private static string Maker(RamModule m)
        {
            if (m.Maker.Length > 0 && m.Maker != "Unknown" && !m.Maker.All(Uri.IsHexDigit)) return m.Maker;
            return m.Part.StartsWith("CM") ? "Corsair" : m.Part.StartsWith("F4-") || m.Part.StartsWith("F5-") ? "G.Skill" : m.Part.StartsWith("KF") || m.Part.StartsWith("KVR") ? "Kingston" : m.Part.StartsWith("CT") ? "Crucial" : "";
        }

        public static bool Usage(out double usedGb, out double totalGb)
        {
            var s = new Status { Length = (uint)Marshal.SizeOf(typeof(Status)) };
            bool ok = GlobalMemoryStatusEx(ref s);
            totalGb = ok ? s.TotalPhysical / GB : 0; usedGb = ok ? (s.TotalPhysical - s.FreePhysical) / GB : 0;
            return ok;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Status { public uint Length, Load; public ulong TotalPhysical, FreePhysical, TotalPage, FreePage, TotalVirtual, FreeVirtual, FreeExtended; }
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref Status s);
    }
}
