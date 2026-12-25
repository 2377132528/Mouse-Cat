using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace CatCursor
{
    public static class UiTheme
    {
        // Unified warm studio palette inspired by catcursor.space (no harsh header contrast!)
        public static readonly Color GradTop = Color.FromArgb(245, 244, 240);       // #F5F4F0
        public static readonly Color GradMid = Color.FromArgb(238, 237, 232);       // #EEEDE8
        public static readonly Color GradBottom = Color.FromArgb(231, 230, 224);    // #E7E6E0

        public static readonly Color CardBg = Color.FromArgb(250, 250, 248);        // #FAFAF8
        public static readonly Color CardBorder = Color.FromArgb(228, 226, 220);    // #E4E2DC
        public static readonly Color TrackBg = Color.FromArgb(228, 226, 219);       // #E4E2DB
        public static readonly Color PillHover = Color.FromArgb(239, 238, 233);     // #EFEEE9

        public static readonly Color Ink = Color.FromArgb(20, 20, 19);              // #141413
        public static readonly Color Muted = Color.FromArgb(109, 108, 104);         // #6D6C68
        public static readonly Color Subtle = Color.FromArgb(152, 150, 144);        // #989690

        public static readonly Color Amber = Color.FromArgb(233, 181, 58);          // #E9B53A
        public static readonly Color AmberHover = Color.FromArgb(222, 166, 36);     // #DEA624
        public static readonly Color AmberTint = Color.FromArgb(253, 244, 220);     // #FDF4DC

        public static readonly Color Danger = Color.FromArgb(217, 65, 72);          // #D94148
        public static readonly Color DangerTint = Color.FromArgb(253, 238, 239);    // #FDEEEF

        // Scale a logical 96-DPI pixel metric to physical pixels
        public static int S(float px, float dpiScale)
        {
            return (int)Math.Round(px * dpiScale);
        }

        public static float Sf(float px, float dpiScale)
        {
            return px * dpiScale;
        }

        // Create a pixel-unit font strictly scaled by dpiScale so text NEVER overflows at 125%/150%/200% DPI!
        public static Font MakeFont(float pxSize, float dpiScale, FontStyle style, bool englishDisplay)
        {
            string family = englishDisplay ? "Segoe UI" : "Microsoft YaHei UI";
            return new Font(family, Math.Max(8f, pxSize * dpiScale), style, GraphicsUnit.Pixel);
        }

        public static Font MakeFont(float pxSize, float dpiScale, FontStyle style)
        {
            return MakeFont(pxSize, dpiScale, style, false);
        }

        // Paint seamless vertical theme gradient aligned to form coordinates (offsetY)
        public static void PaintUnifiedGradient(Graphics g, Rectangle rect, int totalHeight, int offsetY)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            int h = Math.Max(totalHeight, rect.Height + offsetY);
            Rectangle full = new Rectangle(0, -offsetY, Math.Max(rect.Width, 1), Math.Max(h, 2));
            using (LinearGradientBrush br = new LinearGradientBrush(full, GradTop, GradBottom, LinearGradientMode.Vertical))
            {
                ColorBlend cb = new ColorBlend(3);
                cb.Colors = new Color[] { GradTop, GradMid, GradBottom };
                cb.Positions = new float[] { 0f, 0.35f, 1f };
                br.InterpolationColors = cb;
                g.FillRectangle(br, rect);
            }
        }
    }

    public enum PillStyle
    {
        Surface,
        Dark,
        Amber,
        Ghost,
        DangerGhost
    }

    // Modern smooth capsule pill button with optional color swatch
    public class ModernPillButton : Control
    {
        private bool _hover;
        private bool _pressed;

        public PillStyle Variant { get; set; }
        public float DpiScale { get; set; }
        public float FontPx { get; set; }
        public bool Bold { get; set; }
        public Color? SwatchColor { get; set; }
        public Color? DotColor { get; set; }

        public ModernPillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            DpiScale = 1.0f;
            FontPx = 12.5f;
            Bold = true;
            Variant = PillStyle.Surface;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);

            float pad = 1.5f;
            RectangleF r = new RectangleF(pad, pad, Width - pad * 2f - 1f, Height - pad * 2f - 1f);
            if (r.Width <= 2f || r.Height <= 2f) return;

            Color bg;
            Color fg;
            Color border = Color.Transparent;

            switch (Variant)
            {
                case PillStyle.Dark:
                    bg = _pressed ? Color.FromArgb(46, 46, 44) : (_hover ? Color.FromArgb(36, 36, 34) : UiTheme.Ink);
                    fg = Color.FromArgb(250, 250, 248);
                    break;
                case PillStyle.Amber:
                    bg = _pressed ? Color.FromArgb(210, 154, 28) : (_hover ? UiTheme.AmberHover : UiTheme.Amber);
                    fg = UiTheme.Ink;
                    break;
                case PillStyle.Ghost:
                    bg = _pressed ? Color.FromArgb(224, 222, 216) : (_hover ? Color.FromArgb(234, 232, 226) : Color.Transparent);
                    fg = UiTheme.Ink;
                    break;
                case PillStyle.DangerGhost:
                    bg = _pressed ? Color.FromArgb(248, 222, 224) : (_hover ? UiTheme.DangerTint : Color.FromArgb(247, 245, 242));
                    fg = UiTheme.Danger;
                    border = _hover ? Color.FromArgb(238, 180, 184) : UiTheme.CardBorder;
                    break;
                case PillStyle.Surface:
                default:
                    bg = _pressed ? Color.FromArgb(235, 233, 228) : (_hover ? Color.FromArgb(255, 255, 254) : UiTheme.CardBg);
                    fg = UiTheme.Ink;
                    border = _hover ? Color.FromArgb(204, 201, 194) : UiTheme.CardBorder;
                    break;
            }

            using (GraphicsPath gp = CatRenderer.CreateRoundedRect(r, r.Height * 0.5f))
            {
                // Subtle elevation shadow for filled pills
                if (Variant == PillStyle.Surface || Variant == PillStyle.Dark || Variant == PillStyle.Amber)
                {
                    RectangleF shRect = new RectangleF(r.X, r.Y + 1.5f * DpiScale, r.Width, r.Height);
                    using (GraphicsPath shp = CatRenderer.CreateRoundedRect(shRect, r.Height * 0.5f))
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(14, 0, 0, 0)))
                    {
                        g.FillPath(sb, shp);
                    }
                }

                if (bg.A > 0)
                {
                    using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, gp);
                }
                if (border.A > 0)
                {
                    using (Pen p = new Pen(border, Math.Max(1f, DpiScale))) g.DrawPath(p, gp);
                }
            }

            // Text + optional swatch or status dot
            float contentOffset = 0f;
            using (Font f = UiTheme.MakeFont(FontPx, DpiScale, Bold ? FontStyle.Bold : FontStyle.Regular))
            using (SolidBrush tb = new SolidBrush(fg))
            {
                SizeF textSz = g.MeasureString(Text, f);
                float iconW = 0f;
                float gap = 6f * DpiScale;

                if (SwatchColor.HasValue) iconW = 13f * DpiScale;
                else if (DotColor.HasValue) iconW = 8f * DpiScale;

                float totalW = textSz.Width + (iconW > 0f ? iconW + gap : 0f);
                float startX = r.X + (r.Width - totalW) * 0.5f;
                float cy = r.Y + r.Height * 0.5f;

                if (SwatchColor.HasValue)
                {
                    float sr = iconW;
                    RectangleF srRect = new RectangleF(startX, cy - sr * 0.5f, sr, sr);
                    using (SolidBrush sb = new SolidBrush(SwatchColor.Value))
                    using (Pen sp = new Pen(Color.FromArgb(70, 0, 0, 0), Math.Max(1f, DpiScale)))
                    {
                        g.FillEllipse(sb, srRect);
                        g.DrawEllipse(sp, srRect);
                    }
                    contentOffset = sr + gap;
                }
                else if (DotColor.HasValue)
                {
                    float dr = iconW;
                    using (SolidBrush db = new SolidBrush(DotColor.Value))
                    {
                        g.FillEllipse(db, startX, cy - dr * 0.5f, dr, dr);
                    }
                    contentOffset = dr + gap;
                }

                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
                {
                    RectangleF tr = new RectangleF(startX + contentOffset, r.Y, Math.Max(4f, r.Right - (startX + contentOffset)), r.Height);
                    g.DrawString(Text, f, tb, tr, sf);
                }
            }
        }
    }

    // Modern pill segmented control (for top navigation & cursor mode selector)
    public class ModernSegmentedControl : Control
    {
        private string[] _items = new string[0];
        private int _selectedIndex = 0;
        private int _hoverIndex = -1;

        public float DpiScale { get; set; }
        public float FontPx { get; set; }
        public bool UseAmberHighlight { get; set; }
        public event Action<int> SelectedIndexChanged;

        public string[] Items
        {
            get { return _items; }
            set { _items = value ?? new string[0]; Invalidate(); }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (_selectedIndex != value)
                {
                    _selectedIndex = value;
                    Invalidate();
                }
            }
        }

        public ModernSegmentedControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            DpiScale = 1.0f;
            FontPx = 12.5f;
        }

        private int HitIndex(int x)
        {
            if (_items.Length == 0 || Width <= 0) return -1;
            int idx = (int)((float)x / Width * _items.Length);
            if (idx < 0) idx = 0;
            if (idx >= _items.Length) idx = _items.Length - 1;
            return idx;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitIndex(e.X);
            if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverIndex = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = HitIndex(e.X);
            if (idx >= 0 && idx != _selectedIndex)
            {
                _selectedIndex = idx;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(idx);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);
            if (_items.Length == 0) return;

            RectangleF outer = new RectangleF(1f, 1f, Width - 2f, Height - 2f);
            using (GraphicsPath track = CatRenderer.CreateRoundedRect(outer, outer.Height * 0.5f))
            using (SolidBrush tb = new SolidBrush(UiTheme.TrackBg))
            {
                g.FillPath(tb, track);
            }

            float pad = 3.5f * DpiScale;
            float segW = (outer.Width - pad * 2f) / _items.Length;
            float segH = outer.Height - pad * 2f;

            for (int i = 0; i < _items.Length; i++)
            {
                RectangleF sr = new RectangleF(outer.X + pad + i * segW, outer.Y + pad, segW, segH);
                bool active = (i == _selectedIndex);
                bool hover = (i == _hoverIndex && !active);

                if (active)
                {
                    // Soft elevated active pill
                    RectangleF sh = new RectangleF(sr.X, sr.Y + 1.2f * DpiScale, sr.Width, sr.Height);
                    using (GraphicsPath shp = CatRenderer.CreateRoundedRect(sh, sr.Height * 0.5f))
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(20, 0, 0, 0)))
                    {
                        g.FillPath(sb, shp);
                    }
                    using (GraphicsPath ap = CatRenderer.CreateRoundedRect(sr, sr.Height * 0.5f))
                    using (SolidBrush ab = new SolidBrush(UseAmberHighlight ? UiTheme.Amber : Color.FromArgb(253, 253, 251)))
                    {
                        g.FillPath(ab, ap);
                    }
                }
                else if (hover)
                {
                    using (GraphicsPath hp = CatRenderer.CreateRoundedRect(sr, sr.Height * 0.5f))
                    using (SolidBrush hb = new SolidBrush(Color.FromArgb(95, 255, 255, 255)))
                    {
                        g.FillPath(hb, hp);
                    }
                }

                Color textCol = active ? UiTheme.Ink : UiTheme.Muted;
                using (Font f = UiTheme.MakeFont(FontPx, DpiScale, active ? FontStyle.Bold : FontStyle.Regular))
                using (SolidBrush br = new SolidBrush(textCol))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(_items[i], f, br, sr, sf);
                }
            }
        }
    }

    // Modern smooth amber rounded slider (replaces ugly blue Win32 TrackBar!)
    public class ModernSlider : Control
    {
        private int _min = 0;
        private int _max = 100;
        private int _value = 50;
        private bool _dragging;
        private bool _hover;

        public float DpiScale { get; set; }
        public event Action<int> ValueChanged;

        public int Minimum { get { return _min; } set { _min = value; Invalidate(); } }
        public int Maximum { get { return _max; } set { _max = value; Invalidate(); } }
        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(_min, Math.Min(_max, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    Invalidate();
                }
            }
        }

        public ModernSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            DpiScale = 1.0f;
        }

        private void UpdateFromX(int x)
        {
            float pad = 11f * DpiScale;
            float span = Math.Max(1f, Width - pad * 2f);
            float frac = MathUtil.Clamp01((x - pad) / span);
            int next = (int)Math.Round(_min + frac * (_max - _min));
            if (next != _value)
            {
                _value = next;
                Invalidate();
                if (ValueChanged != null) ValueChanged(_value);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _dragging = true; UpdateFromX(e.X); } }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (_dragging) UpdateFromX(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _dragging = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);

            float pad = 11f * DpiScale;
            float trackH = 6.5f * DpiScale;
            float cy = Height * 0.5f;
            float span = Math.Max(4f, Width - pad * 2f);
            float frac = (_max > _min) ? (float)(_value - _min) / (_max - _min) : 0f;
            float knobX = pad + span * frac;

            // Background pill track
            RectangleF trackRect = new RectangleF(pad, cy - trackH * 0.5f, span, trackH);
            using (GraphicsPath tp = CatRenderer.CreateRoundedRect(trackRect, trackH * 0.5f))
            using (SolidBrush tb = new SolidBrush(UiTheme.TrackBg))
            {
                g.FillPath(tb, tp);
            }

            // Warm Amber active fill
            float fillW = Math.Max(trackH, knobX - pad);
            RectangleF fillRect = new RectangleF(pad, cy - trackH * 0.5f, fillW, trackH);
            using (GraphicsPath fp = CatRenderer.CreateRoundedRect(fillRect, trackH * 0.5f))
            using (SolidBrush fb = new SolidBrush(UiTheme.Amber))
            {
                g.FillPath(fb, fp);
            }

            // Elevated circular thumb knob
            float r = (_dragging || _hover ? 9.5f : 8.5f) * DpiScale;
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(32, 0, 0, 0)))
            {
                g.FillEllipse(sh, knobX - r, cy - r + 1.5f * DpiScale, r * 2f, r * 2f);
            }
            using (SolidBrush kb = new SolidBrush(Color.White))
            using (Pen kp = new Pen(_dragging ? UiTheme.AmberHover : UiTheme.Ink, Math.Max(1.6f, 2.0f * DpiScale)))
            {
                g.FillEllipse(kb, knobX - r, cy - r, r * 2f, r * 2f);
                g.DrawEllipse(kp, knobX - r, cy - r, r * 2f, r * 2f);
            }
        }
    }

    // Modern full-row setting with smooth pill Toggle Switch (replaces Win32 CheckBox!)
    public class ModernToggleRow : Control
    {
        private bool _checked;
        private bool _hover;

        public float DpiScale { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public event Action<bool> CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                }
            }
        }

        public ModernToggleRow()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            DpiScale = 1.0f;
            Title = "";
            Subtitle = "";
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _checked = !_checked;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(_checked);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);

            if (_hover)
            {
                RectangleF hr = new RectangleF(0f, 1f, Width - 1f, Height - 2f);
                using (GraphicsPath hp = CatRenderer.CreateRoundedRect(hr, 10f * DpiScale))
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(242, 241, 236)))
                {
                    g.FillPath(hb, hp);
                }
            }

            float swW = 40f * DpiScale;
            float swH = 22f * DpiScale;
            float swX = Width - swW - 8f * DpiScale;
            float swY = (Height - swH) * 0.5f;

            // Label text on left
            float textMaxW = Math.Max(40f, swX - 16f * DpiScale);
            float padX = 8f * DpiScale;
            if (string.IsNullOrEmpty(Subtitle))
            {
                using (Font tf = UiTheme.MakeFont(12.5f, DpiScale, FontStyle.Regular))
                using (SolidBrush tb = new SolidBrush(UiTheme.Ink))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(Title, tf, tb, new RectangleF(padX, 0f, textMaxW, Height), sf);
                }
            }
            else
            {
                using (Font tf = UiTheme.MakeFont(12.5f, DpiScale, FontStyle.Regular))
                using (Font subf = UiTheme.MakeFont(10.5f, DpiScale, FontStyle.Regular))
                using (SolidBrush tb = new SolidBrush(UiTheme.Ink))
                using (SolidBrush sb = new SolidBrush(UiTheme.Muted))
                {
                    g.DrawString(Title, tf, tb, new RectangleF(padX, 4f * DpiScale, textMaxW, 18f * DpiScale));
                    g.DrawString(Subtitle, subf, sb, new RectangleF(padX, 22f * DpiScale, textMaxW, 16f * DpiScale));
                }
            }

            // Modern Pill Switch Track
            RectangleF swRect = new RectangleF(swX, swY, swW, swH);
            using (GraphicsPath sp = CatRenderer.CreateRoundedRect(swRect, swH * 0.5f))
            using (SolidBrush sb = new SolidBrush(_checked ? UiTheme.Amber : Color.FromArgb(212, 210, 203)))
            {
                g.FillPath(sb, sp);
            }

            // Sliding white thumb
            float thumbPad = 3f * DpiScale;
            float thumbD = swH - thumbPad * 2f;
            float thumbX = _checked ? (swX + swW - thumbPad - thumbD) : (swX + thumbPad);
            float thumbY = swY + thumbPad;
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(28, 0, 0, 0)))
            {
                g.FillEllipse(sh, thumbX, thumbY + 1f * DpiScale, thumbD, thumbD);
            }
            using (SolidBrush kb = new SolidBrush(Color.White))
            {
                g.FillEllipse(kb, thumbX, thumbY, thumbD, thumbD);
            }
        }
    }

    // Elevated rounded card panel (#FAFAF8 with soft ambient shadow)
    public class RoundedCardPanel : Panel
    {
        public float DpiScale { get; set; }

        public RoundedCardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            DpiScale = 1.0f;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);

            // Paint matching unified parent gradient behind card corners so corners look 100% seamless!
            Form f = FindForm();
            int totalH = f != null ? f.ClientSize.Height : Height;
            Point locInForm = f != null ? f.PointToClient(PointToScreen(Point.Empty)) : Point.Empty;
            UiTheme.PaintUnifiedGradient(g, ClientRectangle, totalH, locInForm.Y);

            float rad = 20f * DpiScale;
            float m = 4f * DpiScale;
            RectangleF cardRect = new RectangleF(m, m - 1f, Width - m * 2f - 1f, Height - m * 2f - 2f);

            // Multi-layer ultra-soft modern shadow
            for (int i = 3; i >= 1; i--)
            {
                RectangleF sh = new RectangleF(cardRect.X, cardRect.Y + i * 1.8f * DpiScale, cardRect.Width, cardRect.Height);
                using (GraphicsPath shp = CatRenderer.CreateRoundedRect(sh, rad))
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(9, 0, 0, 0)))
                {
                    g.FillPath(sb, shp);
                }
            }

            using (GraphicsPath cp = CatRenderer.CreateRoundedRect(cardRect, rad))
            using (SolidBrush cb = new SolidBrush(UiTheme.CardBg))
            using (Pen bp = new Pen(UiTheme.CardBorder, Math.Max(1f, DpiScale)))
            {
                g.FillPath(cb, cp);
                g.DrawPath(bp, cp);
            }
        }
    }

    // Minimal circular caption button for borderless header (-, [], x)
    public class ModernCaptionButton : Control
    {
        public enum Kind { Minimize, Maximize, Close }

        private bool _hover;
        private bool _pressed;
        public Kind ButtonKind { get; set; }
        public float DpiScale { get; set; }

        public ModernCaptionButton(Kind kind)
        {
            ButtonKind = kind;
            DpiScale = 1.0f;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _pressed = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);

            float pad = 2f * DpiScale;
            RectangleF r = new RectangleF(pad, pad, Width - pad * 2f - 1f, Height - pad * 2f - 1f);

            Color bg = Color.Transparent;
            Color glyph = UiTheme.Muted;

            if (_hover || _pressed)
            {
                if (ButtonKind == Kind.Close)
                {
                    bg = _pressed ? Color.FromArgb(196, 52, 58) : UiTheme.Danger;
                    glyph = Color.White;
                }
                else
                {
                    bg = _pressed ? Color.FromArgb(218, 216, 210) : Color.FromArgb(230, 228, 222);
                    glyph = UiTheme.Ink;
                }
            }

            if (bg.A > 0)
            {
                using (SolidBrush b = new SolidBrush(bg)) g.FillEllipse(b, r);
            }

            float cx = Width * 0.5f;
            float cy = Height * 0.5f;
            float sz = 4.6f * DpiScale;

            using (Pen p = new Pen(glyph, Math.Max(1.3f, 1.5f * DpiScale)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                if (ButtonKind == Kind.Minimize)
                {
                    g.DrawLine(p, cx - sz, cy, cx + sz, cy);
                }
                else if (ButtonKind == Kind.Maximize)
                {
                    g.DrawRectangle(p, cx - sz * 0.9f, cy - sz * 0.9f, sz * 1.8f, sz * 1.8f);
                }
                else
                {
                    g.DrawLine(p, cx - sz, cy - sz, cx + sz, cy + sz);
                    g.DrawLine(p, cx + sz, cy - sz, cx - sz, cy + sz);
                }
            }
        }
    }
}
