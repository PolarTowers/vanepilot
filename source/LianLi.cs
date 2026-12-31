using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using HidSharp;
using Microsoft.Win32.SafeHandles;

namespace PcMonitor
{
    public enum HubType { SL, AL, SLInfinity, SLv2, ALv2 }

    /// <summary>
    /// USB messages understood by the Lian Li UNI hub family. Written from the behaviour documented by
    /// the liquidctl and uni-sync projects. Only fan messages are here; lighting is never touched.
    /// </summary>
    public static class HubProtocol
    {
        public const int Vendor = 0x0CF2;
        public const byte Report = 0xE0;

        public static HubType? Identify(int vid, int pid)
        {
            if (vid != Vendor) return null;
            switch (pid)
            {
                case 0x7750: case 0xA100: return HubType.SL;
                case 0xA101: return HubType.AL;
                case 0xA102: return HubType.SLInfinity;
                case 0xA103: case 0xA105: return HubType.SLv2;
                case 0xA104: return HubType.ALv2;
            }
            return null;
        }

        public static byte[] ModeMessage(HubType t, int channel, bool followMotherboard)
        {
            Check(channel);
            byte cmd = t == HubType.SL ? (byte)49 : t == HubType.AL ? (byte)66 : (byte)98;
            return new byte[] { Report, 16, cmd, (byte)((followMotherboard ? 0x11 : 0x10) << channel) };
        }

        public static byte[] SpeedMessage(HubType t, int channel, int duty)
        {
            Check(channel);
            duty = FanLogic.Clamp(duty, 0, 100);
            double b;
            if (t == HubType.SL || t == HubType.AL) b = (800 + 11 * duty) / 19.0;
            else if (t == HubType.SLInfinity) b = (250 + 17.5 * duty) / 20.0;
            else b = (200 + 19 * duty) / 21.0;
            return new byte[] { Report, (byte)(32 + channel), 0, (byte)b };
        }

        public static int? Rpm(HubType t, byte[] report, int channel)
        {
            Check(channel);
            int i = (t == HubType.SLv2 || t == HubType.ALv2 ? 2 : 1) + channel * 2;
            if (report == null || report.Length < i + 2) return null;
            int rpm = (report[i] << 8) | report[i + 1];
            return rpm > 6000 ? (int?)null : rpm;
        }

        private static void Check(int c) { if (c < 0 || c > 3) throw new ArgumentOutOfRangeException("channel"); }
    }

    public sealed class LianLiHub : IDisposable
    {
        private readonly HidDevice _device;
        private readonly HidStream _stream;
        private SafeFileHandle _poll;
        private readonly bool[] _manual = new bool[4];
        private readonly int?[] _duty = new int?[4];
        public readonly HubType Type;
        public readonly string Key;

        private LianLiHub(HidDevice d, HidStream s, HubType t, string key) { _device = d; _stream = s; Type = t; Key = key; }

        public static List<LianLiHub> FindAll()
        {
            var found = new List<LianLiHub>();
            foreach (HidDevice d in DeviceList.Local.GetHidDevices().Where(x => HubProtocol.Identify(x.VendorID, x.ProductID) != null).OrderBy(x => x.DevicePath))
            {
                try
                {
                    if (!HasReport(d)) continue;
                    HidStream s;
                    if (!d.TryOpen(out s)) { Log.Write("Lian Li hub found but could not be opened (another program may be using it)"); continue; }
                    s.ReadTimeout = 500; s.WriteTimeout = 500;
                    HubType t = HubProtocol.Identify(d.VendorID, d.ProductID).Value;
                    var hub = new LianLiHub(d, s, t, "hub" + found.Count + "-" + d.ProductID.ToString("x4"));
                    found.Add(hub);
                    Log.Write("Lian Li hub opened: " + t + " (" + d.ProductID.ToString("X4") + ")");
                }
                catch (Exception e) { Log.Write("Lian Li hub: " + e.Message); }
            }
            return found;
        }

        // A hub can show up as several HID entries. Only the one carrying report E0 takes fan messages.
        private static bool HasReport(HidDevice d)
        {
            if (d.GetMaxOutputReportLength() < 4) return false;
            try { return d.GetReportDescriptor().OutputReports.Any(r => r.ReportID == HubProtocol.Report); }
            catch { return true; }
        }

        public int?[] ReadRpm()
        {
            var buf = new byte[Math.Max(65, _device.GetMaxInputReportLength())];
            buf[0] = HubProtocol.Report;
            if (_poll == null || _poll.IsInvalid)
            {
                _poll = CreateFile(_device.DevicePath, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (_poll.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            if (!HidD_GetInputReport(_poll, buf, buf.Length)) throw new Win32Exception(Marshal.GetLastWin32Error());
            return Enumerable.Range(0, 4).Select(c => HubProtocol.Rpm(Type, buf, c)).ToArray();
        }

        public void SetDuty(int channel, int duty)
        {
            if (!_manual[channel])
            {
                Send(HubProtocol.ModeMessage(Type, channel, false));
                Thread.Sleep(200);
                _manual[channel] = true; _duty[channel] = null;
            }
            if (_duty[channel] == duty) return;
            Send(HubProtocol.SpeedMessage(Type, channel, duty));
            Thread.Sleep(100);
            _duty[channel] = duty;
        }

        public void FollowMotherboard(int channel)
        {
            Send(HubProtocol.ModeMessage(Type, channel, true));
            Thread.Sleep(200);
            _manual[channel] = false; _duty[channel] = null;
        }

        /// <summary>Leaves a channel this app was driving at a sensible speed. The hub remembers it.</summary>
        public void Park(int channel)
        {
            if (_manual[channel] && _duty[channel] != null && _duty[channel].Value < FanLogic.ExitDuty) SetDuty(channel, FanLogic.ExitDuty);
        }

        public void Forget() { for (int i = 0; i < 4; i++) { _manual[i] = false; _duty[i] = null; } }

        private void Send(byte[] msg)
        {
            var buf = new byte[Math.Max(msg.Length, _device.GetMaxOutputReportLength())];
            Array.Copy(msg, buf, msg.Length);
            _stream.Write(buf);
        }

        public void Dispose()
        {
            try { _stream.Dispose(); } catch { }
            if (_poll != null) _poll.Dispose();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("hid.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.U1)]
        private static extern bool HidD_GetInputReport(SafeFileHandle device, byte[] buffer, int length);
    }
}
