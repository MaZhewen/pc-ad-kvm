using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PcKvm
{
    static class DesktopStyle
    {
        public static readonly Color Ink = Color.FromArgb(29, 28, 49);
        public static readonly Color Secondary = Color.FromArgb(99, 101, 125);
        public static readonly Color Accent = Color.FromArgb(95, 69, 228);
        public static readonly Color Mist = Color.FromArgb(242, 241, 250);
        public static readonly Color Line = Color.FromArgb(222, 221, 235);
        public static readonly Color Paper = Color.FromArgb(239, 238, 253);

        public static TableLayoutPanel Window(Form form)
        {
            form.StartPosition = FormStartPosition.CenterScreen;
            form.AutoScaleMode = AutoScaleMode.Font;
            form.Font = new Font("Microsoft YaHei UI", 10F);
            form.BackColor = Color.White;
            form.ForeColor = Ink;
            form.MinimumSize = new Size(570, 410);
            Rectangle screen = Screen.FromPoint(Cursor.Position).WorkingArea;
            form.ClientSize = new Size(Math.Min(screen.Width - 32, 774), Math.Min(screen.Height - 56, 492));
            TableLayoutPanel columns = Grid(1, 2);
            columns.AutoSize = false;
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            columns.RowStyles[0].SizeType = SizeType.Percent;
            columns.RowStyles[0].Height = 100;
            form.Controls.Add(columns);
            return columns;
        }

        public static TableLayoutPanel Grid(int rows, int columns)
        {
            TableLayoutPanel grid = new TableLayoutPanel { Dock = DockStyle.Fill,
                RowCount = rows, ColumnCount = columns, Margin = Padding.Empty,
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            if (columns == 1) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < rows; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return grid;
        }

        public static TableLayoutPanel Stack(int rows, int flexibleRow)
        {
            TableLayoutPanel grid = Grid(rows, 1);
            grid.AutoSize = false;
            grid.RowStyles[flexibleRow] = new RowStyle(SizeType.Percent, 100);
            grid.Padding = new Padding(30, 24, 30, 26);
            return grid;
        }

        public static Label Caption(string text, bool muted = false)
        {
            return new Label { Text = text, AutoSize = true, UseMnemonic = false,
                ForeColor = muted ? Secondary : Ink, Margin = new Padding(0, 0, 0, 7) };
        }

        public static Label Title(string text, float size)
        {
            Label label = Caption(text);
            label.Font = new Font("Microsoft YaHei UI", size, FontStyle.Bold);
            return label;
        }

        public static Panel Scroll(string name, Control content)
        {
            Panel viewport = new Panel { Name = name, Dock = DockStyle.Fill, Margin = Padding.Empty, AutoScroll = true };
            content.Dock = DockStyle.Top;
            viewport.Controls.Add(content);
            return viewport;
        }

        public static Panel Field(Control input, string name)
        {
            Surface field = new Surface { Dock = DockStyle.Top, Height = 42, Margin = new Padding(0, 0, 0, 1) };
            input.AccessibleName = name;
            input.Dock = DockStyle.Top;
            input.Margin = Padding.Empty;
            TextBox box = input as TextBox;
            if (box != null) box.BorderStyle = BorderStyle.None;
            ComboBox list = input as ComboBox;
            if (list != null) list.FlatStyle = FlatStyle.Flat;
            field.Controls.Add(input);
            field.Layout += delegate {
                int top = Math.Max(1, (field.Height - input.Height) / 2);
                field.Padding = new Padding(11, top, 9, 0);
            };
            field.Click += delegate { input.Focus(); if (list != null) list.DroppedDown = true; };
            input.Enter += delegate { field.Invalidate(); };
            input.Leave += delegate { field.Invalidate(); };
            return field;
        }

        public static TableLayoutPanel Segments(params RadioButton[] buttons)
        {
            TableLayoutPanel group = Grid(1, buttons.Length);
            for (int i = 0; i < buttons.Length; i++)
            {
                group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / buttons.Length));
                group.Controls.Add(buttons[i], i, 0);
            }
            return group;
        }

        public static GraphicsPath Rounded(RectangleF area, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = Math.Min(Math.Min(area.Width, area.Height), radius * 2);
            path.AddArc(area.X, area.Y, diameter, diameter, 180, 90);
            path.AddArc(area.Right - diameter, area.Y, diameter, diameter, 270, 90);
            path.AddArc(area.Right - diameter, area.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(area.X, area.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void PaintControl(Control control, Graphics g, Color fill, Color border, Color text, string symbol = null)
        {
            if (control.Width < 4 || control.Height < 4) return;
            g.Clear(control.Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Rounded(new RectangleF(1, 1, control.Width - 2, control.Height - 2), 10))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(border, control.Focused ? 2 : 1))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            Rectangle caption = control.ClientRectangle;
            if (symbol != null)
            {
                int width = TextRenderer.MeasureText(control.Text, control.Font).Width;
                using (Font font = new Font("Segoe MDL2 Assets", 12))
                {
                    Rectangle icon = new Rectangle((caption.Width - width - 24) / 2, 0, 22, caption.Height);
                    TextRenderer.DrawText(g, symbol, font, icon, text, TextFormatFlags.NoPadding |
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                caption.X += 24;
                caption.Width -= 24;
            }
            TextRenderer.DrawText(g, control.Text, control.Font, caption, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        sealed class Surface : Panel
        {
            public Surface() { DoubleBuffered = true; ResizeRedraw = true; }

            protected override void OnPaint(PaintEventArgs e)
            {
                PaintControl(this, e.Graphics, Color.White, ContainsFocus ? Accent : Line, Ink);
            }
        }
    }

    sealed class ShortcutKeysLabel : Label
    {
        public ShortcutKeysLabel()
        {
            Height = 36;
            Dock = DockStyle.Top;
            Margin = Padding.Empty;
            Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Text.IndexOf('+') < 0)
            {
                base.OnPaint(e);
                return;
            }
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int x = 1;
            foreach (string key in Text.Split('+'))
            {
                int width = TextRenderer.MeasureText(key, Font).Width + 16;
                if (x + width > Width)
                {
                    g.Clear(BackColor);
                    base.OnPaint(e);
                    return;
                }
                using (GraphicsPath shape = DesktopStyle.Rounded(new RectangleF(x, 1, width, Height - 4), 7))
                using (Brush brush = new SolidBrush(DesktopStyle.Mist))
                using (Pen pen = new Pen(DesktopStyle.Line))
                {
                    g.FillPath(brush, shape);
                    g.DrawPath(pen, shape);
                }
                TextRenderer.DrawText(g, key, Font, new Rectangle(x, 0, width, Height - 2), DesktopStyle.Ink,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                x += width + 6;
            }
        }
    }

    sealed class ActionButton : Button
    {
        readonly bool _primary;
        bool _hover;

        public ActionButton(string name, string text, bool primary, EventHandler click)
        {
            Name = name;
            Text = text;
            _primary = primary;
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            Size = new Size(94, 42);
            Margin = Padding.Empty;
            if (primary) Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            Click += click;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            bool hover = Enabled && _hover;
            Color fill = _primary && Enabled ? (hover ? Color.FromArgb(76, 50, 206) : DesktopStyle.Accent)
                : hover ? DesktopStyle.Mist : Parent.BackColor;
            Color text = !Enabled ? DesktopStyle.Secondary : _primary ? Color.White : DesktopStyle.Accent;
            Color border = Focused ? DesktopStyle.Ink : fill;
            DesktopStyle.PaintControl(this, e.Graphics, fill, border, text);
        }
    }

    sealed class ChoiceButton : RadioButton
    {
        readonly string _symbol;

        public ChoiceButton(string name, string text, string symbol = null)
        {
            Name = name;
            Text = text;
            _symbol = symbol;
            Cursor = Cursors.Hand;
            Appearance = Appearance.Button;
            Dock = DockStyle.Top;
            Height = 44;
            Margin = new Padding(0, 0, 4, 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color fill = Checked ? Color.FromArgb(241, 238, 255) : Parent.BackColor;
            Color border = Checked || Focused ? DesktopStyle.Accent : DesktopStyle.Line;
            DesktopStyle.PaintControl(this, e.Graphics, fill, border, Checked ? DesktopStyle.Accent : DesktopStyle.Secondary, _symbol);
        }
    }
}
