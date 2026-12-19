using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace TaskbarLogiBattery.Tests
{
    // "Tests.exe --iconsheet out.png": every device icon at every tray size and a range of charges, on a dark and
    // a light taskbar colour, each drawn at its real size and magnified. For looking at, and for docs.
    static class IconSheet
    {
        public static void Tool(string[] arguments)
        {
            Save(arguments.Length > 0 ? arguments[0] : "icons.png");
        }

        static readonly int[] Sizes = { 16, 20, 24, 32 };
        static readonly int[] Charges = { 100, 75, 50, 25, 15, 3, -1 };
        static readonly DeviceIcon.Shape[] Shapes = { DeviceIcon.Shape.Mouse, DeviceIcon.Shape.Keyboard, DeviceIcon.Shape.Gamepad };
        const int Zoom = 4, Pad = 12;

        public static void Save(string path)
        {
            int cell = 32 * Zoom + Pad, real = 32 + Pad;
            int rowH = cell, blockW = Charges.Length * cell + Pad, blockH = Shapes.Length * Sizes.Length * rowH + Pad;
            using (var sheet = new Bitmap(blockW * 2 + real * 2, blockH, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(sheet))
                {
                    for (int theme = 0; theme < 2; theme++)
                    {
                        bool light = theme == 1;
                        Color back = light ? Color.FromArgb(0xF3, 0xF3, 0xF3) : Color.FromArgb(0x1D, 0x2A, 0x2C);
                        Color fg = light ? Color.FromArgb(0x1C, 0x1C, 0x1C) : Color.White;
                        Color low = light ? Color.FromArgb(0xD1, 0x34, 0x38) : Color.FromArgb(0xFF, 0x6B, 0x6B);
                        int left = theme * (blockW + real);
                        using (var b = new SolidBrush(back)) g.FillRectangle(b, left, 0, blockW + real, blockH);
                        int row = 0;
                        foreach (DeviceIcon.Shape shape in Shapes)
                            foreach (int size in Sizes)
                            {
                                for (int c = 0; c < Charges.Length; c++)
                                {
                                    int pct = Charges[c];
                                    Color outline = pct < 0 ? Color.FromArgb(0x80, fg) : fg;
                                    using (Bitmap icon = DeviceIcon.Draw(size, shape, pct, outline, pct >= 0 && pct <= 20 ? low : fg))
                                    {
                                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                                        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                                        g.DrawImage(icon, new Rectangle(left + real + Pad + c * cell, Pad + row * rowH, size * Zoom, size * Zoom));
                                        if (c == 2) g.DrawImage(icon, new Rectangle(left + Pad, Pad + row * rowH, size, size));
                                    }
                                }
                                row++;
                            }
                    }
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }
    }
}
