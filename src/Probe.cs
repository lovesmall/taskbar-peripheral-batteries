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

        // "--listen VID[:PID] [seconds]": prints every input report the HID collections of one device send, for
        // working out how a device nobody has documented reports its battery. Read-only: the collections are
        // opened without write access and nothing is ever sent to the device.
        public static int Listen(string[] args)
        {
            if (!AttachConsole(-1)) AllocConsole();
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine();

            ushort vid, pid;
            bool anyPid;
            int at = Array.IndexOf(args, "--listen");
            if (at + 1 >= args.Length || !ParseId(args[at + 1], out vid, out pid, out anyPid))
            {
                Console.WriteLine("Usage: --listen VID[:PID] [seconds]   e.g. --listen 0A12:1004 90");
                return 2;
            }
            int seconds;
            if (at + 2 >= args.Length || !int.TryParse(args[at + 2], out seconds)) seconds = 60;
            seconds = Math.Max(1, Math.Min(seconds, 600));

            var infos = Hid.Enumerate(vid).Where(h => anyPid || h.Pid == pid).OrderBy(h => h.Path).ToList();
            Console.WriteLine(App.AppName + " " + Updater.CurrentText + " listen " + args[at + 1] + ", " + seconds + " s, read-only");
            Console.WriteLine();
            if (infos.Count == 0)
            {
                Console.WriteLine("  No HID collection found for this device.");
                return 1;
            }

            DateTime start = DateTime.UtcNow;
            object gate = new object();
            var streams = new System.Collections.Generic.List<HidStream>();
            for (int i = 0; i < infos.Count; i++)
            {
                HidInfo h = infos[i];
                string label = "#" + (i + 1);
                HidStream stream = h.InputLength > 0 ? HidStream.OpenReadOnly(h) : null;
                Console.WriteLine("  " + label + " " + h + " feature=" + h.FeatureLength + (h.InputLength == 0 ? "  (sends nothing)" : stream == null ? "  (cannot be opened)" : ""));
                Console.WriteLine("     " + h.Path);
                if (stream == null) continue;
                stream.Received += (sender, report) =>
                {
                    lock (gate) Console.WriteLine("  {0,7:0.000}  {1}  {2}", (DateTime.UtcNow - start).TotalSeconds, label, Log.Hex(report));
                };
                streams.Add(stream);
            }
            Console.WriteLine();
            Console.WriteLine("  seconds  from  report (hex)");
            foreach (HidStream stream in streams) stream.Start();
            Thread.Sleep(seconds * 1000);
            foreach (HidStream stream in streams) stream.Dispose();
            lock (gate)
            {
                Console.WriteLine();
                Console.WriteLine("  done");
            }
            return 0;
        }

        // "0A12:1004" or "0A12" (hexadecimal).
        public static bool ParseId(string text, out ushort vid, out ushort pid, out bool anyPid)
        {
            vid = pid = 0;
            anyPid = true;
            string[] parts = (text ?? "").Split(':');
            if (parts.Length < 1 || parts.Length > 2) return false;
            if (!ushort.TryParse(parts[0], System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out vid)) return false;
            if (parts.Length == 1) return true;
            anyPid = false;
            return ushort.TryParse(parts[1], System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out pid);
        }

        [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);
        [DllImport("kernel32.dll")] static extern bool AllocConsole();
    }
}
