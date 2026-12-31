using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;

namespace PcMonitor
{
    /// <summary>One value from a graphics card, copied out of LHM so the card can be tested without hardware.</summary>
    public sealed class GpuSensor
    {
        public readonly SensorType Type; public readonly string Name; public readonly int Index; public readonly float? Value;
        public GpuSensor(SensorType type, string name, int index, float? value) { Type = type; Name = name; Index = index; Value = value; }
    }

    /// <summary>The GPU card for NVIDIA, AMD and Intel. Readings a card doesn't have are left out, never shown as 0.</summary>
    public static class GpuInfo
    {
        public static bool IsGpu(HardwareType t) { return t == HardwareType.GpuNvidia || t == HardwareType.GpuAmd || t == HardwareType.GpuIntel; }

        /// <summary>Graphics built into the CPU, such as "AMD Radeon(TM) Graphics" or "AMD Radeon 780M". LHM has a class of its own for Intel's.</summary>
        public static bool Integrated(HardwareType t, string name, string lhmClass)
        {
            if (t == HardwareType.GpuIntel) return lhmClass == "IntelIntegratedGpu";
            return t == HardwareType.GpuAmd && Regex.IsMatch((name ?? "").Trim(), @"Graphics$|\b\d{3}M\b", RegexOptions.IgnoreCase);
        }

        /// <summary>Lowest first. Only uses what never changes while running, so the fans can't jump to another GPU's temperature.</summary>
        public static int Rank(HardwareType t, string name, string lhmClass)
        {
            return (Integrated(t, name, lhmClass) ? 10 : 0) + (t == HardwareType.GpuNvidia ? 0 : t == HardwareType.GpuAmd ? 1 : 2);
        }

        /// <summary>Null for built-in graphics without a temperature: there is nothing to show.</summary>
        public static TempReading Card(string name, bool integrated, IList<GpuSensor> s)
        {
            float? core = Temp(s, "GPU Core", "GPU Package"), hot = Temp(s, "GPU Hot Spot"), mem = Temp(s, "GPU Memory Junction", "GPU Memory");
            if (core == null && integrated) return null;
            float? load = new[] { "GPU Core", "GPU Total", "GPU Render/Compute", "D3D 3D" }
                .Select(n => s.Where(x => x.Type == SensorType.Load && x.Name == n && Sane(x.Value)).Select(x => x.Value).FirstOrDefault()).FirstOrDefault(v => v != null);
            float?[] fans = s.Where(x => x.Type == SensorType.Fan).OrderBy(x => x.Index).Select(x => Sane(x.Value) ? x.Value : null).ToArray();
            string temps = RealHardware.Join(RealHardware.Unit("Hot spot", hot, "\u00B0"), RealHardware.Unit("Memory", mem, "\u00B0"));
            string rest = RealHardware.Join(RealHardware.Pct("Load", load), RealHardware.FanText(fans));
            return new TempReading { Id = "gpu", Title = "GPU", Name = name, Temp = core, Warm = 75, Hot = 84, Detail = string.Join("\n", new[] { temps, rest }.Where(x => x.Length > 0)) };
        }

        private static bool Sane(float? v) { return v != null && !float.IsNaN(v.Value) && !float.IsInfinity(v.Value) && v >= 0; }
        private static float? Temp(IList<GpuSensor> s, params string[] names)
        {
            return names.Select(n => s.Where(x => x.Type == SensorType.Temperature && x.Name == n).Select(x => FanLogic.Real(x.Value)).FirstOrDefault(v => v != null)).FirstOrDefault(v => v != null);
        }
    }
}
