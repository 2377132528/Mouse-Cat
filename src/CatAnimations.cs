using System;
using System.Collections.Generic;

namespace CatCursor
{
    public enum ClipId
    {
        Idle,
        Walk,
        Run,
        Sit,
        Loading,
        LieDown,
        Sleep,
        WakeUp,
        PawLeft,
        PawRight,
        PawBoth,
        SpinFall,
        PurrTurn,
        Stretch,
        Meow,
        Roll,
        Typing
    }

    public class ClipInfo
    {
        public ClipId Id;
        public string Name;
        public string DisplayNameCn;
        public int FrameCount;
        public float Duration;
        public bool Loop;
        public ClipId NextClip;
        public float HitTime; // Normalized 0..1 for paw impact, < 0 if none

        public ClipInfo(ClipId id, string name, string cn, int frames, float duration, bool loop, ClipId next, float hitTime)
        {
            Id = id;
            Name = name;
            DisplayNameCn = cn;
            FrameCount = frames;
            Duration = duration;
            Loop = loop;
            NextClip = next;
            HitTime = hitTime;
        }
    }

    public static class CatAnimations
    {
        public static readonly List<ClipInfo> AllClips = new List<ClipInfo>
        {
            new ClipInfo(ClipId.Idle,     "Idle",          "待机",     32, 4.00f, true,  ClipId.Idle,  -1f),
            new ClipInfo(ClipId.Walk,     "Walk",          "行走",     16, 0.72f, true,  ClipId.Walk,  -1f),
            new ClipInfo(ClipId.Run,      "Run",           "奔跑",     12, 0.44f, true,  ClipId.Run,   -1f),
            new ClipInfo(ClipId.Sit,      "Sit",           "坐下",     32, 4.00f, true,  ClipId.Sit,   -1f),
            new ClipInfo(ClipId.Loading,  "Loading",       "加载中",   32, 3.20f, true,  ClipId.Loading,-1f),
            new ClipInfo(ClipId.LieDown,  "Lie down",      "趴下",     32, 2.10f, false, ClipId.Sleep, -1f),
            new ClipInfo(ClipId.Sleep,    "Sleep",         "打盹",     32, 3.60f, true,  ClipId.Sleep, -1f),
            new ClipInfo(ClipId.WakeUp,   "Wake up",       "醒来",     42, 2.80f, false, ClipId.Idle,  -1f),
            new ClipInfo(ClipId.PawLeft,  "Left paw",      "左爪拍",   16, 0.42f, false, ClipId.Idle,  0.40f),
            new ClipInfo(ClipId.PawRight, "Right paw",     "右爪拍",   16, 0.42f, false, ClipId.Idle,  0.40f),
            new ClipInfo(ClipId.PawBoth,  "Both paws",     "双爪扑",   20, 0.52f, false, ClipId.Idle,  0.40f),
            new ClipInfo(ClipId.SpinFall, "Spin and fall", "晕眩摔倒", 48, 3.60f, false, ClipId.Idle,  -1f),
            new ClipInfo(ClipId.PurrTurn, "Purr and turn", "开心转圈", 40, 2.60f, false, ClipId.Idle,  -1f),
            new ClipInfo(ClipId.Stretch,  "Stretch",       "伸懒腰",   24, 2.80f, true,  ClipId.Stretch,-1f),
            new ClipInfo(ClipId.Meow,     "Meow",          "喵喵叫",   28, 1.10f, false, ClipId.Idle,  -1f),
            new ClipInfo(ClipId.Roll,     "Roll",          "滚毛球",   24, 0.64f, true,  ClipId.Roll,  -1f),
            new ClipInfo(ClipId.Typing,   "Typing",        "办公敲键盘", 32, 2.40f, true, ClipId.Typing,-1f)
        };

        private static readonly Dictionary<ClipId, ClipInfo> ClipMap = BuildMap();

        private static Dictionary<ClipId, ClipInfo> BuildMap()
        {
            Dictionary<ClipId, ClipInfo> map = new Dictionary<ClipId, ClipInfo>();
            foreach (ClipInfo c in AllClips)
            {
                map[c.Id] = c;
            }
            return map;
        }

        public static ClipInfo GetInfo(ClipId id)
        {
            return ClipMap[id];
        }

        // Evaluate a CatPose for the given clip at normalized time u in [0, 1]
        public static CatPose Evaluate(ClipId clip, float u, float baseYaw, float wallTime, bool meowLoud, float rollDir)
        {
            u = MathUtil.Clamp01(u);
            CatPose p = CatPose.DefaultStanding(baseYaw);
            p.BoilTime = wallTime;
            p.MeowLoud = meowLoud;

            switch (clip)
            {
                case ClipId.Idle:
                    EvalIdle(p, u);
                    break;
                case ClipId.Walk:
                    EvalWalk(p, u);
                    break;
                case ClipId.Run:
                    EvalRun(p, u);
                    break;
                case ClipId.Sit:
                    EvalSit(p, u);
                    break;
                case ClipId.Loading:
                    EvalLoading(p, u);
                    break;
                case ClipId.LieDown:
                    EvalLieDown(p, u);
                    break;
                case ClipId.Sleep:
                    EvalSleep(p, u);
                    break;
                case ClipId.WakeUp:
                    EvalWakeUp(p, u);
                    break;
                case ClipId.PawLeft:
                    EvalPawSwat(p, u, true, false);
                    break;
                case ClipId.PawRight:
                    EvalPawSwat(p, u, false, true);
                    break;
                case ClipId.PawBoth:
                    EvalPawBoth(p, u);
                    break;
                case ClipId.SpinFall:
                    EvalSpinFall(p, u);
                    break;
                case ClipId.PurrTurn:
                    EvalPurrTurn(p, u);
                    break;
                case ClipId.Stretch:
                    EvalStretch(p, u);
                    break;
                case ClipId.Meow:
                    EvalMeow(p, u);
                    break;
                case ClipId.Roll:
                    EvalRoll(p, u, rollDir);
                    break;
                case ClipId.Typing:
                    EvalTyping(p, u, wallTime);
                    break;
            }
            return p;
        }

        private static float BlinkCurve(float u, float center, float halfWidth)
        {
            float d = Math.Abs(u - center);
            if (d >= halfWidth) return 1.0f;
            float t = d / halfWidth;
            return t * t;
        }

        private static void EvalIdle(CatPose p, float u)
        {
            float a = u * MathUtil.TWO_PI;
            float breath = (float)Math.Sin(a);
            p.PelvisY = 16.0f + breath * 0.42f;
            p.ChestY = 16.6f + breath * 0.60f;
            p.HeadOffset = new Vec3(6.4f, 10.6f + breath * 0.38f, 0f);
            p.HeadPitch = (float)Math.Sin(a * 0.5f) * 0.04f;
            p.HeadYaw = (float)Math.Sin(a) * 0.07f;

            // Gentle tail sway
            p.TailLift = 0.84f;
            p.TailCurl = 0.48f;
            p.TailPhase = a;
            p.TailWaveAmp = 0.26f;
            p.TailWag = (float)Math.Sin(a) * 0.14f;

            // Natural blink and subtle ear twitch
            p.EyeOpen = BlinkCurve(u, 0.62f, 0.045f);
            float earTwitch = (u > 0.25f && u < 0.34f) ? (float)Math.Sin((u - 0.25f) / 0.09f * MathUtil.PI) * 0.32f : 0f;
            p.EarPitchR = earTwitch;
        }

        // Authentic silky 4-beat lateral feline prowl:
        // Hind-Left (0.00) -> Front-Left (0.22) -> Hind-Right (0.50) -> Front-Right (0.72)
        // Feet always swing FORWARD (+X) in the air and push BACKWARD (-X) at constant speed on the ground!
        private static void EvalWalk(CatPose p, float u)
        {
            float a = u * MathUtil.TWO_PI;

            float phBL = u;
            float phFL = (u + 0.78f) % 1f;
            float phBR = (u + 0.50f) % 1f;
            float phFR = (u + 0.28f) % 1f;

            float stride = 15.0f;
            float liftFront = 5.5f;
            float liftBack = 5.0f;

            p.FootFL = StepFoot(10.4f, -5.2f, phFL, stride, liftFront, 0.38f, out p.PawCurlFL);
            p.FootFR = StepFoot(10.4f, 5.2f, phFR, stride, liftFront, 0.38f, out p.PawCurlFR);
            p.FootBL = StepFoot(-10.6f, -5.6f, phBL, stride, liftBack, 0.38f, out p.PawCurlBL);
            p.FootBR = StepFoot(-10.6f, 5.6f, phBR, stride, liftBack, 0.38f, out p.PawCurlBR);

            // Travelling silky spine wave with clean belly clearance; head stays level and gliding!
            float chestBob = (float)Math.Sin(a * 2f) * 0.85f;
            float hipBob = (float)Math.Sin((a - 1.35f) * 2f) * 0.85f;
            p.ChestY = 16.6f + chestBob;
            p.PelvisY = 16.0f + hipBob;
            p.TorsoArch = 0.6f + (float)Math.Sin((a - 0.65f) * 2f) * 0.7f;
            p.Roll = (float)Math.Sin(a) * 0.045f;

            p.HeadOffset = new Vec3(6.8f, 10.2f - chestBob * 0.65f, (float)Math.Sin(a) * -0.45f);
            p.HeadPitch = -0.04f - chestBob * 0.025f;
            p.HeadYaw = (float)Math.Cos(a) * 0.035f;

            p.TailLift = 0.84f;
            p.TailCurl = 0.50f;
            p.TailPhase = a;
            p.TailWaveAmp = 0.32f;
            p.TailWag = (float)Math.Sin(a - 0.6f) * 0.20f;
        }

        // Unified physically-accurate feline foot trajectory:
        // Swing (ph in [0..swingFrac)): moves smoothly FORWARD (-X -> +X) in air with soft paw droop -> reach.
        // Stance (ph in [swingFrac..1)): pushes BACKWARD (+X -> -X) at constant ground velocity (ZERO foot skate!).
        private static Vec3 StepFoot(float baseX, float baseZ, float ph, float stride, float lift, float swingFrac, out float pawCurl)
        {
            if (ph < swingFrac)
            {
                float s = ph / swingFrac; // 0..1 forward swing in air
                float easeX = MathUtil.SmootherStep(0f, 1f, s);
                float x = MathUtil.Lerp(baseX - stride * 0.5f, baseX + stride * 0.5f, easeX);

                // Asymmetric graceful cat paw arc: brisk clean lift-off, smooth low glide into soft landing
                float arc = (float)Math.Sin(s * MathUtil.PI);
                float y = (float)Math.Pow(Math.Max(0f, arc), 0.78) * lift * (1.14f - 0.28f * s);

                // Toes relax/curl back during lift-off, then extend gracefully forward for touch-down
                if (s < 0.60f)
                {
                    pawCurl = -(float)Math.Sin((s / 0.60f) * MathUtil.PI) * 0.85f;
                }
                else
                {
                    pawCurl = (float)Math.Sin(((s - 0.60f) / 0.40f) * MathUtil.PI) * 0.55f;
                }
                return new Vec3(x, y, baseZ);
            }
            else
            {
                float s = (ph - swingFrac) / (1f - swingFrac); // 0..1 linear ground push backward
                float x = MathUtil.Lerp(baseX + stride * 0.5f, baseX - stride * 0.5f, s);
                pawCurl = 0f;
                return new Vec3(x, 0f, baseZ);
            }
        }

        // Authentic rotary feline gallop: 100% phase-locked Extended Leap <-> Gathered Spine Curl!
        // At u = 0.50: front paws stretched MAX FORWARD (+23), hind legs kicking MAX BACKWARD (-23) -> FULL LEAP!
        // At u = 0.00: front paws tucked under chest, hind legs sweeping forward under belly -> GATHERED ARCH!
        private static void EvalRun(CatPose p, float u)
        {
            float a = u * MathUtil.TWO_PI;
            float strideF = 24.0f;
            float strideB = 24.0f;
            float swingFrac = 0.56f;

            // Front pair finishes forward swing right around u = 0.46..0.56;
            // Hind pair finishes backward ground push right around u = 0.43..0.52!
            float phFL = u;
            float phFR = (u + 0.09f) % 1f;
            float phBL = (u + 0.48f) % 1f;
            float phBR = (u + 0.57f) % 1f;

            p.FootFL = StepFoot(11.5f, -4.8f, phFL, strideF, 8.2f, swingFrac, out p.PawCurlFL);
            p.FootFR = StepFoot(11.5f, 4.8f, phFR, strideF, 8.2f, swingFrac, out p.PawCurlFR);
            p.FootBL = StepFoot(-11.5f, -5.2f, phBL, strideB, 8.5f, swingFrac, out p.PawCurlBL);
            p.FootBR = StepFoot(-11.5f, 5.2f, phBR, strideB, 8.5f, swingFrac, out p.PawCurlBR);

            // Spine extension perfectly phase-locked with the legs:
            // ext = -cos(a): +1 at u = 0.50 (EXTENDED SUPERMAN LEAP), -1 at u = 0.00 (GATHERED CURL)!
            float ext = -(float)Math.Cos(a);
            float leap = Math.Max(0f, -(float)Math.Cos(a - 0.25f));

            p.RootOffset = new Vec3(0f, leap * 7.2f, 0f);
            // Tilts nose up slightly during hind-leg takeoff (u ~ 0.25), tilts down slightly into front landing (u ~ 0.75)
            p.Pitch = (float)Math.Sin(a) * 0.24f;

            p.ChestX = 9.8f + ext * 3.8f;
            p.PelvisX = -10.8f - ext * 3.8f;
            p.ChestY = 16.4f + (float)Math.Sin(a) * 1.4f;
            p.PelvisY = 16.0f - (float)Math.Sin(a) * 1.4f;
            // Gathered (ext = -1) arches spine compactly; Extended (ext = +1) stretches sleek & flat!
            p.TorsoArch = 0.8f - ext * 3.2f;

            p.HeadOffset = new Vec3(8.6f + ext * 1.0f, 8.8f - leap * 0.8f, 0f);
            p.HeadPitch = -0.06f - p.Pitch * 0.65f;
            p.EarPitchL = 0.26f;
            p.EarPitchR = 0.26f;

            p.TailLift = 0.26f + ext * 0.10f;
            p.TailCurl = 0.12f;
            p.TailPhase = a;
            p.TailWaveAmp = 0.18f;
            p.ShadowScale = 1.0f - leap * 0.24f;
        }

        private static void EvalSit(CatPose p, float u)
        {
            float a = u * MathUtil.TWO_PI;
            float breath = (float)Math.Sin(a);

            // Plump iconic pear-shaped sitting cat matching catcursor.space!
            p.PelvisX = -6.2f;
            p.PelvisY = 9.4f;
            p.ChestX = 3.2f;
            p.ChestY = 18.2f + breath * 0.45f;
            p.TorsoArch = 1.6f;

            p.HeadOffset = new Vec3(3.4f, 11.6f + breath * 0.30f, 0f);
            p.HeadPitch = 0.02f + (float)Math.Sin(a * 0.5f) * 0.025f;
            p.HeadYaw = (float)Math.Sin(a) * 0.07f;

            // Front paws tucked cleanly directly underneath chest
            p.FootFL = new Vec3(7.8f, 0.2f, -4.0f);
            p.FootFR = new Vec3(7.8f, 0.2f, 4.0f);
            p.FootBL = new Vec3(-4.5f, 0.6f, -7.2f);
            p.FootBR = new Vec3(-4.5f, 0.6f, 7.2f);

            // Tail extends gracefully along the floor behind the sitting cat!
            p.TailOutFlat = 1.0f;
            p.TailTuck = 0f;
            p.TailPhase = a;
            p.TailWaveAmp = 0.10f;

            p.EyeOpen = BlinkCurve(u, 0.56f, 0.045f);
            p.ShadowScale = 0.96f;
        }

        private static void EvalLoading(CatPose p, float u)
        {
            EvalSit(p, u);
            float a = u * MathUtil.TWO_PI;
            // Attentive slight head tilt while loading
            p.HeadRoll = 0.08f * (float)Math.Sin(a);
            p.HeadPitch = 0.08f;
            p.EyeOpen = BlinkCurve(u, 0.78f, 0.04f);
            p.LoadingSpinner = 1.0f;
            p.LoadingPhase = u * MathUtil.TWO_PI * 2.0f; // 2 clean rotations per 3.2s clip
        }

        private static void EvalLieDown(CatPose p, float u)
        {
            CatPose sit = CatPose.DefaultStanding(p.Yaw);
            EvalSit(sit, 0f);
            CatPose sleep = CatPose.DefaultStanding(p.Yaw);
            EvalSleep(sleep, 0f);

            float t = MathUtil.SmootherStep(0.05f, 0.92f, u);
            BlendPose(p, sit, sleep, t);

            // Eyes gradually droop shut in second half
            if (u < 0.65f)
            {
                p.EyeMode = EyeMode.Normal;
                p.EyeOpen = MathUtil.Lerp(1.0f, 0.12f, MathUtil.SmoothStep(0.30f, 0.65f, u));
            }
            else
            {
                p.EyeMode = EyeMode.Sleep;
                p.EyeOpen = 0f;
            }
            p.SleepZzz = MathUtil.SmoothStep(0.82f, 1.0f, u);
            p.ZzzPhase = u * 0.6f;
        }

        private static void EvalSleep(CatPose p, float u)
        {
            float a = u * MathUtil.TWO_PI;
            float breath = (float)Math.Sin(a);

            p.PelvisX = -8.5f;
            p.PelvisY = 8.4f + breath * 0.65f;
            p.ChestX = 6.2f;
            p.ChestY = 8.8f + breath * 0.85f;
            p.TorsoArch = 1.8f + breath * 0.5f;
            p.TorsoSquash = 0.86f;

            // Head resting low and cozy beside tucked paws
            p.HeadOffset = new Vec3(7.6f, 2.8f + breath * 0.35f, 1.4f);
            p.HeadPitch = -0.22f;
            p.HeadYaw = 0.24f;
            p.HeadRoll = 0.16f;
            p.EarPitchL = 0.14f;
            p.EarPitchR = 0.14f;

            // Tucked paws
            p.FootFL = new Vec3(10.5f, 0f, -4.6f);
            p.FootFR = new Vec3(10.5f, 0f, 4.6f);
            p.FootBL = new Vec3(-9.5f, 0f, -6.5f);
            p.FootBR = new Vec3(-9.5f, 0f, 6.5f);

            p.TailTuck = 1.0f;
            p.TailLift = 0.15f;
            p.TailPhase = a;
            p.TailWaveAmp = 0.05f;

            p.EyeMode = EyeMode.Sleep;
            p.EyeOpen = 0f;
            p.SleepZzz = 1.0f;
            p.ZzzPhase = u;
            p.ShadowScale = 1.08f;
        }

        private static void EvalWakeUp(CatPose p, float u)
        {
            CatPose sleep = CatPose.DefaultStanding(p.Yaw);
            EvalSleep(sleep, 0f);
            CatPose stretch = CatPose.DefaultStanding(p.Yaw);
            EvalStretch(stretch, 0.45f);
            CatPose idle = CatPose.DefaultStanding(p.Yaw);
            EvalIdle(idle, 0f);

            if (u < 0.32f)
            {
                // Lift head & open sleepy eyes
                float t = MathUtil.SmootherStep(0f, 0.32f, u);
                BlendPose(p, sleep, stretch, t * 0.55f);
                p.EyeMode = t < 0.45f ? EyeMode.Sleep : EyeMode.Normal;
                p.EyeOpen = MathUtil.SmoothStep(0.35f, 0.9f, t);
                p.SleepZzz = 1f - t;
            }
            else if (u < 0.70f)
            {
                // Big morning stretch + little yawn
                float t = MathUtil.SmootherStep(0.32f, 0.54f, u);
                float back = MathUtil.SmootherStep(0.54f, 0.70f, u);
                BlendPose(p, sleep, stretch, MathUtil.Lerp(0.55f, 1.0f, t));
                if (back > 0f)
                {
                    BlendPose(p, p.Clone(), idle, back * 0.35f);
                }
                p.MouthOpen = (float)Math.Sin(MathUtil.Clamp01((u - 0.36f) / 0.24f) * MathUtil.PI) * 0.65f;
                p.EyeMode = p.MouthOpen > 0.35f ? EyeMode.Happy : EyeMode.Normal;
                p.SleepZzz = 0f;
            }
            else
            {
                // Settle briskly into standing idle
                float t = MathUtil.SmootherStep(0.70f, 1.0f, u);
                BlendPose(p, stretch, idle, 0.35f + 0.65f * t);
                p.EyeMode = EyeMode.Normal;
                p.EyeOpen = 1.0f;
                p.SleepZzz = 0f;
            }
        }

        private static void EvalPawSwat(CatPose p, float u, bool left, bool right)
        {
            EvalIdle(p, 0f);
            // Anticipation [0..0.24], fast swat [0.24..0.44], recover [0.44..1.0]
            float wind = MathUtil.SmoothStep(0f, 0.22f, u) * (1f - MathUtil.SmoothStep(0.22f, 0.38f, u));
            float strike = MathUtil.SmoothStep(0.22f, 0.40f, u) * (1f - MathUtil.SmoothStep(0.46f, 0.96f, u));
            float impact = MathUtil.SmoothStep(0.35f, 0.41f, u) * (1f - MathUtil.SmoothStep(0.41f, 0.78f, u));

            p.Pitch = wind * 0.20f - strike * 0.14f;
            p.ChestX = 9.5f - wind * 2.4f + strike * 3.8f;
            p.ChestY = 18.0f + wind * 2.5f - strike * 1.2f;
            p.HeadOffset = new Vec3(7.0f + strike * 2.4f, 12.2f + wind * 1.2f - strike * 1.2f, 0f);
            p.HeadPitch = wind * 0.12f - strike * 0.14f;
            p.TailLift = 0.85f + strike * 0.15f;

            if (left)
            {
                Vec3 windPos = new Vec3(14.0f, 14.5f, -9.5f);
                Vec3 hitPos = new Vec3(26.5f, 1.5f, -3.5f);
                Vec3 restPos = new Vec3(12.0f, 0f, -6.2f);
                p.FootFL = Vec3.Lerp(Vec3.Lerp(restPos, windPos, wind), hitPos, strike);
                p.HeadYaw = -0.14f * strike;
                p.ImpactL = impact;
            }
            if (right)
            {
                Vec3 windPos = new Vec3(14.0f, 14.5f, 9.5f);
                Vec3 hitPos = new Vec3(26.5f, 1.5f, 3.5f);
                Vec3 restPos = new Vec3(12.0f, 0f, 6.2f);
                p.FootFR = Vec3.Lerp(Vec3.Lerp(restPos, windPos, wind), hitPos, strike);
                p.HeadYaw = 0.14f * strike;
                p.ImpactR = impact;
            }
        }

        private static void EvalPawBoth(CatPose p, float u)
        {
            EvalIdle(p, 0f);
            // Rear up playfully [0..0.28], pounce slam [0.28..0.44], bounce recover [0.44..1.0]
            float rear = MathUtil.SmoothStep(0f, 0.24f, u) * (1f - MathUtil.SmoothStep(0.24f, 0.40f, u));
            float slam = MathUtil.SmoothStep(0.26f, 0.41f, u) * (1f - MathUtil.SmoothStep(0.50f, 0.98f, u));
            float impact = MathUtil.SmoothStep(0.36f, 0.42f, u) * (1f - MathUtil.SmoothStep(0.42f, 0.82f, u));

            p.RootOffset = new Vec3(slam * 2.5f, rear * 7.8f, 0f);
            p.Pitch = rear * 0.56f - slam * 0.22f;
            p.ChestX = 9.5f - rear * 2.0f + slam * 4.5f;
            p.ChestY = 18.0f + rear * 5.0f - slam * 3.8f;
            p.HeadOffset = new Vec3(6.8f + slam * 2.5f, 12.2f + rear * 1.5f - slam * 1.8f, 0f);

            Vec3 restL = new Vec3(12.0f, 0f, -6.2f);
            Vec3 restR = new Vec3(12.0f, 0f, 6.2f);
            Vec3 upL = new Vec3(18.0f, 16.0f, -11.5f);
            Vec3 upR = new Vec3(18.0f, 16.0f, 11.5f);
            Vec3 hitL = new Vec3(26.0f, 0.8f, -5.8f);
            Vec3 hitR = new Vec3(26.0f, 0.8f, 5.8f);

            p.FootFL = Vec3.Lerp(Vec3.Lerp(restL, upL, rear), hitL, slam);
            p.FootFR = Vec3.Lerp(Vec3.Lerp(restR, upR, rear), hitR, slam);
            p.ImpactL = impact;
            p.ImpactR = impact;
            p.TailLift = 0.92f;
            p.ShadowScale = 1.0f - rear * 0.22f + slam * 0.08f;
        }

        private static void EvalSpinFall(CatPose p, float u)
        {
            EvalIdle(p, 0f);
            if (u < 0.38f)
            {
                // Phase 1: 3 rapid frantic spins
                float t = u / 0.38f;
                float spinAngle = MathUtil.EaseOutCubic(t) * MathUtil.TWO_PI * 3.0f;
                p.Yaw += spinAngle;
                float hop = (float)Math.Sin(t * MathUtil.PI);
                p.RootOffset = new Vec3(0f, hop * 8.0f, 0f);
                p.Pitch = hop * 0.25f;
                p.Roll = (float)Math.Sin(t * MathUtil.TWO_PI * 3f) * 0.25f;
                p.FootFL = new Vec3(14f, 6f * hop, -9f);
                p.FootFR = new Vec3(14f, 6f * hop, 9f);
                p.FootBL = new Vec3(-14f, 4f * hop, -9f);
                p.FootBR = new Vec3(-14f, 4f * hop, 9f);
                p.TailLift = 0.35f;
                p.TailWag = (float)Math.Sin(t * MathUtil.TWO_PI * 4f) * 0.7f;
                p.EyeMode = EyeMode.Dizzy;
                p.DizzyPhase = u * 26.0f;
                p.ShadowScale = 1.0f - hop * 0.25f;
            }
            else if (u < 0.80f)
            {
                // Phase 2: Tumble onto back with 4 paws sticking adorably in the air + orbiting stars
                float t = (u - 0.38f) / 0.42f;
                float fallIn = MathUtil.EaseOutCubic(MathUtil.Clamp01(t * 4.5f));
                float bounce = (float)Math.Abs(Math.Sin(MathUtil.Clamp01(t * 3.0f) * MathUtil.PI)) * (1f - t) * 3.5f;

                p.Roll = MathUtil.Lerp(0f, MathUtil.PI, fallIn);
                p.RootOffset = new Vec3(0f, -2.5f * fallIn + bounce, 0f);
                p.PelvisY = 12.0f;
                p.ChestY = 12.4f;

                float twitch = (float)Math.Sin(t * MathUtil.TWO_PI * 3.5f) * 2.2f;
                p.FootFL = new Vec3(10.5f + twitch, -3.5f, -6.8f);
                p.FootFR = new Vec3(10.5f - twitch, -3.5f, 6.8f);
                p.FootBL = new Vec3(-10.5f - twitch, -3.5f, -7.2f);
                p.FootBR = new Vec3(-10.5f + twitch, -3.5f, 7.2f);

                p.TailOutFlat = 0.85f;
                p.TailLift = 0.08f;
                p.TailCurl = 0.05f;
                p.TailWag = (float)Math.Sin(t * MathUtil.TWO_PI * 2f) * 0.25f;

                p.EyeMode = EyeMode.Dizzy;
                p.DizzyPhase = u * 24.0f;
                p.DizzyStars = MathUtil.SmoothStep(0.05f, 0.20f, t) * (1f - MathUtil.SmoothStep(0.82f, 1.0f, t));
                p.StarsPhase = u * MathUtil.TWO_PI * 3.5f;

                // Brief comic MEOW! on landing
                p.MeowBubble = MathUtil.SmoothStep(0.04f, 0.14f, t) * (1f - MathUtil.SmoothStep(0.45f, 0.60f, t));
                p.MeowLoud = true;
                p.MouthOpen = p.MeowBubble * 0.8f;
                p.ShadowScale = 1.15f;
            }
            else
            {
                // Phase 3: Roll upright back to standing
                float t = (u - 0.80f) / 0.20f;
                float s = MathUtil.SmootherStep(0f, 1f, t);
                p.Roll = MathUtil.Lerp(MathUtil.PI, MathUtil.TWO_PI, s);
                float hop = (float)Math.Sin(s * MathUtil.PI) * 5.0f;
                p.RootOffset = new Vec3(0f, MathUtil.Lerp(-2.5f, 0f, s) + hop, 0f);
                p.EyeMode = t < 0.5f ? EyeMode.Dizzy : EyeMode.Normal;
                p.DizzyPhase = u * 20.0f;
                p.DizzyStars = (1f - s) * 0.5f;
                p.StarsPhase = u * MathUtil.TWO_PI * 3.5f;
            }
        }

        private static void EvalPurrTurn(CatPose p, float u)
        {
            EvalIdle(p, u);
            float a = u * MathUtil.TWO_PI;

            // Joyful 360 degree twirl
            float spinT = MathUtil.SmootherStep(0.08f, 0.90f, u);
            p.Yaw += spinT * MathUtil.TWO_PI;

            // Happy little bounce steps during the turn
            float bounce = (float)Math.Abs(Math.Sin(u * MathUtil.PI * 6f));
            float env = MathUtil.SmoothStep(0f, 0.14f, u) * (1f - MathUtil.SmoothStep(0.84f, 1.0f, u));
            p.RootOffset = new Vec3(0f, bounce * 3.2f * env, 0f);
            p.ChestY = 19.5f + env * 2.5f;
            p.HeadPitch = 0.14f * env;
            p.HeadRoll = (float)Math.Sin(a * 2f) * 0.12f * env;

            // Playful prancing feet
            float step = (float)Math.Sin(u * MathUtil.TWO_PI * 4f) * env;
            p.FootFL = new Vec3(11.5f, Math.Max(0f, step) * 4.5f, -5.8f);
            p.FootFR = new Vec3(11.5f, Math.Max(0f, -step) * 4.5f, 5.8f);
            p.FootBL = new Vec3(-11.5f, Math.Max(0f, -step) * 3.8f, -6.2f);
            p.FootBR = new Vec3(-11.5f, Math.Max(0f, step) * 3.8f, 6.2f);

            p.TailLift = 0.95f;
            p.TailCurl = 0.55f;
            p.TailPhase = a * 3f;
            p.TailWaveAmp = 0.42f;

            p.EyeMode = env > 0.2f ? EyeMode.Happy : EyeMode.Normal;
            p.PurrFx = env;
            p.PurrPhase = u;
        }

        private static void EvalStretch(CatPose p, float u)
        {
            float a = u * MathUtil.TWO_PI;
            float sway = (float)Math.Sin(a);

            // Play-bow / yarn-pull stretch: rump high, chest low, front paws extended far forward
            p.PelvisX = -15.5f - sway * 1.2f;
            p.PelvisY = 20.5f + sway * 1.0f;
            p.ChestX = 11.2f + sway * 1.4f;
            p.ChestY = 10.6f - sway * 0.8f;
            p.TorsoArch = -2.2f;

            p.HeadOffset = new Vec3(8.5f, 8.0f, 0f);
            p.HeadPitch = 0.14f;
            p.EarPitchL = -0.10f;
            p.EarPitchR = -0.10f;

            p.FootFL = new Vec3(23.5f + sway * 1.5f, 0f, -5.5f);
            p.FootFR = new Vec3(23.5f + sway * 1.5f, 0f, 5.5f);
            p.FootBL = new Vec3(-14.5f, 0f, -6.8f);
            p.FootBR = new Vec3(-14.5f, 0f, 6.8f);

            p.TailLift = 0.96f;
            p.TailCurl = 0.48f;
            p.TailPhase = a;
            p.TailWaveAmp = 0.30f;
            p.ShadowScale = 1.12f;
        }

        private static void EvalMeow(CatPose p, float u)
        {
            EvalIdle(p, u);
            float openEnv = MathUtil.SmoothStep(0.08f, 0.24f, u) * (1f - MathUtil.SmoothStep(0.68f, 0.92f, u));
            float bubbleEnv = MathUtil.SmoothStep(0.06f, 0.18f, u) * (1f - MathUtil.SmoothStep(0.76f, 0.96f, u));

            p.ChestY = 18.0f + openEnv * 2.2f;
            p.HeadOffset = new Vec3(7.0f, 12.6f + openEnv * 1.6f, 0f);
            p.HeadPitch = openEnv * 0.28f;
            p.EarSplay = openEnv * 0.12f;
            p.TailLift = 0.90f;
            p.TailWag = (float)Math.Sin(u * MathUtil.TWO_PI * 2f) * 0.25f;

            p.MouthOpen = openEnv;
            p.MeowBubble = bubbleEnv;
            p.EyeMode = openEnv > 0.55f ? EyeMode.Happy : EyeMode.Normal;
        }

        private static void EvalRoll(CatPose p, float u, float rollDir)
        {
            float dir = rollDir < 0f ? -1f : 1f;
            float a = u * MathUtil.TWO_PI * dir;

            // Compact round cat furball somersaulting cleanly around pivotY=12
            p.CurlBall = 1.0f;
            p.PelvisX = -3.8f;
            p.PelvisY = 12.2f;
            p.ChestX = 3.8f;
            p.ChestY = 12.2f;
            p.TorsoArch = 2.0f;
            p.HeadOffset = new Vec3(2.8f, 3.6f, 0f);
            p.HeadPitch = -0.35f;

            // Tuck all 4 feet neatly inside the ball
            p.FootFL = new Vec3(3.5f, 8.0f, -4.0f);
            p.FootFR = new Vec3(3.5f, 8.0f, 4.0f);
            p.FootBL = new Vec3(-3.5f, 8.0f, -4.0f);
            p.FootBR = new Vec3(-3.5f, 8.0f, 4.0f);

            p.TailTuck = 1.0f;
            p.TailLift = 0.05f;

            // Smooth in-place somersault around pivotY=12
            p.Pitch = -a;
            float bounce = (float)Math.Abs(Math.Sin(u * MathUtil.TWO_PI)) * 2.4f;
            p.RootOffset = new Vec3(0f, 1.5f + bounce, 0f);
            p.EyeMode = EyeMode.Normal;
            p.ShadowScale = 0.85f;
        }

        private static void EvalTyping(CatPose p, float u, float wallTime)
        {
            // Adorable upright cat seated snugly behind its computer desk (big face clearly above desk edge!)
            float a = u * MathUtil.TWO_PI;
            float breath = (float)Math.Sin(a);

            p.DeskPresence = 1.0f;
            p.Yaw = MathUtil.PI * 0.5f;
            p.RootOffset = new Vec3(0f, 4.0f, -10.0f);

            p.PelvisX = -3.5f;
            p.PelvisY = 8.5f;
            p.ChestX = 2.0f;
            p.ChestY = 18.0f + breath * 0.45f;
            p.TorsoArch = 1.2f;

            // Plump expressive head perched cleanly above desk back edge (eyes 100% visible!)
            p.HeadOffset = new Vec3(2.8f, 12.6f + breath * 0.30f, 0f);
            p.HeadPitch = -0.10f + (float)Math.Sin(a * 2f) * 0.025f;
            p.HeadYaw = (float)Math.Sin(a) * 0.05f;

            p.FootBL = new Vec3(-4.0f, 0.5f, -6.5f);
            p.FootBR = new Vec3(-4.0f, 0.5f, 6.5f);

            float tapL = (float)Math.Max(0.0, Math.Sin(wallTime * 11.0));
            float tapR = (float)Math.Max(0.0, Math.Sin(wallTime * 11.0 + Math.PI));
            float demoLX = -0.52f + (float)Math.Sin(wallTime * 2.1) * 0.28f;
            float demoLY = 0.40f + (float)Math.Cos(wallTime * 3.0) * 0.25f;
            float demoRX = 0.48f + (float)Math.Cos(wallTime * 2.4) * 0.28f;
            float demoRY = 0.45f + (float)Math.Sin(wallTime * 2.7) * 0.25f;

            ApplyTypingPaws(p, demoLX, demoLY, tapL, demoRX, demoRY, tapR, 0f);

            p.TailLift = 0.85f;
            p.TailCurl = 0.52f;
            p.TailPhase = a * 2f;
            p.TailWaveAmp = 0.30f;
            p.TailWag = (float)Math.Sin(a * 1.5f) * 0.25f;
            p.EyeOpen = BlinkCurve(u, 0.74f, 0.04f);
            p.ShadowScale = 0.0f;
        }

        // Sync cat's office-chair glide, eye gaze, head nod, and short plush typing paws to the pressed keys!
        public static void ApplyTypingPaws(
            CatPose p,
            float leftNormX, float leftNormY, float leftTap,
            float rightNormX, float rightNormY, float rightTap,
            float leanX)
        {
            p.TypingLeanX = leanX;
            p.TypingPawLX = leftNormX;
            p.TypingPawLY = leftNormY;
            p.TypingTapL = leftTap;
            p.TypingPawRX = rightNormX;
            p.TypingPawRY = rightNormY;
            p.TypingTapR = rightTap;

            // Smooth swivel-chair glide along desk back edge so paws stay firmly attached to shoulders and never overstretch!
            float bodyWorldX = MathUtil.Clamp(leanX * 52.0f, -40.0f, 40.0f);
            p.RootOffset = new Vec3(bodyWorldX, 4.0f, -10.0f);

            // Expressive cute typing head nod & focused gaze toward pressed keys
            float tapEnergy = Math.Max(leftTap, rightTap);
            p.HeadPitch = -0.10f - tapEnergy * 0.07f;
            p.HeadYaw = -leanX * 0.26f;
            p.HeadRoll = leanX * 0.08f;
            p.LookX = MathUtil.Clamp(leanX * 0.90f, -0.95f, 0.95f);
            p.LookY = 0.48f;
        }

        public static void BlendPose(CatPose dst, CatPose a, CatPose b, float t)
        {
            t = MathUtil.Clamp01(t);
            dst.RootOffset = Vec3.Lerp(a.RootOffset, b.RootOffset, t);
            dst.Yaw = MathUtil.LerpAngle(a.Yaw, b.Yaw, t);
            dst.Pitch = MathUtil.Lerp(a.Pitch, b.Pitch, t);
            dst.Roll = MathUtil.Lerp(a.Roll, b.Roll, t);

            dst.PelvisX = MathUtil.Lerp(a.PelvisX, b.PelvisX, t);
            dst.PelvisY = MathUtil.Lerp(a.PelvisY, b.PelvisY, t);
            dst.ChestX = MathUtil.Lerp(a.ChestX, b.ChestX, t);
            dst.ChestY = MathUtil.Lerp(a.ChestY, b.ChestY, t);
            dst.TorsoArch = MathUtil.Lerp(a.TorsoArch, b.TorsoArch, t);
            dst.TorsoSquash = MathUtil.Lerp(a.TorsoSquash, b.TorsoSquash, t);
            dst.CurlBall = MathUtil.Lerp(a.CurlBall, b.CurlBall, t);

            dst.HeadOffset = Vec3.Lerp(a.HeadOffset, b.HeadOffset, t);
            dst.HeadYaw = MathUtil.Lerp(a.HeadYaw, b.HeadYaw, t);
            dst.HeadPitch = MathUtil.Lerp(a.HeadPitch, b.HeadPitch, t);
            dst.HeadRoll = MathUtil.Lerp(a.HeadRoll, b.HeadRoll, t);
            dst.EarPitchL = MathUtil.Lerp(a.EarPitchL, b.EarPitchL, t);
            dst.EarPitchR = MathUtil.Lerp(a.EarPitchR, b.EarPitchR, t);
            dst.EarSplay = MathUtil.Lerp(a.EarSplay, b.EarSplay, t);

            dst.FootFL = Vec3.Lerp(a.FootFL, b.FootFL, t);
            dst.FootFR = Vec3.Lerp(a.FootFR, b.FootFR, t);
            dst.FootBL = Vec3.Lerp(a.FootBL, b.FootBL, t);
            dst.FootBR = Vec3.Lerp(a.FootBR, b.FootBR, t);
            dst.PawCurlFL = MathUtil.Lerp(a.PawCurlFL, b.PawCurlFL, t);
            dst.PawCurlFR = MathUtil.Lerp(a.PawCurlFR, b.PawCurlFR, t);
            dst.PawCurlBL = MathUtil.Lerp(a.PawCurlBL, b.PawCurlBL, t);
            dst.PawCurlBR = MathUtil.Lerp(a.PawCurlBR, b.PawCurlBR, t);

            dst.TailLift = MathUtil.Lerp(a.TailLift, b.TailLift, t);
            dst.TailCurl = MathUtil.Lerp(a.TailCurl, b.TailCurl, t);
            dst.TailWag = MathUtil.Lerp(a.TailWag, b.TailWag, t);
            dst.TailPhase = MathUtil.Lerp(a.TailPhase, b.TailPhase, t);
            dst.TailWaveAmp = MathUtil.Lerp(a.TailWaveAmp, b.TailWaveAmp, t);
            dst.TailTuck = MathUtil.Lerp(a.TailTuck, b.TailTuck, t);
            dst.TailOutFlat = MathUtil.Lerp(a.TailOutFlat, b.TailOutFlat, t);

            dst.EyeOpen = MathUtil.Lerp(a.EyeOpen, b.EyeOpen, t);
            dst.LookX = MathUtil.Lerp(a.LookX, b.LookX, t);
            dst.LookY = MathUtil.Lerp(a.LookY, b.LookY, t);
            dst.MouthOpen = MathUtil.Lerp(a.MouthOpen, b.MouthOpen, t);
            dst.EyeMode = t < 0.5f ? a.EyeMode : b.EyeMode;
            dst.DizzyPhase = b.DizzyPhase;
            dst.LoadingSpinner = MathUtil.Lerp(a.LoadingSpinner, b.LoadingSpinner, t);
            dst.LoadingPhase = b.LoadingPhase;
            dst.MeowBubble = MathUtil.Lerp(a.MeowBubble, b.MeowBubble, t);
            dst.MeowLoud = b.MeowLoud;
            dst.BoilTime = b.BoilTime;
            dst.SleepZzz = MathUtil.Lerp(a.SleepZzz, b.SleepZzz, t);
            dst.ZzzPhase = b.ZzzPhase;
            dst.PurrFx = MathUtil.Lerp(a.PurrFx, b.PurrFx, t);
            dst.PurrPhase = b.PurrPhase;
            dst.DizzyStars = MathUtil.Lerp(a.DizzyStars, b.DizzyStars, t);
            dst.StarsPhase = b.StarsPhase;
            dst.ImpactL = MathUtil.Lerp(a.ImpactL, b.ImpactL, t);
            dst.ImpactR = MathUtil.Lerp(a.ImpactR, b.ImpactR, t);
            dst.ShadowScale = MathUtil.Lerp(a.ShadowScale, b.ShadowScale, t);
            dst.DeskPresence = MathUtil.Lerp(a.DeskPresence, b.DeskPresence, t);
            dst.TypingLeanX = MathUtil.Lerp(a.TypingLeanX, b.TypingLeanX, t);
            dst.TypingPawLX = MathUtil.Lerp(a.TypingPawLX, b.TypingPawLX, t);
            dst.TypingPawLY = MathUtil.Lerp(a.TypingPawLY, b.TypingPawLY, t);
            dst.TypingTapL = MathUtil.Lerp(a.TypingTapL, b.TypingTapL, t);
            dst.TypingPawRX = MathUtil.Lerp(a.TypingPawRX, b.TypingPawRX, t);
            dst.TypingPawRY = MathUtil.Lerp(a.TypingPawRY, b.TypingPawRY, t);
            dst.TypingTapR = MathUtil.Lerp(a.TypingTapR, b.TypingTapR, t);
        }
    }
}
