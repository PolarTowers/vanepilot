using System;
using System.Reflection;
using LibreHardwareMonitor.Hardware;

namespace PcMonitor
{
    /// <summary>
    /// Works around three problems in LibreHardwareMonitor's motherboard fan control, using its private fields.
    /// Recheck them when the DLL is updated: Control.SetSoftware, and Nct677X.RestoreDefaultFanControl.
    /// </summary>
    public static class BoardFan
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Take(IControl c, int duty)
        {
            // Entering software mode sends the last remembered value first, which is 0% to begin with. Never do that to a pump.
            if (c.ControlMode != ControlMode.Software) Field(c, "_softwareValue").SetValue(c, (float)duty);
            c.SetSoftware(duty);
        }

        /// <summary>Gives the fan back to the BIOS. floor is the lowest speed in percent that is safe for what is plugged in.</summary>
        public static void Release(IControl c, int floor)
        {
            try
            {
                object part = c.Sensor.Hardware;
                PrepareHandback(Field(part, "_superIO").GetValue(part), c.Sensor.Index, floor);
            }
            catch (Exception e) { Log.Write("The BIOS may not have taken a fan back. Restart the PC to be sure. " + e.Message); }
            c.SetDefault();
        }

        /// <summary>
        /// On these chips LHM clears the manual-mode bit only if it was already set before the app took over, so a fan the BIOS
        /// was running stays at a fixed speed. Marking the bit as set makes LHM clear it. True if the fan is waiting for a hand-back.
        /// </summary>
        public static bool PrepareHandback(object chip, int index, int floor)
        {
            string name = chip.GetType().GetProperty("Chip", Any).GetValue(chip, null).ToString();
            if (name != "NCT6683D" && name != "NCT6686D" && name != "NCT6687D") return false;
            if (!((bool[])Field(chip, "_restoreDefaultFanControlRequired").GetValue(chip))[index]) return false;
            ((byte[])Field(chip, "_initialFanControlMode").GetValue(chip))[index] = (byte)(1 << index);
            // LHM ends the hand-back by writing the speed command it found before the takeover. The BIOS doesn't use that command,
            // so it can be anything, even 0. Keep it at a safe speed for a pump in case the chip follows it for a moment.
            var stored = (byte[])Field(chip, "_initialFanPwmCommand").GetValue(chip);
            floor = FanLogic.Clamp(floor, FanLogic.MotherboardFloor, 100);
            byte found = stored[index], lowest = (byte)((floor * 255 + 99) / 100);
            stored[index] = Math.Max(found, lowest);
            Log.Write("Motherboard fan " + (index + 1) + " handed back to the BIOS, stored command " + Math.Round(found / 2.55) + "%" + (found < lowest ? ", raised to " + floor + "%" : ", minimum " + floor + "%"));
            return true;
        }

        private static FieldInfo Field(object o, string name)
        {
            FieldInfo f = o.GetType().GetField(name, Any);
            if (f == null) throw new MissingFieldException(o.GetType().Name, name);
            return f;
        }
    }
}
