using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace TaskbarLogiBattery
{
    // The app: an invisible window that owns the tray icon(s), the flyout, the menu and the notifications.
    class App : Form
    {
        public const string AppName = "Taskbar Peripheral Batteries";   // as shown to the user
        public const string WindowTitle = "TaskbarPeripheralBatteries.Main";
        public const int ShowFlyoutMessage = 0x8000 + 0x43;   // sent by a second instance
        const uint MainIconId = 1;

        readonly Settings settings = Settings.Load();
        readonly DeviceManager manager = new DeviceManager();
        readonly Flyout flyout = new Flyout();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly Updater updater = new Updater();
        readonly Timer timer = new Timer { Interval = 1000 };
        readonly DateTime started = DateTime.UtcNow;
        readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");

        TrayIcon mainIcon;
        readonly Dictionary<string, TrayIcon> deviceIcons = new Dictionary<string, TrayIcon>();
        List<LogiDevice> devices = new List<LogiDevice>();
        readonly Dictionary<string, Watch> watches = new Dictionary<string, Watch>();
        string iconKey;                       // last drawn state; avoids redrawing identical icons
        DateTime nextUpdateCheck = DateTime.UtcNow.AddSeconds(30);
        volatile string pendingInstaller;
        int updateBusy;

        // What has been announced for a device, so each notification fires once.
        class Watch
        {
            public bool Connected, LowSent, CriticalSent, SawCharging, FullSent;
        }

        public App()
        {
            Text = WindowTitle;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            Size = new Size(1, 1);
            Opacity = 0;

            L.Apply(settings.Language);
            Log.Enabled = settings.DebugLog;
            Win11Menu.Apply(menu);
            menu.Closed += (s, e) =>
            {
                if (!flyout.ContextMenuOpen) return;
                flyout.ContextMenuOpen = false;
                // Opened from the flyout: a click elsewhere closes both, otherwise the flyout takes focus back
                // so that the next outside click still closes it.
                if (e.CloseReason == ToolStripDropDownCloseReason.AppFocusChange) flyout.CloseFlyout();
                else if (flyout.Visible) flyout.Activate();
            };

            flyout.DisplayName = id => Settings.Alias(id);
            flyout.LowThreshold = () => settings.LowThreshold;
            flyout.RefreshClicked += () => manager.RefreshNow();
            flyout.SettingsClicked += p => ShowMenu(p, true);
            flyout.DeviceMenu += (d, p) => ShowDeviceMenu(d, p);

            manager.RegistryKey = Settings.Key;
            manager.PollInterval = TimeSpan.FromSeconds(settings.PollSeconds);
            manager.Changed += list => BeginInvokeSafe(() => OnDevices(list));
            timer.Tick += (s, e) => Tick();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Autostart.Repair();
            mainIcon = NewIcon(MainIconId);
            SyncWidget();
            UpdateIcons(true);
            manager.Start();
            timer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            manager.Dispose();
            foreach (TrayIcon t in deviceIcons.Values) t.Dispose();
            if (mainIcon != null) mainIcon.Dispose();
            base.OnFormClosed(e);
        }

        void BeginInvokeSafe(Action a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); }
            catch (InvalidOperationException) { }
        }

        TrayIcon NewIcon(uint id)
        {
            var t = new TrayIcon(Handle, id);
            t.Click += p => ToggleFlyout(t.Bounds);
            t.ContextMenu += p => ShowMenu(Cursor.Position, false);
            t.BalloonClicked += () => ToggleFlyout(t.Bounds);
            return t;
        }

        // --- devices and notifications ---

        List<LogiDevice> VisibleDevices { get { return devices.Where(d => !settings.IsHidden(d.Id)).ToList(); } }

        string NameOf(LogiDevice d) { return Settings.Alias(d.Id) ?? d.Name ?? d.Id; }

        void OnDevices(List<LogiDevice> list)
        {
            devices = list;
            bool startup = DateTime.UtcNow - started < TimeSpan.FromSeconds(20);
            foreach (LogiDevice d in list)
            {
                if (settings.IsHidden(d.Id)) continue;
                Watch w;
                if (!watches.TryGetValue(d.Id, out w))
                {
                    w = new Watch { Connected = d.Connected };
                    watches[d.Id] = w;
                    if (d.Connected && !startup && settings.NotifyConnect) Announce(d, Event.Connected);
                }
                else if (w.Connected != d.Connected)
                {
                    w.Connected = d.Connected;
                    if (d.Connected && settings.NotifyConnect && !startup) Announce(d, Event.Connected);
                    if (!d.Connected && settings.NotifyDisconnect) Announce(d, Event.Disconnected);
                }

                BatteryReading b = d.Battery;
                if (!d.Connected || b == null) continue;
                if (b.State == ChargeState.Discharging)
                {
                    if (b.Percent <= settings.LowThreshold && !w.LowSent)
                    {
                        w.LowSent = true;
                        if (settings.NotifyLow && b.Percent > 5) Announce(d, Event.Low);
                    }
                    if (b.Percent <= 5 && !w.CriticalSent)
                    {
                        w.CriticalSent = w.LowSent = true;
                        if (settings.NotifyLow) Announce(d, Event.Critical);
                    }
                }
                if (b.OnCharger || b.Percent > settings.LowThreshold + 3) w.LowSent = w.CriticalSent = false;
                if (b.State == ChargeState.Charging) w.SawCharging = true;
                if (b.State == ChargeState.Full && w.SawCharging && !w.FullSent)
                {
                    w.FullSent = true;
                    if (settings.NotifyFull) Announce(d, Event.Full);
                }
                if (b.State != ChargeState.Full) w.FullSent = false;
                if (!b.OnCharger) w.SawCharging = false;
            }
            UpdateIcons(false);
            UpdateWidget();
            flyout.SetDevices(VisibleDevices);
        }

        enum Event { Connected, Disconnected, Low, Critical, Full }

        void Announce(LogiDevice d, Event e)
        {
            string name = NameOf(d);
            BatteryReading b = d.Battery;
            string pct = b != null ? L.Pct(b.Percent) : "";
            string title, text;
            switch (e)
            {
                case Event.Connected:
                    title = L.T(name + " connected", name + " bağlandı", name + " 已连接");
                    text = b == null ? "" : b.State == ChargeState.Charging ? L.T("Charging · ", "Şarj oluyor · ", "正在充电 · ") + pct
                         : L.T("Battery: ", "Pil: ", "电量：") + pct;
                    break;
                case Event.Disconnected:
                    title = L.T(name + " disconnected", name + " bağlantısı kesildi", name + " 已断开");
                    text = b == null ? "" : L.T("Last battery level: ", "Son pil seviyesi: ", "最后电量：") + pct;
                    break;
                case Event.Low:
                    title = L.T(name + " battery is low", name + " pili azaldı", name + " 电量不足");
                    text = L.T(pct + " left. Time to charge it.", pct + " kaldı. Şarj etme zamanı.", "还剩 " + pct + "，该充电了。");
                    break;
                case Event.Critical:
                    title = L.T(name + " battery is almost empty", name + " pili bitmek üzere", name + " 电量即将耗尽");
                    text = L.T("Only " + pct + " left. Charge it now.", "Yalnızca " + pct + " kaldı. Hemen şarj et.", "只剩 " + pct + "，请马上充电。");
                    break;
                default:
                    title = L.T(name + " is fully charged", name + " tamamen şarj oldu", name + " 已充满");
                    text = L.T("You can unplug the charger.", "Şarj kablosunu çıkarabilirsin.", "可以拔掉充电线了。");
                    break;
            }
            Log.Write("notify: " + title + " / " + text);
            bool warning = e == Event.Low || e == Event.Critical;
            // Notifications come from an icon that is on the taskbar: the device's own one in per-device mode.
            TrayIcon t;
            if (!deviceIcons.TryGetValue(d.Id, out t)) t = deviceIcons.Count > 0 ? deviceIcons.Values.First() : mainIcon;
            if (t == null) return;
            t.Notify(title, text, Icons.Notification(LargeIconSize(), d.Kind, warning), warning);
        }

        // --- tray icons ---

        void UpdateIcons(bool force)
        {
            List<LogiDevice> visible = VisibleDevices;
            int size = TrayIconSize();
            var style = (Icons.Style)settings.IconStyle;
            bool light = Theme.Light;

            List<LogiDevice> connected = visible.Where(d => d.Connected).ToList();
            bool trayHidden = settings.ShowWidget && !settings.ShowTrayIcon && widget != null;
            bool perDevice = settings.PerDeviceIcons && connected.Count > 0 && !trayHidden;

            // One icon: the chosen device, or the connected one with the least battery.
            LogiDevice shown = null;
            if (!perDevice)
            {
                shown = visible.FirstOrDefault(d => d.Id == settings.TrayDevice);
                if (shown == null)
                    shown = connected.Where(d => d.Battery != null).OrderBy(d => d.Battery.Percent).FirstOrDefault()
                         ?? connected.FirstOrDefault();
            }

            string key = size + "|" + style + "|" + light + "|" + perDevice + "|" + trayHidden + "|" + settings.LowThreshold + "|" +
                string.Join(";", visible.Select(d => d.Id + ":" + d.Connected + ":" + (d.Battery != null ? d.Battery.Percent + "/" + d.Battery.State : "-") + ":" + NameOf(d))) +
                "|" + (shown != null ? shown.Id : "");
            if (!force && key == iconKey) return;
            iconKey = key;

            if (!perDevice)
            {
                foreach (TrayIcon t in deviceIcons.Values) t.Dispose();
                deviceIcons.Clear();
                mainIcon.Hidden = trayHidden;
                mainIcon.Update(Render(shown, size, style), Tooltip(visible));
                return;
            }

            // One icon per connected device; the main icon steps aside.
            mainIcon.Dispose();
            foreach (string id in deviceIcons.Keys.ToList())
            {
                if (connected.Any(d => d.Id == id)) continue;
                deviceIcons[id].Dispose();
                deviceIcons.Remove(id);
            }
            foreach (LogiDevice d in connected)
            {
                TrayIcon t;
                if (!deviceIcons.TryGetValue(d.Id, out t))
                {
                    t = NewIcon(IconIdFor(d.Id));
                    promoteUntil = DateTime.UtcNow.AddSeconds(30);
                    deviceIcons[d.Id] = t;
                }
                t.Update(Render(d, size, style), Tooltip(new List<LogiDevice> { d }));
            }
        }

        Icon Render(LogiDevice d, int size, Icons.Style style)
        {
            if (d == null || !d.Connected || d.Battery == null)
                return Icons.Tray(size, style, -1, ChargeState.Discharging, false, d != null ? d.Kind : DeviceKind.Other);
            BatteryReading b = d.Battery;
            return Icons.Tray(size, style, b.Percent, b.State, b.Percent <= settings.LowThreshold, d.Kind);
        }

        string Tooltip(List<LogiDevice> list)
        {
            if (list.Count == 0) return L.T("No device found", "Cihaz bulunamadı", "未找到设备");
            var lines = new List<string>();
            foreach (LogiDevice d in list)
            {
                string line = NameOf(d) + ": ";
                if (!d.Connected) line += L.T("not connected", "bağlı değil", "未连接");
                else if (d.Battery == null) line += "?";
                else
                {
                    line += L.Pct(d.Battery.Percent);
                    if (d.Battery.State == ChargeState.Charging) line += L.T(", charging", ", şarj oluyor", "，正在充电");
                    else if (d.Battery.State == ChargeState.Full) line += L.T(", full", ", dolu", "，已充满");
                }
                lines.Add(line);
            }
            return string.Join("\n", lines);
        }

        // Stable per device, so Windows keeps each icon's taskbar placement.
        static uint IconIdFor(string id)
        {
            uint h = 2166136261;
            foreach (char c in id) h = (h ^ c) * 16777619;
            return 100 + h % 60000;
        }

        int TrayIconSize()
        {
            uint dpi = 96;
            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            try { if (tray != IntPtr.Zero) dpi = GetDpiForWindow(tray); }
            catch (EntryPointNotFoundException) { }
            if (dpi == 0) dpi = 96;
            try { return GetSystemMetricsForDpi(SM_CXSMICON, dpi); }
            catch (EntryPointNotFoundException) { return SystemInformation.SmallIconSize.Width; }
        }

        int LargeIconSize()
        {
            return Math.Max(32, TrayIconSize() * 2);
        }

        // New notification-area icons start in the overflow on Windows 11; put ours on the taskbar. Only icons
        // Windows has no choice recorded for are touched, so hiding one in Settings > Personalization > Taskbar sticks.
        void PromoteNewIcons()
        {
            if (DateTime.UtcNow > promoteUntil) return;
            try
            {
                using (RegistryKey root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
                {
                    if (root == null) return;
                    foreach (string sub in root.GetSubKeyNames())
                    {
                        using (RegistryKey k = root.OpenSubKey(sub, true))
                        {
                            string path = k != null ? k.GetValue("ExecutablePath") as string : null;
                            if (path == null || !string.Equals(path, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) continue;
                            if (k.GetValue("IsPromoted") == null) k.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                        }
                    }
                }
            }
            catch (Exception ex) { Log.Write("promote: " + ex.Message); }
        }

        DateTime promoteUntil = DateTime.UtcNow.AddSeconds(30);

        // --- taskbar widget ---

        // Creates, recreates (force: the taskbar was rebuilt) or removes the widget to match the settings.
        void SyncWidget(bool force = false)
        {
            if (widget != null && (force || !settings.ShowWidget || widget.Dead || widget.IsDisposed))
            {
                if (!widget.IsDisposed) widget.Close();
                widget.Dispose();
                widget = null;
            }
            if (settings.ShowWidget && widget == null)
            {
                widget = new TaskbarWidget();
                widget.Clicked += r => ToggleFlyout(r);
                widget.RightClicked += p => ShowMenu(p, false);
                widget.Moved += () =>
                {
                    settings.WidgetOffset = widget.Offset;
                    settings.Save();
                };
                widget.Show();
            }
            if (widget != null)
            {
                widget.Side = settings.WidgetAnchor;
                widget.Offset = settings.WidgetOffset;
            }
            UpdateWidget();
            iconKey = null;   // the tray icon hides or shows with the widget
        }

        void UpdateWidget()
        {
            if (widget == null) return;
            List<LogiDevice> visible = VisibleDevices;
            var items = visible.Where(d => d.Connected).Select(d => new TaskbarWidget.Item
            {
                Kind = d.Kind,
                Percent = d.Battery != null ? d.Battery.Percent : -1,
                Low = d.Battery != null && d.Battery.Percent <= settings.LowThreshold,
                Charging = d.Battery != null && d.Battery.State == ChargeState.Charging
            }).ToList();
            widget.SetItems(items, Tooltip(visible));
        }

        TaskbarWidget widget;

        // --- flyout ---

        void ToggleFlyout(Rectangle anchor)
        {
            if (flyout.Visible || flyout.JustClosed)
            {
                flyout.CloseFlyout();
                return;
            }
            flyout.SetDevices(VisibleDevices);
            flyout.ShowAt(anchor);
            manager.RefreshNow();
        }

        void Tick()
        {
            PromoteNewIcons();
            if (settings.ShowWidget && (widget == null || widget.Dead || widget.IsDisposed)) SyncWidget(true);
            if (widget != null) widget.Render();
            if (settings.CheckUpdates && !Program.Dev && DateTime.UtcNow >= nextUpdateCheck)
            {
                nextUpdateCheck = DateTime.UtcNow.AddHours(6);
                ScheduleUpdateCheck(false);
            }
            if (pendingInstaller != null && !FullscreenAppInFront()) RunPendingInstaller();
            if (flyout.Visible) flyout.Invalidate();   // "updated 1 min ago"
        }

        // --- menu ---

        void ShowMenu(Point at, bool fromFlyout)
        {
            menu.Items.Clear();
            BuildMenu();
            Win11Menu.Apply(menu);
            if (fromFlyout)
            {
                flyout.ContextMenuOpen = true;
                menu.Show(at, ToolStripDropDownDirection.AboveLeft);
                return;
            }
            SetForegroundWindow(Handle);
            menu.Show(at);
        }

        void BuildMenu()
        {
            List<LogiDevice> visible = VisibleDevices;

            var updateItem = new ToolStripMenuItem(L.T("Install update ", "Güncellemeyi yükle: ", "安装更新 ") + updater.LatestText, null, (s, e) => InstallUpdate());
            updateItem.Font = new Font(updateItem.Font, FontStyle.Bold);
            updateItem.Visible = updater.UpdateAvailable;

            var icon = new ToolStripMenuItem(L.T("Tray icon", "Simge", "托盘图标"));
            icon.DropDownItems.Add(Choice(L.T("Lowest battery (automatic)", "En düşük pil (otomatik)", "电量最低的设备（自动）"), settings.TrayDevice == "", () => settings.TrayDevice = ""));
            foreach (LogiDevice d in visible)
            {
                string id = d.Id;
                icon.DropDownItems.Add(Choice(NameOf(d), settings.TrayDevice == id, () => settings.TrayDevice = id));
            }
            icon.DropDownItems.Add(new ToolStripSeparator());
            icon.DropDownItems.Add(Choice(L.T("Battery", "Pil simgesi", "电池"), settings.IconStyle == 0, () => settings.IconStyle = 0));
            icon.DropDownItems.Add(Choice(L.T("Percentage", "Yüzde", "百分比"), settings.IconStyle == 1, () => settings.IconStyle = 1));
            icon.DropDownItems.Add(Choice(L.T("Device", "Cihaz", "设备"), settings.IconStyle == 2, () => settings.IconStyle = 2));
            icon.DropDownItems.Add(new ToolStripSeparator());
            icon.DropDownItems.Add(Toggle(L.T("One icon per device", "Her cihaz için ayrı simge", "每个设备单独一个图标"), settings.PerDeviceIcons, v => settings.PerDeviceIcons = v));

            var notify = new ToolStripMenuItem(L.T("Notifications", "Bildirimler", "通知"));
            notify.DropDownItems.Add(Toggle(L.T("When a device connects", "Cihaz bağlandığında", "设备连接时"), settings.NotifyConnect, v => settings.NotifyConnect = v));
            notify.DropDownItems.Add(Toggle(L.T("When a device disconnects", "Bağlantı koptuğunda", "设备断开时"), settings.NotifyDisconnect, v => settings.NotifyDisconnect = v));
            notify.DropDownItems.Add(Toggle(L.T("When the battery is low", "Pil azaldığında", "电量不足时"), settings.NotifyLow, v => settings.NotifyLow = v));
            notify.DropDownItems.Add(Toggle(L.T("When fully charged", "Tamamen şarj olduğunda", "充满电时"), settings.NotifyFull, v => settings.NotifyFull = v));
            notify.DropDownItems.Add(new ToolStripSeparator());
            var threshold = new ToolStripMenuItem(L.T("Low battery level", "Düşük pil seviyesi", "低电量阈值"));
            foreach (int t in new[] { 5, 10, 15, 20, 25, 30 })
            {
                int v = t;
                threshold.DropDownItems.Add(Choice(L.Pct(t), settings.LowThreshold == t, () => settings.LowThreshold = v));
            }
            notify.DropDownItems.Add(threshold);
            notify.DropDownItems.Add(new ToolStripMenuItem(L.T("Send a test notification", "Test bildirimi gönder", "发送测试通知"), null, (s, e) => TestNotification()));
            KeepOpen(notify);

            var rate = new ToolStripMenuItem(L.T("Check every", "Denetleme sıklığı", "检查间隔"));
            foreach (int sec in new[] { 30, 60, 120, 300 })
            {
                int v = sec;
                string text = sec < 60 ? L.T(sec + " seconds", sec + " saniye", sec + " 秒") : L.T(sec / 60 + (sec == 60 ? " minute" : " minutes"), sec / 60 + " dakika", sec / 60 + " 分钟");
                rate.DropDownItems.Add(Choice(text, settings.PollSeconds == sec, () =>
                {
                    settings.PollSeconds = v;
                    manager.PollInterval = TimeSpan.FromSeconds(v);
                }));
            }

            var devs = new ToolStripMenuItem(L.T("Devices", "Cihazlar", "设备"));
            foreach (LogiDevice d in devices)
            {
                LogiDevice dev = d;
                var item = new ToolStripMenuItem(NameOf(d) + (settings.IsHidden(d.Id) ? L.T(" (hidden)", " (gizli)", "（已隐藏）") : ""));
                FillDeviceMenu(item.DropDownItems, dev);
                devs.DropDownItems.Add(item);
            }
            if (devices.Count == 0) devs.DropDownItems.Add(new ToolStripMenuItem(L.T("No devices yet", "Henüz cihaz yok", "还没有设备")) { Enabled = false });

            var language = new ToolStripMenuItem(L.T("Language / Dil", "Dil / Language", "语言 / Language"));
            language.DropDownItems.Add(Choice(L.T("Windows language", "Windows dili", "Windows 语言"), settings.Language == 0, () => SetLanguage(0)));
            language.DropDownItems.Add(Choice("Türkçe", settings.Language == 1, () => SetLanguage(1)));
            language.DropDownItems.Add(Choice("English", settings.Language == 2, () => SetLanguage(2)));
            language.DropDownItems.Add(Choice("简体中文", settings.Language == 3, () => SetLanguage(3)));

            var about = new ToolStripMenuItem(L.T("Updates", "Güncellemeler", "更新"));
            about.DropDownItems.Add(new ToolStripMenuItem(AppName + " " + Updater.CurrentText) { Enabled = false });
            about.DropDownItems.Add(Toggle(L.T("Check automatically", "Otomatik denetle", "自动检查"), settings.CheckUpdates, v => settings.CheckUpdates = v));
            about.DropDownItems.Add(Toggle(L.T("Install automatically in the background", "Arka planda otomatik yükle", "在后台自动安装"), settings.AutoInstallUpdates, v => settings.AutoInstallUpdates = v));
            about.DropDownItems.Add(new ToolStripMenuItem(L.T("Check now", "Şimdi denetle", "立即检查"), null, (s, e) => ScheduleUpdateCheck(true)));
            about.DropDownItems.Add(new ToolStripMenuItem(L.T("Open GitHub page", "GitHub sayfasını aç", "打开 GitHub 页面"), null, (s, e) => Open("https://github.com/" + Updater.Repo)));
            about.DropDownItems.Add(new ToolStripSeparator());
            about.DropDownItems.Add(Toggle(L.T("Diagnostic log", "Tanılama günlüğü", "诊断日志"), settings.DebugLog, v => { settings.DebugLog = v; Log.Enabled = v; }));
            about.DropDownItems.Add(new ToolStripMenuItem(L.T("Open log file", "Günlük dosyasını aç", "打开日志文件"), null, (s, e) => Open(Log.FilePath)) { Enabled = System.IO.File.Exists(Log.FilePath) });

            menu.Items.Add(updateItem);
            var bar = new ToolStripMenuItem(L.T("Taskbar", "Görev çubuğu", "任务栏"));
            bar.DropDownItems.Add(Toggle(L.T("Show devices in the taskbar", "Cihazları görev çubuğunda göster", "在任务栏显示设备"), settings.ShowWidget, v => settings.ShowWidget = v));
            bar.DropDownItems.Add(Toggle(L.T("Show the tray icon too", "Bildirim alanı simgesini de göster", "同时显示托盘图标"), settings.ShowTrayIcon || !settings.ShowWidget, v => settings.ShowTrayIcon = v));
            bar.DropDownItems.Add(new ToolStripSeparator());
            bar.DropDownItems.Add(Choice(L.T("Next to the clock (right)", "Saatin yanında (sağ)", "时钟旁边（右侧）"), settings.WidgetAnchor == 0, () => { settings.WidgetAnchor = 0; settings.WidgetOffset = 8; }));
            bar.DropDownItems.Add(Choice(L.T("Left edge of the taskbar", "Görev çubuğunun solunda", "任务栏最左侧"), settings.WidgetAnchor == 1, () => { settings.WidgetAnchor = 1; settings.WidgetOffset = 8; }));
            bar.DropDownItems.Add(new ToolStripSeparator());
            bar.DropDownItems.Add(new ToolStripMenuItem(L.T("Tip: drag it to fine-tune the position", "İpucu: konumu ince ayarlamak için sürükle", "提示：拖动可以微调位置")) { Enabled = false });
            icon.Enabled = !settings.ShowWidget || settings.ShowTrayIcon;

            menu.Items.Add(bar);
            menu.Items.Add(icon);
            menu.Items.Add(notify);
            menu.Items.Add(rate);
            menu.Items.Add(devs);
            menu.Items.Add(language);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Toggle(L.T("Start with Windows", "Windows ile başlat", "开机自动启动"), Autostart.IsEnabled(), v => Autostart.Set(v)));
            menu.Items.Add(new ToolStripMenuItem(L.T("Refresh now", "Şimdi yenile", "立即刷新"), null, (s, e) => manager.RefreshNow()));
            menu.Items.Add(about);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem(L.T("Exit", "Çıkış", "退出"), null, (s, e) => Close()));
        }

        void FillDeviceMenu(ToolStripItemCollection items, LogiDevice d)
        {
            string id = d.Id;
            items.Add(new ToolStripMenuItem(L.T("Rename…", "Yeniden adlandır…", "重命名…"), null, (s, e) => Rename(d)));
            items.Add(Toggle(L.T("Show on the tray icon", "Simgede göster", "显示在托盘图标上"), settings.TrayDevice == id, v => settings.TrayDevice = v ? id : ""));
            items.Add(Toggle(L.T("Hide", "Gizle", "隐藏"), settings.IsHidden(id), v => settings.SetHidden(id, v)));
            items.Add(new ToolStripMenuItem(L.T("Forget", "Unut", "忘记此设备"), null, (s, e) => manager.Forget(id)) { Enabled = !d.Connected });
        }

        void ShowDeviceMenu(LogiDevice d, Point at)
        {
            menu.Items.Clear();
            var header = new ToolStripMenuItem(NameOf(d)) { Enabled = false };
            menu.Items.Add(header);
            menu.Items.Add(new ToolStripSeparator());
            FillDeviceMenu(menu.Items, d);
            Win11Menu.Apply(menu);
            flyout.ContextMenuOpen = true;
            menu.Show(at);
        }

        void Rename(LogiDevice d)
        {
            flyout.CloseFlyout();
            string current = Settings.Alias(d.Id) ?? d.Name;
            string name = InputBox.Ask(L.T("Rename device", "Cihazı yeniden adlandır", "重命名设备"),
                L.T("New name for " + d.Name + " (leave empty for the original):", d.Name + " için yeni ad (orijinal ad için boş bırak):", "给 " + d.Name + " 起个新名字（留空则恢复原名）："), current);
            if (name == null) return;
            Settings.SetAlias(d.Id, name == d.Name ? null : name);
            ApplySettings();
        }

        void TestNotification()
        {
            LogiDevice d = VisibleDevices.FirstOrDefault() ?? new LogiDevice { Id = "test", Name = "Logitech", Kind = DeviceKind.Mouse, Battery = new BatteryReading { Percent = 15 } };
            Announce(d, d.Battery != null && d.Battery.Percent <= settings.LowThreshold ? Event.Low : Event.Connected);
        }

        void SetLanguage(int language)
        {
            settings.Language = language;
            L.Apply(language);
        }

        void ApplySettings()
        {
            settings.Save();
            SyncWidget();
            UpdateIcons(true);
            flyout.SetDevices(VisibleDevices);
        }

        ToolStripMenuItem Toggle(string text, bool value, Action<bool> set)
        {
            var item = new ToolStripMenuItem(text) { Checked = value };
            item.Click += (s, e) =>
            {
                item.Checked = !item.Checked;
                set(item.Checked);
                ApplySettings();
            };
            return item;
        }

        ToolStripMenuItem Choice(string text, bool selected, Action select)
        {
            var item = new ToolStripMenuItem(text) { Checked = selected };
            item.Click += (s, e) =>
            {
                select();
                var parent = item.Owner;
                if (parent != null)
                    foreach (ToolStripItem other in parent.Items)
                    {
                        var mi = other as ToolStripMenuItem;
                        if (mi != null && mi.Checked && mi != item && !mi.HasDropDownItems && IsChoiceGroup(parent, mi, item)) mi.Checked = false;
                    }
                item.Checked = true;
                ApplySettings();
            };
            return item;
        }

        // Choices are grouped by separators within a submenu.
        static bool IsChoiceGroup(ToolStrip strip, ToolStripItem a, ToolStripItem b)
        {
            int ia = strip.Items.IndexOf(a), ib = strip.Items.IndexOf(b);
            for (int i = Math.Min(ia, ib); i <= Math.Max(ia, ib); i++)
                if (strip.Items[i] is ToolStripSeparator) return false;
            return true;
        }

        // Lets several toggles be flipped without the submenu closing after each click.
        static void KeepOpen(ToolStripMenuItem parent)
        {
            parent.DropDown.Closing += (s, e) =>
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true;
            };
        }

        static void Open(string target)
        {
            try { Process.Start(target); }
            catch (Exception) { }
        }

        // --- updates (same flow as TaskbarStatus) ---

        void ScheduleUpdateCheck(bool manual)
        {
            if (Interlocked.CompareExchange(ref updateBusy, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool ok = updater.Check();
                if (!ok) nextUpdateCheck = DateTime.UtcNow.AddHours(1);
                string error = ok ? null : L.T("Could not reach GitHub.", "GitHub'a ulaşılamadı.", "无法连接 GitHub。");
                if (ok && updater.UpdateAvailable && (manual || settings.AutoInstallUpdates))
                    error = DownloadUpdate();
                updateBusy = 0;
                if (!manual || (error == null && updater.UpdateAvailable)) return;
                BeginInvokeSafe(() => MessageBox.Show(
                    error ?? L.T("You are up to date (" + Updater.CurrentText + ").", "Güncelsin (" + Updater.CurrentText + ").", "已是最新版本（" + Updater.CurrentText + "）。"),
                    AppName, MessageBoxButtons.OK, error != null ? MessageBoxIcon.Warning : MessageBoxIcon.Information));
            });
        }

        void InstallUpdate()
        {
            if (Interlocked.CompareExchange(ref updateBusy, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string error = DownloadUpdate();
                updateBusy = 0;
                if (error != null) BeginInvokeSafe(() => MessageBox.Show(error, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning));
            });
        }

        string DownloadUpdate()
        {
            try
            {
                pendingInstaller = updater.Download();
                return null;
            }
            catch (Exception ex)
            {
                return L.T("The update could not be downloaded: ", "Güncelleme indirilemedi: ", "更新下载失败：") + ex.Message;
            }
        }

        void RunPendingInstaller()
        {
            string installer = pendingInstaller;
            pendingInstaller = null;
            try { Updater.InstallSilently(installer); }
            catch (System.ComponentModel.Win32Exception) { }
        }

        // Installs wait while a game (or anything fullscreen) is in front.
        static bool FullscreenAppInFront()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == GetDesktopWindow() || fg == GetShellWindow()) return false;
            RECT r;
            if (!GetWindowRect(fg, out r)) return false;
            Rectangle b = Screen.FromHandle(fg).Bounds;
            return r.Left <= b.Left && r.Top <= b.Top && r.Right >= b.Right && r.Bottom >= b.Bottom;
        }

        // --- window messages ---

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == TrayIcon.CallbackMessage)
            {
                if (mainIcon != null && mainIcon.HandleMessage(m)) return;
                foreach (TrayIcon t in deviceIcons.Values.ToList()) if (t.HandleMessage(m)) return;
                return;
            }
            if (m.Msg == taskbarCreated && taskbarCreated != 0)
            {
                iconKey = null;
                if (mainIcon != null) mainIcon.Recreate();
                foreach (TrayIcon t in deviceIcons.Values) t.Recreate();
                if (settings.ShowWidget) SyncWidget(true);
                UpdateIcons(true);
            }
            else if (m.Msg == ShowFlyoutMessage)
            {
                if (!flyout.Visible) ToggleFlyout(widget != null ? widget.ScreenBounds : (deviceIcons.Values.FirstOrDefault() ?? mainIcon).Bounds);
                return;
            }
            switch (m.Msg)
            {
                case WM_DEVICECHANGE:
                    if ((int)m.WParam == DBT_DEVNODES_CHANGED || (int)m.WParam == DBT_DEVICEARRIVAL || (int)m.WParam == DBT_DEVICEREMOVECOMPLETE)
                        manager.RequestRescan();
                    break;
                case WM_SETTINGCHANGE:
                case WM_DISPLAYCHANGE:
                case WM_DPICHANGED:
                    // Theme, accent, scaling: redraw at the new size / colours.
                    BeginInvokeSafe(() => UpdateIcons(true));
                    break;
                case WM_POWERBROADCAST:
                    if ((int)m.WParam == PBT_APMRESUMEAUTOMATIC) manager.RefreshNow();
                    break;
            }
            base.WndProc(ref m);
        }

        // --- native ---

        const int WM_DEVICECHANGE = 0x219, DBT_DEVNODES_CHANGED = 7, DBT_DEVICEARRIVAL = 0x8000, DBT_DEVICEREMOVECOMPLETE = 0x8004;
        const int WM_SETTINGCHANGE = 0x1A, WM_DISPLAYCHANGE = 0x7E, WM_DPICHANGED = 0x2E0, WM_POWERBROADCAST = 0x218, PBT_APMRESUMEAUTOMATIC = 0x12;
        const int SM_CXSMICON = 49;

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int index, uint dpi);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
    }
}
