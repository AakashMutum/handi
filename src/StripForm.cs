using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Handi
{
    // The strip itself. It never takes focus.
    internal sealed class StripForm : Form
    {
        public event Action<RecentFile> Picked;

        private List<RecentFile> files = new List<RecentFile>();
        private float scale = 1f;
        private bool horizontal;
        private int hot = -1, pressed = -1;
        private bool dark;
        private Font nameFont, ageFont;

        public StripForm()
        {
            Text = "handi";
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW;
                return p;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE) { m.Result = new IntPtr(3); return; }
            base.WndProc(ref m);
        }

        public bool Busy { get; set; }

        public void SetFiles(List<RecentFile> list)
        {
            List<RecentFile> old = files;
            files = list;
            hot = pressed = -1;
            foreach (RecentFile f in old)
                if (f.Picture != null && !list.Contains(f)) f.Picture.Dispose();
            Invalidate();
        }

        public int PictureSize(float forScale) { return (int)Math.Round(32 * forScale); }

        private int Dip(double v) { return (int)Math.Round(v * scale); }

        // Puts the strip beside the dialog. Returns false when there is no free room for it.
        public bool PlaceBeside(RECT dialog, Rectangle area, float newScale)
        {
            if (files.Count == 0) return false;
            if (nameFont == null || Math.Abs(newScale - scale) > 0.001f)
            {
                scale = newScale;
                if (nameFont != null) { nameFont.Dispose(); ageFont.Dispose(); }
                nameFont = new Font("Segoe UI", 12 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
                ageFont = new Font("Segoe UI", 11 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            }
            int gap = Dip(8), pad = Dip(4), cell = Dip(48), n = files.Count;
            int w = Dip(208), h = pad * 2 + cell * n;
            Rectangle r;
            bool flat = false;
            int y = Math.Max(area.Top, Math.Min(dialog.Top, area.Bottom - h));
            if (dialog.Right + gap + w <= area.Right && dialog.Right >= area.Left) r = new Rectangle(dialog.Right + gap, y, w, h);
            else if (dialog.Left - gap - w >= area.Left && dialog.Left <= area.Right) r = new Rectangle(dialog.Left - gap - w, y, w, h);
            else
            {
                flat = true;
                int fh = pad * 2 + cell;
                int fw = Math.Min(area.Width, pad * 2 + n * Dip(176));
                int x = Math.Max(area.Left, Math.Min(dialog.Left, area.Right - fw));
                if (dialog.Bottom + gap + fh <= area.Bottom) r = new Rectangle(x, dialog.Bottom + gap, fw, fh);
                else if (dialog.Top - gap - fh >= area.Top) r = new Rectangle(x, dialog.Top - gap - fh, fw, fh);
                else return false;
            }
            if (flat != horizontal) { horizontal = flat; Invalidate(); }
            if (Bounds != r)
                Native.SetWindowPos(Handle, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, Native.SWP_NOACTIVATE | 0x0004);
            return true;
        }

        public void ApplyTheme()
        {
            object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            dark = v is int && (int)v == 0;
            BackColor = dark ? Color.FromArgb(43, 43, 43) : Color.FromArgb(249, 249, 249);
            int round = 2;
            Native.DwmSetWindowAttribute(Handle, 33, ref round, 4);
            Color c = dark ? Color.FromArgb(70, 70, 70) : Color.FromArgb(208, 208, 208);
            int border = c.R | c.G << 8 | c.B << 16;
            Native.DwmSetWindowAttribute(Handle, 34, ref border, 4);
            Invalidate();
        }

        private Rectangle Cell(int i)
        {
            int pad = Dip(4), n = files.Count;
            if (horizontal)
            {
                int inner = ClientSize.Width - pad * 2;
                int x0 = pad + inner * i / n, x1 = pad + inner * (i + 1) / n;
                return new Rectangle(x0, pad, x1 - x0, ClientSize.Height - pad * 2);
            }
            return new Rectangle(pad, pad + Dip(48) * i, ClientSize.Width - pad * 2, Dip(48));
        }

        private int HitTest(Point p)
        {
            for (int i = 0; i < files.Count; i++) if (Cell(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (nameFont == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color text = dark ? Color.White : Color.FromArgb(26, 26, 26);
            Color soft = dark ? Color.FromArgb(180, 180, 180) : Color.FromArgb(96, 96, 96);
            DateTime now = DateTime.UtcNow;
            for (int i = 0; i < files.Count; i++)
            {
                RecentFile f = files[i];
                Rectangle c = Cell(i);
                Color back = BackColor;
                if (i == hot || i == pressed)
                {
                    bool down = i == pressed && i == hot;
                    back = dark ? (down ? Color.FromArgb(54, 54, 54) : Color.FromArgb(61, 61, 61))
                                : (down ? Color.FromArgb(243, 243, 243) : Color.FromArgb(236, 236, 236));
                    using (GraphicsPath p = Round(c, Dip(4)))
                    using (SolidBrush b = new SolidBrush(back)) g.FillPath(b, p);
                }
                int pic = PictureSize(scale);
                Rectangle box = new Rectangle(c.X + Dip(8), c.Y + (c.Height - pic) / 2, pic, pic);
                if (f.Picture != null) g.DrawImage(f.Picture, box);
                int x = box.Right + Dip(10);
                int width = c.Right - Dip(6) - x;
                int nh = nameFont.Height, ah = ageFont.Height;
                int y = c.Y + (c.Height - nh - ah) / 2;
                const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g, f.Name, nameFont, new Rectangle(x, y, width, nh), text, back, flags);
                TextRenderer.DrawText(g, f.Age(now), ageFont, new Rectangle(x, y + nh, width, ah), soft, back, flags);
            }
        }

        private static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = HitTest(e.Location);
            if (i != hot) { hot = i; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hot != -1) { hot = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            pressed = hot = HitTest(e.Location);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int i = pressed;
            pressed = -1;
            Invalidate();
            if (i < 0 || i >= files.Count || Busy || HitTest(e.Location) != i) return;
            if (Picked != null) Picked(files[i]);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (RecentFile f in files) if (f.Picture != null) f.Picture.Dispose();
                files = new List<RecentFile>(); // The loader may still be reading the old list.
                if (nameFont != null) { nameFont.Dispose(); ageFont.Dispose(); }
            }
            base.Dispose(disposing);
        }
    }
}
