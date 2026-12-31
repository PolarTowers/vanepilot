using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using RAMSPDToolkit.I2CSMBus;
using RAMSPDToolkit.Windows.Driver;
using RAMSPDToolkit.Windows.Driver.Interfaces;

namespace PcMonitor
{
    /// <summary>
    /// Loads and unloads PawnIO in Windows. PawnIO is a plug-and-play device, so it is unloaded by disabling the device.
    /// It then stays unloaded, also after a restart, until it is enabled again. Only ever done when the user clicks the button.
    /// </summary>
    public static class PawnDriver
    {
        /// <summary>What Windows says, not what this app last asked for. Null if it can't be read.</summary>
        public static bool? IsLoaded()
        {
            IntPtr manager = OpenSCManager(null, null, 1);
            if (manager == IntPtr.Zero) return null;
            try
            {
                IntPtr service = OpenService(manager, "PawnIO", 4);
                if (service == IntPtr.Zero) return Marshal.GetLastWin32Error() == 1060 ? false : (bool?)null; // 1060: no such service
                try
                {
                    var status = new int[7];
                    return QueryServiceStatus(service, status) ? status[1] != 1 : (bool?)null; // 1: stopped
                }
                finally { CloseServiceHandle(service); }
            }
            finally { CloseServiceHandle(manager); }
        }

        /// <summary>Null when Windows confirms it, otherwise what to tell the user.</summary>
        public static string Set(bool on)
        {
            if (IsLoaded() == on && IsDisabled() != on) return null;
            try
            {
                string[] ids = DeviceIds();
                if (ids.Length == 0) return "Windows has no PawnIO device. Reinstall PawnIO to use its sensors.";
                // A failed unload leaves the device marked as disabled while still loaded. Clear that first, or Windows ignores a second try.
                bool retry = !on && IsLoaded() == true && IsDisabled();
                foreach (string id in ids)
                {
                    if (retry) Enable(id);
                    int code = on ? Enable(id) : PnpUtil("/disable-device \"" + id + "\"");
                    Log.Write("PawnIO " + (on ? "enable" : "disable") + ", pnputil code " + code);
                }
                var clock = Stopwatch.StartNew();
                do { if (IsLoaded() == on) return null; Thread.Sleep(50); } while (clock.ElapsedMilliseconds < 2000);
            }
            catch (Exception e) { Log.Write("PawnIO " + (on ? "load: " : "unload: ") + e.Message); }
            return on ? "Windows could not load PawnIO. Try the sensor button again. If it keeps happening, reinstall PawnIO."
                : "PawnIO is still loaded in Windows.";
        }

        /// <summary>
        /// LHM keeps the memory module's PawnIO connection open after closing, which would block the unload.
        /// The library's memory objects also use the bus once more when they are garbage collected, to reset the module's page.
        /// If the connection is gone by then, that crashes the whole app, so the order here matters.
        /// </summary>
        public static void ReleaseMemoryBus()
        {
            SMBusInterface[] buses = SMBusManager.RegisteredSMBuses.ToArray();
            GC.Collect();
            Task.Run(() => GC.WaitForPendingFinalizers()).Wait(3000); // let the page resets finish while the bus still works
            foreach (SMBusInterface bus in buses) { Retire(bus); SMBusManager.RemoveSMBus(bus); }
            if (DriverManager.Driver != null) DriverManager.UnloadDriver();
            GC.Collect();
            Task.Run(() => GC.WaitForPendingFinalizers()).Wait(3000);
        }

        /// <summary>Makes anything that still uses this bus get an error code instead of a crash.</summary>
        internal static void Retire(SMBusInterface bus)
        {
            if (!(bus is SMBusPawnIO)) return;
            const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
            object gate = typeof(SMBusInterface).GetField("_SMBusLock", Private).GetValue(bus); // held during every transfer
            lock (gate) typeof(SMBusPawnIO).GetField("<PawnIO>k__BackingField", Private).SetValue(bus, new ClosedModule());
        }

        private sealed class ClosedModule : IPawnIOModule
        {
            public int Execute(string name, long[] input, uint inputSize, long[] output, uint outputSize, out uint returned) { returned = 0; return unchecked((int)0x80004005); }
            public void Dispose() { }
        }

        private static int Enable(string id)
        {
            int code = PnpUtil("/enable-device \"" + id + "\"");
            if (code == 0 || code == 3010) return code; // 3010: worked, but Windows wants a restart
            int direct = EnableDirect(id);
            Log.Write("PawnIO enable, pnputil code " + code + ", asked Windows directly: " + (direct == 0 ? "worked" : "code " + direct));
            return direct == 0 ? 0 : code;
        }

        /// <summary>
        /// After a restart, pnputil calls a disabled PawnIO device "Disconnected" and won't enable it (code 1167),
        /// although Windows does have it. This works in that state too. Returns 0 or a CONFIGRET error.
        /// </summary>
        internal static int EnableDirect(string id)
        {
            uint device;
            int code = CM_Locate_DevNode(out device, id, 0);
            return code != 0 ? code : CM_Enable_DevNode(device, 0);
        }

        private static string[] DeviceIds()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\ROOT\PAWNIO"))
                return k == null ? new string[0] : k.GetSubKeyNames().Select(n => @"ROOT\PAWNIO\" + n).ToArray();
        }

        private static bool IsDisabled()
        {
            foreach (string id in DeviceIds())
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + id))
                {
                    object flags = k == null ? null : k.GetValue("ConfigFlags");
                    if (flags is int && ((int)flags & 1) != 0) return true; // CONFIGFLAG_DISABLED
                }
            return false;
        }

        private static int PnpUtil(string args)
        {
            var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "pnputil.exe"), args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (Process p = Process.Start(i)) { p.StandardOutput.ReadToEnd(); p.WaitForExit(); return p.ExitCode; }
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")]
        private static extern int CM_Locate_DevNode(out uint device, string id, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern int CM_Enable_DevNode(uint device, uint flags);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenSCManager(string machine, string database, uint access);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenService(IntPtr manager, string name, uint access);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool QueryServiceStatus(IntPtr service, [Out] int[] status);
        [DllImport("advapi32.dll")]
        private static extern bool CloseServiceHandle(IntPtr handle);
    }
}
