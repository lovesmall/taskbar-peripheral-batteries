using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TaskbarLogiBattery
{
    // The panel that opens from the tray icon, styled like the Windows 11 taskbar flyouts:
    // one card per device with its battery, a footer with refresh and settings.
    class Flyout : Form
    {
        public Func<string, string> DisplayName = id => null;
        public Func<int> LowThreshold = () => 20;
        public event Action RefreshClicked;
        public event Action<Point> SettingsClicked;
        public event Action<LogiDevice, Point> DeviceMenu;

        List<LogiDevice> devices = new List<LogiDevice>();
        DateTime updated = DateTime.MinValue;
        float s = 1f;                       // DPI scale
        int hover = -1;                     // card index, or -2 refresh / -3 settings
        readonly List<Rectangle> cards = new List<Rectangle>();
        Rectangle refreshButton, settingsButton;
        readonly Timer slide = new Timer { Interval = 10 };
        int slideFrom, slideTo, slideStep;
        DateTime hiddenAt;

        const int Width0 = 360, Margin0 = 12, CardHeight0 = 70, Gap0 = 4, Header0 = 48, Footer0 = 48;

        public Flyout()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            Text = "TaskbarLogiBattery";
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            slide.Tick += (o, e) => SlideStep();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        // A click on the tray icon while the flyout is open closes it (deactivation) and then
        // arrives as a fresh click; this tells the caller to leave it closed.
        public bool JustClosed { get { return DateTime.UtcNow - hiddenAt < TimeSpan.FromMilliseconds(300); } }

        public void SetDevices(List<LogiDevice> list)
        {
            devices = list;
            updated = DateTime.UtcNow;
            if (!Visible) return;
            Relayout();
            if (slide.Enabled)
            {
                slideTo = Top;
                Top = slideFrom;
            }
            Invalidate();
        }

        // anchor: the tray icon (screen coordinates).
        public void ShowAt(Rectangle anchor)
        {
            Screen screen = Screen.FromPoint(new Point(anchor.Left + anchor.Width / 2, anchor.Top + anchor.Height / 2));
            s = MonitorDpi(screen) / 96f;
            Rectangle wa = screen.WorkingArea;
            int margin = Px(Margin0);
            int w = Px(Width0);
            anchorRight = Math.Min(wa.Right - margin, Math.Max(wa.Left + margin + w, anchor.Left + anchor.Width / 2 + w / 2));
            if (anchor.IsEmpty) anchorRight = wa.Right - margin;
            anchorTop = anchor.Bottom <= wa.Top + 1 && !anchor.IsEmpty;   // taskbar at the top
            anchorEdge = anchorTop ? wa.Top + margin : wa.Bottom - margin;
            Relayout();

            slideTo = Top;
            slideFrom = anchorTop ? slideTo - Px(16) : slideTo + Px(16);
            slideStep = 0;
            Top = slideFrom;
            hover = -1;
            Show();
            Activate();
            ApplyDwm();
            slide.Start();
        }

        int anchorRight, anchorEdge;
        bool anchorTop;

        void Relayout()
        {
            int w = Px(Width0);
            int n = devices.Count;
            int body = n == 0 ? Px(150) : n * Px(CardHeight0) + (n - 1) * Px(Gap0);
            int h = Px(Header0) + body + Px(Margin0) + Px(Footer0);
            SetBounds(anchorRight - w, anchorTop ? anchorEdge : anchorEdge - h, w, h);
        }

        void SlideStep()
        {
            slideStep++;
            double t = Math.Min(1.0, slideStep / 12.0);
            double ease = 1 - Math.Pow(1 - t, 3);
            Top = (int)Math.Round(slideFrom + (slideTo - slideFrom) * ease);
            if (t >= 1) slide.Stop();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (ContextMenuOpen) return;
            CloseFlyout();
        }

        public bool ContextMenuOpen;

        public void CloseFlyout()
        {
            if (!Visible) return;
            slide.Stop();
            hiddenAt = DateTime.UtcNow;
            Hide();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) CloseFlyout();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DPICHANGED) return;   // layout is recomputed on every show
            base.WndProc(ref m);
        }

        void ApplyDwm()
        {
            int round = DWMWCP_ROUND;
            DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, 4);
            Color c = Theme.Light ? Color.FromArgb(0xD0, 0xD0, 0xD0) : Color.FromArgb(0x40, 0x40, 0x40);
            int colorRef = c.R | (c.G << 8) | (c.B << 16);
            DwmSetWindowAttribute(Handle, DWMWA_BORDER_COLOR, ref colorRef, 4);
            int dark = Theme.Light ? 0 : 1;
            DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4);
        }

        int Px(int v) { return (int)Math.Round(v * s); }

        // --- painting ---

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Background);
            cards.Clear();

            using (Font title = Theme.NewFont(Theme.TextFont, 14 * s, FontStyle.Bold))
                TextRenderer.DrawText(g, L.T("Logitech devices", "Logitech cihazları", "罗技设备"), title,
                    new Rectangle(Px(Margin0 + 4), 0, Width - Px(2 * Margin0), Px(Header0)), Theme.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            List<LogiDevice> list = devices;
            int y = Px(Header0);
            if (list.Count == 0) PaintEmpty(g, new Rectangle(Px(Margin0), y, Width - Px(2 * Margin0), Px(150)));
            for (int i = 0; i < list.Count; i++)
            {
                var r = new Rectangle(Px(Margin0), y, Width - Px(2 * Margin0), Px(CardHeight0));
                cards.Add(r);
                PaintCard(g, r, list[i], hover == i);
                y += Px(CardHeight0) + Px(Gap0);
            }
            PaintFooter(g);
        }

        void PaintEmpty(Graphics g, Rectangle r)
        {
            Icons.DrawGlyph(g, "", 32 * s, new RectangleF(r.X, r.Y + Px(14), r.Width, Px(44)), Theme.TertiaryText);
            using (Font f = Theme.NewFont(Theme.TextFont, 14 * s, FontStyle.Bold))
                TextRenderer.DrawText(g, L.T("No Logitech device found", "Logitech cihazı bulunamadı", "未找到罗技设备"), f,
                    new Rectangle(r.X, r.Y + Px(64), r.Width, Px(24)), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            using (Font f = Theme.NewFont(Theme.TextFont, 12 * s))
                TextRenderer.DrawText(g, L.T("Plug in the receiver and turn the device on.", "Alıcıyı tak ve cihazı aç.", "请插上接收器并打开设备。"), f,
                    new Rectangle(r.X + Px(16), r.Y + Px(90), r.Width - Px(32), Px(40)), Theme.SecondaryText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        void PaintCard(Graphics g, Rectangle r, LogiDevice d, bool hot)
        {
            using (GraphicsPath p = Rounded(r, Px(6)))
            {
                using (var b = new SolidBrush(hot ? Theme.CardHover : Theme.Card)) g.FillPath(b, p);
                using (var pen = new Pen(Theme.CardBorder)) g.DrawPath(pen, p);
            }

            bool on = d.Connected;
            BatteryReading bat = d.Battery;
            bool low = on && bat != null && bat.State == ChargeState.Discharging && bat.Percent <= LowThreshold();
            Color primary = on ? Theme.Text : Theme.TertiaryText;

            // Device glyph in a soft tile.
            var tile = new Rectangle(r.X + Px(12), r.Y + Px(13), Px(40), Px(40));
            using (GraphicsPath p = Rounded(tile, Px(6)))
            using (var b = new SolidBrush(Theme.Subtle)) g.FillPath(b, p);
            Icons.DrawGlyph(g, Theme.KindGlyph(d.Kind), 20 * s, tile, on ? Theme.Text : Theme.TertiaryText);

            int textX = tile.Right + Px(12);
            int pctWidth = Px(64);
            string name = DisplayName(d.Id) ?? d.Name ?? d.Id;
            using (Font f = Theme.NewFont(Theme.TextFont, 14 * s, FontStyle.Bold))
                TextRenderer.DrawText(g, name, f, new Rectangle(textX, r.Y + Px(11), r.Right - textX - pctWidth - Px(8), Px(20)), primary,
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            using (Font f = Theme.NewFont(Theme.TextFont, 12 * s))
                TextRenderer.DrawText(g, Status(d), f, new Rectangle(textX, r.Y + Px(32), r.Right - textX - pctWidth - Px(8), Px(18)),
                    low ? Theme.Critical : Theme.SecondaryText,
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            if (bat != null)
            {
                string pct = (bat.Approximate ? "~" : "") + L.Pct(bat.Percent);
                var pr = new Rectangle(r.Right - Px(12) - pctWidth, r.Y + Px(10), pctWidth, Px(26));
                using (Font f = Theme.NewFont(Theme.DisplayFont, 20 * s, FontStyle.Bold))
                    TextRenderer.DrawText(g, pct, f, pr, low ? Theme.Critical : primary,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                if (on && bat.OnCharger)
                {
                    using (Font f = Theme.NewFont(Theme.DisplayFont, 20 * s, FontStyle.Bold))
                    {
                        Size sz = TextRenderer.MeasureText(g, pct, f, Size.Empty, TextFormatFlags.NoPadding);
                        Icons.DrawGlyph(g, "", 13 * s, new RectangleF(pr.Right - sz.Width - Px(18), pr.Y, Px(16), pr.Height),
                            bat.State == ChargeState.Full ? Theme.Success : Theme.Accent);
                    }
                }

                // Battery bar.
                var track = new Rectangle(textX, r.Bottom - Px(15), r.Right - Px(12) - textX, Px(4));
                using (GraphicsPath p = Rounded(track, Px(2)))
                using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p);
                int fw = (int)Math.Round(track.Width * Math.Max(bat.Percent, 2) / 100.0);
                if (fw >= Px(4))
                {
                    Color fill = !on ? Theme.TertiaryText : low ? Theme.Critical : bat.State == ChargeState.Full ? Theme.Success : Theme.Accent;
                    using (GraphicsPath p = Rounded(new Rectangle(track.X, track.Y, fw, track.Height), Px(2)))
                    using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                }
            }
        }

        string Status(LogiDevice d)
        {
            if (!d.Connected)
            {
                string ago = L.Ago(d.LastSeen);
                return L.T("Not connected", "Bağlı değil", "未连接") + (ago.Length > 0 ? " · " + L.T("seen ", "son görülme ", "上次在线：") + ago : "");
            }
            string state = null;
            BatteryReading b = d.Battery;
            if (b == null) state = L.T("Connected", "Bağlı", "已连接");
            else if (b.State == ChargeState.Charging) state = L.T("Charging", "Şarj oluyor", "正在充电");
            else if (b.State == ChargeState.Full) state = L.T("Fully charged", "Tam şarjlı", "已充满");
            else if (b.State == ChargeState.Error) state = L.T("Charging problem", "Şarj sorunu", "充电异常");
            else if (b.Percent <= LowThreshold()) state = L.T("Low battery", "Pil zayıf", "电量不足");
            string link = d.Connection == "USB" ? L.T("Wired", "Kablolu", "有线") : d.Connection;
            if (string.IsNullOrEmpty(link)) return state ?? L.T("Connected", "Bağlı", "已连接");
            return state == null ? link : link + " · " + state;
        }

        void PaintFooter(Graphics g)
        {
            var r = new Rectangle(0, Height - Px(Footer0), Width, Px(Footer0));
            using (var b = new SolidBrush(Theme.Footer)) g.FillRectangle(b, r);
            using (var pen = new Pen(Theme.Divider)) g.DrawLine(pen, 0, r.Y, Width, r.Y);

            using (Font f = Theme.NewFont(Theme.TextFont, 12 * s))
                TextRenderer.DrawText(g, L.T("Updated ", "Güncellendi: ", "更新：") + L.Ago(updated), f,
                    new Rectangle(Px(Margin0 + 4), r.Y, Width / 2, r.Height), Theme.SecondaryText,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            int bs = Px(32);
            settingsButton = new Rectangle(Width - Px(Margin0) - bs, r.Y + (r.Height - bs) / 2, bs, bs);
            refreshButton = new Rectangle(settingsButton.X - Px(4) - bs, settingsButton.Y, bs, bs);
            PaintButton(g, refreshButton, "", hover == -2);
            PaintButton(g, settingsButton, "", hover == -3);
        }

        void PaintButton(Graphics g, Rectangle r, string glyph, bool hot)
        {
            if (hot)
                using (GraphicsPath p = Rounded(r, Px(4)))
                using (var b = new SolidBrush(Theme.Subtle)) g.FillPath(b, p);
            Icons.DrawGlyph(g, glyph, 16 * s, r, Theme.Text);
        }

        static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = Math.Max(1, radius * 2);
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // --- mouse ---

        int HitTest(Point p)
        {
            if (refreshButton.Contains(p)) return -2;
            if (settingsButton.Contains(p)) return -3;
            for (int i = 0; i < cards.Count; i++) if (cards[i].Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h == hover) return;
            hover = h;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover == -1) return;
            hover = -1;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int h = HitTest(e.Location);
            if (h == -2 && e.Button == MouseButtons.Left)
            {
                if (RefreshClicked != null) RefreshClicked();
            }
            else if (h == -3 && e.Button == MouseButtons.Left)
            {
                if (SettingsClicked != null) SettingsClicked(PointToScreen(new Point(settingsButton.Left, settingsButton.Top)));
            }
            else if (h >= 0 && h < devices.Count && e.Button == MouseButtons.Right)
            {
                if (DeviceMenu != null) DeviceMenu(devices[h], PointToScreen(e.Location));
            }
        }

        // --- native ---

        static uint MonitorDpi(Screen screen)
        {
            try
            {
                IntPtr mon = MonitorFromPoint(new POINT { X = screen.Bounds.Left + 1, Y = screen.Bounds.Top + 1 }, 2);
                uint x, y;
                if (GetDpiForMonitor(mon, 0, out x, out y) == 0) return x;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return 96;
        }

        const int WS_EX_TOOLWINDOW = 0x80, CS_DROPSHADOW = 0x20000, WM_DPICHANGED = 0x02E0;
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20, DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWA_BORDER_COLOR = 34, DWMWCP_ROUND = 2;

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    }
}
