using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace TaskbarLogiBattery.Tests
{
    static class XInputTests
    {
        public static void All()
        {
            Runner.Test("xbox: each battery level becomes an approximate percentage", () =>
            {
                foreach (byte type in new[] { XInput.TypeAlkaline, XInput.TypeNimh })
                {
                    Expect(5, type, XInput.LevelEmpty);
                    Expect(25, type, XInput.LevelLow);
                    Expect(55, type, XInput.LevelMedium);
                    Expect(100, type, XInput.LevelFull);
                }
            });

            Runner.Test("xbox: no reading without a wireless controller with a known battery", () =>
            {
                foreach (byte level in new[] { XInput.LevelEmpty, XInput.LevelLow, XInput.LevelMedium, XInput.LevelFull })
                {
                    Runner.True(XInput.ToReading(Pad(XInput.TypeDisconnected, level)) == null, "empty slot, level " + level);
                    Runner.True(XInput.ToReading(Pad(XInput.TypeWired, level)) == null, "wired, level " + level);
                    Runner.True(XInput.ToReading(Pad(XInput.TypeUnknown, level)) == null, "unknown battery, level " + level);
                    Runner.True(XInput.ToReading(Pad(0x42, level)) == null, "undefined type, level " + level);
                }
                Runner.True(XInput.ToReading(Pad(XInput.TypeAlkaline, 4)) == null, "undefined level");
            });

            Runner.Test("xbox: slots are described for the log", () =>
            {
                Runner.Equal("none", XInput.Describe(Pad(XInput.TypeDisconnected, 0)), "empty slot");
                Runner.Equal("wired", XInput.Describe(Pad(XInput.TypeWired, 3)), "wired");
                Runner.Equal("alkaline battery, level medium", XInput.Describe(Pad(XInput.TypeAlkaline, XInput.LevelMedium)), "alkaline");
                Runner.Equal("NiMH battery, level full", XInput.Describe(Pad(XInput.TypeNimh, XInput.LevelFull)), "NiMH");
                Runner.Equal("unknown battery, level low", XInput.Describe(Pad(XInput.TypeUnknown, XInput.LevelLow)), "unknown");
                Runner.Equal("0x42 battery, level 0x09", XInput.Describe(Pad(0x42, 9)), "undefined");
            });

            Runner.Test("xbox: scenario - a controller turns on, drains and turns off", () =>
            {
                var slots = new XInput.Battery[XInput.Slots];   // all empty
                using (var manager = NewManager(slot => { lock (slots) return slots[slot]; }))
                {
                    List<LogiDevice> latest = new List<LogiDevice>();
                    manager.Changed += list => { lock (slots) latest = list; };
                    Func<LogiDevice> pad = () => { lock (slots) return latest.FirstOrDefault(d => d.Id == "x1"); };
                    manager.Start();

                    Thread.Sleep(600);
                    Runner.True(pad() == null, "nothing listed while every slot is empty");

                    lock (slots) slots[0] = Pad(XInput.TypeAlkaline, XInput.LevelMedium);
                    manager.RefreshNow();
                    WaitFor(() => pad() != null && pad().Connected, "controller listed");
                    LogiDevice first = pad();
                    Runner.Equal("Xbox Controller", first.Name, "name");
                    Runner.Equal(DeviceKind.Gamepad, first.Kind, "kind");
                    Runner.Equal("Xbox Wireless", first.Connection, "connection");
                    Runner.Equal(55, first.Battery.Percent, "medium");
                    Runner.True(first.Battery.Approximate, "approximate");
                    Runner.Equal(ChargeState.Discharging, first.Battery.State, "state");
                    Runner.Equal(1, Count(() => latest), "only the connected slot is listed");

                    lock (slots) slots[0] = Pad(XInput.TypeAlkaline, XInput.LevelEmpty);
                    WaitFor(() => pad().Battery.Percent == 5, "drained to empty on a later poll");

                    lock (slots) slots[0] = Pad(XInput.TypeDisconnected, 0);
                    WaitFor(() => !pad().Connected, "turned off");
                    Runner.Equal(5, pad().Battery.Percent, "last level is kept");
                }
            });

            Runner.Test("xbox: scenario - a second controller, and one on a cable", () =>
            {
                var slots = new XInput.Battery[XInput.Slots];
                slots[0] = Pad(XInput.TypeWired, XInput.LevelFull);
                slots[1] = Pad(XInput.TypeNimh, XInput.LevelFull);
                using (var manager = NewManager(slot => slots[slot]))
                {
                    List<LogiDevice> latest = new List<LogiDevice>();
                    manager.Changed += list => { lock (slots) latest = list; };
                    manager.Start();
                    WaitFor(() => Count(() => latest) == 1, "one controller listed");
                    LogiDevice second;
                    lock (slots) second = latest[0];
                    Runner.Equal("x2", second.Id, "id");
                    Runner.Equal("Xbox Controller 2", second.Name, "name");
                    Runner.Equal(100, second.Battery.Percent, "full");
                    Thread.Sleep(600);
                    Runner.Equal(1, Count(() => latest), "the wired controller never shows up");
                }
            });

            Runner.Test("xbox: scenario - XInput missing on the system", () =>
            {
                int calls = 0;
                using (var manager = NewManager(slot => { Interlocked.Increment(ref calls); return null; }))
                {
                    List<LogiDevice> latest = null;
                    manager.Changed += list => latest = list;
                    manager.Start();
                    Thread.Sleep(600);
                    manager.RefreshNow();
                    Thread.Sleep(600);
                    Runner.True(latest != null && latest.Count == 0, "nothing listed");
                    Runner.Equal(XInput.Slots, calls, "each slot is asked once, then left alone");
                }
            });
        }

        static void Expect(int percent, byte type, byte level)
        {
            BatteryReading r = XInput.ToReading(Pad(type, level));
            Runner.True(r != null, "reading for type " + type + " level " + level);
            Runner.Equal(percent, r.Percent, "percent for type " + type + " level " + level);
            Runner.True(r.Approximate, "approximate");
            Runner.Equal(ChargeState.Discharging, r.State, "state");
        }

        static XInput.Battery Pad(byte type, byte level) { return new XInput.Battery { Type = type, Level = level }; }

        // Nothing is remembered (no registry key) and the timings are short.
        static DeviceManager NewManager(Func<int, XInput.Battery?> read)
        {
            return new DeviceManager
            {
                ReadGamepad = read,
                PollInterval = TimeSpan.FromMilliseconds(200),
                DisconnectGrace = TimeSpan.FromMilliseconds(300)
            };
        }

        static int Count(Func<List<LogiDevice>> list) { return list().Count(d => d.Id.StartsWith("x")); }

        static void WaitFor(Func<bool> condition, string what)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.Elapsed < TimeSpan.FromSeconds(15))
            {
                if (condition()) return;
                Thread.Sleep(50);
            }
            throw new Exception("timed out waiting for: " + what);
        }
    }
}
