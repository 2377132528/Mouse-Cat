using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CatCursor
{
    // Interactive 16-clip Sprite Sheet & 3D Rig Inspector mirroring https://cat-cursor-xi.vercel.app/#sheet
    public class SpriteSheetControl : Control
    {
        private readonly AppSettings _settings;
        private readonly float _dpi;
        private readonly CatSkeleton _stageSkel = new CatSkeleton();
        private readonly CatSkeleton _stripSkel = new CatSkeleton();
        private readonly KeyboardDeskState _demoDesk = new KeyboardDeskState();
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly Timer _timer;

        private CatCoat _coat;
        private ClipId _selectedClip = ClipId.Walk;
        private bool _playing = true;
        private float _normU = 0f;
        private float _speed = 1.0f;
        private int _dirIndex = 3; // 0..7 compass; default facing Left
        private bool _showBones = false;
        private double _lastSec;
        private float _demoKeyTimer;
        private int _demoKeyIdx;
        private static readonly uint[] SheetDemoVks = new uint[] { 0x43, 0x41, 0x54, 0x20, 0x57, 0x4F, 0x52, 0x4B, 0x0D };

        // Interactive layout hitboxes (supports all 17 clips including Typing!)
        private readonly RectangleF[] _clipRects = new RectangleF[17];
        private RectangleF _prevBtnRect, _playBtnRect, _nextBtnRect, _scrubberRect;
        private readonly RectangleF[] _compassRects = new RectangleF[8];
        private readonly RectangleF[] _speedRects = new RectangleF[3];
        private RectangleF _bonesBtnRect;
        private readonly RectangleF[] _stripCellRects = new RectangleF[16];
        private bool _draggingScrubber;
        private int _hoverStripIdx = -1;

        // Compass order: 0=UL, 1=U, 2=UR, 3=L, 4=R, 5=DL, 6=D, 7=DR
        private static readonly float[] CompassYaws = new float[]
        {
            -2.356f, -1.571f, -0.785f,
             3.142f,           0.000f,
             2.356f,  1.571f,  0.785f
        };
        private static readonly string[] CompassArrows = new string[]
        {
            "↖", "↑", "↗", "←", "→", "↙", "↓", "↘"
        };
        private static readonly float[] SpeedValues = new float[] { 0.25f, 0.5f, 1.0f };
        private static readonly string[] SpeedLabels = new string[] { "0.25x", "0.5x", "1x" };

        public SpriteSheetControl(AppSettings settings, float dpiScale)
        {
            _settings = settings;
            _dpi = dpiScale;
            _coat = settings.CreateActiveCoat();

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.GradBottom;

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

        private void ComputeLayout()
        {
            float d = _dpi;
            float rightX = Math.Max(420f * d, Width * 0.46f);
            float rightW = Width - rightX - 28f * d;

            // 17 clip pill buttons (rows 0..3 x 4 cols, row 4 has Typing spanning 2 cols)
            float padX = 7f * d;
            float padY = 6f * d;
            float colW = (rightW - padX * 3f) / 4f;
            float rowH = 30f * d;
            float startY = 16f * d;

            int clipCount = CatAnimations.AllClips.Count;
            for (int i = 0; i < clipCount; i++)
            {
                int col = i % 4;
                int row = i / 4;
                float w = (i == 16) ? (colW * 2f + padX) : colW;
                _clipRects[i] = new RectangleF(rightX + col * (colW + padX), startY + row * (rowH + padY), w, rowH);
            }

            // Transport row
            float transY = startY + 5 * (rowH + padY) + 10f * d;
            float btnSz = 36f * d;
            _prevBtnRect = new RectangleF(rightX, transY, btnSz, btnSz);
            _playBtnRect = new RectangleF(rightX + btnSz + 8f * d, transY, btnSz, btnSz);
            _nextBtnRect = new RectangleF(rightX + (btnSz + 8f * d) * 2f, transY, btnSz, btnSz);
            _scrubberRect = new RectangleF(rightX, transY + btnSz + 14f * d, rightW, 20f * d);

            // 8-direction compass (3x3 grid, center dot skipped)
            float compY = transY + btnSz + 46f * d;
            float cell = 38f * d;
            float cGap = 6f * d;
            int idx = 0;
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    if (r == 1 && c == 1) continue;
                    _compassRects[idx++] = new RectangleF(rightX + c * (cell + cGap), compY + r * (cell + cGap), cell, cell);
                }
            }

            // Speed pills + Show bones button to the right of compass
            float spX = rightX + 3 * (cell + cGap) + 24f * d;
            float spW = 58f * d;
            for (int i = 0; i < 3; i++)
            {
                _speedRects[i] = new RectangleF(spX + i * (spW + 8f * d), compY + 10f * d, spW, 34f * d);
            }
            _bonesBtnRect = new RectangleF(spX, compY + 58f * d, spW * 3f + 16f * d, 38f * d);

            // Bottom 16-frame horizontal sprite strip
            float stripY = Height - 148f * d;
            float stripMargin = 24f * d;
            float stripW = Math.Max(320f * d, Width - stripMargin * 2f);
            float cellW = stripW / 16f;
            for (int i = 0; i < 16; i++)
            {
                _stripCellRects[i] = new RectangleF(stripMargin + i * cellW, stripY + 28f * d, cellW, 98f * d);
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!Visible) return;
            double now = _clock.Elapsed.TotalSeconds;
            float dt = MathUtil.Clamp((float)(now - _lastSec), 0.001f, 0.05f);
            _lastSec = now;

            if (_playing && !_draggingScrubber)
            {
                ClipInfo info = CatAnimations.GetInfo(_selectedClip);
                _normU = (_normU + (dt * _speed) / info.Duration) % 1.0f;
                if (_selectedClip == ClipId.Typing)
                {
                    _demoDesk.Update(dt * _speed);
                    _demoKeyTimer -= dt * _speed;
                    if (_demoKeyTimer <= 0f)
                    {
                        _demoDesk.ClearAllHeld();
                        _demoDesk.PressVk(SheetDemoVks[_demoKeyIdx % SheetDemoVks.Length]);
                        _demoKeyIdx++;
                        _demoKeyTimer = 0.25f;
                    }
                }
            }
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            ComputeLayout();

            // 17 clips
            for (int i = 0; i < CatAnimations.AllClips.Count; i++)
            {
                if (_clipRects[i].Contains(e.X, e.Y))
                {
                    _selectedClip = CatAnimations.AllClips[i].Id;
                    _normU = 0f;
                    Invalidate();
                    return;
                }
            }

            // Transport
            if (_playBtnRect.Contains(e.X, e.Y)) { _playing = !_playing; Invalidate(); return; }
            if (_prevBtnRect.Contains(e.X, e.Y)) { StepFrame(-1); return; }
            if (_nextBtnRect.Contains(e.X, e.Y)) { StepFrame(1); return; }
            if (_scrubberRect.Contains(e.X, e.Y))
            {
                _draggingScrubber = true;
                _playing = false;
                ScrubTo(e.X);
                return;
            }

            // Compass
            for (int i = 0; i < 8; i++)
            {
                if (_compassRects[i].Contains(e.X, e.Y))
                {
                    _dirIndex = i;
                    Invalidate();
                    return;
                }
            }

            // Speed
            for (int i = 0; i < 3; i++)
            {
                if (_speedRects[i].Contains(e.X, e.Y))
                {
                    _speed = SpeedValues[i];
                    Invalidate();
                    return;
                }
            }

            // Show bones toggle
            if (_bonesBtnRect.Contains(e.X, e.Y))
            {
                _showBones = !_showBones;
                Invalidate();
                return;
            }

            // Bottom sprite strip cells
            for (int i = 0; i < 16; i++)
            {
                if (_stripCellRects[i].Contains(e.X, e.Y))
                {
                    _playing = false;
                    _normU = i / 16.0f;
                    Invalidate();
                    return;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingScrubber)
            {
                ScrubTo(e.X);
                return;
            }
            ComputeLayout();
            int prev = _hoverStripIdx;
            _hoverStripIdx = -1;
            for (int i = 0; i < 16; i++)
            {
                if (_stripCellRects[i].Contains(e.X, e.Y))
                {
                    _hoverStripIdx = i;
                    break;
                }
            }
            if (prev != _hoverStripIdx) Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _draggingScrubber = false;
        }

        private void StepFrame(int delta)
        {
            _playing = false;
            int idx = ((int)Math.Floor(_normU * 16f) + delta + 16) % 16;
            _normU = idx / 16.0f;
            Invalidate();
        }

        private void ScrubTo(float x)
        {
            float frac = MathUtil.Clamp01((x - _scrubberRect.Left) / _scrubberRect.Width);
            _normU = frac;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            CatRenderer.ConfigureGraphics(g);
            ComputeLayout();
            float d = _dpi;

            // Paint seamless unified gradient matching parent window
            Form f = FindForm();
            int totalH = f != null ? f.ClientSize.Height : Height;
            Point locInForm = f != null ? f.PointToClient(PointToScreen(Point.Empty)) : Point.Empty;
            UiTheme.PaintUnifiedGradient(g, ClientRectangle, totalH, locInForm.Y);

            ClipInfo info = CatAnimations.GetInfo(_selectedClip);
            float yaw = CompassYaws[_dirIndex];
            float wall = (float)_clock.Elapsed.TotalSeconds;

            // 1. Left large 3D Stage + Ground Direction Disc
            float stageCx = Math.Max(200f * d, Width * 0.23f);
            float stageCy = Math.Max(215f * d, (Height - 155f * d) * 0.62f);
            DrawGroundDisc(g, stageCx, stageCy, yaw, d);

            CatPose mainPose = CatAnimations.Evaluate(_selectedClip, _normU, yaw, wall, true, 1f);
            if (_selectedClip == ClipId.Typing)
            {
                CatAnimations.ApplyTypingPaws(
                    mainPose,
                    _demoDesk.LeftTargetNormX, _demoDesk.LeftTargetNormY, _demoDesk.LeftTapBounce,
                    _demoDesk.RightTargetNormX, _demoDesk.RightTargetNormY, _demoDesk.RightTapBounce,
                    _demoDesk.GazeNormX * 0.65f);
            }
            float stageScale = (_selectedClip == ClipId.Typing) ? (1.65f * d) : (2.35f * d);
            CatRenderer.Render(g, mainPose, _stageSkel, _coat, stageCx, stageCy, stageScale, _settings.ShowStickerOutline, _settings.ShowShadow, _showBones, _selectedClip == ClipId.Typing ? _demoDesk : null);

            // 2. Right Panel: All Clip Pill Buttons
            for (int i = 0; i < CatAnimations.AllClips.Count; i++)
            {
                ClipInfo c = CatAnimations.AllClips[i];
                bool sel = (c.Id == _selectedClip);
                DrawPillButton(g, _clipRects[i], c.DisplayNameCn, sel, false, d);
            }

            // 3. Transport + Frame Scrubber
            int frameNum = ((int)Math.Floor(_normU * 16f) % 16) + 1;
            DrawCircleButton(g, _prevBtnRect, "◀", false, d);
            DrawCircleButton(g, _playBtnRect, _playing ? "⏸" : "▶", false, d);
            DrawCircleButton(g, _nextBtnRect, "▶", false, d);

            using (Font ff = UiTheme.MakeFont(12.5f, d, FontStyle.Regular))
            using (SolidBrush tb = new SolidBrush(UiTheme.Muted))
            using (StringFormat lsf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(string.Format("第 {0} / 16 帧 · {1} ({2:0.##}s)", frameNum, info.Name, info.Duration), ff, tb, new RectangleF(_nextBtnRect.Right + 14f * d, _nextBtnRect.Y, 260f * d, _nextBtnRect.Height), lsf);
            }

            // Modern Amber Scrubber bar
            float barY = _scrubberRect.Y + _scrubberRect.Height * 0.5f;
            using (Pen trk = new Pen(UiTheme.TrackBg, 5f * d))
            {
                trk.StartCap = LineCap.Round;
                trk.EndCap = LineCap.Round;
                g.DrawLine(trk, _scrubberRect.Left, barY, _scrubberRect.Right, barY);
            }
            float knobX = _scrubberRect.Left + _scrubberRect.Width * _normU;
            using (Pen prog = new Pen(UiTheme.Amber, 5f * d))
            {
                prog.StartCap = LineCap.Round;
                prog.EndCap = LineCap.Round;
                g.DrawLine(prog, _scrubberRect.Left, barY, knobX, barY);
            }
            float kr = 8f * d;
            using (SolidBrush kb = new SolidBrush(Color.White))
            using (Pen kp = new Pen(UiTheme.Ink, Math.Max(1.6f, 2f * d)))
            {
                g.FillEllipse(kb, knobX - kr, barY - kr, kr * 2f, kr * 2f);
                g.DrawEllipse(kp, knobX - kr, barY - kr, kr * 2f, kr * 2f);
            }

            // 4. 8-direction Compass
            for (int i = 0; i < 8; i++)
            {
                DrawCircleButton(g, _compassRects[i], CompassArrows[i], i == _dirIndex, d);
            }
            float midCompX = _compassRects[1].X + _compassRects[1].Width * 0.5f;
            float midCompY = _compassRects[3].Y + _compassRects[3].Height * 0.5f;
            using (SolidBrush db = new SolidBrush(UiTheme.Subtle))
            {
                float dr = 3.5f * d;
                g.FillEllipse(db, midCompX - dr, midCompY - dr, dr * 2f, dr * 2f);
            }

            // 5. Speed pills + Show Bones toggle
            for (int i = 0; i < 3; i++)
            {
                bool sel = Math.Abs(_speed - SpeedValues[i]) < 0.01f;
                DrawPillButton(g, _speedRects[i], SpeedLabels[i], sel, false, d);
            }
            DrawPillButton(g, _bonesBtnRect, _showBones ? "✓ 显示骨骼 (Show bones)" : "显示骨骼 (Show bones)", _showBones, true, d);

            // 6. Divider + Bottom Horizontal 16-Frame Sprite Strip
            float stripTop = Height - 152f * d;
            using (Pen div = new Pen(UiTheme.CardBorder, Math.Max(1f, d)))
            {
                g.DrawLine(div, 24f * d, stripTop, Width - 24f * d, stripTop);
            }
            using (Font sf = UiTheme.MakeFont(13.5f, d, FontStyle.Bold))
            using (Font subf = UiTheme.MakeFont(12f, d, FontStyle.Regular))
            using (SolidBrush ink = new SolidBrush(UiTheme.Ink))
            using (SolidBrush sub = new SolidBrush(UiTheme.Muted))
            {
                string titleStr = info.DisplayNameCn + "  " + info.Name;
                SizeF titleSz = g.MeasureString(titleStr, sf);
                g.DrawString(titleStr, sf, ink, 24f * d, stripTop + 8f * d);
                g.DrawString(string.Format("16 帧采样预览（原剪辑 {0} 帧 · {1:0.##} 秒）— 点击任意帧定位", info.FrameCount, info.Duration), subf, sub, 24f * d + titleSz.Width + 14f * d, stripTop + 9f * d);
            }

            int curIdx = (int)Math.Floor(_normU * 16f) % 16;
            for (int i = 0; i < 16; i++)
            {
                RectangleF cell = _stripCellRects[i];
                float cx = cell.X + cell.Width * 0.5f;
                float cy = cell.Y + cell.Height * 0.72f;

                if (i == curIdx)
                {
                    using (SolidBrush ab = new SolidBrush(UiTheme.Amber))
                    {
                        g.FillEllipse(ab, cx - 22f * d, cy - 4f * d, 44f * d, 15f * d);
                    }
                }
                else if (i == _hoverStripIdx)
                {
                    using (SolidBrush hb = new SolidBrush(Color.FromArgb(222, 220, 214)))
                    {
                        g.FillEllipse(hb, cx - 20f * d, cy - 3f * d, 40f * d, 13f * d);
                    }
                }

                CatPose fp = CatAnimations.Evaluate(_selectedClip, i / 16.0f, yaw, 0.25f, true, 1f);
                CatRenderer.Render(g, fp, _stripSkel, _coat, cx, cy, 0.54f * d, _settings.ShowStickerOutline, false, _showBones);
            }
        }

        private static void DrawGroundDisc(Graphics g, float cx, float cy, float yaw, float d)
        {
            float rx = 148f * d;
            float ry = rx * MathUtil.SIN_ELEV * 1.05f;
            using (SolidBrush disc = new SolidBrush(Color.FromArgb(224, 223, 217)))
            {
                g.FillEllipse(disc, cx - rx, cy - ry, rx * 2f, ry * 2f);
            }

            for (int i = 0; i < 8; i++)
            {
                float a = i * (MathUtil.TWO_PI / 8f);
                float tx = cx + (float)Math.Cos(a) * (rx * 0.86f);
                float ty = cy + (float)Math.Sin(a) * (ry * 0.86f);
                bool active = Math.Abs(MathUtil.WrapAngle(a - yaw)) < 0.22f;
                using (SolidBrush tb = new SolidBrush(active ? UiTheme.Amber : UiTheme.Subtle))
                {
                    float tr = (active ? 6.5f : 3.0f) * d;
                    g.FillEllipse(tb, tx - tr, ty - tr * 0.55f, tr * 2f, tr * 1.1f);
                }
            }
        }

        private static void DrawPillButton(Graphics g, RectangleF r, string text, bool active, bool boldAlways, float d)
        {
            using (GraphicsPath gp = CatRenderer.CreateRoundedRect(r, r.Height * 0.5f))
            {
                Color bg = active ? UiTheme.Amber : UiTheme.CardBg;
                using (SolidBrush br = new SolidBrush(bg)) g.FillPath(br, gp);
                if (!active)
                {
                    using (Pen bd = new Pen(UiTheme.CardBorder, Math.Max(1f, d))) g.DrawPath(bd, gp);
                }
            }
            using (Font f = UiTheme.MakeFont(12f, d, (active || boldAlways) ? FontStyle.Bold : FontStyle.Regular))
            using (SolidBrush tb = new SolidBrush(UiTheme.Ink))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(text, f, tb, r, sf);
            }
        }

        private static void DrawCircleButton(Graphics g, RectangleF r, string text, bool active, float d)
        {
            Color bg = active ? UiTheme.Amber : UiTheme.CardBg;
            using (SolidBrush br = new SolidBrush(bg)) g.FillEllipse(br, r);
            if (!active)
            {
                using (Pen bd = new Pen(UiTheme.CardBorder, Math.Max(1f, d))) g.DrawEllipse(bd, r);
            }
            using (Font f = UiTheme.MakeFont(13.5f, d, FontStyle.Bold))
            using (SolidBrush tb = new SolidBrush(UiTheme.Ink))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(text, f, tb, r, sf);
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
}
