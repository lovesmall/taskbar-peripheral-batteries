using System;
using System.Globalization;
using System.Reflection;
using Microsoft.Win32;

namespace TaskbarLogiBattery
{
    // User preferences, persisted under HKCU\Software\TaskbarLogiBattery (one value per public field:
    // bools and ints as DWORDs, strings as REG_SZ).
    class Settings
    {
        public static string Key = @"Software\TaskbarLogiBattery";

        public bool NotifyConnect = true;
        public bool NotifyDisconnect = true;
        public bool NotifyLow = true;
        public bool NotifyFull = true;
        public bool CheckUpdates = true;
        public bool AutoInstallUpdates = true;
        public bool PerDeviceIcons = false;
        public bool ShowWidget = true;      // device glyphs and percentages inside the taskbar
        public bool ShowTrayIcon = false;   // the notification-area icon as well (always shown without the widget)
        public bool DebugLog = false;

        public int LowThreshold = 20;   // %
        public int PollSeconds = 60;
        public int IconStyle = 0;       // 0 = battery, 1 = percentage, 2 = device (see DeviceIcon)
        public int WidgetAnchor = 0;    // 0 = next to the tray, 1 = left edge of the taskbar
        public int WidgetOffset = 8;    // gap to the anchor edge, physical px
        public int Language = 0;        // 0 = Windows language, 1 = Turkish, 2 = English

        public string TrayDevice = "";  // device id shown by the single icon; "" = the lowest battery
        public string Hidden = "";      // ids of hidden devices, separated by ';'

        public bool IsHidden(string id)
        {
            return (";" + Hidden + ";").Contains(";" + id + ";");
        }

        public void SetHidden(string id, bool hide)
        {
            string list = (";" + Hidden + ";").Replace(";" + id + ";", ";");
            if (hide) list += id + ";";
            Hidden = list.Trim(';');
        }

        // Custom names live next to the remembered devices (HKCU\...\Devices\<id>\Alias).
        public static string Alias(string id)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key + @"\Devices\" + id))
                return k != null ? k.GetValue("Alias") as string : null;
        }

        public static void SetAlias(string id, string alias)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key + @"\Devices\" + id))
            {
                if (string.IsNullOrWhiteSpace(alias)) k.DeleteValue("Alias", false);
                else k.SetValue("Alias", alias.Trim());
            }
        }

        public static Settings Load()
        {
            var s = new Settings();
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key))
            {
                if (k == null) return s;
                foreach (FieldInfo f in Fields())
                {
                    object v = k.GetValue(f.Name);
                    if (f.FieldType == typeof(string))
                    {
                        if (v is string) f.SetValue(s, v);
                    }
                    else if (v is int)
                    {
                        if (f.FieldType == typeof(bool)) f.SetValue(s, (int)v != 0);
                        else f.SetValue(s, (int)v);
                    }
                }
            }
            return s;
        }

        public void Save()
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key))
            {
                foreach (FieldInfo f in Fields())
                {
                    object v = f.GetValue(this);
                    if (v is string) k.SetValue(f.Name, v, RegistryValueKind.String);
                    else k.SetValue(f.Name, v is bool ? ((bool)v ? 1 : 0) : (int)v, RegistryValueKind.DWord);
                }
            }
        }

        static FieldInfo[] Fields()
        {
            return typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance);
        }
    }

    // UI language: 0 = follow Windows (Turkish on Turkish systems, English elsewhere), 1 = Turkish, 2 = English.
    static class L
    {
        static readonly bool SystemTurkish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
        static bool turkish = SystemTurkish;

        public static bool Turkish { get { return turkish; } }

        public static void Apply(int language)
        {
            turkish = language == 1 || (language == 0 && SystemTurkish);
        }

        public static string T(string english, string turkishText)
        {
            return turkish ? turkishText : english;
        }

        // "%85" in Turkish, "85%" in English.
        public static string Pct(int value)
        {
            return turkish ? "%" + value : value + "%";
        }

        public static string Ago(DateTime utc)
        {
            if (utc == DateTime.MinValue) return "";
            TimeSpan t = DateTime.UtcNow - utc;
            if (t.TotalMinutes < 1) return T("just now", "az önce");
            if (t.TotalMinutes < 60) return T((int)t.TotalMinutes + " min ago", (int)t.TotalMinutes + " dk önce");
            if (t.TotalHours < 24) return T((int)t.TotalHours + " h ago", (int)t.TotalHours + " sa önce");
            if (t.TotalDays < 2) return T("yesterday", "dün");
            return T((int)t.TotalDays + " days ago", (int)t.TotalDays + " gün önce");
        }
    }
}
