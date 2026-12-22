using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SunTheme
{
    internal static class DrawingUtil
    {
        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
            if (r <= 0.01f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, RectangleF rect, float radius, Color color)
        {
            if (color.A == 0 || rect.Width <= 0 || rect.Height <= 0) return;
            using (GraphicsPath path = RoundRect(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void DrawRounded(Graphics g, RectangleF rect, float radius, Color color, float width)
        {
            if (color.A == 0 || width <= 0 || rect.Width <= 0 || rect.Height <= 0) return;
            using (GraphicsPath path = RoundRect(rect, radius))
            using (Pen pen = new Pen(color, width))
            {
                g.DrawPath(pen, path);
            }
        }
    }

    internal enum ButtonGlyph
    {
        None,
        Sun,
        Check,
        Restore,
        Clock,
        Close,
        Minimize
    }

    internal static class GlyphPainter
    {
        public static void Draw(Graphics g, ButtonGlyph glyph, RectangleF b, Color color, float stroke)
        {
            if (glyph == ButtonGlyph.None) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = b.Width;
            float h = b.Height;
            float cx = b.X + w / 2f;
            float cy = b.Y + h / 2f;
            float size = Math.Min(w, h);
            stroke = Math.Max(1.25f, stroke);

            if (glyph == ButtonGlyph.Sun)
            {
                float r = size * 0.20f;
                using (SolidBrush brush = new SolidBrush(color))
                    g.FillEllipse(brush, cx - r, cy - r, r * 2f, r * 2f);
                using (Pen pen = new Pen(color, stroke))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4.0;
                        float r1 = size * 0.35f;
                        float r2 = size * 0.48f;
                        g.DrawLine(pen,
                            cx + (float)Math.Cos(a) * r1, cy + (float)Math.Sin(a) * r1,
                            cx + (float)Math.Cos(a) * r2, cy + (float)Math.Sin(a) * r2);
                    }
                }
            }
            else if (glyph == ButtonGlyph.Check)
            {
                using (Pen pen = new Pen(color, stroke * 1.25f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    PointF[] points = new PointF[]
                    {
                        new PointF(b.X + w * 0.18f, b.Y + h * 0.53f),
                        new PointF(b.X + w * 0.41f, b.Y + h * 0.75f),
                        new PointF(b.X + w * 0.83f, b.Y + h * 0.27f)
                    };
                    g.DrawLines(pen, points);
                }
            }
            else if (glyph == ButtonGlyph.Restore)
            {
                float r = size * 0.30f;
                RectangleF arc = new RectangleF(cx - r, cy - r, 2 * r, 2 * r);
                using (Pen pen = new Pen(color, stroke))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, arc, -48f, 300f);
                    double theta = (-48.0 + 300.0) * Math.PI / 180.0;
                    float tx = (float)(-Math.Sin(theta));
                    float ty = (float)Math.Cos(theta);
                    PointF tip = new PointF(cx + (float)Math.Cos(theta) * r, cy + (float)Math.Sin(theta) * r);
                    float arrowLen = size * 0.22f;
                    float halfW = size * 0.14f;
                    PointF basePt = new PointF(tip.X - tx * arrowLen, tip.Y - ty * arrowLen);
                    PointF a = new PointF(basePt.X - ty * halfW, basePt.Y + tx * halfW);
                    PointF c = new PointF(basePt.X + ty * halfW, basePt.Y - tx * halfW);
                    g.DrawLine(pen, tip, a);
                    g.DrawLine(pen, tip, c);
                }
            }
            else if (glyph == ButtonGlyph.Clock)
            {
                float r = size * 0.40f;
                using (Pen pen = new Pen(color, stroke))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawEllipse(pen, cx - r, cy - r, r * 2f, r * 2f);
                    g.DrawLine(pen, cx, cy, cx, cy - r * 0.58f);
                    g.DrawLine(pen, cx, cy, cx + r * 0.46f, cy + r * 0.20f);
                }
            }
            else if (glyph == ButtonGlyph.Close)
            {
                using (Pen pen = new Pen(color, stroke))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, b.X + w * 0.28f, b.Y + h * 0.28f, b.X + w * 0.72f, b.Y + h * 0.72f);
                    g.DrawLine(pen, b.X + w * 0.72f, b.Y + h * 0.28f, b.X + w * 0.28f, b.Y + h * 0.72f);
                }
            }
            else if (glyph == ButtonGlyph.Minimize)
            {
                using (Pen pen = new Pen(color, stroke))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, b.X + w * 0.25f, cy, b.X + w * 0.75f, cy);
                }
            }
            g.SmoothingMode = old;
        }

        public static void DrawMoon(Graphics g, RectangleF b, Color color, Color cutout)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float size = Math.Min(b.Width, b.Height);
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillEllipse(brush, b.X + b.Width * 0.06f, b.Y + b.Height * 0.12f, size * 0.76f, size * 0.76f);
            }
            using (SolidBrush brush = new SolidBrush(cutout))
            {
                g.FillEllipse(brush, b.X + b.Width * 0.31f, b.Y + b.Height * 0.02f, size * 0.76f, size * 0.76f);
            }
            g.SmoothingMode = old;
        }
    }

    /// <summary>A rounded, owner-drawn push button with hover / pressed / disabled / focus states.</summary>
    internal sealed class FlatButton : Button
    {
        public Color SurfaceColor = Color.White;
        public Color NormalFill = Color.Transparent;
        public Color HoverFill = Color.Transparent;
        public Color PressedFill = Color.Transparent;
        public Color DisabledFill = Color.Transparent;
        public Color NormalTextColor = Color.Black;
        public Color DisabledTextColor = Color.Gray;
        public Color BorderColor = Color.Transparent;
        public Color HoverBorderColor = Color.Transparent;
        public Color DisabledBorderColor = Color.Transparent;
        public float BorderWidth = 0f;
        public float CornerRadius = 12f;
        public ButtonGlyph Glyph = ButtonGlyph.None;
        public float GlyphSize = 18f;
        public float IconGap = 8f;
        public bool HideText;

        private bool _hover;
        private bool _pressed;

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            UseMnemonic = false;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            EnabledChanged += delegate
            {
                if (!Enabled) { _hover = false; _pressed = false; }
                Cursor = Enabled ? Cursors.Hand : Cursors.Default;
                Invalidate();
            };
            Cursor = Cursors.Hand;
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Painted in full by OnPaint to keep corners and hover states flicker-free.
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left && Enabled)
            {
                _pressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            _pressed = false;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.Clear(SurfaceColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            bool enabled = Enabled;
            Color fill, border, foreground;
            if (!enabled)
            {
                fill = DisabledFill;
                border = DisabledBorderColor;
                foreground = DisabledTextColor;
            }
            else if (_pressed)
            {
                fill = PressedFill;
                border = HoverBorderColor;
                foreground = NormalTextColor;
            }
            else if (_hover)
            {
                fill = HoverFill;
                border = HoverBorderColor;
                foreground = NormalTextColor;
            }
            else
            {
                fill = NormalFill;
                border = BorderColor;
                foreground = NormalTextColor;
            }

            bool hasBorder = BorderWidth > 0f;
            RectangleF rect = hasBorder
                ? new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f)
                : new RectangleF(0f, 0f, Width, Height);
            using (GraphicsPath path = DrawingUtil.RoundRect(rect, CornerRadius))
            {
                if (fill.A > 0)
                {
                    using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                }
                if (hasBorder && border.A > 0)
                {
                    using (Pen pen = new Pen(border, BorderWidth)) g.DrawPath(pen, path);
                }
                if (Focused && ShowFocusCues)
                {
                    RectangleF inner = rect;
                    inner.Inflate(-3.5f, -3.5f);
                    using (GraphicsPath ring = DrawingUtil.RoundRect(inner, Math.Max(2f, CornerRadius - 3f)))
                    using (Pen pen = new Pen(Color.FromArgb(210, foreground), Math.Max(1.4f, 2f * (GlyphSize / 100f + 1f))))
                    {
                        pen.DashStyle = DashStyle.Dot;
                        g.DrawPath(pen, ring);
                    }
                }
            }

            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                                    TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            bool drawText = !HideText && !string.IsNullOrEmpty(Text);
            Size textSize = drawText
                ? TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), flags)
                : Size.Empty;
            float glyphW = Glyph == ButtonGlyph.None ? 0f : GlyphSize;
            float gap = Glyph == ButtonGlyph.None ? 0f : IconGap;
            float total = textSize.Width + glyphW + gap;
            float startX = (float)Math.Floor((Width - total) / 2f);
            float centerY = Height / 2f;
            if (Glyph != ButtonGlyph.None)
            {
                RectangleF glyphRect = new RectangleF(startX, centerY - GlyphSize / 2f - 0.5f, GlyphSize, GlyphSize);
                float stroke = Math.Max(1.4f, GlyphSize * 0.105f);
                GlyphPainter.Draw(g, Glyph, glyphRect, foreground, stroke);
            }
            if (drawText)
            {
                Rectangle textRect = new Rectangle((int)Math.Round(startX + glyphW + gap), 0,
                    Math.Max(0, textSize.Width + 2), Height);
                TextRenderer.DrawText(g, Text, Font, textRect, foreground, flags | TextFormatFlags.Left);
            }
        }
    }

    /// <summary>Small text-link button used for "更改 / 选择位置".</summary>
    internal sealed class LinkButton : Button
    {
        public Color SurfaceColor = Color.White;
        public Color LinkColor = Color.SaddleBrown;
        public Color HoverFill = Color.Beige;
        public float CornerRadius = 6f;
        public float PadX = 6f;

        private bool _hover;

        public LinkButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            UseMnemonic = false;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            Cursor = Cursors.Hand;
        }

        public int PreferredButtonWidth()
        {
            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            Size s = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), flags);
            return s.Width + (int)Math.Ceiling(PadX * 2f) + 2;
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.Clear(SurfaceColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_hover || Focused)
                DrawingUtil.FillRounded(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), CornerRadius, HoverFill);
            if (Focused && ShowFocusCues)
            {
                RectangleF r = new RectangleF(2.5f, 2.5f, Width - 5f, Height - 5f);
                using (GraphicsPath p = DrawingUtil.RoundRect(r, Math.Max(2f, CornerRadius - 1.5f)))
                using (Pen pen = new Pen(Color.FromArgb(190, LinkColor), 1.3f))
                {
                    pen.DashStyle = DashStyle.Dot;
                    g.DrawPath(pen, p);
                }
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, LinkColor,
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
