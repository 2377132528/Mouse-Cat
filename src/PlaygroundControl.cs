using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CatCursor
{
    // Interactive sandbox mirroring https://cat-cursor-xi.vercel.app/#play
    public class PlaygroundControl : Control
    {
        private class ActionButtonDef
        {
            public string Label;
            public string SubLabel;
            public ClipId PreviewClip;
            public float PreviewU;
            public string ActionKey;
            public RectangleF Bounds;
        }

        private readonly AppSettings _settings;
        private readonly AudioEngine _audio;
        private readonly float _dpi;
        private readonly CatController _cat = new CatController();
        private readonly CatSkeleton _skel = new CatSkeleton();
        private readonly CatSkeleton _thumbSkel = new CatSkeleton();
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly Timer _timer;

        private CatCoat _coat;
        private double _lastSec;
        private PointF _mousePos = new PointF(420f, 240f);
        private bool _mouseInside;

        // Interactive Amber Yarn Ball physics
        private PointF _yarnPos = new PointF(560f, 260f);
        private PointF _yarnVel = new PointF(0f, 0f);
        private float _yarnAngle = 0f;
        private float YarnRadius { get { return 24f * _dpi; } }
        private readonly PointF[] _yarnTail = new PointF[10];
        private bool _draggingYarn;
        private PointF _yarnGrabOffset;

        // Interactive meow.txt desktop file
        private PointF _filePos = new PointF(880f, 62f);
        private bool _draggingFile;
        private PointF _fileGrabOffset;
        private bool _toysPlaced;
        private DateTime _lastFileClick = DateTime.MinValue;
        private Form _meowNoteForm;

        // Demo path / auto-walk & volume slider
        private float _demoWalkTimer;
        private float _demoWalkAngle;
        private float _volumeBarVisibleTimer;
        private bool _draggingVolumeBar;
        private int _hoverButtonIndex = -1;

        private readonly List<ActionButtonDef> _buttons = new List<ActionButtonDef>();
        private readonly Bitmap[] _thumbCache = new Bitmap[11];
        private CoatId _cachedCoatId = (CoatId)(-1);
        private int _cachedFurArgb;
        private int _cachedEyeArgb;

        public event Action<bool> HoverStateChanged;
        public event Action VolumeChanged;

        public PlaygroundControl(AppSettings settings, AudioEngine audio, float dpiScale)
        {
            _settings = settings;
            _audio = audio;
            _dpi = dpiScale;
            _coat = settings.CreateActiveCoat();

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.GradBottom;
            TabStop = true;

            InitButtons();
            InitYarnTail();

            _cat.Scale = 1.05f;
            _cat.Initialize(380f, 230f);
            _cat.SoundTriggered += OnCatSound;
            _cat.LoopSoundChanged += OnCatLoop;
            _cat.PawHit += OnCatPawHit;

            _clock.Start();
            _lastSec = _clock.Elapsed.TotalSeconds;

            _timer = new Timer();
            _timer.Interval = 16;
            _timer.Tick += OnTick;
            _timer.Start();
        }

        private void InitButtons()
        {
            _buttons.Clear();
            _buttons.Add(new ActionButtonDef { Label = "Move",         SubLabel = "移动",   PreviewClip = ClipId.Walk,     PreviewU = 0.25f, ActionKey = "move" });
            _buttons.Add(new ActionButtonDef { Label = "Left click",   SubLabel = "左键",   PreviewClip = ClipId.PawLeft,  PreviewU = 0.40f, ActionKey = "left" });
            _buttons.Add(new ActionButtonDef { Label = "Right click",  SubLabel = "右键",   PreviewClip = ClipId.PawRight, PreviewU = 0.40f, ActionKey = "right" });
            _buttons.Add(new ActionButtonDef { Label = "Middle click", SubLabel = "中键",   PreviewClip = ClipId.PawBoth,  PreviewU = 0.35f, ActionKey = "middle" });
            _buttons.Add(new ActionButtonDef { Label = "Drag yarn",    SubLabel = "拖毛球", PreviewClip = ClipId.Stretch,  PreviewU = 0.25f, ActionKey = "drag" });
            _buttons.Add(new ActionButtonDef { Label = "Load (L)",     SubLabel = "加载",   PreviewClip = ClipId.Loading,  PreviewU = 0.30f, ActionKey = "load" });
            _buttons.Add(new ActionButtonDef { Label = "Scroll",       SubLabel = "滚轮",   PreviewClip = ClipId.Roll,     PreviewU = 0.20f, ActionKey = "scroll" });
            _buttons.Add(new ActionButtonDef { Label = "Volume",       SubLabel = "音量喵", PreviewClip = ClipId.Meow,     PreviewU = 0.45f, ActionKey = "volume" });
            _buttons.Add(new ActionButtonDef { Label = "Shake gently", SubLabel = "轻晃",   PreviewClip = ClipId.PurrTurn, PreviewU = 0.35f, ActionKey = "purr" });
            _buttons.Add(new ActionButtonDef { Label = "Shake hard",   SubLabel = "猛晃",   PreviewClip = ClipId.SpinFall, PreviewU = 0.55f, ActionKey = "spin" });
            _buttons.Add(new ActionButtonDef { Label = "Rest",         SubLabel = "打盹",   PreviewClip = ClipId.Sleep,    PreviewU = 0.35f, ActionKey = "rest" });
        }

        private void InitYarnTail()
        {
            for (int i = 0; i < _yarnTail.Length; i++)
            {
                _yarnTail[i] = new PointF(_yarnPos.X + YarnRadius + i * 7f, _yarnPos.Y + 12f + (float)Math.Sin(i * 0.6f) * 3f);
            }
        }

        public void SyncSettings()
        {
            _coat = _settings.CreateActiveCoat();
            _cat.Scale = MathUtil.Clamp(_settings.Scale, 0.7f, 1.55f) * _dpi;
            _cat.EnableTypingDesk = _settings.EnableTypingDesk;
            RebuildThumbCacheIfNeeded();
            Invalidate();
        }

        public void NotifyVolumeKey(int dir)
        {
            _volumeBarVisibleTimer = 3.2f;
            _cat.TriggerMeow(dir >= 0);
        }

        public void NotifyKeyDown(uint vkCode)
        {
            if (Visible && _settings.EnableTypingDesk)
            {
                _cat.OnKeyDown(vkCode);
            }
        }

        public void NotifyKeyUp(uint vkCode)
        {
            _cat.OnKeyUp(vkCode);
        }

        private void OnCatSound(CatSoundEvent ev)
        {
            if (Visible) _audio.PlayEvent(ev);
        }

        private void OnCatLoop(string name, bool active)
        {
            if (Visible) _audio.SetLoop(name, active);
        }

        private void OnCatPawHit(float hx, float hy, bool both)
        {
            // Swat yarn ball if nearby!
            float dx = _yarnPos.X - hx;
            float dy = _yarnPos.Y - hy;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist < YarnRadius + 58f)
            {
                float nx = dist > 1f ? dx / dist : (float)Math.Cos(_cat.HeadingYaw);
                float ny = dist > 1f ? dy / dist : (float)Math.Sin(_cat.HeadingYaw);
                float impulse = both ? 560f : 410f;
                _yarnVel.X += nx * impulse;
                _yarnVel.Y += ny * impulse;
            }
        }

        private void RebuildThumbCacheIfNeeded()
        {
            if (_cachedCoatId == _settings.Coat &&
                _cachedFurArgb == _settings.CustomFurArgb &&
                _cachedEyeArgb == _settings.CustomEyeArgb &&
                _thumbCache[0] != null)
            {
                return;
            }
            _cachedCoatId = _settings.Coat;
            _cachedFurArgb = _settings.CustomFurArgb;
            _cachedEyeArgb = _settings.CustomEyeArgb;

            for (int i = 0; i < _buttons.Count; i++)
            {
                if (_thumbCache[i] != null) _thumbCache[i].Dispose();
                Bitmap bmp = new Bitmap(78, 72, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    float yaw = (_buttons[i].PreviewClip == ClipId.PurrTurn || _buttons[i].PreviewClip == ClipId.Meow) ? 1.75f : 2.35f;
                    CatPose p = CatAnimations.Evaluate(_buttons[i].PreviewClip, _buttons[i].PreviewU, yaw, 0.2f, true, 1f);
                    CatRenderer.Render(g, p, _thumbSkel, _coat, 39f, 54f, 0.62f, true, true, false);
                }
                _thumbCache[i] = bmp;
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                SetHoverInside(false);
                _audio.StopAllLoops();
            }
            else
            {
                SyncSettings();
                LayoutDockButtons();
                EnsureToysPlaced();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutDockButtons();
            EnsureToysPlaced();
            if (_toysPlaced)
            {
                if (_filePos.X > Width - 76f) _filePos.X = Math.Max(40f, Width - 102f);
                if (_yarnPos.X > Width - 40f) _yarnPos.X = Width * 0.60f;
            }
        }

        private void EnsureToysPlaced()
        {
            if (_toysPlaced || Width < 360 || Height < 260) return;
            _toysPlaced = true;
            _filePos = new PointF(Width - 108f * _dpi, 48f * _dpi);
            _yarnPos = new PointF(Width * 0.62f, (Height - 110f * _dpi) * 0.50f);
            _yarnVel = new PointF(0f, 0f);
            _mousePos = new PointF(Width * 0.42f, (Height - 110f * _dpi) * 0.50f);
            _cat.Initialize(_mousePos.X, _mousePos.Y);
            InitYarnTail();
        }

        private void LayoutDockButtons()
        {
            if (_buttons.Count == 0 || Width <= 0) return;
            float d = _dpi;
            float marginX = 20f * d;
            float availW = Math.Max(260f * d, Width - marginX * 2f);
            float cellW = availW / _buttons.Count;
            float btnH = 96f * d;
            float y = Height - btnH - 12f * d;

            for (int i = 0; i < _buttons.Count; i++)
            {
                _buttons[i].Bounds = new RectangleF(marginX + i * cellW, y, cellW, btnH);
            }
        }

        private RectangleF GetVolumeBarRect()
        {
            return new RectangleF(22f * _dpi, Math.Max(48f * _dpi, (Height - 280f * _dpi) * 0.42f), 26f * _dpi, 180f * _dpi);
        }

        private RectangleF GetFileRect()
        {
            return new RectangleF(_filePos.X, _filePos.Y, 68f * _dpi, 84f * _dpi);
        }

        private void SetHoverInside(bool inside)
        {
            if (_mouseInside == inside) return;
            _mouseInside = inside;
            if (inside)
            {
                Cursor = Cursors.Default;
            }
            if (HoverStateChanged != null) HoverStateChanged(inside);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            SetHoverInside(true);
            Focus();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverButtonIndex = -1;
            _draggingVolumeBar = false;
            SetHoverInside(false);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _mousePos = new PointF(e.X, e.Y);
            _demoWalkTimer = 0f;

            if (_draggingVolumeBar)
            {
                UpdateVolumeFromY(e.Y);
                return;
            }

            if (_draggingYarn)
            {
                _yarnPos = new PointF(
                    MathUtil.Clamp(e.X - _yarnGrabOffset.X, YarnRadius + 8f, Width - YarnRadius - 8f),
                    MathUtil.Clamp(e.Y - _yarnGrabOffset.Y, YarnRadius + 8f, Height - 125f));
                _yarnVel = new PointF(0f, 0f);
                return;
            }

            if (_draggingFile)
            {
                _filePos = new PointF(
                    MathUtil.Clamp(e.X - _fileGrabOffset.X, 12f, Width - 76f),
                    MathUtil.Clamp(e.Y - _fileGrabOffset.Y, 12f, Height - 190f));
                return;
            }

            _hoverButtonIndex = HitTestDock(e.X, e.Y);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            _mousePos = new PointF(e.X, e.Y);
            _demoWalkTimer = 0f;

            // 1. Volume slider check
            if (_volumeBarVisibleTimer > 0f && GetVolumeBarRect().Contains(e.X, e.Y))
            {
                _draggingVolumeBar = true;
                UpdateVolumeFromY(e.Y);
                return;
            }

            // 2. Bottom 11 action dock buttons
            int btnIdx = HitTestDock(e.X, e.Y);
            if (btnIdx >= 0 && e.Button == MouseButtons.Left)
            {
                TriggerDockButton(_buttons[btnIdx].ActionKey);
                return;
            }

            // 3. meow.txt desktop file
            if (GetFileRect().Contains(e.X, e.Y))
            {
                if (e.Button == MouseButtons.Right)
                {
                    _cat.OnRightDown(e.X, e.Y);
                    ShowFileContextMenu(e.Location);
                    return;
                }
                if (e.Button == MouseButtons.Left)
                {
                    if ((DateTime.UtcNow - _lastFileClick).TotalMilliseconds < 380)
                    {
                        OpenMeowTxtDialog();
                        _lastFileClick = DateTime.MinValue;
                    }
                    else
                    {
                        _lastFileClick = DateTime.UtcNow;
                        _draggingFile = true;
                        _fileGrabOffset = new PointF(e.X - _filePos.X, e.Y - _filePos.Y);
                    }
                    _cat.OnLeftDown(e.X, e.Y);
                    return;
                }
            }

            // 4. Amber Yarn Ball grab
            float ydx = e.X - _yarnPos.X;
            float ydy = e.Y - _yarnPos.Y;
            if (e.Button == MouseButtons.Left && (ydx * ydx + ydy * ydy) <= (YarnRadius + 8f) * (YarnRadius + 8f))
            {
                _draggingYarn = true;
                _yarnGrabOffset = new PointF(ydx, ydy);
                _cat.OnLeftDown(e.X, e.Y);
                _cat.TriggerDemoAction(ClipId.Stretch);
                return;
            }

            // 5. General canvas clicks
            if (e.Button == MouseButtons.Left) _cat.OnLeftDown(e.X, e.Y);
            else if (e.Button == MouseButtons.Right) _cat.OnRightDown(e.X, e.Y);
            else if (e.Button == MouseButtons.Middle) _cat.OnMiddleDown(e.X, e.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _draggingVolumeBar = false;
            if (_draggingYarn)
            {
                _draggingYarn = false;
                _cat.OnLeftUp(e.X, e.Y);
                return;
            }
            if (_draggingFile)
            {
                _draggingFile = false;
                _cat.OnLeftUp(e.X, e.Y);
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                _cat.OnLeftUp(e.X, e.Y);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            _cat.OnScroll(e.Delta);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_volumeBarVisibleTimer > 0f && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right))
            {
                _settings.Volume = Math.Min(100, _settings.Volume + 5);
                _volumeBarVisibleTimer = 3.5f;
                if (VolumeChanged != null) VolumeChanged();
                _cat.TriggerMeow(true);
            }
            else if (_volumeBarVisibleTimer > 0f && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left))
            {
                _settings.Volume = Math.Max(0, _settings.Volume - 5);
                _volumeBarVisibleTimer = 3.5f;
                if (VolumeChanged != null) VolumeChanged();
                _cat.TriggerMeow(false);
            }
        }

        private void UpdateVolumeFromY(float y)
        {
            RectangleF r = GetVolumeBarRect();
            float frac = 1f - MathUtil.Clamp01((y - r.Top) / r.Height);
            int nextVol = (int)Math.Round(frac * 100f);
            bool louder = nextVol >= _settings.Volume;
            if (nextVol != _settings.Volume)
            {
                _settings.Volume = nextVol;
                _settings.SoundEnabled = nextVol > 0;
                if (VolumeChanged != null) VolumeChanged();
                if (_cat.CurrentClip != ClipId.Meow) _cat.TriggerMeow(louder);
            }
            _volumeBarVisibleTimer = 4.0f;
        }

        private void TriggerDockButton(string key)
        {
            switch (key)
            {
                case "move":
                    _demoWalkTimer = 2.6f;
                    _demoWalkAngle = 0f;
                    break;
                case "left":
                    _cat.TriggerDemoAction(ClipId.PawLeft);
                    break;
                case "right":
                    _cat.TriggerDemoAction(ClipId.PawRight);
                    break;
                case "middle":
                    _cat.TriggerDemoAction(ClipId.PawBoth);
                    break;
                case "drag":
                    _mousePos = new PointF(_yarnPos.X, _yarnPos.Y);
                    _cat.TriggerDemoAction(ClipId.Stretch);
                    break;
                case "load":
                    _cat.TriggerDemoAction(ClipId.Loading);
                    break;
                case "scroll":
                    _cat.TriggerDemoAction(ClipId.Roll);
                    break;
                case "volume":
                    _volumeBarVisibleTimer = 4.5f;
                    _cat.TriggerMeow(true);
                    break;
                case "purr":
                    _cat.TriggerDemoAction(ClipId.PurrTurn);
                    break;
                case "spin":
                    _cat.TriggerDemoAction(ClipId.SpinFall);
                    break;
                case "rest":
                    _cat.TriggerDemoAction(ClipId.LieDown);
                    break;
            }
        }

        private int HitTestDock(int x, int y)
        {
            for (int i = 0; i < _buttons.Count; i++)
            {
                if (_buttons[i].Bounds.Contains(x, y)) return i;
            }
            return -1;
        }

        private void ShowFileContextMenu(Point pt)
        {
            ContextMenuStrip cms = new ContextMenuStrip();
            cms.Items.Add("打开 (Open)", null, delegate { OpenMeowTxtDialog(); });
            cms.Items.Add("文件信息 (Get Info)", null, delegate
            {
                MessageBox.Show(
                    "meow.txt Info\n\nKind: Plain Text Document\nSize: 74 bytes\nWhere: Windows Desktop · Cat Cursor Playground\nTags: Cat, Yarn, Nap",
                    "meow.txt Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add("重置毛球与文件位置 (Reset Toys)", null, delegate
            {
                _filePos = new PointF(Math.Max(140f, Width - 96f), 28f);
                _yarnPos = new PointF(Width * 0.56f, Height * 0.45f);
                _yarnVel = new PointF(0f, 0f);
                InitYarnTail();
            });
            cms.Show(this, pt);
        }

        private void OpenMeowTxtDialog()
        {
            if (_meowNoteForm != null && !_meowNoteForm.IsDisposed)
            {
                _meowNoteForm.Activate();
                return;
            }
            Form f = new Form
            {
                Text = "meow.txt",
                Size = new Size(340, 270),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.FromArgb(246, 246, 243)
            };
            TextBox tb = new TextBox
            {
                Multiline = true,
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(246, 246, 243),
                ForeColor = Color.FromArgb(20, 20, 20),
                Font = new Font("Segoe UI", 11.5f),
                Padding = new Padding(16),
                Text = "meow\r\nmeow meow\r\nmeow meow meow\r\n\r\nTo do\r\n1. Nap\r\n2. Catch the yarn\r\n3. Nap again"
            };
            Panel pad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18) };
            pad.Controls.Add(tb);
            f.Controls.Add(pad);
            _meowNoteForm = f;
            f.Show(FindForm());
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!Visible) return;
            double now = _clock.Elapsed.TotalSeconds;
            float dt = MathUtil.Clamp((float)(now - _lastSec), 0.001f, 0.05f);
            _lastSec = now;

            if (_volumeBarVisibleTimer > 0f) _volumeBarVisibleTimer -= dt;

            PointF target = _mousePos;
            if (_demoWalkTimer > 0f)
            {
                _demoWalkTimer -= dt;
                _demoWalkAngle += dt * 2.8f;
                float cx = Width * 0.48f;
                float cy = (Height - 110f) * 0.48f;
                target = new PointF(cx + (float)Math.Cos(_demoWalkAngle) * 140f, cy + (float)Math.Sin(_demoWalkAngle) * 72f);
            }

            _cat.Update(target.X, target.Y, dt, false);
            UpdateYarnPhysics(dt);
            Invalidate();
        }

        private void UpdateYarnPhysics(float dt)
        {
            if (!_draggingYarn)
            {
                // Push yarn when cat walks into it
                float dx = _yarnPos.X - _cat.CatX;
                float dy = _yarnPos.Y - _cat.CatY;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                float minDist = YarnRadius + 24f * _cat.Scale;
                if (dist < minDist && dist > 0.1f && (_cat.CurrentClip == ClipId.Walk || _cat.CurrentClip == ClipId.Run))
                {
                    float nx = dx / dist;
                    float ny = dy / dist;
                    _yarnVel.X += nx * 240f * dt * 6f;
                    _yarnVel.Y += ny * 240f * dt * 6f;
                }

                _yarnPos.X += _yarnVel.X * dt;
                _yarnPos.Y += _yarnVel.Y * dt;
                float spd = (float)Math.Sqrt(_yarnVel.X * _yarnVel.X + _yarnVel.Y * _yarnVel.Y);
                _yarnAngle += (_yarnVel.X >= 0f ? 1f : -1f) * (spd / YarnRadius) * dt;

                // Smooth damping
                float damp = (float)Math.Exp(-2.6f * dt);
                _yarnVel.X *= damp;
                _yarnVel.Y *= damp;

                // Soft bounds bounce
                float minX = YarnRadius + 16f;
                float maxX = Math.Max(minX + 10f, Width - YarnRadius - 16f);
                float minY = YarnRadius + 16f;
                float maxY = Math.Max(minY + 10f, Height - 122f - YarnRadius);

                if (_yarnPos.X < minX) { _yarnPos.X = minX; _yarnVel.X = Math.Abs(_yarnVel.X) * 0.65f; }
                if (_yarnPos.X > maxX) { _yarnPos.X = maxX; _yarnVel.X = -Math.Abs(_yarnVel.X) * 0.65f; }
                if (_yarnPos.Y < minY) { _yarnPos.Y = minY; _yarnVel.Y = Math.Abs(_yarnVel.Y) * 0.65f; }
                if (_yarnPos.Y > maxY) { _yarnPos.Y = maxY; _yarnVel.Y = -Math.Abs(_yarnVel.Y) * 0.65f; }
            }

            // Spring-chain trailing yarn tail
            _yarnTail[0] = new PointF(_yarnPos.X + (float)Math.Cos(_yarnAngle) * (YarnRadius * 0.72f), _yarnPos.Y + YarnRadius * 0.62f);
            const float segDist = 7.5f;
            for (int i = 1; i < _yarnTail.Length; i++)
            {
                float dx = _yarnTail[i].X - _yarnTail[i - 1].X;
                float dy = _yarnTail[i].Y - _yarnTail[i - 1].Y;
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d > segDist && d > 0.001f)
                {
                    _yarnTail[i] = new PointF(
                        _yarnTail[i - 1].X + dx / d * segDist,
                        _yarnTail[i - 1].Y + dy / d * segDist);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);
            RebuildThumbCacheIfNeeded();

            // Seamless unified vertical gradient matching header & main window
            Form f = FindForm();
            int totalH = f != null ? f.ClientSize.Height : Height;
            Point locInForm = f != null ? f.PointToClient(PointToScreen(Point.Empty)) : Point.Empty;
            UiTheme.PaintUnifiedGradient(g, ClientRectangle, totalH, locInForm.Y);

            // Subtle hint pill at top-left
            using (Font hf = UiTheme.MakeFont(12f, _dpi, FontStyle.Regular))
            using (SolidBrush hb = new SolidBrush(UiTheme.Muted))
            {
                g.DrawString("在这里自由移动、点击、滚轮、拖毛球、轻晃(呼噜)/猛晃(晕倒)，或直接敲键盘让猫咪弹出电脑办公桌同步敲击！", hf, hb, 24f * _dpi, 14f * _dpi);
            }

            // 1. Draggable meow.txt file icon
            DrawMeowFile(g);

            // 2. Interactive Amber Yarn Ball
            CatRenderer.RenderYarnBall(g, _yarnPos.X, _yarnPos.Y, YarnRadius, _yarnAngle, _yarnTail);

            // 3. Bottom 11 Action Buttons Dock
            DrawActionDock(g);

            // 4. Vertical Volume Slider (when active)
            if (_volumeBarVisibleTimer > 0f)
            {
                DrawVolumeSlider(g);
            }

            // 5. Click ripples
            for (int i = 0; i < _cat.Ripples.Count; i++)
            {
                ClickRipple rp = _cat.Ripples[i];
                float u = MathUtil.Clamp01(rp.Age / rp.Duration);
                float rad = (5f + u * 20f) * _cat.Scale;
                int a = (int)((1f - u) * 165f);
                using (Pen p = new Pen(Color.FromArgb(a, 233, 181, 58), 2f))
                {
                    g.DrawEllipse(p, rp.X - rad, rp.Y - rad * 0.52f, rad * 2f, rad * 1.04f);
                }
            }

            // 6. Playground Cat (with live office desk when typing!)
            CatRenderer.Render(
                g,
                _cat.CurrentPose,
                _skel,
                _coat,
                _cat.CatX,
                _cat.CatY,
                _cat.Scale,
                _settings.ShowStickerOutline,
                _settings.ShowShadow,
                false,
                _cat.DeskState);
        }

        private void DrawMeowFile(Graphics g)
        {
            float d = _dpi;
            float x = _filePos.X;
            float y = _filePos.Y;
            float w = 52f * d;
            float h = 62f * d;
            float fold = 14f * d;

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(24, 0, 0, 0)))
            {
                g.FillRectangle(sh, x + 8f * d, y + 6f * d, w, h);
            }

            PointF[] doc = new PointF[]
            {
                new PointF(x + 6f * d, y),
                new PointF(x + 6f * d + w - fold, y),
                new PointF(x + 6f * d + w, y + fold),
                new PointF(x + 6f * d + w, y + h),
                new PointF(x + 6f * d, y + h)
            };
            using (SolidBrush paper = new SolidBrush(UiTheme.CardBg))
            using (Pen border = new Pen(UiTheme.CardBorder, Math.Max(1.2f, 1.3f * d)))
            {
                g.FillPolygon(paper, doc);
                g.DrawPolygon(border, doc);
            }
            PointF[] corner = new PointF[]
            {
                new PointF(x + 6f * d + w - fold, y),
                new PointF(x + 6f * d + w - fold, y + fold),
                new PointF(x + 6f * d + w, y + fold)
            };
            using (SolidBrush cf = new SolidBrush(Color.FromArgb(232, 231, 226)))
            using (Pen border = new Pen(UiTheme.CardBorder, Math.Max(1.1f, 1.2f * d)))
            {
                g.FillPolygon(cf, corner);
                g.DrawPolygon(border, corner);
            }
            using (Pen lp = new Pen(Color.FromArgb(208, 207, 202), Math.Max(1.8f, 2.2f * d)))
            {
                g.DrawLine(lp, x + 15f * d, y + 20f * d, x + 46f * d, y + 20f * d);
                g.DrawLine(lp, x + 15f * d, y + 27f * d, x + 49f * d, y + 27f * d);
                g.DrawLine(lp, x + 15f * d, y + 34f * d, x + 42f * d, y + 34f * d);
            }
            using (Font tf = UiTheme.MakeFont(11f, d, FontStyle.Bold, true))
            using (SolidBrush tb = new SolidBrush(UiTheme.Subtle))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
            {
                g.DrawString("TXT", tf, tb, new RectangleF(x + 6f * d, y + 43f * d, w, 16f * d), sf);
                using (Font lf = UiTheme.MakeFont(12f, d, FontStyle.Regular, true))
                using (SolidBrush lb = new SolidBrush(UiTheme.Ink))
                {
                    g.DrawString("meow.txt", lf, lb, new RectangleF(x - 10f * d, y + h + 5f * d, w + 32f * d, 20f * d), sf);
                }
            }
        }

        private void DrawActionDock(Graphics g)
        {
            for (int i = 0; i < _buttons.Count; i++)
            {
                ActionButtonDef b = _buttons[i];
                bool isActive = IsActionActive(b.ActionKey);
                bool isHover = (i == _hoverButtonIndex);

                float d = _dpi;
                float cx = b.Bounds.X + b.Bounds.Width * 0.5f;
                float cy = b.Bounds.Y + 48f * d;

                if (isActive)
                {
                    using (SolidBrush ab = new SolidBrush(UiTheme.Amber))
                    {
                        g.FillEllipse(ab, cx - 28f * d, cy - 2f * d, 56f * d, 20f * d);
                    }
                }
                else if (isHover)
                {
                    using (SolidBrush hb = new SolidBrush(Color.FromArgb(222, 220, 214)))
                    {
                        g.FillEllipse(hb, cx - 26f * d, cy - 1f * d, 52f * d, 18f * d);
                    }
                }

                if (_thumbCache[i] != null)
                {
                    float tw = 76f * d;
                    float th = 70f * d;
                    g.DrawImage(_thumbCache[i], cx - tw * 0.5f, b.Bounds.Y - 2f * d, tw, th);
                }

                using (Font lf = UiTheme.MakeFont(11.5f, d, isActive ? FontStyle.Bold : FontStyle.Regular))
                using (SolidBrush tb = new SolidBrush(isActive ? UiTheme.Ink : UiTheme.Muted))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
                {
                    g.DrawString(b.SubLabel, lf, tb, new RectangleF(b.Bounds.X - 4f * d, b.Bounds.Y + 70f * d, b.Bounds.Width + 8f * d, 22f * d), sf);
                }
            }
        }

        private bool IsActionActive(string key)
        {
            switch (key)
            {
                case "move": return _cat.CurrentClip == ClipId.Walk || _cat.CurrentClip == ClipId.Run;
                case "left": return _cat.CurrentClip == ClipId.PawLeft;
                case "right": return _cat.CurrentClip == ClipId.PawRight;
                case "middle": return _cat.CurrentClip == ClipId.PawBoth;
                case "drag": return _cat.CurrentClip == ClipId.Stretch;
                case "load": return _cat.CurrentClip == ClipId.Loading;
                case "scroll": return _cat.CurrentClip == ClipId.Roll;
                case "volume": return _cat.CurrentClip == ClipId.Meow;
                case "purr": return _cat.CurrentClip == ClipId.PurrTurn;
                case "spin": return _cat.CurrentClip == ClipId.SpinFall;
                case "rest": return _cat.CurrentClip == ClipId.Sit || _cat.CurrentClip == ClipId.LieDown || _cat.CurrentClip == ClipId.Sleep;
                default: return false;
            }
        }

        private void DrawVolumeSlider(Graphics g)
        {
            RectangleF r = GetVolumeBarRect();
            using (GraphicsPath track = CatRenderer.CreateRoundedRect(r, 13f))
            {
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(246, 246, 243)))
                using (Pen bd = new Pen(Color.FromArgb(212, 212, 209), 1.2f))
                {
                    g.FillPath(bg, track);
                    g.DrawPath(bd, track);
                }
                GraphicsState st = g.Save();
                g.SetClip(track, CombineMode.Intersect);
                float fillH = r.Height * (_settings.Volume / 100f);
                using (SolidBrush amb = new SolidBrush(CatCoat.DefaultAmber))
                {
                    g.FillRectangle(amb, r.X, r.Bottom - fillH, r.Width, fillH);
                }
                g.Restore(st);
            }
            using (Font vf = UiTheme.MakeFont(11f, _dpi, FontStyle.Bold, true))
            using (SolidBrush tb = new SolidBrush(UiTheme.Ink))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
            {
                g.DrawString(_settings.Volume + "%", vf, tb, new RectangleF(r.X - 10f * _dpi, r.Bottom + 5f * _dpi, r.Width + 20f * _dpi, 18f * _dpi), sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
                for (int i = 0; i < _thumbCache.Length; i++)
                {
                    if (_thumbCache[i] != null) _thumbCache[i].Dispose();
                }
                if (_meowNoteForm != null && !_meowNoteForm.IsDisposed) _meowNoteForm.Close();
            }
            base.Dispose(disposing);
        }
    }
}
