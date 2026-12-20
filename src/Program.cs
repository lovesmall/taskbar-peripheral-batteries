using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace TaskbarLogiBattery
{
    static class Program
    {
        // --dev: runs next to the installed copy for testing (own settings, no updates).
        public static bool Dev { get; private set; }

        [STAThread]
        static int Main(string[] args)
        {
            // --probe: print what is found to the console (for bug reports).
            if (args.Contains("--probe")) return Probe.Run();
            // --listen VID[:PID] [seconds]: print what a device's HID collections send (read-only).
            if (args.Contains("--listen")) return Probe.Listen(args);

            Dev = args.Contains("--dev");
            if (Dev) Settings.Key = @"Software\TaskbarPeripheralBatteries.Dev";
            else
            {
                try { Settings.ImportLegacy(Settings.LegacyKey, Settings.Key); }
                catch (Exception ex) { Log.Write("import of the old settings: " + ex.Message); }
            }

            bool owned;
            using (var mutex = new Mutex(true, Dev ? "TaskbarPeripheralBatteries_Dev" : "TaskbarPeripheralBatteries_SingleInstance", out owned))
            {
                if (!owned)
                {
                    // Already running: started again from the Start menu, so open the flyout of that copy.
                    if (!args.Contains(Autostart.Arg))
                    {
                        IntPtr other = FindWindow(null, App.WindowTitle);
                        if (other != IntPtr.Zero) PostMessage(other, App.ShowFlyoutMessage, IntPtr.Zero, IntPtr.Zero);
                    }
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new App());
                mutex.ReleaseMutex();
            }
            return 0;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
    }
}
