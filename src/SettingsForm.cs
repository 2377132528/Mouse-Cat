using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CatCursor
{
    // Live big Hero Cat showcase mirroring https://www.catcursor.space/ on the unified gradient background
    public class HeroCatCanvas : Control
    {
        private struct QuickPill
        {
            public string Label;
            public ClipId Clip;
            public RectangleF Rect;
        }

        private readonly AppSettings _settings;
        private readonly AudioEngine _audio;
        private readonly CatSkeleton _skel = new CatSkeleton();
        private readonly KeyboardDeskState _demoDesk = new KeyboardDeskState();
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly Timer _timer;
        private readonly QuickPill[] _pills;

        private CatCoat _coat;
        private ClipId _clip = ClipId.Sit;
        private float _clipTime;
        private float _demoKeyTimer;
        private int _demoKeyStep;
        private static readonly uint[] DemoTypingVks = new uint[]
        {
            0x4D, 0x45, 0x4F, 0x57, 0x20, 0x43, 0x4F, 0x44, 0x45, 0x0D // M E O W Space C O D E Enter
        };
        private double _lastSec;
        private float _lookX;
        private float _lookY;
        private float _yaw = 2.42f;
        private int _hoverPill = -1;
        private string _previewBubble = "";
        private float _previewBubbleTimer = 0f;
        private float _previewBubbleMax = 6.0f;

        public float DpiScale { get; set; }

        public void ShowPreviewBubble(string text, float duration)
        {
            _previewBubble = text;
            _previewBubbleTimer = duration;
            _previewBubbleMax = duration;
            TriggerClip(ClipId.PurrTurn);
            _audio.PlayEvent(CatSoundEvent.MeowSoft);
        }

        public HeroCatCanvas(AppSettings settings, AudioEngine audio, float dpiScale)
        {
            _settings = settings;
            _audio = audio;
            DpiScale = dpiScale;
            _coat = settings.CreateActiveCoat();

            _pills = new QuickPill[]
            {
                new QuickPill { Label = "坐姿",   Clip = ClipId.Sit },
                new QuickPill { Label = "行走",   Clip = ClipId.Walk },
                new QuickPill { Label = "拍爪",   Clip = ClipId.PawLeft },
                new QuickPill { Label = "滚毛球", Clip = ClipId.Roll },
                new QuickPill { Label = "敲键盘", Clip = ClipId.Typing },
                new QuickPill { Label = "加载",   Clip = ClipId.Loading },
                new QuickPill { Label = "呼噜",   Clip = ClipId.PurrTurn },
                new QuickPill { Label = "晕倒",   Clip = ClipId.SpinFall },
                new QuickPill { Label = "喵叫",   Clip = ClipId.Meow },
                new QuickPill { Label = "打盹",   Clip = ClipId.LieDown }
            };

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;

            _clock.Start();
            _lastSec = _clock.Elapsed.TotalSeconds;

            _timer = new Timer();
            _timer.Interval = 16;
            _timer.Tick += OnTick;
            _timer.Start();
        }

        public void SyncSettings()
        {
            _coat = _settings.CreateActiveCoat();
            Invalidate();
        }

        public void TriggerClip(ClipId clip)
        {
            _clip = clip;
            _clipTime = 0f;
            if (clip == ClipId.Meow) _audio.PlayEvent(CatSoundEvent.MeowLoud);
            else if (clip == ClipId.PawLeft || clip == ClipId.PawRight) _audio.PlayEvent(CatSoundEvent.Pat);
            else if (clip == ClipId.PawBoth) _audio.PlayEvent(CatSoundEvent.Pats);
            else if (clip == ClipId.SpinFall) _audio.PlayEvent(CatSoundEvent.Fall);
        }

        private void LayoutPills()
        {
            float d = DpiScale;
            int cols = 5;
            float gapX = 8f * d;
            float gapY = 8f * d;
            float pillH = 30f * d;
            float maxRowW = Math.Max(240f * d, Width - 32f * d);
            float pillW = Math.Min(88f * d, (maxRowW - gapX * (cols - 1)) / cols);
            float totalRowW = pillW * cols + gapX * (cols - 1);
            float startX = (Width - totalRowW) * 0.5f;
            float startY = Height - (pillH * 2f + gapY + 14f * d);

            for (int i = 0; i < _pills.Length; i++)
            {
                int r = i / cols;
                int c = i % cols;
                _pills[i].Rect = new RectangleF(startX + c * (pillW + gapX), startY + r * (pillH + gapY), pillW, pillH);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            LayoutPills();
            int prev = _hoverPill;
            _hoverPill = -1;
            for (int i = 0; i < _pills.Length; i++)
            {
                if (_pills[i].Rect.Contains(e.X, e.Y)) { _hoverPill = i; break; }
            }

            float cx = Width * 0.5f;
            float cy = Height * 0.50f;
            _lookX = MathUtil.Clamp((e.X - cx) / (140f * DpiScale), -1f, 1f);
            _lookY = MathUtil.Clamp((e.Y - cy) / (120f * DpiScale), -1f, 1f);
            if (prev != _hoverPill) Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverPill = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            LayoutPills();
            if (e.Button == MouseButtons.Left)
            {
                for (int i = 0; i < _pills.Length; i++)
                {
                    if (_pills[i].Rect.Contains(e.X, e.Y))
                    {
                        TriggerClip(_pills[i].Clip);
                        return;
                    }
                }
            }

            if (e.Button == MouseButtons.Right) TriggerClip(ClipId.PawRight);
            else if (e.Button == MouseButtons.Middle) TriggerClip(ClipId.PawBoth);
            else
            {
                if (_clip == ClipId.Sit || _clip == ClipId.Idle) TriggerClip(ClipId.PawLeft);
                else if (_clip == ClipId.Sleep) TriggerClip(ClipId.WakeUp);
                else TriggerClip(ClipId.Meow);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            TriggerClip(ClipId.Roll);
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!Visible) return;
            double now = _clock.Elapsed.TotalSeconds;
            float dt = MathUtil.Clamp((float)(now - _lastSec), 0.001f, 0.05f);
            _lastSec = now;

            ClipInfo info = CatAnimations.GetInfo(_clip);
            _clipTime += dt;
            if (_previewBubbleTimer > 0f) _previewBubbleTimer = Math.Max(0f, _previewBubbleTimer - dt);
            if (_clip == ClipId.Typing)
            {
                _demoDesk.Update(dt);
                _demoKeyTimer -= dt;
                if (_demoKeyTimer <= 0f)
                {
                    _demoDesk.ClearAllHeld();
                    uint vk = DemoTypingVks[_demoKeyStep % DemoTypingVks.Length];
                    _demoDesk.PressVk(vk);
                    _demoKeyStep++;
                    _demoKeyTimer = 0.24f;
                }
            }
            if (_clipTime >= info.Duration)
            {
                if (info.Loop) _clipTime -= info.Duration;
                else
                {
                    _clip = (info.NextClip == ClipId.Sleep) ? ClipId.Sleep : ClipId.Sit;
                    _clipTime = 0f;
                }
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);
            float d = DpiScale;

            // Paint seamless unified gradient matching parent form
            Form f = FindForm();
            int totalH = f != null ? f.ClientSize.Height : Height;
            Point locInForm = f != null ? f.PointToClient(PointToScreen(Point.Empty)) : Point.Empty;
            UiTheme.PaintUnifiedGradient(g, ClientRectangle, totalH, locInForm.Y);

            // Editorial headline & subtitle with generous vertical breathing room (zero descender clipping!)
            using (Font hFont = UiTheme.MakeFont(28f, d, FontStyle.Bold, true))
            using (Font subFont = UiTheme.MakeFont(13f, d, FontStyle.Regular))
            using (SolidBrush ink = new SolidBrush(UiTheme.Ink))
            using (SolidBrush muted = new SolidBrush(UiTheme.Muted))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString("Give your cursor a purrsonality", hFont, ink, new RectangleF(10f * d, 14f * d, Width - 20f * d, 46f * d), sf);
                g.DrawString("让你的 Windows 桌面指针变成会走、会拍爪、会打盹的小猫", subFont, muted, new RectangleF(10f * d, 60f * d, Width - 20f * d, 24f * d), sf);
            }

            // Centerpiece golden oval rug + big interactive Hero Cat
            float cx = Width * 0.5f;
            float cy = Height * 0.55f;
            float rugRx = Math.Min(Width * 0.40f, 185f * d);
            float rugRy = rugRx * MathUtil.SIN_ELEV * 1.04f;

            // Soft diffused shadow beneath golden rug
            using (GraphicsPath shPath = new GraphicsPath())
            {
                shPath.AddEllipse(cx - rugRx * 1.03f, cy - rugRy + 18f * d, rugRx * 2.06f, rugRy * 2.06f);
                using (PathGradientBrush pgb = new PathGradientBrush(shPath))
                {
                    pgb.CenterColor = Color.FromArgb(30, 110, 75, 10);
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, 110, 75, 10) };
                    g.FillPath(pgb, shPath);
                }
            }
            using (SolidBrush rug = new SolidBrush(UiTheme.Amber))
            {
                g.FillEllipse(rug, cx - rugRx, cy - rugRy + 10f * d, rugRx * 2f, rugRy * 2f);
            }

            ClipInfo info = CatAnimations.GetInfo(_clip);
            float u = MathUtil.Clamp01(_clipTime / info.Duration);
            CatPose pose = CatAnimations.Evaluate(_clip, u, _yaw, (float)_clock.Elapsed.TotalSeconds, true, 1f);
            if (_previewBubbleTimer > 0.01f) pose.MeowBubble = 0f;
            if (_clip == ClipId.Typing)
            {
                CatAnimations.ApplyTypingPaws(
                    pose,
                    _demoDesk.LeftTargetNormX, _demoDesk.LeftTargetNormY, _demoDesk.LeftTapBounce,
                    _demoDesk.RightTargetNormX, _demoDesk.RightTargetNormY, _demoDesk.RightTapBounce,
                    _demoDesk.GazeNormX * 0.65f);
            }
            else
            {
                pose.LookX = _lookX;
                pose.LookY = _lookY;
            }

            float previewScale = (_clip == ClipId.Typing)
                ? (1.72f * d)
                : MathUtil.Clamp(2.20f * d * (0.76f + 0.24f * _settings.Scale), 1.85f * d, 3.0f * d);
            CatRenderer.Render(g, pose, _skel, _coat, cx, cy + 10f * d, previewScale, _settings.ShowStickerOutline, _settings.ShowShadow, false, _clip == ClipId.Typing ? _demoDesk : null);

            // Live greeting preview bubble above Hero Cat!
            if (_previewBubbleTimer > 0.01f && !string.IsNullOrEmpty(_previewBubble))
            {
                CatRenderer.DrawGreetingBubble(g, cx, cy - 84f * d, _previewBubble, _previewBubbleTimer, _previewBubbleMax, d, Width);
            }

            // Interactive hint directly above pills
            LayoutPills();
            float hintY = _pills[0].Rect.Top - 26f * d;
            using (Font hf = UiTheme.MakeFont(11.5f, d, FontStyle.Regular))
            using (SolidBrush hb = new SolidBrush(UiTheme.Subtle))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString("点一点猫咪拍爪 / 滚动滚轮打滚 · 点击下方胶囊预览动作", hf, hb, new RectangleF(10f * d, hintY, Width - 20f * d, 20f * d), sf);
            }

            // Modern quick-preview pills
            using (Font pf = UiTheme.MakeFont(12f, d, FontStyle.Bold))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i < _pills.Length; i++)
                {
                    QuickPill qp = _pills[i];
                    bool active = (_clip == qp.Clip) || (qp.Clip == ClipId.LieDown && _clip == ClipId.Sleep);
                    bool hover = (i == _hoverPill);

                    Color bg = active ? UiTheme.Amber : (hover ? Color.White : UiTheme.CardBg);
                    Color bd = active ? UiTheme.Amber : (hover ? Color.FromArgb(204, 201, 194) : UiTheme.CardBorder);
                    using (GraphicsPath gp = CatRenderer.CreateRoundedRect(qp.Rect, qp.Rect.Height * 0.5f))
                    {
                        using (SolidBrush sb = new SolidBrush(bg)) g.FillPath(sb, gp);
                        using (Pen bp = new Pen(bd, Math.Max(1f, d))) g.DrawPath(bp, gp);
                    }
                    using (SolidBrush tb = new SolidBrush(active ? UiTheme.Ink : UiTheme.Muted))
                    {
                        g.DrawString(qp.Label, pf, tb, qp.Rect, sf);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class BufferedOwnerBoxWrap : Panel
    {
        public BufferedOwnerBoxWrap()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
    }

    // Modern borderless seamless-gradient Settings, Cat Care/Shop, Playground & Sprite Sheet Window
    public class SettingsForm : Form
    {
        private readonly AppSettings _settings;
        private readonly AudioEngine _audio;
        private readonly CompanionManager _companion;
        private readonly float _dpi;

        // Custom seamless borderless header
        private Panel _headerPanel;
        private ModernSegmentedControl _navTabs;
        private ModernPillButton _soundTopBtn;
        private ModernPillButton _pauseTopBtn;
        private ModernCaptionButton _minBtn;
        private ModernCaptionButton _maxBtn;
        private ModernCaptionButton _closeBtn;
        private Bitmap _logoBmp;

        // Pages
        private Panel _contentHost;
        private Panel _homePage;
        private RoundedCardPanel _settingsCard;
        private HeroCatCanvas _heroCanvas;
        private CatCareControl _carePage;
        private PlaygroundControl _playPage;
        private SpriteSheetControl _sheetPage;

        // Modern Home Settings controls
        private Panel _ownerWrap;
        private TextBox _ownerBox;
        private ModernPillButton _previewGreetBtn;
        private readonly Dictionary<CoatId, PictureBox> _coatButtons = new Dictionary<CoatId, PictureBox>();
        private readonly ToolTip _toolTip = new ToolTip();
        private ModernPillButton _customFurBtn;
        private ModernPillButton _customEyeBtn;
        private ModernSlider _sizeSlider;
        private Label _sizeValLabel;
        private ModernSegmentedControl _cursorModeSeg;
        private ModernToggleRow _soundToggle;
        private ModernPillButton _testMeowBtn;
        private ModernSlider _volSlider;
        private Label _volValLabel;
        private ModernToggleRow _greetingsToggle;
        private ModernToggleRow _outlineToggle;
        private ModernToggleRow _shadowToggle;
        private ModernToggleRow _busyToggle;
        private ModernToggleRow _typingDeskToggle;
        private ModernToggleRow _rippleToggle;
        private ModernToggleRow _autoStartToggle;
        private ModernPillButton _quitBtn;
        private ModernPillButton _hideTrayBtn;

        private bool _updatingUi;
        private bool _allowRealClose;
        private int _activeTab = 0;

        public event Action SettingsChanged;
        public event Action PauseToggled;
        public event Action QuitRequested;

        public SettingsForm(AppSettings settings, AudioEngine audio, CompanionManager companion)
        {
            _settings = settings;
            _audio = audio;
            _companion = companion;

            AutoScaleMode = AutoScaleMode.None;
            using (Graphics g = CreateGraphics())
            {
                float rawDpi = MathUtil.Clamp(g.DpiX / 96f, 1.0f, 2.25f);
                Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
                float fitScale = Math.Min((wa.Width * 0.92f) / 1120f, (wa.Height * 0.90f) / 748f);
                _dpi = MathUtil.Clamp(Math.Min(rawDpi, fitScale), 0.85f, 2.0f);
            }

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            Text = "Cat cursor";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(S(1120), S(748));
            MinimumSize = new Size(S(980), S(680));
            BackColor = UiTheme.GradBottom;
            ForeColor = UiTheme.Ink;

            BuildHeader();
            BuildPages();
            SwitchTab(0);
            RefreshFromSettings();
            PerformResponsiveLayout();
        }

        private int S(float px) { return UiTheme.S(px, _dpi); }

        public void SetWindowIcon(Icon icon)
        {
            if (icon != null) Icon = icon;
        }

        public void ForceClose()
        {
            _allowRealClose = true;
            Close();
        }

        public void NotifyVolumeKey(int dir)
        {
            if (_playPage != null && _playPage.Visible)
            {
                _playPage.NotifyVolumeKey(dir);
            }
        }

        public void NotifyKeyDown(uint vkCode)
        {
            if (_playPage != null && _playPage.Visible)
            {
                _playPage.NotifyKeyDown(vkCode);
            }
        }

        public void NotifyKeyUp(uint vkCode)
        {
            if (_playPage != null && _playPage.Visible)
            {
                _playPage.NotifyKeyUp(vkCode);
            }
        }

        // Real-time screen-space hit-test used by OverlayForm so overlay NEVER sticks suppressed!
        public bool IsScreenPointInActivePlayground(int screenX, int screenY)
        {
            if (!Visible || WindowState == FormWindowState.Minimized || _activeTab != 2 || _playPage == null || !_playPage.Visible)
            {
                return false;
            }
            Rectangle screenRect = _playPage.RectangleToScreen(_playPage.ClientRectangle);
            return screenRect.Contains(screenX, screenY);
        }

        public void OpenTab(int index)
        {
            SwitchTab(index);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Win32Native.TryEnableRoundedCorners(Handle);
        }

        // Borderless native resize hit-test on window edges/corners
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32Native.WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                Point pt = PointToClient(new Point(m.LParam.ToInt32() & 0xFFFF, (m.LParam.ToInt32() >> 16) & 0xFFFF));
                int grip = S(7);
                bool left = pt.X <= grip;
                bool right = pt.X >= ClientSize.Width - grip;
                bool top = pt.Y <= grip;
                bool bottom = pt.Y >= ClientSize.Height - grip;

                if (top && left) { m.Result = (IntPtr)13; return; }
                if (top && right) { m.Result = (IntPtr)14; return; }
                if (bottom && left) { m.Result = (IntPtr)16; return; }
                if (bottom && right) { m.Result = (IntPtr)17; return; }
                if (left) { m.Result = (IntPtr)10; return; }
                if (right) { m.Result = (IntPtr)11; return; }
                if (top) { m.Result = (IntPtr)12; return; }
                if (bottom) { m.Result = (IntPtr)15; return; }
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowRealClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiTheme.PaintUnifiedGradient(e.Graphics, ClientRectangle, ClientSize.Height, 0);
            using (Pen border = new Pen(Color.FromArgb(215, 213, 206), Math.Max(1f, _dpi)))
            {
                e.Graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            PerformResponsiveLayout();
            Invalidate();
        }

        private void BuildHeader()
        {
            _headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(68),
                BackColor = Color.Transparent
            };

            // Paint seamless gradient + brand mark + subtle divider directly (zero text collision!)
            _headerPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                CatRenderer.ConfigureGraphics(g);
                UiTheme.PaintUnifiedGradient(g, _headerPanel.ClientRectangle, ClientSize.Height, 0);

                // Subtle bottom hairline fade
                using (Pen div = new Pen(Color.FromArgb(95, 210, 208, 200), Math.Max(1f, _dpi)))
                {
                    g.DrawLine(div, S(24), _headerPanel.Height - 1, _headerPanel.Width - S(24), _headerPanel.Height - 1);
                }

                // Brand cat mark + "Cat cursor" + pill "Win" badge
                int logoSz = S(32);
                int lx = S(24);
                int ly = (_headerPanel.Height - logoSz) / 2;
                if (_logoBmp != null)
                {
                    g.DrawImage(_logoBmp, lx, ly, logoSz, logoSz);
                }

                using (Font brandF = UiTheme.MakeFont(19f, _dpi, FontStyle.Bold, true))
                using (SolidBrush ink = new SolidBrush(UiTheme.Ink))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
                {
                    float tx = lx + logoSz + S(10);
                    SizeF brandSz = g.MeasureString("Cat cursor", brandF);
                    g.DrawString("Cat cursor", brandF, ink, new RectangleF(tx, 0, brandSz.Width + S(8), _headerPanel.Height), sf);

                    // Clean subtle Windows pill badge
                    float bx = tx + brandSz.Width + S(8);
                    float bw = S(64);
                    float bh = S(22);
                    RectangleF badgeR = new RectangleF(bx, (_headerPanel.Height - bh) * 0.5f + S(1), bw, bh);
                    using (GraphicsPath bp = CatRenderer.CreateRoundedRect(badgeR, bh * 0.5f))
                    using (SolidBrush bb = new SolidBrush(UiTheme.CardBg))
                    using (Pen bpen = new Pen(UiTheme.CardBorder, Math.Max(1f, _dpi)))
                    using (Font bf = UiTheme.MakeFont(10.5f, _dpi, FontStyle.Bold, true))
                    using (SolidBrush mub = new SolidBrush(UiTheme.Muted))
                    using (StringFormat csf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        g.FillPath(bb, bp);
                        g.DrawPath(bpen, bp);
                        g.DrawString("Windows", bf, mub, badgeR, csf);
                    }
                }
            };

            // Drag window from empty header area; double-click to maximize/restore
            _headerPanel.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (e.Clicks == 2) ToggleMaximize();
                    else
                    {
                        Win32Native.ReleaseCapture();
                        Win32Native.SendMessage(Handle, Win32Native.WM_NCLBUTTONDOWN, (IntPtr)Win32Native.HTCAPTION, IntPtr.Zero);
                    }
                }
            };

            // Center modern segmented navigation tabs (4 crisp tabs)
            _navTabs = new ModernSegmentedControl
            {
                DpiScale = _dpi,
                FontPx = 12.2f,
                Items = new string[] { "设置", "养猫与商城", "游乐场", "动作图鉴" },
                Size = new Size(S(366), S(38))
            };
            _navTabs.SelectedIndexChanged += delegate(int idx) { SwitchTab(idx); };

            // Right header pills + modern window caption controls
            _soundTopBtn = new ModernPillButton
            {
                DpiScale = _dpi,
                FontPx = 12f,
                Variant = PillStyle.Surface,
                Size = new Size(S(96), S(34)),
                Text = "声音 55%"
            };
            _soundTopBtn.Click += delegate
            {
                _settings.SoundEnabled = !_settings.SoundEnabled;
                RaiseSettingsChanged();
            };

            _pauseTopBtn = new ModernPillButton
            {
                DpiScale = _dpi,
                FontPx = 12f,
                Variant = PillStyle.Dark,
                Size = new Size(S(110), S(34)),
                Text = "运行中"
            };
            _pauseTopBtn.Click += delegate { if (PauseToggled != null) PauseToggled(); };

            _minBtn = new ModernCaptionButton(ModernCaptionButton.Kind.Minimize) { DpiScale = _dpi, Size = new Size(S(32), S(32)) };
            _maxBtn = new ModernCaptionButton(ModernCaptionButton.Kind.Maximize) { DpiScale = _dpi, Size = new Size(S(32), S(32)) };
            _closeBtn = new ModernCaptionButton(ModernCaptionButton.Kind.Close) { DpiScale = _dpi, Size = new Size(S(32), S(32)) };

            _minBtn.Click += delegate { WindowState = FormWindowState.Minimized; };
            _maxBtn.Click += delegate { ToggleMaximize(); };
            _closeBtn.Click += delegate { Hide(); };

            _toolTip.SetToolTip(_closeBtn, "最小化到右下角托盘继续运行");
            _toolTip.SetToolTip(_pauseTopBtn, "点击暂停/恢复 (快捷键 Ctrl+Alt+P)");

            _headerPanel.Controls.Add(_navTabs);
            _headerPanel.Controls.Add(_soundTopBtn);
            _headerPanel.Controls.Add(_pauseTopBtn);
            _headerPanel.Controls.Add(_minBtn);
            _headerPanel.Controls.Add(_maxBtn);
            _headerPanel.Controls.Add(_closeBtn);

            Controls.Add(_headerPanel);
        }

        private void ToggleMaximize()
        {
            WindowState = (WindowState == FormWindowState.Maximized) ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        private void BuildPages()
        {
            _contentHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent
            };
            Controls.Add(_contentHost);
            _contentHost.BringToFront();

            BuildHomePage();

            _carePage = new CatCareControl(_settings, _audio, _companion, _dpi);
            _carePage.Dock = DockStyle.Fill;
            _carePage.Visible = false;
            _carePage.StateMutated += delegate { RaiseSettingsChanged(); };

            _playPage = new PlaygroundControl(_settings, _audio, _dpi);
            _playPage.Dock = DockStyle.Fill;
            _playPage.Visible = false;
            _playPage.VolumeChanged += delegate { RaiseSettingsChanged(); };

            _sheetPage = new SpriteSheetControl(_settings, _dpi);
            _sheetPage.Dock = DockStyle.Fill;
            _sheetPage.Visible = false;

            _contentHost.Controls.Add(_homePage);
            _contentHost.Controls.Add(_carePage);
            _contentHost.Controls.Add(_playPage);
            _contentHost.Controls.Add(_sheetPage);
        }

        private void BuildHomePage()
        {
            _homePage = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent
            };
            _homePage.Paint += delegate(object s, PaintEventArgs e)
            {
                UiTheme.PaintUnifiedGradient(e.Graphics, _homePage.ClientRectangle, ClientSize.Height, _headerPanel.Height);
            };

            // Elevated rounded left settings card (#FAFAF8)
            _settingsCard = new RoundedCardPanel { DpiScale = _dpi };

            int padX = S(24);
            int cardInnerW = S(430);
            int y = S(16);

            // 0. Owner Name + Greeting Preview
            _settingsCard.Controls.Add(MakeSectionTitle("主人称呼", "问候与互动时对你的称呼", padX, y));
            y += S(22);

            int ownerW = cardInnerW - S(116);
            _ownerWrap = new BufferedOwnerBoxWrap
            {
                Location = new Point(padX, y),
                Size = new Size(ownerW, S(32)),
                BackColor = Color.Transparent
            };
            _ownerWrap.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                CatRenderer.ConfigureGraphics(g);
                g.Clear(UiTheme.CardBg);
                RectangleF rr = new RectangleF(1f, 1f, _ownerWrap.Width - 2f, _ownerWrap.Height - 2f);
                using (GraphicsPath gp = CatRenderer.CreateRoundedRect(rr, S(10)))
                using (SolidBrush fb = new SolidBrush(Color.FromArgb(242, 241, 236)))
                using (Pen bp = new Pen(UiTheme.CardBorder, Math.Max(1f, _dpi)))
                {
                    g.FillPath(fb, gp);
                    g.DrawPath(bp, gp);
                }
            };
            _ownerBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(242, 241, 236),
                ForeColor = UiTheme.Ink,
                Font = UiTheme.MakeFont(12.5f, _dpi, FontStyle.Bold),
                MaxLength = 16,
                Location = new Point(S(12), S(7)),
                Size = new Size(ownerW - S(24), S(18))
            };
            _ownerBox.TextChanged += delegate
            {
                if (_updatingUi) return;
                string txt = (_ownerBox.Text ?? "").Trim();
                _settings.OwnerName = txt.Length > 0 ? txt : "铲屎官";
                _settings.Save();
                if (_carePage != null) _carePage.Invalidate();
            };
            _ownerWrap.Controls.Add(_ownerBox);

            _previewGreetBtn = new ModernPillButton
            {
                DpiScale = _dpi,
                FontPx = 11.5f,
                Variant = PillStyle.Amber,
                Text = "测试问候",
                Location = new Point(padX + ownerW + S(10), y + S(1)),
                Size = new Size(S(106), S(30))
            };
            _previewGreetBtn.Click += delegate
            {
                string msg = _companion.PreviewCurrentTimeGreeting();
                _heroCanvas.ShowPreviewBubble(msg, 6.0f);
            };
            _settingsCard.Controls.Add(_ownerWrap);
            _settingsCard.Controls.Add(_previewGreetBtn);
            y += S(42);

            // 1. Coat Picker
            _settingsCard.Controls.Add(MakeSectionTitle("选择猫咪毛色", "Coat & Color", padX, y));
            y += S(22);

            CoatId[] coatOrder = new CoatId[] { CoatId.Black, CoatId.Orange, CoatId.Tuxedo, CoatId.White, CoatId.GreyTabby, CoatId.Calico, CoatId.Custom };
            int circleSz = S(46);
            int circleGap = (cardInnerW - circleSz * coatOrder.Length) / (coatOrder.Length - 1);
            for (int i = 0; i < coatOrder.Length; i++)
            {
                CoatId cid = coatOrder[i];
                PictureBox pb = new PictureBox
                {
                    Size = new Size(circleSz, circleSz),
                    Location = new Point(padX + i * (circleSz + circleGap), y),
                    BackColor = Color.Transparent,
                    Cursor = Cursors.Hand,
                    Tag = cid
                };
                pb.Paint += OnCoatButtonPaint;
                pb.Click += delegate { _settings.Coat = cid; RaiseSettingsChanged(); };
                _toolTip.SetToolTip(pb, CatCoat.Create(cid).DisplayNameCn + " · " + CatCoat.Create(cid).Name);
                _coatButtons[cid] = pb;
                _settingsCard.Controls.Add(pb);
            }
            y += circleSz + S(8);

            _customFurBtn = new ModernPillButton
            {
                DpiScale = _dpi,
                FontPx = 11f,
                Bold = false,
                Variant = PillStyle.Surface,
                Text = "自定义毛色",
                Location = new Point(padX, y),
                Size = new Size(S(112), S(27))
            };
            _customFurBtn.Click += delegate
            {
                using (ColorDialog dlg = new ColorDialog { Color = Color.FromArgb(_settings.CustomFurArgb), FullOpen = true })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _settings.CustomFurArgb = dlg.Color.ToArgb();
                        _settings.Coat = CoatId.Custom;
                        RaiseSettingsChanged();
                    }
                }
            };

            _customEyeBtn = new ModernPillButton
            {
                DpiScale = _dpi,
                FontPx = 11f,
                Bold = false,
                Variant = PillStyle.Surface,
                Text = "自定义眼色",
                Location = new Point(padX + S(120), y),
                Size = new Size(S(112), S(27))
            };
            _customEyeBtn.Click += delegate
            {
                using (ColorDialog dlg = new ColorDialog { Color = Color.FromArgb(_settings.CustomEyeArgb), FullOpen = true })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _settings.CustomEyeArgb = dlg.Color.ToArgb();
                        _settings.Coat = CoatId.Custom;
                        RaiseSettingsChanged();
                    }
                }
            };
            _settingsCard.Controls.Add(_customFurBtn);
            _settingsCard.Controls.Add(_customEyeBtn);
            y += S(35);

            // 2. Size Slider
            _settingsCard.Controls.Add(MakeSectionTitle("猫咪大小缩放", "Size", padX, y));
            _sizeValLabel = MakeValueReadout("100%", padX + cardInnerW - S(64), y);
            _settingsCard.Controls.Add(_sizeValLabel);
            y += S(20);

            _sizeSlider = new ModernSlider
            {
                DpiScale = _dpi,
                Minimum = 50,
                Maximum = 200,
                Value = 100,
                Location = new Point(padX - S(4), y),
                Size = new Size(cardInnerW + S(8), S(24))
            };
            _sizeSlider.ValueChanged += delegate(int val)
            {
                if (_updatingUi) return;
                _settings.Scale = val / 100f;
                RaiseSettingsChanged();
            };
            _settingsCard.Controls.Add(_sizeSlider);
            y += S(31);

            // 3. System Cursor Mode
            _settingsCard.Controls.Add(MakeSectionTitle("系统指针模式", "退出或暂停自动恢复", padX, y));
            y += S(22);

            _cursorModeSeg = new ModernSegmentedControl
            {
                DpiScale = _dpi,
                FontPx = 11.8f,
                UseAmberHighlight = true,
                Items = new string[] { "微光圆点", "隐藏指针", "保留箭头" },
                Location = new Point(padX, y),
                Size = new Size(cardInnerW, S(33))
            };
            _cursorModeSeg.SelectedIndexChanged += delegate(int idx)
            {
                if (_updatingUi) return;
                _settings.CursorMode = (CursorDisplayMode)idx;
                RaiseSettingsChanged();
            };
            _settingsCard.Controls.Add(_cursorModeSeg);
            y += S(41);

            // 4. Sound & Volume
            _settingsCard.Controls.Add(MakeSectionTitle("猫咪音效与音量", "Sounds", padX, y));
            _volValLabel = MakeValueReadout("55%", padX + cardInnerW - S(64), y);
            _settingsCard.Controls.Add(_volValLabel);
            y += S(21);

            _soundToggle = new ModernToggleRow
            {
                DpiScale = _dpi,
                Title = "启用拟真猫咪音效",
                Location = new Point(padX - S(6), y),
                Size = new Size(S(298), S(28))
            };
            _soundToggle.CheckedChanged += delegate(bool chk)
            {
                if (_updatingUi) return;
                _settings.SoundEnabled = chk;
                RaiseSettingsChanged();
            };

            _testMeowBtn = new ModernPillButton
            {
                DpiScale = _dpi,
                FontPx = 11.5f,
                Variant = PillStyle.Amber,
                Text = "试听喵一声",
                Location = new Point(padX + cardInnerW - S(112), y),
                Size = new Size(S(112), S(27))
            };
            _testMeowBtn.Click += delegate
            {
                _audio.PlayEvent(CatSoundEvent.MeowLoud);
                _heroCanvas.TriggerClip(ClipId.Meow);
            };
            _settingsCard.Controls.Add(_soundToggle);
            _settingsCard.Controls.Add(_testMeowBtn);
            y += S(29);

            _volSlider = new ModernSlider
            {
                DpiScale = _dpi,
                Minimum = 0,
                Maximum = 100,
                Value = 55,
                Location = new Point(padX - S(4), y),
                Size = new Size(cardInnerW + S(8), S(24))
            };
            _volSlider.ValueChanged += delegate(int val)
            {
                if (_updatingUi) return;
                _settings.Volume = val;
                RaiseSettingsChanged();
            };
            _settingsCard.Controls.Add(_volSlider);
            y += S(31);

            // 5. Preferences (7 sleek compact toggle switches)
            _settingsCard.Controls.Add(MakeSectionTitle("外观与陪伴偏好", "", padX, y));
            y += S(20);

            int toggleW = cardInnerW + S(10);
            int toggleH = S(24);
            _greetingsToggle = AddToggleRow(_settingsCard, "开启分时段问候与亲密度提醒", padX - S(6), y, toggleW, toggleH, delegate(bool v) { _settings.EnableCompanionGreetings = v; RaiseSettingsChanged(); });
            y += toggleH;
            _typingDeskToggle = AddToggleRow(_settingsCard, "打字时弹出电脑办公桌同步敲键盘", padX - S(6), y, toggleW, toggleH, delegate(bool v) { _settings.EnableTypingDesk = v; RaiseSettingsChanged(); });
            y += toggleH;
            _outlineToggle = AddToggleRow(_settingsCard, "白色贴纸描边", padX - S(6), y, toggleW, toggleH, delegate(bool v) { _settings.ShowStickerOutline = v; RaiseSettingsChanged(); });
            y += toggleH;
            _shadowToggle = AddToggleRow(_settingsCard, "地面柔和阴影", padX - S(6), y, toggleW, toggleH, delegate(bool v) { _settings.ShowShadow = v; RaiseSettingsChanged(); });
            y += toggleH;
            _busyToggle = AddToggleRow(_settingsCard, "系统繁忙自动显示额头加载环", padX - S(6), y, toggleW, toggleH, delegate(bool v) { _settings.AutoBusyLoading = v; RaiseSettingsChanged(); });
            y += toggleH;
            _rippleToggle = AddToggleRow(_settingsCard, "点击水波纹与追赶定位点", padX - S(6), y, toggleW, toggleH, delegate(bool v) { _settings.ShowClickRipples = v; _settings.ShowHotspotIndicator = v; RaiseSettingsChanged(); });
            y += toggleH;
            _autoStartToggle = AddToggleRow(_settingsCard, "Windows 开机自动启动（最小化至托盘）", padX - S(6), y, toggleW, toggleH, delegate(bool v)
            {
                _settings.StartWithWindows = v;
                StartupRegistryHelper.SetAutoStart(v);
                RaiseSettingsChanged();
            });
            y += toggleH + S(8);

            // Bottom action pills
            int halfBtnW = (cardInnerW - S(12)) / 2;
            _quitBtn = new ModernPillButton
            {
                DpiScale = _dpi,
                FontPx = 11.8f,
                Variant = PillStyle.DangerGhost,
                Text = "退出并恢复指针",
                Location = new Point(padX, y),
                Size = new Size(halfBtnW, S(34))
            };
            _quitBtn.Click += delegate { if (QuitRequested != null) QuitRequested(); };

            _hideTrayBtn = new ModernPillButton
            {
                DpiScale = _dpi,
                FontPx = 11.8f,
                Variant = PillStyle.Dark,
                Text = "最小化到托盘运行",
                Location = new Point(padX + halfBtnW + S(12), y),
                Size = new Size(halfBtnW, S(34))
            };
            _hideTrayBtn.Click += delegate { Hide(); };

            _settingsCard.Controls.Add(_quitBtn);
            _settingsCard.Controls.Add(_hideTrayBtn);

            // Right Hero Cat Showcase
            _heroCanvas = new HeroCatCanvas(_settings, _audio, _dpi);

            _homePage.Controls.Add(_settingsCard);
            _homePage.Controls.Add(_heroCanvas);
        }

        private Label MakeSectionTitle(string cn, string sub, int x, int y)
        {
            string full = string.IsNullOrEmpty(sub) ? cn : (cn + "   " + sub);
            return new Label
            {
                Text = full,
                UseMnemonic = false,
                Font = UiTheme.MakeFont(12.5f, _dpi, FontStyle.Bold),
                ForeColor = UiTheme.Ink,
                BackColor = Color.Transparent,
                Location = new Point(x, y),
                Size = new Size(S(350), S(22))
            };
        }

        private Label MakeValueReadout(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Font = UiTheme.MakeFont(12.5f, _dpi, FontStyle.Bold, true),
                ForeColor = UiTheme.Ink,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleRight,
                Location = new Point(x, y),
                Size = new Size(S(64), S(22))
            };
        }

        private ModernToggleRow AddToggleRow(Control parent, string title, int x, int y, int w, int h, Action<bool> onChanged)
        {
            ModernToggleRow row = new ModernToggleRow
            {
                DpiScale = _dpi,
                Title = title,
                Location = new Point(x, y),
                Size = new Size(w, h)
            };
            row.CheckedChanged += delegate(bool chk)
            {
                if (!_updatingUi) onChanged(chk);
            };
            parent.Controls.Add(row);
            return row;
        }

        private void PerformResponsiveLayout()
        {
            if (_headerPanel == null) return;
            int w = ClientSize.Width;

            // Header layout: centered tabs, right-aligned status pills + caption buttons
            int capY = (_headerPanel.Height - _closeBtn.Height) / 2;
            _closeBtn.Location = new Point(w - S(16) - _closeBtn.Width, capY);
            _maxBtn.Location = new Point(_closeBtn.Left - S(4) - _maxBtn.Width, capY);
            _minBtn.Location = new Point(_maxBtn.Left - S(4) - _minBtn.Width, capY);

            int btnY = (_headerPanel.Height - _pauseTopBtn.Height) / 2;
            _pauseTopBtn.Location = new Point(_minBtn.Left - S(16) - _pauseTopBtn.Width, btnY);
            _soundTopBtn.Location = new Point(_pauseTopBtn.Left - S(8) - _soundTopBtn.Width, btnY);

            int navX = Math.Max(S(268), (w - _navTabs.Width) / 2 - S(30));
            if (navX + _navTabs.Width > _soundTopBtn.Left - S(14))
            {
                navX = Math.Max(S(246), _soundTopBtn.Left - S(14) - _navTabs.Width);
            }
            _navTabs.Location = new Point(navX, (_headerPanel.Height - _navTabs.Height) / 2);

            // Home page 2-column layout
            if (_homePage != null && _settingsCard != null && _heroCanvas != null)
            {
                int contentH = Math.Max(S(600), ClientSize.Height - _headerPanel.Height);
                int padL = S(24);
                int padT = S(16);
                int padB = S(18);
                int cardW = S(478);
                int cardH = Math.Max(S(622), contentH - padT - padB);

                _settingsCard.Location = new Point(padL, padT);
                _settingsCard.Size = new Size(cardW, Math.Min(contentH - padT - padB, S(646)));

                int heroX = _settingsCard.Right + S(18);
                int heroW = Math.Max(S(360), ClientSize.Width - heroX - S(22));
                _heroCanvas.Location = new Point(heroX, padT);
                _heroCanvas.Size = new Size(heroW, contentH - padT - padB);
            }
        }

        private void OnCoatButtonPaint(object sender, PaintEventArgs e)
        {
            PictureBox pb = (PictureBox)sender;
            CoatId cid = (CoatId)pb.Tag;
            bool selected = (_settings.Coat == cid);
            CatCoat coat = CatCoat.Create(cid, Color.FromArgb(_settings.CustomFurArgb), Color.FromArgb(_settings.CustomEyeArgb));

            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);
            g.Clear(UiTheme.CardBg);

            float inset = 3f * _dpi;
            RectangleF ring = new RectangleF(inset, inset, pb.Width - inset * 2f, pb.Height - inset * 2f);
            using (SolidBrush bg = new SolidBrush(selected ? UiTheme.AmberTint : Color.FromArgb(241, 240, 236)))
            {
                g.FillEllipse(bg, ring);
            }

            int headSz = (int)(pb.Width * 0.74f);
            int off = (pb.Width - headSz) / 2;
            using (Bitmap head = CatRenderer.RenderCatHeadBitmap(coat, Math.Max(32, headSz), false))
            {
                g.DrawImage(head, off, off, headSz, headSz);
            }

            if (selected)
            {
                using (Pen ap = new Pen(UiTheme.Amber, Math.Max(2.2f, 2.8f * _dpi)))
                {
                    g.DrawEllipse(ap, ring);
                }
            }
            else
            {
                using (Pen bp = new Pen(UiTheme.CardBorder, Math.Max(1f, 1.2f * _dpi)))
                {
                    g.DrawEllipse(bp, ring);
                }
            }
        }

        private void SwitchTab(int tab)
        {
            _activeTab = tab;
            _navTabs.SelectedIndex = tab;
            _homePage.Visible = (tab == 0);
            _carePage.Visible = (tab == 1);
            _playPage.Visible = (tab == 2);
            _sheetPage.Visible = (tab == 3);

            if (tab == 1) _carePage.SyncSettings();
            if (tab == 2) _playPage.SyncSettings();
            if (tab == 3) _sheetPage.SyncSettings();
            PerformResponsiveLayout();
        }

        public void RefreshFromSettings()
        {
            _updatingUi = true;
            try
            {
                CatCoat coat = _settings.CreateActiveCoat();

                if (_logoBmp != null) _logoBmp.Dispose();
                _logoBmp = CatRenderer.RenderCatHeadBitmap(coat, Math.Max(48, S(48)), true);
                _headerPanel.Invalidate();

                _soundTopBtn.Text = _settings.SoundEnabled ? ("声音 " + _settings.Volume + "%") : "已静音";
                _soundTopBtn.Variant = _settings.SoundEnabled ? PillStyle.Surface : PillStyle.Ghost;
                _soundTopBtn.Invalidate();

                _pauseTopBtn.Text = _settings.Paused ? "已暂停" : "运行中";
                _pauseTopBtn.Variant = _settings.Paused ? PillStyle.Amber : PillStyle.Dark;
                _pauseTopBtn.DotColor = _settings.Paused ? Color.FromArgb(145, 96, 8) : Color.FromArgb(74, 222, 128);
                _pauseTopBtn.Invalidate();

                foreach (PictureBox pb in _coatButtons.Values) pb.Invalidate();

                _customFurBtn.SwatchColor = Color.FromArgb(_settings.CustomFurArgb);
                _customFurBtn.Invalidate();
                _customEyeBtn.SwatchColor = Color.FromArgb(_settings.CustomEyeArgb);
                _customEyeBtn.Invalidate();

                int sizePct = Math.Max(50, Math.Min(200, (int)Math.Round(_settings.Scale * 100f)));
                _sizeSlider.Value = sizePct;
                _sizeValLabel.Text = sizePct + "%";

                _cursorModeSeg.SelectedIndex = (int)_settings.CursorMode;

                _soundToggle.Checked = _settings.SoundEnabled;
                _volSlider.Value = Math.Max(0, Math.Min(100, _settings.Volume));
                _volValLabel.Text = _settings.Volume + "%";

                if (_ownerBox != null && _ownerBox.Text != _settings.OwnerName)
                {
                    _ownerBox.Text = _settings.OwnerName;
                }

                _greetingsToggle.Checked = _settings.EnableCompanionGreetings;
                _typingDeskToggle.Checked = _settings.EnableTypingDesk;
                _outlineToggle.Checked = _settings.ShowStickerOutline;
                _shadowToggle.Checked = _settings.ShowShadow;
                _busyToggle.Checked = _settings.AutoBusyLoading;
                _rippleToggle.Checked = _settings.ShowClickRipples;
                _autoStartToggle.Checked = _settings.StartWithWindows;

                _heroCanvas.SyncSettings();
                _carePage.SyncSettings();
                _playPage.SyncSettings();
                _sheetPage.SyncSettings();
            }
            finally
            {
                _updatingUi = false;
            }
        }

        private void RaiseSettingsChanged()
        {
            if (SettingsChanged != null) SettingsChanged();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_logoBmp != null) _logoBmp.Dispose();
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
