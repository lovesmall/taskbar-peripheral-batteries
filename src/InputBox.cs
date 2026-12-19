using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TaskbarLogiBattery
{
    // A small Windows 11 style dialog asking for one line of text (used to rename a device).
    class InputBox : Form
    {
        readonly TextBox box = new TextBox();
        readonly string message;
        readonly FluentButton ok, cancel;

        InputBox(string title, string message, string value)
        {
            this.message = message;
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.NewFont(Theme.TextFont, 14 * DpiScale);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            ClientSize = new Size(S(400), S(170));
            Icon = Icons.Notification(32, DeviceKind.Other, false);

            box.Text = value;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Theme.Light ? Color.White : Color.FromArgb(0x2D, 0x2D, 0x2D);
            box.ForeColor = Theme.Text;
            box.Font = Font;
            box.SetBounds(S(24), S(64), ClientSize.Width - S(48), S(30));
            Controls.Add(box);

            ok = new FluentButton(L.T("Save", "Kaydet", "保存"), true) { DialogResult = DialogResult.OK };
            cancel = new FluentButton(L.T("Cancel", "İptal", "取消"), false) { DialogResult = DialogResult.Cancel };
            int bw = (ClientSize.Width - S(24) * 2 - S(8)) / 2;
            ok.SetBounds(S(24), ClientSize.Height - S(56), bw, S(34));
            cancel.SetBounds(S(24) + bw + S(8), ClientSize.Height - S(56), bw, S(34));
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        static float DpiScale
        {
            get { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }
        }

        int S(int v) { return (int)Math.Round(v * DpiScale); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = Theme.Light ? 0 : 1;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);          // DWMWA_USE_IMMERSIVE_DARK_MODE
            int mica = 2;
            DwmSetWindowAttribute(Handle, 38, ref mica, 4);          // DWMWA_SYSTEMBACKDROP_TYPE (title bar only)
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            box.Focus();
            box.SelectAll();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            TextRenderer.DrawText(e.Graphics, message, Font, new Rectangle(S(24), S(20), ClientSize.Width - S(48), S(36)),
                Theme.SecondaryText, TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            using (var pen = new Pen(Theme.Divider))
                e.Graphics.DrawLine(pen, 0, ClientSize.Height - S(76), ClientSize.Width, ClientSize.Height - S(76));
        }

        // Returns null when cancelled.
        public static string Ask(string title, string message, string value)
        {
            using (var f = new InputBox(title, message, value))
                return f.ShowDialog() == DialogResult.OK ? f.box.Text : null;
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        // Accent (primary) or neutral button with rounded corners.
        class FluentButton : Button
        {
            readonly bool primary;
            bool hot, down;

            public FluentButton(string text, bool primary)
            {
                Text = text;
                this.primary = primary;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                FlatStyle = FlatStyle.Flat;
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hot = down = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Parent.BackColor);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color accent = Theme.Light ? Color.FromArgb(0x00, 0x5F, 0xB8) : Theme.Accent;
                Color back = primary ? accent : Theme.Light ? Color.FromArgb(0xFB, 0xFB, 0xFB) : Color.FromArgb(0x37, 0x37, 0x37);
                if (hot) back = ControlPaint.Light(back, primary ? 0.1f : 0.05f);
                if (down) back = ControlPaint.Dark(back, 0.05f);
                Color text = primary ? (Theme.Light ? Color.White : Color.Black) : Theme.Text;
                var r = new Rectangle(0, 0, Width - 1, Height - 1);
                int d = 8;
                using (var p = new GraphicsPath())
                {
                    p.AddArc(r.X, r.Y, d, d, 180, 90);
                    p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                    p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                    p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                    p.CloseFigure();
                    using (var b = new SolidBrush(back)) g.FillPath(b, p);
                    if (!primary) using (var pen = new Pen(Theme.Light ? Color.FromArgb(0xE5, 0xE5, 0xE5) : Color.FromArgb(0x45, 0x45, 0x45))) g.DrawPath(pen, p);
                }
                TextRenderer.DrawText(g, Text, Font, r, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                if (Focused && ShowFocusCues)
                    using (var pen = new Pen(Theme.Text) { DashStyle = DashStyle.Dot }) g.DrawRectangle(pen, 2, 2, Width - 5, Height - 5);
            }
        }
    }
}
