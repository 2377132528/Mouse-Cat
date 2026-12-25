using System;
using System.Collections.Generic;

namespace CatCursor
{
    public struct ClickRipple
    {
        public float X;
        public float Y;
        public float Age;
        public float Duration;
    }

    public enum CatSoundEvent
    {
        MeowLoud,
        MeowSoft,
        Pat,
        Pats,
        Rub,
        Drop,
        Fall,
        KeyTap
    }

    // Detects gentle shaking (purr360) and vigorous hard shaking (spinFall)
    public class ShakeDetector
    {
        private struct Stroke
        {
            public float Time;
            public float Length;
            public float Speed;
            public float DirX;
            public float DirY;
        }

        private readonly List<Stroke> _strokes = new List<Stroke>(24);
        private float _lastX;
        private float _lastY;
        private float _anchorX;
        private float _anchorY;
        private float _anchorTime;
        private float _prevDx;
        private float _prevDy;
        private bool _hasLast;
        private float _hardCooldown;
        private float _gentleCooldown;

        public void Reset()
        {
            _strokes.Clear();
            _hasLast = false;
        }

        // Returns 2 for Hard Shake (SpinFall), 1 for Gentle Shake (PurrTurn), 0 for none
        public int Feed(float x, float y, float now, float dt)
        {
            if (_hardCooldown > 0f) _hardCooldown -= dt;
            if (_gentleCooldown > 0f) _gentleCooldown -= dt;

            if (!_hasLast)
            {
                _lastX = _anchorX = x;
                _lastY = _anchorY = y;
                _anchorTime = now;
                _hasLast = true;
                return 0;
            }

            float dx = x - _lastX;
            float dy = y - _lastY;
            float stepDist = (float)Math.Sqrt(dx * dx + dy * dy);
            _lastX = x;
            _lastY = y;

            if (stepDist < 1.5f) return 0;

            float strokeDx = x - _anchorX;
            float strokeDy = y - _anchorY;
            float strokeLen = (float)Math.Sqrt(strokeDx * strokeDx + strokeDy * strokeDy);

            // Detect direction reversal via dot product
            float dot = dx * _prevDx + dy * _prevDy;
            bool reversed = (_prevDx != 0f || _prevDy != 0f) && dot < -0.25f * stepDist * (float)Math.Sqrt(_prevDx * _prevDx + _prevDy * _prevDy);

            if (reversed && strokeLen >= 6f)
            {
                float dur = Math.Max(0.015f, now - _anchorTime);
                float speed = strokeLen / dur;
                _strokes.Add(new Stroke
                {
                    Time = now,
                    Length = strokeLen,
                    Speed = speed,
                    DirX = strokeDx / strokeLen,
                    DirY = strokeDy / strokeLen
                });
                _anchorX = x;
                _anchorY = y;
                _anchorTime = now;
            }
            else if (strokeLen > 240f)
            {
                // Long unidirectional drag resets anchor
                _anchorX = x;
                _anchorY = y;
                _anchorTime = now;
            }

            _prevDx = dx;
            _prevDy = dy;

            // Prune strokes older than 1.6s
            while (_strokes.Count > 0 && now - _strokes[0].Time > 1.6f)
            {
                _strokes.RemoveAt(0);
            }

            // 1. Check Hard Shake: >= 6 rapid vigorous reversals within 0.9s, avg len >= 60px, avg speed >= 1300 px/s
            if (_hardCooldown <= 0f)
            {
                int hardCount = 0;
                float sumLen = 0f;
                float sumSpd = 0f;
                bool allFast = true;
                for (int i = _strokes.Count - 1; i >= 0; i--)
                {
                    Stroke s = _strokes[i];
                    if (now - s.Time > 0.90f) break;
                    hardCount++;
                    sumLen += s.Length;
                    sumSpd += s.Speed;
                    if (s.Speed < 520f) allFast = false;
                }
                if (hardCount >= 6 && allFast && (sumLen / hardCount) >= 58f && (sumSpd / hardCount) >= 1250f)
                {
                    _strokes.Clear();
                    _hardCooldown = 2.0f;
                    _gentleCooldown = 2.5f;
                    return 2;
                }
            }

            // 2. Check Gentle Shake: deliberate rhythmic petting (>= 5 compact back-and-forth strokes within 1.3s, len 14..140px)
            if (_gentleCooldown <= 0f && _strokes.Count >= 5)
            {
                int gentleCount = 0;
                float firstTime = now;
                float lastTime = 0f;
                for (int i = _strokes.Count - 1; i >= 0; i--)
                {
                    Stroke s = _strokes[i];
                    if (now - s.Time > 1.35f) break;
                    if (s.Length >= 14f && s.Length <= 145f && s.Speed >= 120f && s.Speed <= 1150f)
                    {
                        gentleCount++;
                        if (s.Time < firstTime) firstTime = s.Time;
                        if (s.Time > lastTime) lastTime = s.Time;
                    }
                }
                if (gentleCount >= 5 && (lastTime - firstTime) >= 0.45f)
                {
                    _strokes.Clear();
                    _gentleCooldown = 3.2f;
                    return 1;
                }
            }

            return 0;
        }
    }

    public class CatController
    {
        // Current live cursor & cat coordinates in screen pixels
        public float TargetX;
        public float TargetY;
        public float CatX;
        public float CatY;
        public float HeadingYaw = 2.35f; // Initial cute 3/4 view facing left-down
        public float Scale = 1.0f;

        // Current evaluated animation & state
        public ClipId CurrentClip = ClipId.Idle;
        public float ClipTime = 0f;
        public float WallTime = 0f;
        public bool IsPaused = false;
        public bool AutoLoadingBusy = false;
        public bool EnableTypingDesk = true;

        // Live office keyboard workstation state
        public readonly KeyboardDeskState DeskState = new KeyboardDeskState();

        // Exposed pose & ripples for renderer
        public CatPose CurrentPose = new CatPose();
        public readonly List<ClickRipple> Ripples = new List<ClickRipple>(8);
        public float HotspotAlpha = 0f; // Onion-ring indicator when cat lags behind cursor

        // Audio / gameplay callbacks
        public event Action<CatSoundEvent> SoundTriggered;
        public event Action<string, bool> LoopSoundChanged; // "purr", "sleep", "roll"
        public event Action<float, float, bool> PawHit;     // screen x, y, bothPaws

        // Internal locomotion & timers
        private float _prevTargetX;
        private float _prevTargetY;
        private bool _initialized;
        private float _speedPx;
        private float _catSpeedPx;
        private float _lowSpeedTimer;
        private float _idleTimer;
        private float _wakeRefX;
        private float _wakeRefY;

        // Interaction states
        private readonly Queue<ClipId> _clickQueue = new Queue<ClipId>();
        private bool _hitFiredForClip;
        private float _clickSpeedMult = 1.0f;

        private bool _leftButtonDown;
        private float _dragDownX;
        private float _dragDownY;
        private bool _isDragging;

        private float _scrollQuietTimer;
        private float _rollRate = 1.6f;
        private float _rollDir = 1f;
        private bool _meowLoud = true;
        private float _manualLoadingTimer;
        private float _typingActiveTimer;
        private float _deskPresence;
        private float _typingAnchorX;
        private float _typingAnchorY;
        private float _smoothLeftX = -0.35f;
        private float _smoothLeftY = 0.45f;
        private float _smoothRightX = 0.35f;
        private float _smoothRightY = 0.45f;
        private float _smoothLeanX = 0f;

        // Shake detector
        private readonly ShakeDetector _shake = new ShakeDetector();

        // Smooth cross-fade between clips
        private CatPose _blendFromPose;
        private float _blendTimer;
        private float _blendDuration = 0.14f;

        // Active audio loop states
        private bool _loopPurr;
        private bool _loopSleep;
        private bool _loopRoll;

        public void Initialize(float startX, float startY)
        {
            TargetX = _prevTargetX = _wakeRefX = startX;
            TargetY = _prevTargetY = _wakeRefY = startY;
            CatX = startX + 26f * Scale;
            CatY = startY + 14f * Scale;
            HeadingYaw = 2.42f;
            _initialized = true;
        }

        public void OnLeftDown(float x, float y)
        {
            _leftButtonDown = true;
            _dragDownX = x;
            _dragDownY = y;
            _isDragging = false;
            AddRipple(x, y);
            QueueClick(ClipId.PawLeft);
        }

        public void OnLeftUp(float x, float y)
        {
            _leftButtonDown = false;
            if (_isDragging)
            {
                _isDragging = false;
                FireSound(CatSoundEvent.Drop);
                if (CurrentClip == ClipId.Stretch)
                {
                    TransitionTo(ClipId.Idle, 0.16f);
                }
            }
        }

        public void OnRightDown(float x, float y)
        {
            AddRipple(x, y);
            QueueClick(ClipId.PawRight);
        }

        public void OnMiddleDown(float x, float y)
        {
            AddRipple(x, y);
            QueueClick(ClipId.PawBoth);
        }

        public void OnScroll(int wheelDelta)
        {
            if (wheelDelta == 0) return;
            _rollDir = wheelDelta > 0 ? -1f : 1f;
            float mag = Math.Abs(wheelDelta) * 8.0f;
            _rollRate = MathUtil.Lerp(1.15f, 3.0f, MathUtil.Clamp01((mag - 250f) / 4250f));
            _scrollQuietTimer = 0.22f;
            _idleTimer = 0f;

            if (CurrentClip != ClipId.Roll && CurrentClip != ClipId.SpinFall)
            {
                TransitionTo(ClipId.Roll, 0.10f);
            }
        }

        public void TriggerMeow(bool loud)
        {
            _meowLoud = loud;
            _idleTimer = 0f;
            TransitionTo(ClipId.Meow, 0.10f);
            FireSound(loud ? CatSoundEvent.MeowLoud : CatSoundEvent.MeowSoft);
        }

        public void TriggerLoading(float seconds)
        {
            _manualLoadingTimer = seconds;
            _idleTimer = 0f;
            TransitionTo(ClipId.Loading, 0.16f);
        }

        public void OnKeyDown(uint vkCode)
        {
            if (!EnableTypingDesk) return;
            int idx = DeskState.PressVk(vkCode);
            if (idx < 0) return;

            _typingActiveTimer = 2.8f;
            _idleTimer = 0f;
            _typingAnchorX = TargetX;
            _typingAnchorY = TargetY;

            if (CurrentClip != ClipId.Typing)
            {
                _clickQueue.Clear();
                TransitionTo(ClipId.Typing, 0.14f);
            }
            FireSound(CatSoundEvent.KeyTap);
        }

        public void OnKeyUp(uint vkCode)
        {
            DeskState.ReleaseVk(vkCode);
        }

        public void TriggerDemoAction(ClipId clip)
        {
            _idleTimer = 0f;
            switch (clip)
            {
                case ClipId.PawLeft:
                    QueueClick(ClipId.PawLeft);
                    AddRipple(TargetX, TargetY);
                    break;
                case ClipId.PawRight:
                    QueueClick(ClipId.PawRight);
                    AddRipple(TargetX, TargetY);
                    break;
                case ClipId.PawBoth:
                    QueueClick(ClipId.PawBoth);
                    AddRipple(TargetX, TargetY);
                    break;
                case ClipId.Meow:
                    TriggerMeow(true);
                    break;
                case ClipId.Loading:
                    TriggerLoading(4.0f);
                    break;
                case ClipId.Roll:
                    _scrollQuietTimer = 1.6f;
                    _rollRate = 1.75f;
                    _rollDir = 1f;
                    TransitionTo(ClipId.Roll, 0.10f);
                    break;
                case ClipId.PurrTurn:
                    TransitionTo(ClipId.PurrTurn, 0.12f);
                    break;
                case ClipId.SpinFall:
                    TransitionTo(ClipId.SpinFall, 0.08f);
                    FireSound(CatSoundEvent.Fall);
                    break;
                case ClipId.Stretch:
                    TransitionTo(ClipId.Stretch, 0.14f);
                    FireSound(CatSoundEvent.Rub);
                    break;
                case ClipId.LieDown:
                case ClipId.Sleep:
                    TransitionTo(ClipId.LieDown, 0.18f);
                    break;
                default:
                    TransitionTo(clip, 0.14f);
                    break;
            }
        }

        private void QueueClick(ClipId pawClip)
        {
            _idleTimer = 0f;
            if (CurrentClip == ClipId.Sleep || CurrentClip == ClipId.LieDown)
            {
                // Snap awake directly into swat
                TransitionTo(pawClip, 0.08f);
                _clickSpeedMult = 1.0f;
                return;
            }
            if (IsPawClip(CurrentClip))
            {
                if (_clickQueue.Count < 3)
                {
                    _clickQueue.Enqueue(pawClip);
                    _clickSpeedMult = 1.7f;
                }
            }
            else if (CurrentClip != ClipId.SpinFall)
            {
                _clickQueue.Clear();
                _clickSpeedMult = 1.0f;
                TransitionTo(pawClip, 0.07f);
            }
        }

        private void AddRipple(float x, float y)
        {
            Ripples.Add(new ClickRipple { X = x, Y = y, Age = 0f, Duration = 0.42f });
            if (Ripples.Count > 8) Ripples.RemoveAt(0);
        }

        public void Update(float targetX, float targetY, float dt, bool systemBusyCursor)
        {
            dt = MathUtil.Clamp(dt, 0.001f, 0.05f);
            WallTime += dt;

            if (!_initialized)
            {
                Initialize(targetX, targetY);
            }

            TargetX = targetX;
            TargetY = targetY;

            // Update click ripples
            for (int i = Ripples.Count - 1; i >= 0; i--)
            {
                ClickRipple r = Ripples[i];
                r.Age += dt;
                if (r.Age >= r.Duration) Ripples.RemoveAt(i);
                else Ripples[i] = r;
            }

            // Pointer movement metrics
            float mdx = targetX - _prevTargetX;
            float mdy = targetY - _prevTargetY;
            float moveDist = (float)Math.Sqrt(mdx * mdx + mdy * mdy);
            float instSpeed = moveDist / dt;
            _speedPx = MathUtil.Damp(_speedPx, instSpeed, 14f, dt);
            _prevTargetX = targetX;
            _prevTargetY = targetY;

            // Safety: sync physical left button state so drag/stretch can NEVER stick if WM_LBUTTONUP was missed
            if ((_leftButtonDown || _isDragging) && !Win32Native.IsLeftMousePhysicallyDown())
            {
                _leftButtonDown = false;
                if (_isDragging)
                {
                    _isDragging = false;
                    if (CurrentClip == ClipId.Stretch)
                    {
                        TransitionTo(ClipId.Idle, 0.14f);
                    }
                }
            }

            // Update live keyboard desk state & smooth desk pop-in/out
            DeskState.Update(dt);
            if (CurrentClip == ClipId.Typing)
            {
                if (DeskState.AnyKeyHeld())
                {
                    _typingActiveTimer = Math.Max(_typingActiveTimer, 2.2f);
                }
                else
                {
                    _typingActiveTimer -= dt;
                }

                // Exit typing workstation smoothly if idle > 2.8s OR user moves mouse purposefully > 36px away
                float tdx = targetX - _typingAnchorX;
                float tdy = targetY - _typingAnchorY;
                bool mouseMovedAway = (tdx * tdx + tdy * tdy) > (36f * 36f) && moveDist > 2.5f && _typingActiveTimer < 2.55f;
                if (!EnableTypingDesk || _typingActiveTimer <= 0f || mouseMovedAway)
                {
                    DeskState.ClearAllHeld();
                    _typingActiveTimer = 0f;
                    TransitionTo(ClipId.Idle, 0.18f);
                }
            }

            float wantDesk = (CurrentClip == ClipId.Typing) ? 1.0f : 0.0f;
            _deskPresence = MathUtil.Damp(_deskPresence, wantDesk, wantDesk > 0.5f ? 14f : 11f, dt);
            if (_deskPresence < 0.005f && wantDesk == 0f) _deskPresence = 0f;

            // Smooth synchronized paw coordinates & office-chair lean toward pressed keys
            _smoothLeftX = MathUtil.Damp(_smoothLeftX, DeskState.LeftTargetNormX, 24f, dt);
            _smoothLeftY = MathUtil.Damp(_smoothLeftY, DeskState.LeftTargetNormY, 24f, dt);
            _smoothRightX = MathUtil.Damp(_smoothRightX, DeskState.RightTargetNormX, 24f, dt);
            _smoothRightY = MathUtil.Damp(_smoothRightY, DeskState.RightTargetNormY, 24f, dt);
            _smoothLeanX = MathUtil.Damp(_smoothLeanX, DeskState.GazeNormX * 0.72f, 11f, dt);

            // Detect dragging when left mouse button is held down and moved > 16px
            if (_leftButtonDown && !_isDragging)
            {
                float ddx = targetX - _dragDownX;
                float ddy = targetY - _dragDownY;
                if (ddx * ddx + ddy * ddy > 16f * 16f)
                {
                    _isDragging = true;
                    _idleTimer = 0f;
                    TransitionTo(ClipId.Stretch, 0.14f);
                    FireSound(CatSoundEvent.Rub);
                }
            }

            // Shake detector (gentle -> PurrTurn, hard -> SpinFall)
            if (!_isDragging && CurrentClip != ClipId.SpinFall)
            {
                int shakeResult = _shake.Feed(targetX, targetY, WallTime, dt);
                if (shakeResult == 2)
                {
                    _idleTimer = 0f;
                    _clickQueue.Clear();
                    TransitionTo(ClipId.SpinFall, 0.08f);
                    FireSound(CatSoundEvent.Fall);
                }
                else if (shakeResult == 1 && CurrentClip != ClipId.PurrTurn && !IsPawClip(CurrentClip))
                {
                    _idleTimer = 0f;
                    TransitionTo(ClipId.PurrTurn, 0.12f);
                }
            }

            // Loading timer & automatic OS busy cursor detection
            if (_manualLoadingTimer > 0f) _manualLoadingTimer -= dt;
            bool shouldLoad = _manualLoadingTimer > 0f || (AutoLoadingBusy && systemBusyCursor);
            if (shouldLoad && CurrentClip != ClipId.Loading && CurrentClip != ClipId.SpinFall && !IsPawClip(CurrentClip))
            {
                TransitionTo(ClipId.Loading, 0.14f);
            }
            else if (!shouldLoad && CurrentClip == ClipId.Loading)
            {
                TransitionTo(ClipId.Idle, 0.18f);
            }

            // Scroll timeout
            if (_scrollQuietTimer > 0f)
            {
                _scrollQuietTimer -= dt;
                if (_scrollQuietTimer <= 0f && CurrentClip == ClipId.Roll)
                {
                    TransitionTo(ClipId.Idle, 0.14f);
                }
            }

            // Distance between cat center and live pointer
            float reachPx = CatSkeleton.REACH * Scale;
            float toTargetX = targetX - CatX;
            float toTargetY = targetY - CatY;
            float distToTarget = (float)Math.Sqrt(toTargetX * toTargetX + toTargetY * toTargetY);

            // Check wake from sleep / lieDown / sit / purr whenever cursor moves!
            if (CurrentClip == ClipId.Sleep || CurrentClip == ClipId.LieDown)
            {
                float wdx = targetX - _wakeRefX;
                float wdy = targetY - _wakeRefY;
                float wakeDist = (float)Math.Sqrt(wdx * wdx + wdy * wdy);
                if (wakeDist > 20f || _speedPx > 180f || distToTarget > reachPx + 42f)
                {
                    // Instant snappy wake straight into chasing cursor
                    _idleTimer = 0f;
                    TransitionTo(ClipId.Walk, 0.14f);
                }
                else if (wakeDist > 5f)
                {
                    _idleTimer = 0f;
                    TransitionTo(ClipId.WakeUp, 0.14f);
                }
            }
            else if (CurrentClip == ClipId.PurrTurn && distToTarget > reachPx + 95f && moveDist > 2.5f)
            {
                // Never stall in PurrTurn when user clearly moves cursor away to work
                _idleTimer = 0f;
                TransitionTo(ClipId.Walk, 0.14f);
            }
            else if (CurrentClip == ClipId.SpinFall && ClipTime > 1.2f && distToTarget > reachPx + 160f && moveDist > 4f)
            {
                // Allow brisk escape from long SpinFall if user moves far across screen
                _idleTimer = 0f;
                TransitionTo(ClipId.Run, 0.16f);
            }

            // Compute desired stand position stably along the pointer-to-cat vector (eliminates 180-deg flip stalling!)
            float desiredCatX;
            float desiredCatY;
            if (distToTarget > 4.0f)
            {
                float dirX = toTargetX / distToTarget;
                float dirY = toTargetY / distToTarget;
                desiredCatX = targetX - dirX * reachPx;
                desiredCatY = targetY - dirY * reachPx * 0.65f;
            }
            else
            {
                desiredCatX = CatX;
                desiredCatY = CatY;
            }

            // Locomotion follow when not resting/tumbling/working at desk
            bool lockedPose = (CurrentClip == ClipId.Sleep || CurrentClip == ClipId.LieDown ||
                               CurrentClip == ClipId.SpinFall || CurrentClip == ClipId.PurrTurn ||
                               CurrentClip == ClipId.Typing);

            float moveX = desiredCatX - CatX;
            float moveY = desiredCatY - CatY;
            float lagDist = (float)Math.Sqrt(moveX * moveX + moveY * moveY);

            if (!lockedPose)
            {
                // Snappy, responsive spring-damped follow toward cursor (faster catch-up on large jumps!)
                float baseRate = _isDragging ? 18.0f : (lagDist > 120f ? 14.5f : 10.5f);
                float stepK = 1f - (float)Math.Exp(-baseRate * dt);
                float prevCatX = CatX;
                float prevCatY = CatY;

                if (lagDist > 2.0f || _isDragging)
                {
                    CatX += moveX * stepK;
                    CatY += moveY * stepK;
                }

                float catVelX = (CatX - prevCatX) / dt;
                float catVelY = (CatY - prevCatY) / dt;
                float catSpeed = (float)Math.Sqrt(catVelX * catVelX + catVelY * catVelY);
                _catSpeedPx = MathUtil.Damp(_catSpeedPx, catSpeed, 16f, dt);

                // Orient smoothly toward cursor whenever pointer is outside tiny inner deadzone
                if (distToTarget > 8f)
                {
                    float aimDx = targetX - CatX;
                    float aimDy = (targetY - CatY) / Math.Max(0.38f, MathUtil.SIN_ELEV * 1.45f);
                    if (aimDx * aimDx + aimDy * aimDy > 9f)
                    {
                        float targetYaw = (float)Math.Atan2(aimDy, aimDx);
                        HeadingYaw = MathUtil.DampAngle(HeadingYaw, targetYaw, _isDragging ? 16f : 12f, dt);
                    }
                }

                // Gait switching (Idle <-> Walk <-> Run)
                bool canLocomote = (CurrentClip == ClipId.Idle || CurrentClip == ClipId.Walk ||
                                    CurrentClip == ClipId.Run || CurrentClip == ClipId.Sit ||
                                    CurrentClip == ClipId.WakeUp || CurrentClip == ClipId.Meow);

                if (canLocomote && !shouldLoad)
                {
                    if (catSpeed > 185f || lagDist > 130f)
                    {
                        _idleTimer = 0f;
                        _lowSpeedTimer = 0f;
                        if (CurrentClip != ClipId.Run) TransitionTo(ClipId.Run, 0.10f);
                    }
                    else if (catSpeed > 18f || lagDist > 12f || (CurrentClip == ClipId.Run && catSpeed > 125f))
                    {
                        _idleTimer = 0f;
                        _lowSpeedTimer = 0f;
                        if (CurrentClip == ClipId.Run && catSpeed <= 125f) TransitionTo(ClipId.Walk, 0.12f);
                        else if (CurrentClip != ClipId.Walk && CurrentClip != ClipId.Run) TransitionTo(ClipId.Walk, 0.10f);
                    }
                    else if (catSpeed < 9f)
                    {
                        _lowSpeedTimer += dt;
                        if (_lowSpeedTimer > 0.06f && (CurrentClip == ClipId.Walk || CurrentClip == ClipId.Run))
                        {
                            TransitionTo(ClipId.Idle, 0.12f);
                        }
                    }
                }

                // Idle progression: 0.6s face cleanly -> 1.4s Sit -> +2.4s LieDown -> Sleep
                if (moveDist < 1.2f && catSpeed < 10f && (CurrentClip == ClipId.Idle || CurrentClip == ClipId.Sit))
                {
                    _idleTimer += dt;
                    if (_idleTimer > 0.6f && CurrentClip == ClipId.Idle)
                    {
                        float cleanAngle = (Math.Cos(HeadingYaw) >= 0f) ? 0.68f : 2.46f;
                        HeadingYaw = MathUtil.DampAngle(HeadingYaw, cleanAngle, 2.8f, dt);
                    }
                    if (_idleTimer > 1.4f && CurrentClip == ClipId.Idle)
                    {
                        TransitionTo(ClipId.Sit, 0.24f);
                    }
                    else if (_idleTimer > 3.8f && CurrentClip == ClipId.Sit)
                    {
                        _wakeRefX = targetX;
                        _wakeRefY = targetY;
                        TransitionTo(ClipId.LieDown, 0.22f);
                    }
                }
                else if (moveDist >= 1.2f || catSpeed >= 10f)
                {
                    _idleTimer = 0f;
                }
            }

            // Advance clip playback clock (ground-speed coupled stride for Walk & Run so paws grip without skating!)
            ClipInfo info = CatAnimations.GetInfo(CurrentClip);
            float rate = 1.0f;
            if (CurrentClip == ClipId.Walk)
            {
                // Stride distance in px for one full walk cycle ~ 38 * Scale
                float stridePx = Math.Max(20f, 38f * Scale);
                float cyclesPerSec = MathUtil.Clamp(_catSpeedPx / stridePx, 0.90f, 2.85f);
                rate = cyclesPerSec * info.Duration;
            }
            else if (CurrentClip == ClipId.Run)
            {
                // Gallop covers ~ 92 * Scale per full leap cycle
                float stridePx = Math.Max(45f, 92f * Scale);
                float cyclesPerSec = MathUtil.Clamp(_catSpeedPx / stridePx, 1.85f, 3.80f);
                rate = cyclesPerSec * info.Duration;
            }
            else if (IsPawClip(CurrentClip))
            {
                rate = _clickSpeedMult;
            }
            else if (CurrentClip == ClipId.Roll)
            {
                rate = _rollRate * info.Duration;
            }

            ClipTime += dt * rate;
            float u = ClipTime / info.Duration;

            // Trigger paw hit sound & impact callback right at HitTime (0.40)
            if (info.HitTime >= 0f && !_hitFiredForClip && u >= info.HitTime)
            {
                _hitFiredForClip = true;
                FireSound(CurrentClip == ClipId.PawBoth ? CatSoundEvent.Pats : CatSoundEvent.Pat);
                if (PawHit != null) PawHit(TargetX, TargetY, CurrentClip == ClipId.PawBoth);
            }

            // Handle clip completion / looping
            if (info.Loop)
            {
                if (ClipTime >= info.Duration) ClipTime -= info.Duration * (float)Math.Floor(ClipTime / info.Duration);
                u = ClipTime / info.Duration;
            }
            else if (u >= 1.0f)
            {
                if (IsPawClip(CurrentClip) && _clickQueue.Count > 0)
                {
                    ClipId nextPaw = _clickQueue.Dequeue();
                    TransitionTo(nextPaw, 0.05f);
                    u = 0f;
                }
                else
                {
                    _clickSpeedMult = 1.0f;
                    if (info.NextClip == ClipId.Sleep)
                    {
                        _wakeRefX = targetX;
                        _wakeRefY = targetY;
                    }
                    TransitionTo(info.NextClip, 0.14f);
                    u = 0f;
                }
            }

            // Evaluate current pose
            CatPose targetPose = CatAnimations.Evaluate(CurrentClip, u, HeadingYaw, WallTime, _meowLoud, _rollDir);

            // Apply live synchronized keyboard paws & office chair swivel when Typing!
            if (CurrentClip == ClipId.Typing)
            {
                CatAnimations.ApplyTypingPaws(
                    targetPose,
                    _smoothLeftX, _smoothLeftY, DeskState.LeftTapBounce,
                    _smoothRightX, _smoothRightY, DeskState.RightTapBounce,
                    _smoothLeanX);
            }
            targetPose.DeskPresence = _deskPresence;

            // Subtle eye gaze & head tracking toward pointer when idle/sitting/loading
            if (CurrentClip == ClipId.Idle || CurrentClip == ClipId.Sit || CurrentClip == ClipId.Loading)
            {
                float gx = MathUtil.Clamp((targetX - CatX) / (90f * Scale), -1f, 1f);
                float gy = MathUtil.Clamp((targetY - CatY) / (70f * Scale), -1f, 1f);
                targetPose.LookX = gx;
                targetPose.LookY = gy;
            }

            // Smooth cross-fade blending between clips
            if (_blendFromPose != null && _blendTimer < _blendDuration)
            {
                _blendTimer += dt;
                float bt = MathUtil.SmootherStep(0f, 1f, _blendTimer / _blendDuration);
                CatAnimations.BlendPose(CurrentPose, _blendFromPose, targetPose, bt);
                if (_blendTimer >= _blendDuration) _blendFromPose = null;
            }
            else
            {
                CurrentPose = targetPose;
            }

            // Hotspot onion-ring dot fades in when cat lags > 68px behind cursor (or > 16px during spin/purr)
            float hotspotThreshold = (CurrentClip == ClipId.SpinFall || CurrentClip == ClipId.PurrTurn) ? 16f : 68f;
            float wantHotspot = (distToTarget > hotspotThreshold) ? 1f : 0f;
            HotspotAlpha = MathUtil.Damp(HotspotAlpha, wantHotspot, 10f, dt);

            // Sync looping audio states (purr, sleep, roll)
            SyncLoopState("purr", ref _loopPurr, CurrentClip == ClipId.PurrTurn);
            SyncLoopState("sleep", ref _loopSleep, CurrentClip == ClipId.Sleep);
            SyncLoopState("roll", ref _loopRoll, CurrentClip == ClipId.Roll);
        }

        private void TransitionTo(ClipId next, float blendDuration)
        {
            if (CurrentPose != null)
            {
                _blendFromPose = CurrentPose.Clone();
                _blendTimer = 0f;
                _blendDuration = Math.Max(0.03f, blendDuration);
            }
            CurrentClip = next;
            ClipTime = 0f;
            _hitFiredForClip = false;
        }

        private static bool IsPawClip(ClipId c)
        {
            return c == ClipId.PawLeft || c == ClipId.PawRight || c == ClipId.PawBoth;
        }

        private void FireSound(CatSoundEvent ev)
        {
            if (SoundTriggered != null) SoundTriggered(ev);
        }

        private void SyncLoopState(string name, ref bool flag, bool desired)
        {
            if (flag != desired)
            {
                flag = desired;
                if (LoopSoundChanged != null) LoopSoundChanged(name, desired);
            }
        }
    }
}
