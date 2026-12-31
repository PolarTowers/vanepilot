using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PcMonitor
{
    /// <summary>CPU name and load straight from Windows, so the card stays useful while PawnIO is not in use.</summary>
    public sealed class CpuInfo
    {
        private long _idle, _total;
        private bool _started;

        /// <summary>Load since the previous call in percent, or null on the first one.</summary>
        public float? Load()
        {
            long idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) return null;
            long total = kernel + user; // kernel time includes idle time
            float? load = _started ? Percent(idle - _idle, total - _total) : null;
            _idle = idle; _total = total; _started = true;
            return load;
        }

        public static float? Percent(long idle, long total)
        {
            if (total <= 0) return null;
            return Math.Max(0f, Math.Min(100f, 100f * (total - idle) / total));
        }

        public static string Name()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                return Clean(k == null ? null : k.GetValue("ProcessorNameString") as string);
        }

        /// <summary>"AMD Ryzen 9 9900X 12-Core Processor" becomes "AMD Ryzen 9 9900X", as LHM shows it.</summary>
        public static string Clean(string name) { return Regex.Replace(name ?? "", @"\s+\d+-Core Processor.*$", "").Trim(); }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    }
}
