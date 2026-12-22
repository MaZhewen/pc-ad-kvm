using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PcKvm
{
    sealed class DeviceDiagram : Control
    {
        public static TableLayoutPanel Sidebar(DeviceDiagram diagram, Label summary, Label instructions)
        {
            TableLayoutPanel sidebar = DesktopStyle.Stack(4, 1);
            sidebar.BackColor = DesktopStyle.Paper;
            sidebar.Padding = new Padding(20, 22, 20, 34);
            Label brand = DesktopStyle.Title("PC-KVM", 12);
            brand.ForeColor = DesktopStyle.Accent;
            brand.Margin = new Padding(4, 0, 0, 0);
            sidebar.Controls.Add(brand, 0, 0);
            sidebar.Controls.Add(diagram, 0, 1);
            summary.Anchor = AnchorStyles.None;
            summary.TextAlign = ContentAlignment.MiddleCenter;
            instructions.Dock = DockStyle.Fill;
            instructions.TextAlign = ContentAlignment.TopCenter;
            instructions.Margin = new Padding(2, 2, 2, 0);
            sidebar.Controls.Add(summary, 0, 2);
            sidebar.Controls.Add(instructions, 0, 3);
            return sidebar;
        }

        bool _left, _ready, _android;

        public DeviceDiagram()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = DesktopStyle.Paper;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            AccessibleRole = AccessibleRole.Graphic;
        }

        public void SetState(bool left, bool ready, bool android)
        {
            if (AccessibleName != null && _left == left && _ready == ready && _android == android) return;
            _left = left;
            _ready = ready;
            _android = android;
            AccessibleName = "Android 位于电脑" + (left ? "左侧" : "右侧");
            Invalidate();
        }

        static void Fill(Graphics g, Color color, float x, float y, float w, float h, float radius)
        {
            using (GraphicsPath path = DesktopStyle.Rounded(new RectangleF(x, y, w, h), radius))
            using (Brush brush = new SolidBrush(color)) g.FillPath(brush, path);
        }

        static void ScreenArt(Graphics g, RectangleF screen, bool android, bool active)
        {
            GraphicsState state = g.Save();
            using (GraphicsPath clip = DesktopStyle.Rounded(screen, android ? 8 : 5)) g.SetClip(clip);
            g.TranslateTransform(screen.X, screen.Y);
            g.ScaleTransform(screen.Width / 100, screen.Height / 100);
            Color light = android ? Color.FromArgb(255, 215, 176) : Color.FromArgb(171, 224, 255);
            Color dark = android ? Color.FromArgb(244, 93, 139) : Color.FromArgb(92, 54, 229);
            using (Brush sky = new LinearGradientBrush(new Rectangle(0, 0, 100, 100), light, dark, 64f))
                g.FillRectangle(sky, 0, 0, 100, 100);
            using (Brush wave = new LinearGradientBrush(new Rectangle(0, 0, 100, 100),
                android ? Color.FromArgb(255, 176, 110) : Color.FromArgb(146, 91, 255),
                android ? Color.FromArgb(205, 64, 131) : Color.FromArgb(46, 35, 180), 90f))
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddBezier(-5, 88, 42, 83, 47, 1, 107, 10);
                path.AddLine(107, 10, 107, 105);
                path.AddLine(107, 105, -5, 105);
                g.FillPath(wave, path);
            }
            using (Brush glow = new LinearGradientBrush(new Rectangle(0, 0, 100, 100),
                Color.FromArgb(180, 255, 231, 255), Color.FromArgb(0, 255, 255, 255), 76f))
                g.FillEllipse(glow, 15, 54, 132, 95);
            if (!active)
                using (Brush veil = new SolidBrush(Color.FromArgb(80, 244, 241, 255))) g.FillRectangle(veil, 0, 0, 100, 100);
            g.Restore(state);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            float scale = Math.Min(Width / 272f, Height / 220f);
            if (scale <= 0) return;
            g.TranslateTransform((Width - 272 * scale) / 2, (Height - 220 * scale) / 2);
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Brush dot = new SolidBrush(Color.FromArgb(211, 208, 242)))
                for (int y = 18; y < 210; y += 16)
                    for (int x = 8; x < 270; x += 16) g.FillEllipse(dot, x, y, 2, 2);

            int pc = _left ? 102 : 7, phone = _left ? 7 : 207;
            Color casing = Color.FromArgb(38, 36, 70);
            using (Brush shadow = new SolidBrush(Color.FromArgb(21, 71, 55, 156)))
            {
                g.FillEllipse(shadow, pc + 8, 166, 148, 10);
                g.FillEllipse(shadow, phone - 4, 166, 66, 8);
            }
            Fill(g, Color.FromArgb(161, 159, 194), pc + 71, 139, 21, 30, 2);
            Fill(g, Color.FromArgb(122, 121, 159), pc + 49, 165, 65, 5, 2);
            Fill(g, casing, pc, 49, 163, 101, 10);
            ScreenArt(g, new RectangleF(pc + 5, 54, 153, 91), false, !_android);
            Fill(g, casing, phone, 60, 58, 110, 11);
            ScreenArt(g, new RectangleF(phone + 3, 63, 52, 104), true, _android);
            Fill(g, casing, phone + 22, 65, 14, 4, 2);
            Fill(g, Color.White, phone + 19, 162, 20, 2, 1);

            int mid = _left ? 83 : 188;
            using (Pen wire = new Pen(_ready ? DesktopStyle.Accent : Color.FromArgb(149, 141, 203), 2))
            {
                if (!_ready) wire.DashStyle = DashStyle.Dot;
                g.DrawLine(wire, mid - 18, 108, mid + 19, 108);
            }
            if (_ready)
            {
                Fill(g, Color.White, mid - 10, 98, 20, 20, 10);
                using (Pen check = new Pen(Color.FromArgb(16, 152, 111), 2))
                    g.DrawLines(check, new Point[] { new Point(mid - 5, 108), new Point(mid - 1, 112), new Point(mid + 5, 104) });
            }

            g.TranslateTransform(_android ? phone + 17 : pc + 74, _android ? 102 : 87);
            Point[] cursor = { new Point(0, 0), new Point(6, 26), new Point(12, 18), new Point(19, 28),
                new Point(24, 24), new Point(16, 15), new Point(26, 13) };
            using (Pen outline = new Pen(casing, 2) { LineJoin = LineJoin.Round })
            {
                g.FillPolygon(Brushes.White, cursor);
                g.DrawPolygon(outline, cursor);
            }
        }
    }
}
