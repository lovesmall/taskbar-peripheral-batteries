using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace TaskbarLogiBattery
{
    // "TaskbarPeripheralBatteries.exe --probe": lists the Logitech HID interfaces, the XInput slots and what the app reads from them,
    // and with --raw the HID++ / Centurion traffic too. Meant to be pasted into a GitHub issue.
    static class Probe
    {
        public static int Run()
        {
            if (!AttachConsole(-1)) AllocConsole();
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine();
            Console.WriteLine(App.AppName + " " + Updater.CurrentText + " probe");
            Console.WriteLine();
            foreach (HidInfo h in Hid.Enumerate(0x046D).OrderBy(h => h.InterfaceKey))
                Console.WriteLine("  " + h);
            Console.WriteLine();
            for (int slot = 0; slot < XInput.Slots; slot++)
            {
                XInput.Battery? b = XInput.Read(slot);
                Console.WriteLine("  XInput slot " + (slot + 1) + ": " + (b == null ? "XInput is not available" : XInput.Describe(b.Value)));
            }
            Console.WriteLine();

            bool raw = Environment.GetCommandLineArgs().Contains("--raw");
            Log.Echo = line =>
            {
                if (raw || !(line.Contains(" <- ") || line.Contains(" -> ") || line.Contains(" <= ") || line.Contains(" => "))) Console.WriteLine(line);
            };
            var m = new DeviceManager();   // no registry: nothing is remembered from a probe
            m.Changed += list =>
            {
                Console.WriteLine("--- devices");
                foreach (LogiDevice d in list)
                    Console.WriteLine("  {0,-8} {1,-28} {2,-9} {3,-10} {4}", d.Id, d.Name, d.Kind, d.Connected ? d.Connection : "offline",
                        d.Battery == null ? "-" : L.Pct(d.Battery.Percent) + " " + d.Battery.State + (d.Battery.Millivolts > 0 ? " " + d.Battery.Millivolts + " mV" : ""));
            };
            m.Start();
            Thread.Sleep(8000);
            m.Dispose();
            Console.WriteLine();
            return 0;
        }

        [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);
        [DllImport("kernel32.dll")] static extern bool AllocConsole();
    }
}
