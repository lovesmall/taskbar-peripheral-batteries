using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TaskbarLogiBattery
{
    // The "Device" tray style for mice, keyboards and gamepads: the device's outline, filled with the charge.
    // A mouse fills from the bottom up, a keyboard and a gamepad from left to right. Small marks (wheel, keys,
    // sticks) show in the empty part and are cut out of the filled part, so a full icon still reads as its
    // device. The pixels are computed here, without GDI+: every size is drawn for its own pixel grid and the
    // result is the same on every machine.
    static class DeviceIcon
    {
        public enum Shape { None, Mouse, Keyboard, Gamepad }

        const int Samples = 6;   // per pixel and axis; 36 coverage steps

        // Same grouping as Theme.KindGlyph. Kinds without a silhouette keep the glyph and bar.
        public static Shape ShapeOf(DeviceKind kind)
        {
            switch (kind)
            {
                case DeviceKind.Mouse: case DeviceKind.Trackball: return Shape.Mouse;
                case DeviceKind.Keyboard: case DeviceKind.Numpad: return Shape.Keyboard;
                case DeviceKind.Gamepad: case DeviceKind.Wheel: return Shape.Gamepad;
                default: return Shape.None;
            }
        }

        public static Bitmap Draw(int size, Shape shape, int percent, Color outline, Color fill)
        {
            uint[] pixels = Render(size, shape, percent, (uint)outline.ToArgb(), (uint)fill.ToArgb());
            var copy = new int[pixels.Length];
            Buffer.BlockCopy(pixels, 0, copy, 0, pixels.Length * 4);
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < size; y++) Marshal.Copy(copy, y * size, data.Scan0 + y * data.Stride, size);
            }
            finally { bmp.UnlockBits(data); }
            return bmp;
        }

        // size x size straight-alpha ARGB pixels, row by row. percent < 0: charge unknown, outline and marks only.
        public static uint[] Render(int size, Shape shape, int percent, uint outline, uint fill)
        {
            var pixels = new uint[Math.Max(size, 0) * Math.Max(size, 0)];
            Geometry g = Geometry.For(shape, size);
            if (g == null) return pixels;
            int edge = FillEdge(g, size, percent);
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    int inOutline = 0, inFill = 0;
                    for (int sy = 0; sy < Samples; sy++)
                        for (int sx = 0; sx < Samples; sx++)
                        {
                            float x = px + (sx + 0.5f) / Samples, y = py + (sy + 0.5f) / Samples;
                            if (!g.Inside(x, y, 0)) continue;
                            bool mark = g.Mark(x, y);
                            bool filled = percent >= 0 && (g.Vertical ? y >= edge : x < edge);
                            if (filled) { if (!mark) inFill++; }
                            else if (mark || !g.Inside(x, y, g.Stroke)) inOutline++;
                        }
                    pixels[py * size + px] = Blend(outline, inOutline, fill, inFill);
                }
            return pixels;
        }

        // The pixel line between the filled and the empty part: rows from it down (mouse) or columns left of it
        // (keyboard, gamepad) are filled. Any charge above zero shows at least one pixel inside the outline.
        public static int FillEdge(int size, Shape shape, int percent)
        {
            Geometry g = Geometry.For(shape, size);
            return g == null ? 0 : FillEdge(g, size, percent);
        }

        static int FillEdge(Geometry g, int size, int percent)
        {
            if (percent <= 0) return g.Vertical ? size : 0;
            if (percent >= 100) return g.Vertical ? 0 : size;
            float span = (g.Hi - g.Lo) * percent / 100f;
            if (g.Vertical) return Math.Min(Round(g.Hi - span), (int)Math.Floor(g.Hi) - 1);
            return Math.Max(Round(g.Lo + span), (int)Math.Ceiling(g.Lo) + 1);
        }

        static uint Blend(uint a, int na, uint b, int nb)
        {
            long wa = (long)na * (a >> 24), wb = (long)nb * (b >> 24), w = wa + wb;
            if (w == 0) return 0;
            int total = Samples * Samples;
            uint alpha = (uint)((w + total / 2) / total);
            if (alpha == 0) return 0;
            uint red = (uint)((wa * ((a >> 16) & 255) + wb * ((b >> 16) & 255) + w / 2) / w);
            uint green = (uint)((wa * ((a >> 8) & 255) + wb * ((b >> 8) & 255) + w / 2) / w);
            uint blue = (uint)((wa * (a & 255) + wb * (b & 255) + w / 2) / w);
            return (alpha << 24) | (red << 16) | (green << 8) | blue;
        }

        static int Round(float v) { return (int)Math.Floor(v + 0.5f); }

        // A silhouette on the pixel grid of one icon size. Designed on a 16 px grid; the long straight edges
        // are snapped to whole pixels so they stay sharp at 16, 20, 24 and 32 px.
        abstract class Geometry
        {
            public float Stroke;       // outline thickness
            public bool Vertical;      // fills bottom-up; otherwise left to right
            public float Lo, Hi;       // the inside of the outline along the fill direction

            public abstract bool Inside(float x, float y, float inset);
            public abstract bool Mark(float x, float y);

            public static Geometry For(Shape shape, int size)
            {
                if (size < 8) return null;
                switch (shape)
                {
                    case Shape.Mouse: return new MouseGeometry(size);
                    case Shape.Keyboard: return new KeyboardGeometry(size);
                    case Shape.Gamepad: return new GamepadGeometry(size);
                    default: return null;
                }
            }

            // 1 px below 24 px icons, then in half pixel steps (1.5 at 24, 2 at 32).
            protected static float StrokeFor(int size)
            {
                return Math.Max(1f, (float)Math.Floor(size / 16f * 2 + 0.25f) / 2f);
            }

            // Half of the short side of the mouse and the keyboard: 10 of 16 px, kept whole.
            protected static int ShortHalf(int size) { return (int)Math.Floor(size * 5 / 16f + 0.25f); }

            protected static bool InRoundedBox(float dx, float dy, float halfW, float halfH, float radius)
            {
                if (halfW <= 0 || halfH <= 0) return false;
                radius = Math.Max(0, Math.Min(radius, Math.Min(halfW, halfH)));
                float qx = Math.Abs(dx) - (halfW - radius), qy = Math.Abs(dy) - (halfH - radius);
                if (qx <= 0 || qy <= 0) return qx <= radius && qy <= radius;
                return qx * qx + qy * qy <= radius * radius;
            }
        }

        // Seen from above, like a PRO X SUPERLIGHT: the front (top) is a flatter arc than the round back.
        sealed class MouseGeometry : Geometry
        {
            const float FrontDepth = 0.72f;   // depth of the front arc, relative to half the width

            readonly float cx, top, bottom, halfW, front;
            readonly float wheelHalf, wheelTop, wheelBottom;

            public MouseGeometry(int size)
            {
                float k = size / 16f;
                Stroke = StrokeFor(size);
                Vertical = true;
                cx = size / 2;
                halfW = ShortHalf(size);
                top = 0;
                bottom = size;
                front = halfW * FrontDepth;
                Lo = top + Stroke;
                Hi = bottom - Stroke;
                wheelHalf = Math.Max(1, (int)Math.Floor(k + 0.25f));
                wheelTop = Round(3 * k);
                wheelBottom = wheelTop + Round(3 * k);
            }

            public override bool Inside(float x, float y, float inset)
            {
                float hw = halfW - inset, dx = Math.Abs(x - cx);
                if (hw <= 0 || dx > hw || y < top + inset || y > bottom - inset) return false;
                float frontEnd = top + front, backStart = bottom - halfW;
                if (y < frontEnd)
                {
                    float depth = front - inset, nx = dx / hw, ny = (frontEnd - y) / depth;
                    return depth > 0 && nx * nx + ny * ny <= 1;
                }
                if (y > backStart)
                {
                    float dy = y - backStart;
                    return dx * dx + dy * dy <= hw * hw;
                }
                return true;
            }

            // The scroll wheel: a short upright bar with round ends.
            public override bool Mark(float x, float y)
            {
                float dx = Math.Abs(x - cx);
                if (dx > wheelHalf || y < wheelTop || y > wheelBottom) return false;
                float dy = y < wheelTop + wheelHalf ? wheelTop + wheelHalf - y : y > wheelBottom - wheelHalf ? y - (wheelBottom - wheelHalf) : 0;
                return dx * dx + dy * dy <= wheelHalf * wheelHalf;
            }
        }

        sealed class KeyboardGeometry : Geometry
        {
            readonly float cx, cy, halfW, halfH, radius;
            readonly int key, keysTop, spaceTop, spaceLeft, size;
            readonly int[] keyLeft = new int[4];

            public KeyboardGeometry(int size)
            {
                float k = size / 16f;
                this.size = size;
                Stroke = StrokeFor(size);
                Vertical = false;
                cx = size / 2f;
                cy = size / 2;
                halfW = size / 2f;
                halfH = ShortHalf(size);
                radius = 2.5f * k;
                Lo = Stroke;
                Hi = size - Stroke;

                // Two rows spread evenly over the inside: four keys, then the space bar.
                key = Math.Max(1, Round(k));
                float insideTop = cy - halfH + Stroke, insideBottom = cy + halfH - Stroke;
                float gap = (insideBottom - insideTop - 2 * key) / 3f;
                keysTop = Round(insideTop + gap);
                spaceTop = Round(insideBottom - gap - key);
                keyLeft[0] = Round(cx - 4.5f * k - key / 2f);
                keyLeft[1] = Round(cx - 1.5f * k - key / 2f);
                keyLeft[2] = size - keyLeft[1] - key;
                keyLeft[3] = size - keyLeft[0] - key;
                spaceLeft = Round(cx - 3 * k);
            }

            public override bool Inside(float x, float y, float inset)
            {
                return InRoundedBox(x - cx, y - cy, halfW - inset, halfH - inset, radius - inset);
            }

            public override bool Mark(float x, float y)
            {
                if (y >= spaceTop && y < spaceTop + key) return x >= spaceLeft && x < size - spaceLeft;
                if (y < keysTop || y >= keysTop + key) return false;
                foreach (int left in keyLeft) if (x >= left && x < left + key) return true;
                return false;
            }
        }

        // A body with two grips; the sticks are the marks.
        sealed class GamepadGeometry : Geometry
        {
            readonly float cx, top, k;
            readonly int size, stick, stickLeft, stickTop;

            public GamepadGeometry(int size)
            {
                k = size / 16f;
                this.size = size;
                Stroke = StrokeFor(size);
                Vertical = false;
                cx = size / 2f;
                top = Round(3 * k);
                Lo = cx - 7.8f * k + Stroke;
                Hi = cx + 7.8f * k - Stroke;
                stick = Math.Max(2, Round(2 * k));
                stickLeft = Round(cx - 3 * k - stick / 2f);
                stickTop = Round(top + 4 * k - stick / 2f);
            }

            public override bool Inside(float x, float y, float inset)
            {
                float ax = Math.Abs(x - cx), dy = y - top;
                if (InRoundedBox(ax, dy - 3.8f * k, 6.7f * k - inset, 3.8f * k - inset, 3.3f * k - inset)) return true;
                // Grip: a thick line from the shoulder down and outwards.
                float radius = 2.2f * k - inset;
                if (radius <= 0) return false;
                float x0 = 4.6f * k, y0 = 4.6f * k, x1 = 5.6f * k, y1 = 8.8f * k;
                float vx = x1 - x0, vy = y1 - y0, wx = ax - x0, wy = dy - y0;
                float t = Math.Max(0, Math.Min(1, (wx * vx + wy * vy) / (vx * vx + vy * vy)));
                float ex = wx - t * vx, ey = wy - t * vy;
                return ex * ex + ey * ey <= radius * radius;
            }

            // Two dots in whole-pixel boxes, slightly squared off so that a 2 px dot is not a blur.
            public override bool Mark(float x, float y)
            {
                float mx = x < cx ? x : size - x;   // the right stick mirrors the left one
                float ex = mx - stickLeft - stick / 2f, ey = y - stickTop - stick / 2f, reach = stick * 0.575f;
                return Math.Abs(ex) <= stick / 2f && Math.Abs(ey) <= stick / 2f && ex * ex + ey * ey <= reach * reach;
            }
        }
    }
}
