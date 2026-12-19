using System;
using Microsoft.Win32;

namespace TaskbarLogiBattery.Tests
{
    // The app was called TaskbarLogiBattery: on its first run under the new name it takes over the old settings.
    static class RenameTests
    {
        public static void All()
        {
            Runner.Test("rename: scenario - first run takes over settings, device names and remembered devices", () => WithKeys((oldKey, newKey) =>
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(oldKey))
                {
                    k.SetValue("IconStyle", 2, RegistryValueKind.DWord);
                    k.SetValue("ShowWidget", 0, RegistryValueKind.DWord);
                    k.SetValue("TrayDevice", "w4093", RegistryValueKind.String);
                }
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(oldKey + @"\Devices\w4093"))
                {
                    k.SetValue("Name", "PRO X SUPERLIGHT");
                    k.SetValue("Alias", "My mouse");
                    k.SetValue("Percent", 56, RegistryValueKind.DWord);
                    k.SetValue("LastSeen", 638700000000000000L, RegistryValueKind.QWord);
                }

                Runner.True(Settings.ImportLegacy(oldKey, newKey), "something was copied");

                string before = Settings.Key;
                Settings.Key = newKey;
                try
                {
                    Settings s = Settings.Load();
                    Runner.Equal(2, s.IconStyle, "icon style");
                    Runner.Equal(false, s.ShowWidget, "taskbar text");
                    Runner.Equal("w4093", s.TrayDevice, "tray device");
                    Runner.Equal("My mouse", Settings.Alias("w4093"), "device name");
                }
                finally { Settings.Key = before; }
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(newKey + @"\Devices\w4093"))
                {
                    Runner.Equal("PRO X SUPERLIGHT", k.GetValue("Name") as string, "remembered name");
                    Runner.Equal(56, (int)k.GetValue("Percent"), "remembered charge");
                    Runner.Equal(638700000000000000L, (long)k.GetValue("LastSeen"), "last seen");
                }
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(oldKey))
                {
                    Runner.Equal(3, k.GetValueNames().Length, "the old settings are left alone");
                    Runner.Equal(2, (int)k.GetValue("IconStyle"), "old icon style");
                }
            }));

            Runner.Test("rename: a value the new app already has wins, and the import happens only once", () => WithKeys((oldKey, newKey) =>
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(newKey))
                    k.SetValue("Language", 3, RegistryValueKind.DWord);   // written by the installer
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(oldKey))
                {
                    k.SetValue("Language", 2, RegistryValueKind.DWord);
                    k.SetValue("LowThreshold", 10, RegistryValueKind.DWord);
                }
                Runner.True(Settings.ImportLegacy(oldKey, newKey), "first import");
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(newKey))
                {
                    Runner.Equal(3, (int)k.GetValue("Language"), "language kept");
                    Runner.Equal(10, (int)k.GetValue("LowThreshold"), "threshold taken over");
                }

                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(oldKey))
                {
                    k.SetValue("LowThreshold", 30, RegistryValueKind.DWord);
                    k.SetValue("PollSeconds", 300, RegistryValueKind.DWord);
                }
                Runner.True(!Settings.ImportLegacy(oldKey, newKey), "second import does nothing");
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(newKey))
                {
                    Runner.Equal(10, (int)k.GetValue("LowThreshold"), "threshold unchanged");
                    Runner.True(k.GetValue("PollSeconds") == null, "nothing new copied");
                }
            }));

            Runner.Test("rename: nothing to take over on a fresh machine, also later", () => WithKeys((oldKey, newKey) =>
            {
                Runner.True(!Settings.ImportLegacy(oldKey, newKey), "no old settings");
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(oldKey))
                    Runner.True(k == null, "the old key is not created");
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(oldKey))
                    k.SetValue("IconStyle", 1, RegistryValueKind.DWord);   // the old app is installed afterwards
                Runner.True(!Settings.ImportLegacy(oldKey, newKey), "still nothing");
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(newKey))
                    Runner.True(k.GetValue("IconStyle") == null, "not copied");
            }));

            Runner.Test("rename: the names the app goes by", () =>
            {
                Runner.Equal("Taskbar Peripheral Batteries", App.AppName, "shown name");
                Runner.Equal(@"Software\TaskbarPeripheralBatteries", Settings.Key, "settings");
                Runner.Equal(@"Software\TaskbarLogiBattery", Settings.LegacyKey, "old settings");
                Runner.Equal("lovesmall/taskbar-peripheral-batteries", Updater.Repo, "releases");
            });
        }

        // Two scratch keys under HKCU, removed afterwards.
        static void WithKeys(Action<string, string> body)
        {
            string root = @"Software\TaskbarPeripheralBatteries.Tests\" + Guid.NewGuid().ToString("N");
            try { body(root + @"\old", root + @"\new"); }
            finally
            {
                Registry.CurrentUser.DeleteSubKeyTree(root, false);
                try { Registry.CurrentUser.DeleteSubKey(@"Software\TaskbarPeripheralBatteries.Tests", false); }
                catch (InvalidOperationException) { }   // another run's keys are still there
            }
        }
    }
}
