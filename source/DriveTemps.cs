using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace PcMonitor
{
    public sealed class DriveTemp
    {
        public int Disk;
        public string Model;
        public float? Temp;
        public List<DriveVolume> Volumes = new List<DriveVolume>();
    }

    /// <summary>A drive letter as File Explorer shows it.</summary>
    public sealed class DriveVolume
    {
        public string Letter, Label;
        public long Free, Total;
        public string Title { get { return (string.IsNullOrWhiteSpace(Label) ? "Local Disk" : Label) + " (" + Letter + ")"; } }
        public string Space { get { return Size(Free) + " free of " + Size(Total); } }

        /// <summary>Three digits, cut off rather than rounded, so it matches File Explorer.</summary>
        public static string Size(long bytes)
        {
            string[] units = { "bytes", "KB", "MB", "GB", "TB", "PB" };
            decimal v = bytes; int u = 0;
            while (v >= 1000 && u < units.Length - 1) { v /= 1024; u++; }
            decimal step = u == 0 || v >= 100 ? 1 : v >= 10 ? 10 : 100;
            return (Math.Floor(v * step) / step).ToString(step == 1 ? "0" : step == 10 ? "0.0" : "0.00") + " " + units[u];
        }
    }

    /// <summary>
    /// Drive names, free space and temperatures straight from Windows. The temperature is for drives LibreHardwareMonitor
    /// lists without one.
    /// Read-only: the drive is opened without read or write access, and no driver is needed.
    /// </summary>
    public static class DriveTemps
    {
        private const uint QueryProperty = 0x2D1400; // IOCTL_STORAGE_QUERY_PROPERTY
        private const uint GetDeviceNumber = 0x2D1080; // IOCTL_STORAGE_GET_DEVICE_NUMBER
        private const int DeviceProperty = 0, DeviceTemperatureProperty = 52;
        private const int MaxDisks = 16;

        public static List<DriveTemp> ReadAll()
        {
            var all = new List<DriveTemp>();
            for (int i = 0; i < MaxDisks; i++)
            {
                using (SafeFileHandle h = CreateFile(@"\\.\PhysicalDrive" + i, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    if (h.IsInvalid) continue; // numbers can have gaps
                    string model = ParseModel(Query(h, DeviceProperty));
                    if (model != null) all.Add(new DriveTemp { Disk = i, Model = model, Temp = ParseTemp(Query(h, DeviceTemperatureProperty)) });
                }
            }
            AddVolumes(all);
            return all;
        }

        private static void AddVolumes(List<DriveTemp> drives)
        {
            foreach (DriveInfo v in DriveInfo.GetDrives())
            {
                try
                {
                    if (v.DriveType != DriveType.Fixed || !v.IsReady) continue;
                    string letter = v.Name.TrimEnd('\\');
                    int? disk = DiskOf(letter);
                    DriveTemp d = drives.FirstOrDefault(x => x.Disk == disk);
                    if (d != null) d.Volumes.Add(new DriveVolume { Letter = letter, Label = v.VolumeLabel, Free = v.TotalFreeSpace, Total = v.TotalSize });
                }
                catch (IOException) { } // unplugged while reading
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>STORAGE_DEVICE_NUMBER: device type at 0 (7 = disk), disk number at 4.</summary>
        private static int? DiskOf(string letter)
        {
            using (SafeFileHandle h = CreateFile(@"\\.\" + letter, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                var answer = new byte[12];
                int got;
                if (h.IsInvalid || !DeviceIoControl(h, GetDeviceNumber, null, 0, answer, answer.Length, out got, IntPtr.Zero) || got < 8) return null;
                return BitConverter.ToInt32(answer, 0) == 7 ? BitConverter.ToInt32(answer, 4) : (int?)null;
            }
        }

        /// <summary>Null unless exactly one drive has this name, so two identical drives never swap details.</summary>
        public static DriveTemp Find(IEnumerable<DriveTemp> drives, string model)
        {
            DriveTemp[] hits = drives.Where(d => string.Equals(d.Model, model.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            return hits.Length == 1 ? hits[0] : null;
        }

        /// <summary>STORAGE_TEMPERATURE_DATA_DESCRIPTOR: sensor count at 12, first sensor at 24, its temperature in °C at 26.</summary>
        public static float? ParseTemp(byte[] b)
        {
            if (b == null || b.Length < 28 || BitConverter.ToUInt16(b, 12) == 0) return null;
            short t = BitConverter.ToInt16(b, 26);
            return t > 0 && t < 150 ? t : (float?)null; // 0x8000 means "not reported"
        }

        /// <summary>STORAGE_DEVICE_DESCRIPTOR: offset of the zero-terminated product name at 16.</summary>
        public static string ParseModel(byte[] b)
        {
            if (b == null || b.Length < 20) return null;
            int start = BitConverter.ToInt32(b, 16);
            if (start <= 0 || start >= b.Length) return null;
            int end = Array.IndexOf(b, (byte)0, start);
            string s = Encoding.ASCII.GetString(b, start, (end < 0 ? b.Length : end) - start).Trim();
            return s.Length == 0 ? null : s;
        }

        private static byte[] Query(SafeFileHandle h, int property)
        {
            var ask = new byte[12];
            BitConverter.GetBytes(property).CopyTo(ask, 0);
            var answer = new byte[1024];
            int got;
            if (!DeviceIoControl(h, QueryProperty, ask, ask.Length, answer, answer.Length, out got, IntPtr.Zero)) return null;
            Array.Resize(ref answer, got);
            return answer;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, IntPtr overlapped);
    }
}
