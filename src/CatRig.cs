using System;

namespace CatCursor
{
    public enum EyeMode
    {
        Normal,
        Happy,
        Sleep,
        Dizzy
    }

    public class CatPose
    {
        // Root world transform in rig units
        public Vec3 RootOffset;
        public float Yaw;       // Radians: 0 = +X (right), PI = -X (left), PI/2 = +Z (toward viewer)
        public float Pitch;     // Body nose pitch (+ = nose up)
        public float Roll;      // Body barrel roll (+ = tilt right)

        // Spine & torso offsets in cat-local space (+X forward, +Y up, +Z right)
        public float PelvisY = 16.0f;
        public float PelvisX = -10.5f;
        public float ChestY = 16.6f;
        public float ChestX = 9.0f;
        public float TorsoArch = 0.6f;   // Mid-spine arch (+) or sag (-)
        public float TorsoSquash = 1.0f; // >1 taller, <1 flatter loaf
        public float CurlBall = 0f;      // 0..1 curl into round ball for Roll / Sleep

        // Head transform relative to chest (chubby nestled chibi head)
        public Vec3 HeadOffset = new Vec3(6.4f, 10.6f, 0f);
        public float HeadYaw = 0f;
        public float HeadPitch = 0f;
        public float HeadRoll = 0f;

        // Ears
        public float EarPitchL = 0f;
        public float EarPitchR = 0f;
        public float EarSplay = 0f;

        // Feet targets (wrist/ankle pad positions) in cat-local space (+X forward, +Y up, +Z right)
        public Vec3 FootFL = new Vec3(10.2f, 0f, -5.5f);
        public Vec3 FootFR = new Vec3(10.2f, 0f, 5.5f);
        public Vec3 FootBL = new Vec3(-10.8f, 0f, -6.0f);
        public Vec3 FootBR = new Vec3(-10.8f, 0f, 6.0f);

        // Paw curl/flex (-1 = toes droop back during lift, 0 = flat planted on ground, +1 = reach forward)
        public float PawCurlFL = 0f;
        public float PawCurlFR = 0f;
        public float PawCurlBL = 0f;
        public float PawCurlBR = 0f;

        // Tail shape parameters (12 segments)
        public float TailLift = 0.78f;
        public float TailCurl = 0.45f;
        public float TailWag = 0f;
        public float TailPhase = 0f;
        public float TailWaveAmp = 0.24f;
        public float TailTuck = 0f;
        public float TailOutFlat = 0f;

        // Facial expression & FX
        public EyeMode EyeMode = EyeMode.Normal;
        public float EyeOpen = 1.0f;
        public float LookX = 0f;
        public float LookY = 0f;
        public float MouthOpen = 0f;
        public float DizzyPhase = 0f;

        // Special overlay states
        public float LoadingSpinner = 0f;
        public float LoadingPhase = 0f;
        public float MeowBubble = 0f;
        public bool MeowLoud = true;
        public float BoilTime = 0f;
        public float SleepZzz = 0f;
        public float ZzzPhase = 0f;
        public float PurrFx = 0f;
        public float PurrPhase = 0f;
        public float DizzyStars = 0f;
        public float StarsPhase = 0f;
        public float ImpactL = 0f;
        public float ImpactR = 0f;
        public float ShadowScale = 1.0f;

        // Office desk workstation typing state (0 = hidden, 1 = full workstation in front of cat)
        public float DeskPresence = 0f;
        public float TypingLeanX = 0f;     // Subtle torso swivel lean (-1..+1 screen X)
        public float TypingPawLX = -0.35f; // Screen-left paw target NormX (-1..+1)
        public float TypingPawLY = 0.50f;  // Screen-left paw target NormY (0..1)
        public float TypingTapL = 0f;      // 0..1 active tap down bounce
        public float TypingPawRX = 0.35f;  // Screen-right paw target NormX (-1..+1)
        public float TypingPawRY = 0.50f;  // Screen-right paw target NormY (0..1)
        public float TypingTapR = 0f;      // 0..1 active tap down bounce

        public CatPose Clone()
        {
            return (CatPose)MemberwiseClone();
        }

        public static CatPose DefaultStanding(float yaw)
        {
            CatPose p = new CatPose();
            p.Yaw = yaw;
            return p;
        }
    }

    public class CatSkeleton
    {
        // Cute chunky Cat Cursor proportions (in rig units)
        public const float SKULL_RX = 14.6f;
        public const float SKULL_RY = 12.6f;
        public const float SKULL_RZ = 13.4f;
        public const float PELVIS_R = 10.2f;
        public const float CHEST_R = 9.4f;

        // Digitigrade feline limb segment lengths (compact, organic & plush with crisp tummy clearance)
        public const float UPPER_LEN = 9.4f;   // Front upper arm
        public const float FORE_LEN = 9.0f;    // Front forearm
        public const float THIGH_LEN = 10.0f;  // Hind muscular thigh
        public const float SHIN_LEN = 9.2f;    // Hind lower leg (to hock/ankle)
        public const float PAW_LEN = 4.5f;     // Cushioned forward feline paw

        public const int TAIL_N = 12;
        public const float TAIL_LEN = 38.0f;
        public const float TAIL_R0 = 4.6f;
        public const float TAIL_R1 = 2.0f;
        public const float OUTLINE_WIDTH = 3.2f;
        public const float REACH = 23.0f;

        // Evaluated 3D world positions
        public Vec3 Pelvis;
        public Vec3 MidSpine;
        public Vec3 Chest;
        public Vec3 Neck;
        public Vec3 Head;

        // Head orientation basis in world space
        public Vec3 HeadForward;
        public Vec3 HeadUp;
        public Vec3 HeadRight;

        // Ears
        public Vec3 EarLBase, EarLTip, EarLOuter, EarLInner;
        public Vec3 EarRBase, EarRTip, EarROuter, EarRInner;

        // 4 digitigrade legs: Root (Shoulder/Hip) -> Mid (Elbow/Knee) -> Ankle (Wrist/Hock) -> Paw (Toe tip)
        public Vec3 ShoulderFL, ElbowFL, WristFL, PawFL;
        public Vec3 ShoulderFR, ElbowFR, WristFR, PawFR;
        public Vec3 HipBL, KneeBL, HockBL, PawBL;
        public Vec3 HipBR, KneeBR, HockBR, PawBR;

        // 12-segment tail
        public Vec3[] Tail = new Vec3[TAIL_N + 1];
        public float[] TailRadius = new float[TAIL_N + 1];

        // Ground shadow center
        public Vec3 ShadowCenter;

        public void Evaluate(CatPose pose)
        {
            float yaw = pose.Yaw;
            float pitch = pose.Pitch;
            float roll = pose.Roll;
            Vec3 root = pose.RootOffset;

            // 1. Spine (local space)
            Vec3 pelvisL = new Vec3(pose.PelvisX, pose.PelvisY, 0f);
            Vec3 chestL = new Vec3(pose.ChestX, pose.ChestY, 0f);
            Vec3 midL = Vec3.Lerp(pelvisL, chestL, 0.5f) + new Vec3(0f, pose.TorsoArch, 0f);
            Vec3 headL = chestL + pose.HeadOffset;
            Vec3 neckL = Vec3.Lerp(chestL, headL, 0.45f);

            Pelvis = MathUtil.LocalToWorld(pelvisL, yaw, pitch, roll, root);
            MidSpine = MathUtil.LocalToWorld(midL, yaw, pitch, roll, root);
            Chest = MathUtil.LocalToWorld(chestL, yaw, pitch, roll, root);
            Neck = MathUtil.LocalToWorld(neckL, yaw, pitch, roll, root);
            Head = MathUtil.LocalToWorld(headL, yaw, pitch, roll, root);

            // 2. Head local basis transformed to world
            Vec3 hFwdLocal = TransformHeadDir(new Vec3(1f, 0f, 0f), pose.HeadYaw, pose.HeadPitch, pose.HeadRoll);
            Vec3 hUpLocal = TransformHeadDir(new Vec3(0f, 1f, 0f), pose.HeadYaw, pose.HeadPitch, pose.HeadRoll);
            Vec3 hRightLocal = TransformHeadDir(new Vec3(0f, 0f, 1f), pose.HeadYaw, pose.HeadPitch, pose.HeadRoll);

            HeadForward = MathUtil.LocalToWorld(hFwdLocal, yaw, pitch, roll, new Vec3(0, 0, 0), 0f).Normalized();
            HeadUp = MathUtil.LocalToWorld(hUpLocal, yaw, pitch, roll, new Vec3(0, 0, 0), 0f).Normalized();
            HeadRight = MathUtil.LocalToWorld(hRightLocal, yaw, pitch, roll, new Vec3(0, 0, 0), 0f).Normalized();

            // 3. Ears
            BuildEar(-1f, pose.EarPitchL, pose.EarSplay, pose.CurlBall, out EarLBase, out EarLTip, out EarLOuter, out EarLInner);
            BuildEar(1f, pose.EarPitchR, pose.EarSplay, pose.CurlBall, out EarRBase, out EarRTip, out EarROuter, out EarRInner);

            // 4. Organic 3-segment Digitigrade Legs (Shoulder/Hip tucked warmly inside torso!)
            // Front legs: Shoulder -> Elbow (bends backward) -> Wrist (just above pad) -> Paw Tip (extends forward +X)
            Vec3 shFL_L = chestL + new Vec3(1.2f, -2.2f, -5.2f);
            Vec3 shFR_L = chestL + new Vec3(1.2f, -2.2f, 5.2f);
            float armStretch = 1.0f + pose.DeskPresence * 1.65f; // Allows comfortable desk-wide reach while typing!
            SolveFrontLeg(shFL_L, pose.FootFL, pose.PawCurlFL, -1f, armStretch, yaw, pitch, roll, root, out ShoulderFL, out ElbowFL, out WristFL, out PawFL);
            SolveFrontLeg(shFR_L, pose.FootFR, pose.PawCurlFR, 1f, armStretch, yaw, pitch, roll, root, out ShoulderFR, out ElbowFR, out WristFR, out PawFR);

            // Hind legs: Hip -> Knee (bends forward) -> Hock/Ankle (curves back subtly) -> Paw Tip (extends forward +X)
            Vec3 hpBL_L = pelvisL + new Vec3(-1.2f, -1.8f, -5.6f);
            Vec3 hpBR_L = pelvisL + new Vec3(-1.2f, -1.8f, 5.6f);
            SolveHindLeg(hpBL_L, pose.FootBL, pose.PawCurlBL, -1f, yaw, pitch, roll, root, out HipBL, out KneeBL, out HockBL, out PawBL);
            SolveHindLeg(hpBR_L, pose.FootBR, pose.PawCurlBR, 1f, yaw, pitch, roll, root, out HipBR, out KneeBR, out HockBR, out PawBR);

            // 5. 12-segment procedural tapered tail
            float effectiveLen = TAIL_LEN * (1f - pose.CurlBall * 0.58f);
            float segLen = effectiveLen / TAIL_N;
            Vec3 tailOriginL = pelvisL + new Vec3(-6.8f, 0.8f, 0f);
            Vec3 curL = tailOriginL;

            for (int i = 0; i <= TAIL_N; i++)
            {
                float u = (float)i / TAIL_N;
                TailRadius[i] = MathUtil.Lerp(TAIL_R0, TAIL_R1, (float)Math.Pow(u, 0.85));
                Tail[i] = MathUtil.LocalToWorld(curL, yaw, pitch, roll, root);

                if (i < TAIL_N)
                {
                    if (pose.CurlBall > 0.5f)
                    {
                        float ang = u * MathUtil.PI * 1.4f;
                        Vec3 ballDir = new Vec3((float)Math.Sin(ang), -(float)Math.Cos(ang) * 0.6f, 0.25f).Normalized();
                        curL = curL + ballDir * segLen;
                    }
                    else if (pose.TailOutFlat > 0.01f)
                    {
                        Vec3 upDir = ComputeUprightTailDir(u, pose);
                        float tipLift = (u > 0.65f) ? (u - 0.65f) * 0.65f : 0f;
                        float sway = (float)Math.Sin(pose.TailPhase - u * 2.5f) * 0.12f * u;
                        Vec3 flatDir = new Vec3(-1.0f, -0.22f * (1f - u) + tipLift, 0.22f + sway).Normalized();
                        Vec3 d = Vec3.Lerp(upDir, flatDir, pose.TailOutFlat).Normalized();
                        curL = curL + d * segLen;
                        if (curL.Y < 2.2f) curL.Y = 2.2f;
                    }
                    else if (pose.TailTuck > 0.01f)
                    {
                        Vec3 upDir = ComputeUprightTailDir(u, pose);
                        float wrapAng = -0.35f + u * 2.75f;
                        Vec3 tuckDir = new Vec3(
                            (float)Math.Sin(wrapAng) * 0.92f - 0.30f * (1f - u),
                            Math.Max(-0.15f, -0.35f * (1f - u) + 0.02f),
                            (float)Math.Cos(wrapAng) * 0.95f
                        ).Normalized();
                        Vec3 d = Vec3.Lerp(upDir, tuckDir, pose.TailTuck).Normalized();
                        curL = curL + d * segLen;
                        if (curL.Y < 2.2f) curL.Y = 2.2f;
                    }
                    else
                    {
                        Vec3 d = ComputeUprightTailDir(u, pose);
                        curL = curL + d * segLen;
                        if (curL.Y < 1.8f) curL.Y = 1.8f;
                    }
                }
            }

            Vec3 bodyCenterW = Vec3.Lerp(Pelvis, Chest, 0.48f);
            ShadowCenter = new Vec3(bodyCenterW.X, 0f, bodyCenterW.Z);
        }

        private static void SolveFrontLeg(
            Vec3 shoulderL, Vec3 footTargetL, float pawCurl, float sideSign, float reachBoost,
            float yaw, float pitch, float roll, Vec3 root,
            out Vec3 wShoulder, out Vec3 wElbow, out Vec3 wWrist, out Vec3 wPaw)
        {
            // Wrist sits slightly behind & above the front toe pad
            float liftFactor = MathUtil.Clamp01(footTargetL.Y / 6.0f);
            Vec3 wristL = footTargetL + new Vec3(-1.6f, 2.2f, 0f);
            float upperLen = UPPER_LEN * reachBoost;
            float foreLen = FORE_LEN * reachBoost;
            Vec3 elbowL = MathUtil.SolveTwoBoneIK(shoulderL, wristL, upperLen, foreLen, new Vec3(-1.0f, -0.18f, sideSign * 0.18f));

            // Paw tip extends smoothly forward (+X) on ground, or droops/curls gracefully back when lifted!
            float toeForward = MathUtil.Lerp(PAW_LEN, PAW_LEN * 0.45f, Math.Max(0f, -pawCurl) * liftFactor);
            float toeDrop = -2.0f + Math.Min(0f, pawCurl) * 2.2f * liftFactor + Math.Max(0f, pawCurl) * 1.4f * liftFactor;
            Vec3 pawL = wristL + new Vec3(toeForward, toeDrop, 0f);
            if (pawL.Y < 0f && footTargetL.Y >= 0f) pawL.Y = 0f;

            wShoulder = MathUtil.LocalToWorld(shoulderL, yaw, pitch, roll, root);
            wElbow = MathUtil.LocalToWorld(elbowL, yaw, pitch, roll, root);
            wWrist = MathUtil.LocalToWorld(wristL, yaw, pitch, roll, root);
            wPaw = MathUtil.LocalToWorld(pawL, yaw, pitch, roll, root);
        }

        private static void SolveHindLeg(
            Vec3 hipL, Vec3 footTargetL, float pawCurl, float sideSign,
            float yaw, float pitch, float roll, Vec3 root,
            out Vec3 wHip, out Vec3 wKnee, out Vec3 wHock, out Vec3 wPaw)
        {
            // Digitigrade feline hind leg: Hock (ankle) sits distinctly behind the paw pad and lifted slightly!
            float liftFactor = MathUtil.Clamp01(footTargetL.Y / 6.0f);
            Vec3 hockL = footTargetL + new Vec3(-3.8f, 3.6f, 0f);
            Vec3 kneeL = MathUtil.SolveTwoBoneIK(hipL, hockL, THIGH_LEN, SHIN_LEN, new Vec3(1.0f, 0.12f, sideSign * 0.22f));

            // Metatarsus + soft toe pad extends forward (+X) from hock to ground contact
            float fwdReach = PAW_LEN + 1.4f + pawCurl * 1.2f * liftFactor;
            float dropY = -3.4f + Math.Min(0f, pawCurl) * 1.8f * liftFactor;
            Vec3 pawL = hockL + new Vec3(fwdReach, dropY, 0f);
            if (pawL.Y < 0f && footTargetL.Y >= 0f) pawL.Y = 0f;

            wHip = MathUtil.LocalToWorld(hipL, yaw, pitch, roll, root);
            wKnee = MathUtil.LocalToWorld(kneeL, yaw, pitch, roll, root);
            wHock = MathUtil.LocalToWorld(hockL, yaw, pitch, roll, root);
            wPaw = MathUtil.LocalToWorld(pawL, yaw, pitch, roll, root);
        }

        private static Vec3 ComputeUprightTailDir(float u, CatPose pose)
        {
            float liftAngle = MathUtil.Lerp(0.18f, 1.52f, (float)Math.Pow(u, 0.72)) * pose.TailLift;
            liftAngle += (float)Math.Sin(u * MathUtil.PI * 1.15f) * pose.TailCurl * 0.65f;
            float dx = -(float)Math.Cos(liftAngle);
            float dy = (float)Math.Sin(liftAngle);

            if (u > 0.65f)
            {
                float tipU = (u - 0.65f) / 0.35f;
                dx += tipU * pose.TailCurl * 0.45f;
            }

            float wag = pose.TailWag * u + (float)Math.Sin(pose.TailPhase - u * 3.4f) * pose.TailWaveAmp * (0.3f + 0.7f * u);
            return new Vec3(dx, dy, wag).Normalized();
        }

        private void BuildEar(float sideSign, float earPitch, float splay, float curlBall, out Vec3 earBase, out Vec3 tip, out Vec3 outer, out Vec3 inner)
        {
            Vec3 side = HeadRight * sideSign;
            earBase = Head + HeadUp * (SKULL_RY * 0.48f) + side * (SKULL_RZ * 0.46f) + HeadForward * (-0.8f);

            float earHeight = 14.2f * (1f - curlBall * 0.55f);
            Vec3 earUp = (HeadUp * 1.0f + side * (0.24f + splay) + HeadForward * (0.08f - earPitch)).Normalized();
            tip = earBase + earUp * earHeight;
            outer = earBase + side * 6.5f - HeadUp * 4.6f - HeadForward * 5.2f;
            inner = earBase - side * 5.2f + HeadUp * 0.6f + HeadForward * 4.8f;
        }

        private static Vec3 TransformHeadDir(Vec3 dir, float yaw, float pitch, float roll)
        {
            Vec3 v = dir;
            if (Math.Abs(roll) > 1e-5f) v = Vec3.RotateX(v, roll);
            if (Math.Abs(pitch) > 1e-5f) v = Vec3.RotateZ(v, pitch);
            if (Math.Abs(yaw) > 1e-5f)
            {
                float c = (float)Math.Cos(yaw);
                float s = (float)Math.Sin(yaw);
                v = new Vec3(v.X * c - v.Z * s, v.Y, v.X * s + v.Z * c);
            }
            return v;
        }
    }
}
