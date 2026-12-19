using System;
using System.Runtime.InteropServices;

namespace TaskbarLogiBattery
{
    // Battery of Xbox controllers (and other XInput gamepads). XInput is the only documented way to read it
    // without the controller's own protocol; it reports four levels, not a percentage, and nothing over
    // Bluetooth. https://learn.microsoft.com/windows/win32/api/xinput/nf-xinput-xinputgetbatteryinformation
    static class XInput
    {
        public const int Slots = 4;   // XUSER_MAX_COUNT

        // xinput.h: BATTERY_TYPE_* and BATTERY_LEVEL_*
        public const byte TypeDisconnected = 0x00, TypeWired = 0x01, TypeAlkaline = 0x02, TypeNimh = 0x03, TypeUnknown = 0xFF;
        public const byte LevelEmpty = 0x00, LevelLow = 0x01, LevelMedium = 0x02, LevelFull = 0x03;
        const byte DevTypeGamepad = 0x00;   // BATTERY_DEVTYPE_GAMEPAD

        [StructLayout(LayoutKind.Sequential)]
        public struct Battery { public byte Type, Level; }   // XINPUT_BATTERY_INFORMATION

        // null: XInput 1.4 is not on this system (it ships with Windows 8 and later).
        public static Battery? Read(int slot)
        {
            try
            {
                Battery b;
                // Any error (ERROR_DEVICE_NOT_CONNECTED for an empty slot) means there is nothing to show.
                if (XInputGetBatteryInformation((uint)slot, DevTypeGamepad, out b) != 0) return new Battery { Type = TypeDisconnected };
                return b;
            }
            catch (DllNotFoundException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
        }

        // The level is documented as valid only for a wireless controller with a known battery type. Each level
        // covers a range (empty 0-10 %, low 10-40 %, medium 40-70 %, full 70-100 %); it is shown as the middle
        // of its range, and "full" as 100 % so that fresh batteries look full. XInput does not report charging.
        public static BatteryReading ToReading(Battery b)
        {
            if (b.Type != TypeAlkaline && b.Type != TypeNimh) return null;
            int percent;
            switch (b.Level)
            {
                case LevelEmpty: percent = 5; break;
                case LevelLow: percent = 25; break;
                case LevelMedium: percent = 55; break;
                case LevelFull: percent = 100; break;
                default: return null;
            }
            return new BatteryReading { Percent = percent, Approximate = true, State = ChargeState.Discharging };
        }

        // For the diagnostic log and --probe.
        public static string Describe(Battery b)
        {
            string type = b.Type == TypeDisconnected ? "none" : b.Type == TypeWired ? "wired" : b.Type == TypeAlkaline ? "alkaline"
                        : b.Type == TypeNimh ? "NiMH" : b.Type == TypeUnknown ? "unknown" : "0x" + b.Type.ToString("X2");
            if (b.Type == TypeDisconnected || b.Type == TypeWired) return type;
            string level = b.Level == LevelEmpty ? "empty" : b.Level == LevelLow ? "low" : b.Level == LevelMedium ? "medium"
                         : b.Level == LevelFull ? "full" : "0x" + b.Level.ToString("X2");
            return type + " battery, level " + level;
        }

        [DllImport("xinput1_4.dll")]
        static extern uint XInputGetBatteryInformation(uint userIndex, byte devType, out Battery battery);
    }
}
