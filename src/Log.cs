using System;
using System.IO;

namespace TaskbarLogiBattery
{
    // Optional diagnostic log (%LOCALAPPDATA%\TaskbarPeripheralBatteries\log.txt), off unless enabled from the menu.
    static class Log
    {
        public static bool Enabled;
        public static Action<string> Echo;   // the --probe console mode prints everything
        static readonly object gate = new object();

        public static string FilePath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TaskbarPeripheralBatteries", "log.txt");
            }
        }

        public static void Write(string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss.fff") + "  " + message;
            var echo = Echo;
            if (echo != null) echo(line);
            if (!Enabled) return;
            lock (gate)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                    var info = new FileInfo(FilePath);
                    if (info.Exists && info.Length > 1024 * 1024) info.Delete();
                    File.AppendAllText(FilePath, line + Environment.NewLine);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        public static string Hex(byte[] data, int count = int.MaxValue)
        {
            int n = Math.Min(count, data.Length);
            var chars = new char[n * 3];
            for (int i = 0; i < n; i++)
            {
                string h = data[i].ToString("X2");
                chars[i * 3] = h[0];
                chars[i * 3 + 1] = h[1];
                chars[i * 3 + 2] = ' ';
            }
            return new string(chars).TrimEnd();
        }
    }
}
