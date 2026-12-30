using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ChatGptProxy.App
{
    public enum ModernButtonKind
    {
        Primary = 0,
        Secondary = 1,
        Danger = 2,
        Warning = 3
    }

    public static class GdiHelpers
    {
        public static GraphicsPath CreateRoundedRectPath(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            Rectangle arc = new Rectangle(bounds.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class ModernCardPanel : Panel
    {
        private Color _cardBackground;
        private Color _borderColor;
        private Color _leftAccentColor;
        private bool _showLeftAccent;
        private int _cornerRadius;

        public ModernCardPanel()
        {
            _cardBackground = Color.White;
            _borderColor = Color.FromArgb(226, 232, 240);
            _leftAccentColor = Color.FromArgb(16, 163, 127);
            _showLeftAccent = false;
            _cornerRadius = 10;

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Padding = new Padding(16);
        }

        public Color CardBackground
        {
            get { return _cardBackground; }
            set { _cardBackground = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        public Color LeftAccentColor
        {
            get { return _leftAccentColor; }
            set { _leftAccentColor = value; Invalidate(); }
        }

        public bool ShowLeftAccent
        {
            get { return _showLeftAccent; }
            set { _showLeftAccent = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = Math.Max(0, value); Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (rect.Width <= 2 || rect.Height <= 2)
            {
                return;
            }

            using (GraphicsPath path = GdiHelpers.CreateRoundedRectPath(rect, _cornerRadius))
            {
                using (SolidBrush bgBrush = new SolidBrush(_cardBackground))
                {
                    g.FillPath(bgBrush, path);
                }

                if (_showLeftAccent)
                {
                    Region oldClip = g.Clip;
                    g.SetClip(path);
                    using (SolidBrush accentBrush = new SolidBrush(_leftAccentColor))
                    {
                        g.FillRectangle(accentBrush, new Rectangle(0, 0, 4, Height));
                    }
                    g.Clip = oldClip;
                }

                using (Pen borderPen = new Pen(_borderColor, 1f))
                {
                    g.DrawPath(borderPen, path);
                }
            }
        }
    }

    public class ModernButton : Button
    {
        private ModernButtonKind _kind;
        private ThemePalette _palette;
        private bool _hovering;
        private bool _pressing;
        private int _cornerRadius;

        public ModernButton()
        {
            _kind = ModernButtonKind.Secondary;
            _palette = ThemePalette.CreateLight();
            _cornerRadius = 7;

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Regular);
            Height = 34;
            Padding = new Padding(12, 0, 12, 0);
        }

        public ModernButtonKind Kind
        {
            get { return _kind; }
            set { _kind = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = Math.Max(0, value); Invalidate(); }
        }

        public void ApplyPalette(ThemePalette palette)
        {
            if (palette != null)
            {
                _palette = palette;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovering = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovering = false;
            _pressing = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left)
            {
                _pressing = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            _pressing = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color parentBg = Parent != null ? Parent.BackColor : _palette.WindowBg;
            if (parentBg == Color.Transparent)
            {
                parentBg = _palette.CardBg;
            }
            using (SolidBrush parentBrush = new SolidBrush(parentBg))
            {
                g.FillRectangle(parentBrush, ClientRectangle);
            }

            Color fill;
            Color fg;
            Color border = Color.Transparent;

            if (!Enabled)
            {
                fill = _palette.CardAltBg;
                fg = _palette.TextMuted;
                border = _palette.Border;
            }
            else if (_kind == ModernButtonKind.Primary)
            {
                fill = _pressing ? _palette.AccentHover : (_hovering ? _palette.AccentHover : _palette.Accent);
                fg = _palette.AccentText;
            }
            else if (_kind == ModernButtonKind.Danger)
            {
                fill = _pressing ? Color.FromArgb(185, 28, 28) : (_hovering ? Color.FromArgb(200, 32, 32) : _palette.Danger);
                fg = Color.White;
            }
            else if (_kind == ModernButtonKind.Warning)
            {
                fill = _pressing ? Color.FromArgb(180, 83, 9) : (_hovering ? Color.FromArgb(202, 102, 10) : _palette.Warning);
                fg = Color.White;
            }
            else
            {
                fill = _pressing ? _palette.Border : (_hovering ? _palette.SecondaryBtnHoverBg : _palette.SecondaryBtnBg);
                fg = _palette.TextPrimary;
                border = _palette.BorderStrong;
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (rect.Width > 2 && rect.Height > 2)
            {
                using (GraphicsPath path = GdiHelpers.CreateRoundedRectPath(rect, _cornerRadius))
                {
                    using (SolidBrush bgBrush = new SolidBrush(fill))
                    {
                        g.FillPath(bgBrush, path);
                    }
                    if (border != Color.Transparent)
                    {
                        using (Pen p = new Pen(border, 1f))
                        {
                            g.DrawPath(p, path);
                        }
                    }
                }
            }

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter |
                                    TextFormatFlags.VerticalCenter |
                                    TextFormatFlags.EndEllipsis;
            Rectangle textRect = new Rectangle(6, 0, Math.Max(1, Width - 12), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, fg, flags);
        }
    }

    public class ModernToggleSwitch : Control
    {
        private bool _checked;
        private Color _onColor;
        private Color _offColor;
        private Color _knobColor;
        private string _labelText;

        public ModernToggleSwitch()
        {
            _checked = false;
            _onColor = Color.FromArgb(16, 163, 127);
            _offColor = Color.FromArgb(203, 213, 225);
            _knobColor = Color.White;
            _labelText = "";

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Regular);
            ForeColor = Color.FromArgb(15, 23, 42);
            Size = new Size(340, 26);
        }

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    EventHandler handler = CheckedChanged;
                    if (handler != null)
                    {
                        handler(this, EventArgs.Empty);
                    }
                }
            }
        }

        public void SetCheckedSilent(bool value)
        {
            if (_checked != value)
            {
                _checked = value;
                Invalidate();
            }
        }

        public Color OnColor
        {
            get { return _onColor; }
            set { _onColor = value; Invalidate(); }
        }

        public Color OffColor
        {
            get { return _offColor; }
            set { _offColor = value; Invalidate(); }
        }

        public Color KnobColor
        {
            get { return _knobColor; }
            set { _knobColor = value; Invalidate(); }
        }

        public string LabelText
        {
            get { return _labelText; }
            set { _labelText = value ?? ""; Invalidate(); }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (Enabled)
            {
                Checked = !Checked;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                Checked = !Checked;
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int trackW = 40;
            int trackH = 22;
            int trackY = Math.Max(0, (Height - trackH) / 2);
            Rectangle trackRect = new Rectangle(1, trackY, trackW, trackH);

            Color trackColor = !Enabled
                ? Color.FromArgb(148, 163, 184)
                : (_checked ? _onColor : _offColor);

            using (GraphicsPath path = GdiHelpers.CreateRoundedRectPath(trackRect, trackH / 2))
            using (SolidBrush trackBrush = new SolidBrush(trackColor))
            {
                g.FillPath(trackBrush, path);
            }

            int knobSize = trackH - 6;
            int knobX = _checked ? (trackRect.Right - knobSize - 3) : (trackRect.Left + 3);
            int knobY = trackRect.Top + 3;
            using (SolidBrush knobBrush = new SolidBrush(_knobColor))
            {
                g.FillEllipse(knobBrush, new Rectangle(knobX, knobY, knobSize, knobSize));
            }

            if (!string.IsNullOrEmpty(_labelText))
            {
                int textX = trackRect.Right + 10;
                Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, Width - textX), Height);
                TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, _labelText, Font, textRect, Enabled ? ForeColor : Color.Gray, flags);
            }
        }
    }

    public class StatusPill : Control
    {
        private string _pillText;
        private Color _pillBg;
        private Color _pillFg;
        private Color _pillBorder;

        public StatusPill()
        {
            _pillText = "OK";
            _pillBg = Color.FromArgb(220, 252, 231);
            _pillFg = Color.FromArgb(22, 163, 74);
            _pillBorder = Color.Transparent;

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
            Size = new Size(80, 24);
        }

        public string PillText
        {
            get { return _pillText; }
            set { _pillText = value ?? ""; Invalidate(); }
        }

        public void SetStyleColors(Color bg, Color fg, Color border)
        {
            _pillBg = bg;
            _pillFg = fg;
            _pillBorder = border;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (rect.Width > 2 && rect.Height > 2)
            {
                using (GraphicsPath path = GdiHelpers.CreateRoundedRectPath(rect, rect.Height / 2))
                {
                    using (SolidBrush bgBrush = new SolidBrush(_pillBg))
                    {
                        g.FillPath(bgBrush, path);
                    }
                    if (_pillBorder != Color.Transparent)
                    {
                        using (Pen borderPen = new Pen(_pillBorder, 1f))
                        {
                            g.DrawPath(borderPen, path);
                        }
                    }
                }
            }

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, _pillText, Font, ClientRectangle, _pillFg, flags);
        }
    }

    public static class AppIconFactory
    {
        public enum IconState
        {
            Active = 0,
            Stopped = 1,
            Broken = 2
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Icon CreateStatusIcon(IconState state, int size)
        {
            int px = Math.Max(16, size);
            using (Bitmap bmp = new Bitmap(px, px))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    Color c1;
                    Color c2;
                    if (state == IconState.Broken)
                    {
                        c1 = Color.FromArgb(220, 38, 38);
                        c2 = Color.FromArgb(185, 28, 28);
                    }
                    else if (state == IconState.Stopped)
                    {
                        c1 = Color.FromArgb(100, 116, 139);
                        c2 = Color.FromArgb(71, 85, 105);
                    }
                    else
                    {
                        c1 = Color.FromArgb(16, 185, 129);
                        c2 = Color.FromArgb(14, 165, 233);
                    }

                    Rectangle bgRect = new Rectangle(1, 1, px - 2, px - 2);
                    using (GraphicsPath bgPath = GdiHelpers.CreateRoundedRectPath(bgRect, Math.Max(3, px / 4)))
                    using (LinearGradientBrush brush = new LinearGradientBrush(bgRect, c1, c2, 45f))
                    {
                        g.FillPath(brush, bgPath);
                    }

                    float s = px / 32f;
                    using (Pen whitePen = new Pen(Color.White, Math.Max(1.8f, 2.5f * s)))
                    {
                        whitePen.StartCap = LineCap.Round;
                        whitePen.EndCap = LineCap.Round;
                        whitePen.LineJoin = LineJoin.Round;

                        if (state == IconState.Broken)
                        {
                            g.DrawLine(whitePen, 9f * s, 9f * s, 23f * s, 23f * s);
                            g.DrawLine(whitePen, 23f * s, 9f * s, 9f * s, 23f * s);
                        }
                        else
                        {
                            // Clean proxy bridge node/arrow glyph
                            PointF[] arcPts = new PointF[]
                            {
                                new PointF(8f * s, 21f * s),
                                new PointF(14f * s, 11f * s),
                                new PointF(24f * s, 11f * s)
                            };
                            g.DrawLines(whitePen, arcPts);
                            g.DrawLine(whitePen, 20f * s, 7.5f * s, 24.5f * s, 11f * s);
                            g.DrawLine(whitePen, 20f * s, 14.5f * s, 24.5f * s, 11f * s);
                            using (SolidBrush dotBrush = new SolidBrush(Color.White))
                            {
                                float r = 2.6f * s;
                                g.FillEllipse(dotBrush, 8f * s - r, 21f * s - r, r * 2f, r * 2f);
                                g.FillEllipse(dotBrush, 22f * s - r, 21f * s - r, r * 2f, r * 2f);
                            }
                            g.DrawLine(whitePen, 11f * s, 21f * s, 19f * s, 21f * s);
                        }
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }
    }
}
