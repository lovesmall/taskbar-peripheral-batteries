using System;
using System.Drawing;

namespace TaskbarLogiBattery.Tests
{
    static class DeviceIconTests
    {
        const uint Outline = 0xFFFFFFFF, Fill = 0xFFFF0000;
        static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48 };
        static readonly DeviceIcon.Shape[] Shapes = { DeviceIcon.Shape.Mouse, DeviceIcon.Shape.Keyboard, DeviceIcon.Shape.Gamepad };

        public static void All()
        {
            Runner.Test("icon: mice, keyboards and gamepads have a silhouette, other kinds do not", () =>
            {
                Runner.Equal(DeviceIcon.Shape.Mouse, DeviceIcon.ShapeOf(DeviceKind.Mouse), "mouse");
                Runner.Equal(DeviceIcon.Shape.Mouse, DeviceIcon.ShapeOf(DeviceKind.Trackball), "trackball");
                Runner.Equal(DeviceIcon.Shape.Keyboard, DeviceIcon.ShapeOf(DeviceKind.Keyboard), "keyboard");
                Runner.Equal(DeviceIcon.Shape.Keyboard, DeviceIcon.ShapeOf(DeviceKind.Numpad), "numpad");
                Runner.Equal(DeviceIcon.Shape.Gamepad, DeviceIcon.ShapeOf(DeviceKind.Gamepad), "gamepad");
                Runner.Equal(DeviceIcon.Shape.Gamepad, DeviceIcon.ShapeOf(DeviceKind.Wheel), "wheel");
                foreach (DeviceKind kind in new[] { DeviceKind.Other, DeviceKind.Headset, DeviceKind.Presenter, DeviceKind.Webcam, DeviceKind.Speaker })
                    Runner.Equal(DeviceIcon.Shape.None, DeviceIcon.ShapeOf(kind), kind.ToString());
            });

            Runner.Test("icon: nothing is drawn without a silhouette or below 8 px", () =>
            {
                Runner.Equal(0, Count(DeviceIcon.Render(16, DeviceIcon.Shape.None, 50, Outline, Fill), p => p != 0), "no silhouette");
                Runner.Equal(0, Count(DeviceIcon.Render(4, DeviceIcon.Shape.Mouse, 50, Outline, Fill), p => p != 0), "4 px");
                Runner.Equal(0, DeviceIcon.Render(0, DeviceIcon.Shape.Mouse, 50, Outline, Fill).Length, "0 px");
            });

            Runner.Test("icon: an empty or unknown battery shows the outline only", () => Each((shape, size, name) =>
            {
                foreach (int percent in new[] { 0, -1, -50 })
                {
                    uint[] px = DeviceIcon.Render(size, shape, percent, Outline, Fill);
                    Runner.Equal(0, Count(px, IsFill), name + " fill at " + percent);
                    Runner.True(Count(px, IsOutline) > size, name + " outline at " + percent);
                }
            }));

            Runner.Test("icon: any charge above zero is visible", () => Each((shape, size, name) =>
            {
                Runner.True(Count(DeviceIcon.Render(size, shape, 1, Outline, Fill), p => IsFill(p) && p >> 24 == 255) >= 1, name);
            }));

            Runner.Test("icon: a full battery fills the whole silhouette, marks cut out", () => Each((shape, size, name) =>
            {
                uint[] full = DeviceIcon.Render(size, shape, 100, Outline, Fill), empty = DeviceIcon.Render(size, shape, 0, Outline, Fill);
                Runner.Equal(0, Count(full, IsOutline), name + " outline left");
                // The same pixels are covered either way: outline and marks when empty, fill when full.
                int marks = 0;
                for (int i = 0; i < full.Length; i++)
                    if (full[i] >> 24 < 64 && empty[i] >> 24 > 192) marks++;
                Runner.True(marks >= 2, name + " marks cut out of the fill (" + marks + ")");
                Runner.Equal(Count(full, IsFill), Count(DeviceIcon.Render(size, shape, 150, Outline, Fill), IsFill), name + " above 100");
            }));

            Runner.Test("icon: at half charge the lower half is filled, whatever the device", () => Each((shape, size, name) =>
            {
                uint[] px = DeviceIcon.Render(size, shape, 50, Outline, Fill);
                int edge = DeviceIcon.FillEdge(size, shape, 50);
                Runner.True(Math.Abs(edge - size / 2) <= Math.Max(1, size / 12), name + " edge near the middle: " + edge);
                int fillBelow = 0, fillAbove = 0, outlineBelow = 0, outlineAbove = 0;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        uint p = px[y * size + x];
                        if (IsFill(p)) { if (y >= edge) fillBelow++; else fillAbove++; }
                        if (IsOutline(p)) { if (y >= edge) outlineBelow++; else outlineAbove++; }
                    }
                Runner.True(fillBelow > size, name + " filled part");
                Runner.Equal(0, fillAbove, name + " fill above the edge");
                Runner.Equal(0, outlineBelow, name + " outline below the edge");
                Runner.True(outlineAbove > size / 2, name + " outline of the empty part");
            }));

            Runner.Test("icon: the fill never shrinks while the charge rises", () => Each((shape, size, name) =>
            {
                int before = 0;
                for (int percent = 0; percent <= 100; percent++)
                {
                    int area = Count(DeviceIcon.Render(size, shape, percent, Outline, Fill), IsFill);
                    Runner.True(area >= before, name + " at " + percent + "%: " + area + " < " + before);
                    before = area;
                }
                Runner.True(before > size * size / 4, name + " full area");
            }));

            Runner.Test("icon: where the fill starts, at 16 px", () =>
            {
                // Mouse: inside rows 1..14. Keyboard: 4..11. Gamepad: 4..12.
                Runner.Equal(16, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Mouse, 0), "mouse 0%");
                Runner.Equal(14, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Mouse, 1), "mouse 1%");
                Runner.Equal(8, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Mouse, 50), "mouse 50%");
                Runner.Equal(1, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Mouse, 99), "mouse 99%");
                Runner.Equal(0, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Mouse, 100), "mouse 100%");
                Runner.Equal(16, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Keyboard, 0), "keyboard 0%");
                Runner.Equal(11, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Keyboard, 1), "keyboard 1%");
                Runner.Equal(8, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Keyboard, 50), "keyboard 50%");
                Runner.Equal(4, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Keyboard, 99), "keyboard 99%");
                Runner.Equal(0, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Keyboard, 100), "keyboard 100%");
                Runner.Equal(16, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Gamepad, 0), "gamepad 0%");
                Runner.Equal(12, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Gamepad, 1), "gamepad 1%");
                Runner.Equal(9, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Gamepad, 50), "gamepad 50%");
                Runner.Equal(0, DeviceIcon.FillEdge(16, DeviceIcon.Shape.Gamepad, 100), "gamepad 100%");
            });

            Runner.Test("icon: the silhouettes are symmetric left to right", () => Each((shape, size, name) =>
            {
                uint[] px = DeviceIcon.Render(size, shape, -1, Outline, Fill);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size / 2; x++)
                    {
                        int a = (int)(px[y * size + x] >> 24), b = (int)(px[y * size + size - 1 - x] >> 24);
                        Runner.True(Math.Abs(a - b) <= 8, name + " at " + x + "," + y + ": " + a + " vs " + b);
                    }
            }));

            Runner.Test("icon: a dimmed outline stays dimmed", () => Each((shape, size, name) =>
            {
                uint[] px = DeviceIcon.Render(size, shape, -1, 0x80FFFFFF, Fill);
                Runner.Equal(0, Count(px, p => p >> 24 > 0x80), name);
                Runner.True(Count(px, p => p >> 24 >= 0x40) > size, name + " visible part");
            }));

            Runner.Test("icon: the bitmap holds the rendered pixels", () =>
            {
                Color fill = Color.FromArgb(0xD1, 0x34, 0x38), outline = Color.FromArgb(0x1C, 0x1C, 0x1C);
                uint[] px = DeviceIcon.Render(24, DeviceIcon.Shape.Gamepad, 40, (uint)outline.ToArgb(), (uint)fill.ToArgb());
                using (Bitmap bmp = DeviceIcon.Draw(24, DeviceIcon.Shape.Gamepad, 40, outline, fill))
                {
                    Runner.Equal(24, bmp.Width, "width");
                    Runner.Equal(24, bmp.Height, "height");
                    for (int y = 0; y < 24; y++)
                        for (int x = 0; x < 24; x++)
                            Runner.Equal(px[y * 24 + x], (uint)bmp.GetPixel(x, y).ToArgb(), "pixel " + x + "," + y);
                }
            });
        }

        static void Each(Action<DeviceIcon.Shape, int, string> body)
        {
            foreach (DeviceIcon.Shape shape in Shapes)
                foreach (int size in Sizes) body(shape, size, shape + " " + size + " px");
        }

        static bool IsFill(uint p) { return p >> 24 != 0 && (p & 0xFFFFFF) == (Fill & 0xFFFFFF); }
        static bool IsOutline(uint p) { return p >> 24 != 0 && (p & 0xFFFFFF) == (Outline & 0xFFFFFF); }

        static int Count(uint[] pixels, Func<uint, bool> match)
        {
            int n = 0;
            foreach (uint p in pixels) if (match(p)) n++;
            return n;
        }
    }
}
