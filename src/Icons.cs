using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TaskbarLogiBattery
{
    // Colours and fonts shared by the tray icon, the flyout and the dialogs (Windows 11 Fluent values).
    static class Theme
    {
        public static readonly string GlyphFont = FontExists("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        public static readonly string TextFont = FontExists("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
        public static readonly string DisplayFont = FontExists("Segoe UI Variable Display") ? "Segoe UI Variable Display" : "Segoe UI";

        // The taskbar (and its flyouts) follow the system theme, not the app theme.
        public static bool Light { get { return Win11Menu.IsLightTheme(); } }

        public static Color Background { get { return Light ? Color.FromArgb(0xF3, 0xF3, 0xF3) : Color.FromArgb(0x20, 0x20, 0x20); } }
        public static Color Card { get { return Light ? Color.FromArgb(0xFB, 0xFB, 0xFB) : Color.FromArgb(0x2B, 0x2B, 0x2B); } }
        public static Color CardHover { get { return Light ? Color.FromArgb(0xF6, 0xF6, 0xF6) : Color.FromArgb(0x32, 0x32, 0x32); } }
        public static Color CardBorder { get { return Light ? Color.FromArgb(0xE5, 0xE5, 0xE5) : Color.FromArgb(0x1D, 0x1D, 0x1D); } }
        public static Color Footer { get { return Light ? Color.FromArgb(0xEE, 0xEE, 0xEE) : Color.FromArgb(0x1C, 0x1C, 0x1C); } }
        public static Color Divider { get { return Light ? Color.FromArgb(0xE0, 0xE0, 0xE0) : Color.FromArgb(0x30, 0x30, 0x30); } }
        public static Color Text { get { return Light ? Color.FromArgb(0x1A, 0x1A, 0x1A) : Color.White; } }
        public static Color SecondaryText { get { return Light ? Color.FromArgb(0x5F, 0x5F, 0x5F) : Color.FromArgb(0xC5, 0xC5, 0xC5); } }
        public static Color TertiaryText { get { return Light ? Color.FromArgb(0x8A, 0x8A, 0x8A) : Color.FromArgb(0x87, 0x87, 0x87); } }
        public static Color Track { get { return Light ? Color.FromArgb(0xD8, 0xD8, 0xD8) : Color.FromArgb(0x45, 0x45, 0x45); } }
        public static Color Subtle { get { return Light ? Color.FromArgb(0x0A, 0, 0, 0) : Color.FromArgb(0x0F, 0xFF, 0xFF, 0xFF); } }
        public static Color SubtlePressed { get { return Light ? Color.FromArgb(0x06, 0, 0, 0) : Color.FromArgb(0x0A, 0xFF, 0xFF, 0xFF); } }
        public static Color Critical { get { return Light ? Color.FromArgb(0xC4, 0x2B, 0x1C) : Color.FromArgb(0xFF, 0x99, 0xA4); } }
        public static Color Caution { get { return Light ? Color.FromArgb(0x9D, 0x5D, 0x00) : Color.FromArgb(0xFC, 0xE1, 0x00); } }
        public static Color Success { get { return Light ? Color.FromArgb(0x0F, 0x7B, 0x0F) : Color.FromArgb(0x6C, 0xCB, 0x5F); } }

        // Taskbar icon foreground.
        public static Color TrayForeground { get { return Light ? Color.FromArgb(0x1C, 0x1C, 0x1C) : Color.White; } }
        public static Color TrayCritical { get { return Light ? Color.FromArgb(0xD1, 0x34, 0x38) : Color.FromArgb(0xFF, 0x6B, 0x6B); } }

        // System accent as Windows 11 uses it for controls: Light 2 on dark, Dark 1 on light.
        public static Color Accent
        {
            get
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                    {
                        var p = k != null ? k.GetValue("AccentPalette") as byte[] : null;
                        if (p != null && p.Length >= 32)
                        {
                            int i = (Light ? 4 : 1) * 4;
                            return Color.FromArgb(p[i], p[i + 1], p[i + 2]);
                        }
                    }
                }
                catch (Exception) { }
                return Light ? Color.FromArgb(0x00, 0x5F, 0xB8) : Color.FromArgb(0x60, 0xCD, 0xFF);
            }
        }

        public static Font NewFont(string family, float px, FontStyle style = FontStyle.Regular)
        {
            return new Font(family, px, style, GraphicsUnit.Pixel);
        }

        static bool FontExists(string family)
        {
            using (var f = new Font(family, 10f)) return f.Name == family;
        }

        public static string KindGlyph(DeviceKind kind)
        {
            switch (kind)
            {
                case DeviceKind.Mouse: case DeviceKind.Trackball: return "";
                case DeviceKind.Keyboard: case DeviceKind.Numpad: return "";
                case DeviceKind.Headset: return "";
                case DeviceKind.Gamepad: case DeviceKind.Wheel: return "";
                case DeviceKind.Speaker: return "";
                case DeviceKind.Webcam: return "";
                case DeviceKind.Presenter: return "";
                default: return "";
            }
        }
    }

    // Draws the tray icons. The battery follows the Windows 11 taskbar battery (Fluent "MobBattery" glyph
    // outline), with a fill measured to the pixel and a red fill when low.
    // The device style is drawn by DeviceIcon for mice, keyboards and gamepads; other kinds get their glyph
    // with a small bar underneath.
    static class Icons
    {
        const string BatteryOutline = "", ChargingBase = "", Bolt = "";

        public enum Style { Battery = 0, Percent = 1, Device = 2 }

        // percent < 0: unknown / nothing connected.
        public static Icon Tray(int size, Style style, int percent, ChargeState state, bool low, DeviceKind kind)
        {
            // Mice, keyboards and gamepads have a silhouette that fills up with the charge.
            DeviceIcon.Shape shape = DeviceIcon.ShapeOf(kind);
            if (style == Style.Device && shape != DeviceIcon.Shape.None)
            {
                Color outline = percent < 0 ? Color.FromArgb(0x80, Theme.TrayForeground) : Theme.TrayForeground;
                using (Bitmap filled = DeviceIcon.Draw(size, shape, percent, outline, FillColor(low, state)))
                    return ToIcon(filled);
            }

            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    Color fg = Theme.TrayForeground;
                    Color fill = FillColor(low, state);
                    if (style == Style.Percent && percent >= 0) DrawPercent(g, size, percent, fill, state);
                    else if (style == Style.Device) DrawDevice(g, size, kind, percent, fill, fg);
                    else DrawBattery(g, size, percent, state, fill, fg);
                }
                return ToIcon(bmp);
            }
        }

        // Red while a low battery is draining, otherwise the taskbar's foreground.
        static Color FillColor(bool low, ChargeState state)
        {
            return low && state == ChargeState.Discharging ? Theme.TrayCritical : Theme.TrayForeground;
        }

        // Large icon for notifications: the device glyph on an accent-coloured disc.
        public static Icon Notification(int size, DeviceKind kind, bool warning)
        {
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    Color disc = warning ? Color.FromArgb(0xC4, 0x2B, 0x1C) : AccentStrong();
                    using (var b = new SolidBrush(disc)) g.FillEllipse(b, 0, 0, size - 1, size - 1);
                    DrawGlyph(g, Theme.KindGlyph(kind), size * 0.5f, new RectangleF(0, 0, size, size), Color.White);
                }
                return ToIcon(bmp);
            }
        }

        static Color AccentStrong()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                {
                    var p = k != null ? k.GetValue("AccentPalette") as byte[] : null;
                    if (p != null && p.Length >= 32) return Color.FromArgb(p[12], p[13], p[14]);
                }
            }
            catch (Exception) { }
            return Color.FromArgb(0x00, 0x78, 0xD4);
        }

        static void DrawBattery(Graphics g, int size, int percent, ChargeState state, Color fill, Color fg)
        {
            var box = new RectangleF(0, 0, size, size);
            if (percent < 0)
            {
                DrawGlyph(g, BatteryOutline, size, box, Color.FromArgb(0x80, fg));
                return;
            }
            if (state == ChargeState.Charging)
            {
                // The charging glyphs carry the bolt; pick the fill level closest to the percentage.
                int step = Math.Max(0, Math.Min(10, (int)Math.Round(percent / 10.0)));
                DrawGlyph(g, char.ConvertFromUtf32(ChargingBase[0] + step), size, box, fg);
                return;
            }
            DrawGlyph(g, BatteryOutline, size, box, fg);
            Rectangle inner = Interior(size);
            if (inner.Width <= 0) return;
            int w = (int)Math.Round(inner.Width * Math.Max(percent, 4) / 100.0);
            using (var b = new SolidBrush(fill))
            {
                g.SmoothingMode = SmoothingMode.None;
                g.FillRectangle(b, inner.X, inner.Y, Math.Max(1, w), inner.Height);
                g.SmoothingMode = SmoothingMode.AntiAlias;
            }
        }

        static void DrawPercent(Graphics g, int size, int percent, Color color, ChargeState state)
        {
            string text = percent >= 100 ? "100" : percent.ToString();
            float px = size * (text.Length >= 3 ? 0.56f : 0.78f);
            using (var f = Theme.NewFont(Theme.DisplayFont, px, FontStyle.Bold))
            using (var b = new SolidBrush(color))
            using (StringFormat sf = Centered())
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.DrawString(text, f, b, new RectangleF(0, size * 0.04f, size, size), sf);
            }
            if (state == ChargeState.Charging || state == ChargeState.Full)
                using (var p = new Pen(color, Math.Max(1f, size / 16f)))
                    g.DrawLine(p, size * 0.2f, size - p.Width / 2, size * 0.8f, size - p.Width / 2);
        }

        static void DrawDevice(Graphics g, int size, DeviceKind kind, int percent, Color fill, Color fg)
        {
            float bar = Math.Max(2f, (float)Math.Round(size / 8f));
            DrawGlyph(g, Theme.KindGlyph(kind), size - bar - 2, new RectangleF(0, 0, size, size - bar - 1), percent < 0 ? Color.FromArgb(0x80, fg) : fg);
            if (percent < 0) return;
            float y = size - bar;
            g.SmoothingMode = SmoothingMode.None;
            using (var track = new SolidBrush(Color.FromArgb(0x50, fg))) g.FillRectangle(track, 1, y, size - 2, bar);
            using (var b = new SolidBrush(fill)) g.FillRectangle(b, 1, y, Math.Max(1, (size - 2) * percent / 100f), bar);
            g.SmoothingMode = SmoothingMode.AntiAlias;
        }

        // GenericTypographic minus LineLimit, which drops a glyph whose line box is taller than the rectangle.
        public static StringFormat Centered()
        {
            var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            sf.FormatFlags = (sf.FormatFlags & ~StringFormatFlags.LineLimit) | StringFormatFlags.NoClip | StringFormatFlags.NoWrap;
            return sf;
        }

        public static void DrawGlyph(Graphics g, string glyph, float px, RectangleF r, Color color)
        {
            using (var f = Theme.NewFont(Theme.GlyphFont, px))
            using (var b = new SolidBrush(color))
            using (StringFormat sf = Centered())
                g.DrawString(glyph, f, b, r, sf);
        }

        // The empty space inside the battery outline at this size (cached), minus a one pixel gap.
        static readonly System.Collections.Generic.Dictionary<int, Rectangle> interiors = new System.Collections.Generic.Dictionary<int, Rectangle>();

        static Rectangle Interior(int size)
        {
            Rectangle r;
            if (interiors.TryGetValue(size, out r)) return r;
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    DrawGlyph(g, BatteryOutline, size, new RectangleF(0, 0, size, size), Color.White);
                }
                Func<int, int, bool> on = (x, y) => bmp.GetPixel(x, y).A >= 96;
                int top = -1, bottom = -1;
                for (int y = 0; y < size && top < 0; y++) for (int x = 0; x < size; x++) if (on(x, y)) { top = y; break; }
                for (int y = size - 1; y >= 0 && bottom < 0; y--) for (int x = 0; x < size; x++) if (on(x, y)) { bottom = y; break; }
                r = Rectangle.Empty;
                if (top >= 0 && bottom > top)
                {
                    int mid = (top + bottom) / 2, x0 = 0;
                    while (x0 < size && !on(x0, mid)) x0++;          // left stroke
                    while (x0 < size && on(x0, mid)) x0++;           // interior starts
                    int x1 = x0;
                    while (x1 < size && !on(x1, mid)) x1++;          // right stroke
                    int cx = (x0 + x1) / 2, y0 = top;
                    while (y0 < size && on(cx, y0)) y0++;
                    int y1 = bottom;
                    while (y1 > 0 && on(cx, y1)) y1--;
                    int gap = size >= 24 ? 2 : 1;
                    r = Rectangle.FromLTRB(x0 + gap, y0 + gap, x1 - gap, y1 + 1 - gap);
                }
            }
            interiors[size] = r;
            return r;
        }

        // Bitmap.GetHicon loses the alpha channel; build a 32-bit (straight alpha) icon from a DIB instead.
        public static Icon ToIcon(Bitmap bmp)
        {
            int w = bmp.Width, h0 = bmp.Height;
            var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -h0, biPlanes = 1, biBitCount = 32 };
            IntPtr bits;
            IntPtr color = CreateDIBSection(IntPtr.Zero, ref bi, 0, out bits, IntPtr.Zero, 0);
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h0), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[w * 4];
                for (int y = 0; y < h0; y++)
                {
                    Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                    Marshal.Copy(row, 0, bits + y * w * 4, row.Length);
                }
            }
            finally { bmp.UnlockBits(data); }
            IntPtr mask = CreateBitmap(w, h0, 1, 1, IntPtr.Zero);
            try
            {
                var info = new ICONINFO { fIcon = true, hbmColor = color, hbmMask = mask };
                IntPtr h = CreateIconIndirect(ref info);
                Icon icon = (Icon)Icon.FromHandle(h).Clone();
                DestroyIcon(h);
                return icon;
            }
            finally
            {
                DeleteObject(color);
                DeleteObject(mask);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ICONINFO { public bool fIcon; public int xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }

        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

        [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref ICONINFO info);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int w, int h, uint planes, uint bpp, IntPtr bits);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    }
}
