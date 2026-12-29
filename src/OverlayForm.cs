using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;

namespace CatCursor
{
    // Click-through, topmost, zero-flicker per-pixel alpha layered desktop overlay
    // Driven by a high-priority 60Hz PostMessage pump (never starves like low-priority WM_TIMER!)
    public class OverlayForm : Form
    {
        private const int HOTKEY_PAUSE = 9001;
        private const int HOTKEY_MEOW = 9002;

        private readonly CatController _controller;
        private readonly CompanionManager _companion;
        private readonly CatSkeleton _skeleton = new CatSkeleton();
        private readonly Stopwatch _clock = new Stopwatch();

        private System.Threading.Timer _pumpTimer;
        private int _frameQueued;
        private IntPtr _hwndCache = IntPtr.Zero;
        private volatile bool _closed;

        private AppSettings _settings;
        private CatCoat _coat;
        private Bitmap _surface;
        private int _surfaceSize = 420;
        private double _lastSec;
        private double _lastTopmostSec;
        private bool _suppressedByPlayground;
        private int _lastCursorX = int.MinValue;
        private int _lastCursorY = int.MinValue;

        // Live screen-space check callback so Playground suppression NEVER gets stuck on missed MouseLeave!
        public Func<int, int, bool> IsInsidePlaygroundCheck;

        public event Action HotkeyPauseTriggered;
        public event Action HotkeyMeowTriggered;
        public event Action<bool> EffectiveSuppressionChanged;

        public bool SuppressedByPlayground
        {
            get { return _suppressedByPlayground; }
        }

        public OverlayForm(CatController controller, AppSettings settings, CompanionManager companion)
        {
            _controller = controller;
            _settings = settings;
            _companion = companion;
            _coat = settings.CreateActiveCoat();

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(_surfaceSize, _surfaceSize);
            Location = new Point(-2000, -2000);

            AllocateSurface(_surfaceSize);

            _clock.Start();
            _lastSec = _clock.Elapsed.TotalSeconds;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Win32Native.WS_EX_LAYERED
                            | Win32Native.WS_EX_TRANSPARENT
                            | Win32Native.WS_EX_TOPMOST
                            | Win32Native.WS_EX_TOOLWINDOW
                            | Win32Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _hwndCache = Handle;
            // Global hotkeys: Ctrl+Alt+P (Pause/Resume), Ctrl+Alt+M (Meow)
            Win32Native.RegisterHotKey(Handle, HOTKEY_PAUSE, Win32Native.MOD_CONTROL | Win32Native.MOD_ALT | Win32Native.MOD_NOREPEAT, (uint)Keys.P);
            Win32Native.RegisterHotKey(Handle, HOTKEY_MEOW, Win32Native.MOD_CONTROL | Win32Native.MOD_ALT | Win32Native.MOD_NOREPEAT, (uint)Keys.M);

            // High-priority 60Hz PostMessage pump (immune to WM_TIMER starvation during mouse motion/drags!)
            _pumpTimer = new System.Threading.Timer(OnPumpCallback, null, 16, 16);
        }

        private void OnPumpCallback(object state)
        {
            if (_closed || _hwndCache == IntPtr.Zero) return;
            if (Interlocked.CompareExchange(ref _frameQueued, 1, 0) == 0)
            {
                Win32Native.PostMessage(_hwndCache, Win32Native.WM_APP_FRAME, IntPtr.Zero, IntPtr.Zero);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32Native.WM_APP_FRAME)
            {
                Interlocked.Exchange(ref _frameQueued, 0);
                RenderFrame();
                return;
            }
            if (m.Msg == Win32Native.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_PAUSE && HotkeyPauseTriggered != null)
                {
                    HotkeyPauseTriggered();
                }
                else if (id == HOTKEY_MEOW && HotkeyMeowTriggered != null)
                {
                    HotkeyMeowTriggered();
                }
            }
            base.WndProc(ref m);
        }

        public void ApplySettings(AppSettings settings)
        {
            _settings = settings;
            _coat = settings.CreateActiveCoat();
            _controller.Scale = settings.Scale;
            _controller.AutoLoadingBusy = settings.AutoBusyLoading;
            _controller.EnableTypingDesk = settings.EnableTypingDesk;

            // Generous surface size so 2.5D office desk, keyboard, AND floating greeting bubbles never clip!
            int desired = Math.Max(420, (int)Math.Ceiling(310f * settings.Scale) + 150);
            if (desired % 2 == 1) desired++;
            if (desired != _surfaceSize)
            {
                AllocateSurface(desired);
            }

            if (settings.Paused)
            {
                ClearSurface();
            }
        }

        private void AllocateSurface(int size)
        {
            if (_surface != null)
            {
                _surface.Dispose();
                _surface = null;
            }
            _surfaceSize = size;
            _surface = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        }

        private void ClearSurface()
        {
            if (!IsHandleCreated || _surface == null) return;
            using (Graphics g = Graphics.FromImage(_surface))
            {
                g.Clear(Color.Transparent);
            }
            Win32Native.UpdateLayeredBitmap(Handle, _surface, Left, Top);
        }

        private void RenderFrame()
        {
            if (_closed || !IsHandleCreated || _surface == null) return;

            double now = _clock.Elapsed.TotalSeconds;
            float dt = (float)(now - _lastSec);
            _lastSec = now;

            if (_settings.Paused)
            {
                return;
            }

            // Read live OS cursor position directly in physical screen pixels every frame
            Win32Native.POINT pt;
            if (!Win32Native.GetCursorPos(out pt)) return;

            // Detect real user mouse activity for time-of-day greetings & idle timer
            if (_lastCursorX != int.MinValue)
            {
                int dx = pt.X - _lastCursorX;
                int dy = pt.Y - _lastCursorY;
                if (dx * dx + dy * dy > 16)
                {
                    if (_companion != null) _companion.NotifyUserActivity(false);
                }
            }
            _lastCursorX = pt.X;
            _lastCursorY = pt.Y;
            if (_companion != null) _companion.Update(dt);

            // Real-time geometric Playground hit-test (never gets stuck when cursor exits Playground quickly!)
            bool inPlay = (IsInsidePlaygroundCheck != null) && IsInsidePlaygroundCheck(pt.X, pt.Y);
            if (inPlay != _suppressedByPlayground)
            {
                _suppressedByPlayground = inPlay;
                if (inPlay) ClearSurface();
                if (EffectiveSuppressionChanged != null) EffectiveSuppressionChanged(inPlay);
            }
            if (_suppressedByPlayground) return;

            bool busy = _settings.AutoBusyLoading && Win32Native.IsSystemCursorBusy();
            _controller.Update(pt.X, pt.Y, dt, busy);

            int half = _surfaceSize / 2;
            float originX = half;
            float originY = half + 26f * _settings.Scale;
            int winX = (int)Math.Round(_controller.CatX - originX);
            int winY = (int)Math.Round(_controller.CatY - originY);

            using (Graphics g = Graphics.FromImage(_surface))
            {
                g.Clear(Color.Transparent);
                CatRenderer.ConfigureGraphics(g);

                // 1. Click ripples at hotspot
                if (_settings.ShowClickRipples)
                {
                    for (int i = 0; i < _controller.Ripples.Count; i++)
                    {
                        ClickRipple rp = _controller.Ripples[i];
                        float u = MathUtil.Clamp01(rp.Age / rp.Duration);
                        float rx = rp.X - winX;
                        float ry = rp.Y - winY;
                        if (rx > -30 && rx < _surfaceSize + 30 && ry > -30 && ry < _surfaceSize + 30)
                        {
                            float rad = (4f + u * 18f) * _settings.Scale;
                            int alpha = (int)((1f - u) * 145f);
                            using (Pen p = new Pen(Color.FromArgb(alpha, 233, 181, 58), Math.Max(1.2f, 1.8f * _settings.Scale)))
                            {
                                g.DrawEllipse(p, rx - rad, ry - rad * 0.52f, rad * 2f, rad * 1.04f);
                            }
                        }
                    }
                }

                // 2. Lagging hotspot onion-ring indicator
                if (_settings.ShowHotspotIndicator && _controller.HotspotAlpha > 0.04f)
                {
                    float hx = pt.X - winX;
                    float hy = pt.Y - winY;
                    if (hx > 12 && hx < _surfaceSize - 12 && hy > 12 && hy < _surfaceSize - 12)
                    {
                        DrawHotspotIndicator(g, hx, hy, _controller.HotspotAlpha);
                    }
                }

                // 3. Render 2.5D sticker cat (with live office computer desk & lit keyboard when typing!)
                CatPose drawPose = _controller.CurrentPose;
                bool hasGreetingBubble = (_companion != null && _companion.BubbleTimer > 0.01f && !string.IsNullOrEmpty(_companion.ActiveBubbleText));
                if (hasGreetingBubble && drawPose.MeowBubble > 0.01f)
                {
                    drawPose = drawPose.Clone();
                    drawPose.MeowBubble = 0f;
                }
                CatRenderer.Render(
                    g,
                    drawPose,
                    _skeleton,
                    _coat,
                    originX,
                    originY,
                    _settings.Scale,
                    _settings.ShowStickerOutline,
                    _settings.ShowShadow,
                    false,
                    _controller.DeskState);

                // 4. Render time-of-day greeting / idle companion / low-intimacy reminder bubble above cat!
                if (hasGreetingBubble)
                {
                    float headSx, headSy, headD;
                    MathUtil.Project(_skeleton.Head, _settings.Scale, originX, originY, out headSx, out headSy, out headD);
                    CatRenderer.DrawGreetingBubble(
                        g, headSx, headSy - 22f * _settings.Scale,
                        _companion.ActiveBubbleText,
                        _companion.BubbleTimer,
                        _companion.BubbleMaxDuration,
                        _settings.Scale,
                        _surfaceSize);
                }
            }

            Win32Native.UpdateLayeredBitmap(Handle, _surface, winX, winY);

            if (now - _lastTopmostSec > 0.8)
            {
                _lastTopmostSec = now;
                Win32Native.SetWindowPos(
                    Handle, Win32Native.HWND_TOPMOST, 0, 0, 0, 0,
                    Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_NOACTIVATE);
            }
        }

        private static void DrawHotspotIndicator(Graphics g, float x, float y, float alpha)
        {
            int aOuter = (int)(110 * alpha);
            int aInner = (int)(200 * alpha);
            using (Pen pOuter = new Pen(Color.FromArgb(aOuter, 246, 246, 243), 2.5f))
            using (Pen pRing = new Pen(Color.FromArgb(aInner, 233, 181, 58), 1.6f))
            using (SolidBrush bDot = new SolidBrush(Color.FromArgb(aInner, 20, 20, 20)))
            {
                g.DrawEllipse(pOuter, x - 7f, y - 7f, 14f, 14f);
                g.DrawEllipse(pRing, x - 6f, y - 6f, 12f, 12f);
                g.FillEllipse(bDot, x - 2.4f, y - 2.4f, 4.8f, 4.8f);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _closed = true;
            if (_pumpTimer != null)
            {
                _pumpTimer.Dispose();
                _pumpTimer = null;
            }
            if (IsHandleCreated)
            {
                Win32Native.UnregisterHotKey(Handle, HOTKEY_PAUSE);
                Win32Native.UnregisterHotKey(Handle, HOTKEY_MEOW);
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _closed = true;
                if (_pumpTimer != null)
                {
                    _pumpTimer.Dispose();
                    _pumpTimer = null;
                }
                if (_surface != null)
                {
                    _surface.Dispose();
                    _surface = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
