using System;
using System.Globalization;
using System.Reflection;
using Microsoft.Win32;

namespace TaskbarLogiBattery
{
    // User preferences, persisted under HKCU\Software\TaskbarPeripheralBatteries (one value per public field:
    // bools and ints as DWORDs, strings as REG_SZ).
    class Settings
    {
        public static string Key = @"Software\TaskbarPeripheralBatteries";
        public const string LegacyKey = @"Software\TaskbarLogiBattery";   // the app's name before the rename
        const string ImportedValue = "ImportedLegacySettings";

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
        public int Language = 0;        // 0 = Windows language, 1 = Turkish, 2 = English, 3 = Simplified Chinese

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

        // Once, on the first run under the new name: take over the settings, device names and remembered devices
        // of TaskbarLogiBattery. A value this app already has is kept, and the old key is left as it is.
        // Returns true when something was copied.
        public static bool ImportLegacy(string fromKey, string toKey)
        {
            using (RegistryKey to = Registry.CurrentUser.CreateSubKey(toKey))
            {
                if (to.GetValue(ImportedValue) != null) return false;
                to.SetValue(ImportedValue, 1, RegistryValueKind.DWord);
                using (RegistryKey from = Registry.CurrentUser.OpenSubKey(fromKey))
                {
                    if (from == null) return false;
                    return Copy(from, to) > 0;
                }
            }
        }

        static int Copy(RegistryKey from, RegistryKey to)
        {
            int copied = 0;
            foreach (string name in from.GetValueNames())
            {
                if (to.GetValue(name) != null) continue;
                to.SetValue(name, from.GetValue(name), from.GetValueKind(name));
                copied++;
            }
            foreach (string sub in from.GetSubKeyNames())
                using (RegistryKey a = from.OpenSubKey(sub))
                using (RegistryKey b = to.CreateSubKey(sub))
                    copied += Copy(a, b);
            return copied;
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

    // UI language: 0 = follow Windows (Turkish or Chinese on such systems, English elsewhere), 1 = Turkish,
    // 2 = English, 3 = Simplified Chinese.
    static class L
    {
        public enum Lang { English, Turkish, Chinese }

        static readonly Lang SystemLang = FromCulture(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        static Lang current = SystemLang;

        public static Lang Current { get { return current; } }

        public static void Apply(int language)
        {
            current = Resolve(language, SystemLang);
        }

        // The language for a stored setting; an unknown value follows Windows like 0 does.
        public static Lang Resolve(int language, Lang system)
        {
            switch (language)
            {
                case 1: return Lang.Turkish;
                case 2: return Lang.English;
                case 3: return Lang.Chinese;
                default: return system;
            }
        }

        // "zh" covers every Chinese locale; Traditional Chinese systems get Simplified rather than English.
        public static Lang FromCulture(string twoLetterIsoName)
        {
            switch ((twoLetterIsoName ?? "").ToLowerInvariant())
            {
                case "tr": return Lang.Turkish;
                case "zh": return Lang.Chinese;
                default: return Lang.English;
            }
        }

        public static string T(string english, string turkish, string chinese)
        {
            return current == Lang.Turkish ? turkish : current == Lang.Chinese ? chinese : english;
        }

        // "%85" in Turkish, "85%" in English and Chinese.
        public static string Pct(int value)
        {
            return current == Lang.Turkish ? "%" + value : value + "%";
        }

        public static string Ago(DateTime utc)
        {
            if (utc == DateTime.MinValue) return "";
            return Ago(DateTime.UtcNow - utc);
        }

        public static string Ago(TimeSpan t)
        {
            if (t.TotalMinutes < 1) return T("just now", "az önce", "刚刚");
            if (t.TotalMinutes < 60) return T((int)t.TotalMinutes + " min ago", (int)t.TotalMinutes + " dk önce", (int)t.TotalMinutes + " 分钟前");
            if (t.TotalHours < 24) return T((int)t.TotalHours + " h ago", (int)t.TotalHours + " sa önce", (int)t.TotalHours + " 小时前");
            if (t.TotalDays < 2) return T("yesterday", "dün", "昨天");
            return T((int)t.TotalDays + " days ago", (int)t.TotalDays + " gün önce", (int)t.TotalDays + " 天前");
        }
    }
}
