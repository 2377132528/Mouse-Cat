using System;
using System.Drawing;

namespace CatCursor
{
    public struct Vec2
    {
        public float X;
        public float Y;

        public Vec2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float Length()
        {
            return (float)Math.Sqrt(X * X + Y * Y);
        }

        public float LengthSq()
        {
            return X * X + Y * Y;
        }

        public Vec2 Normalized()
        {
            float len = Length();
            if (len < 1e-6f) return new Vec2(0f, 0f);
            return new Vec2(X / len, Y / len);
        }

        public PointF ToPointF()
        {
            return new PointF(X, Y);
        }

        public static Vec2 operator +(Vec2 a, Vec2 b) { return new Vec2(a.X + b.X, a.Y + b.Y); }
        public static Vec2 operator -(Vec2 a, Vec2 b) { return new Vec2(a.X - b.X, a.Y - b.Y); }
        public static Vec2 operator *(Vec2 a, float s) { return new Vec2(a.X * s, a.Y * s); }
        public static Vec2 operator /(Vec2 a, float s) { return new Vec2(a.X / s, a.Y / s); }

        public static float Dot(Vec2 a, Vec2 b) { return a.X * b.X + a.Y * b.Y; }
        public static Vec2 Lerp(Vec2 a, Vec2 b, float t) { return a + (b - a) * t; }
    }

    public struct Vec3
    {
        public float X;
        public float Y;
        public float Z;

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float Length()
        {
            return (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        }

        public float LengthSq()
        {
            return X * X + Y * Y + Z * Z;
        }

        public Vec3 Normalized()
        {
            float len = Length();
            if (len < 1e-6f) return new Vec3(0f, 0f, 0f);
            return new Vec3(X / len, Y / len, Z / len);
        }

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator -(Vec3 a) { return new Vec3(-a.X, -a.Y, -a.Z); }
        public static Vec3 operator *(Vec3 a, float s) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static Vec3 operator *(float s, Vec3 a) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static Vec3 operator /(Vec3 a, float s) { return new Vec3(a.X / s, a.Y / s, a.Z / s); }

        public static float Dot(Vec3 a, Vec3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }

        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X
            );
        }

        public static Vec3 Lerp(Vec3 a, Vec3 b, float t)
        {
            return new Vec3(
                a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.Z + (b.Z - a.Z) * t
            );
        }

        public static Vec3 RotateX(Vec3 v, float rad)
        {
            float c = (float)Math.Cos(rad);
            float s = (float)Math.Sin(rad);
            return new Vec3(v.X, v.Y * c - v.Z * s, v.Y * s + v.Z * c);
        }

        public static Vec3 RotateY(Vec3 v, float rad)
        {
            float c = (float)Math.Cos(rad);
            float s = (float)Math.Sin(rad);
            return new Vec3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c);
        }

        public static Vec3 RotateZ(Vec3 v, float rad)
        {
            float c = (float)Math.Cos(rad);
            float s = (float)Math.Sin(rad);
            return new Vec3(v.X * c - v.Y * s, v.X * s + v.Y * c, v.Z);
        }
    }

    public static class MathUtil
    {
        public const float PI = (float)Math.PI;
        public const float TWO_PI = (float)(Math.PI * 2.0);
        public const float DEG2RAD = (float)(Math.PI / 180.0);

        // 22-degree orthographic camera elevation matching Cat Cursor
        public const float ELEV_DEG = 22.0f;
        public static readonly float SIN_ELEV = (float)Math.Sin(ELEV_DEG * DEG2RAD);
        public static readonly float COS_ELEV = (float)Math.Cos(ELEV_DEG * DEG2RAD);

        public static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        public static float Clamp01(float v)
        {
            return Clamp(v, 0f, 1f);
        }

        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        public static float SmoothStep(float e0, float e1, float x)
        {
            float t = Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        public static float SmootherStep(float e0, float e1, float x)
        {
            float t = Clamp01((x - e0) / (e1 - e0));
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        public static float EaseOutCubic(float t)
        {
            t = Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        public static float EaseInOutSine(float t)
        {
            t = Clamp01(t);
            return 0.5f - 0.5f * (float)Math.Cos(t * PI);
        }

        public static float WrapAngle(float a)
        {
            while (a > PI) a -= TWO_PI;
            while (a < -PI) a += TWO_PI;
            return a;
        }

        public static float LerpAngle(float a, float b, float t)
        {
            float diff = WrapAngle(b - a);
            return a + diff * t;
        }

        public static float Damp(float current, float target, float lambda, float dt)
        {
            return Lerp(current, target, 1f - (float)Math.Exp(-lambda * dt));
        }

        public static float DampAngle(float current, float target, float lambda, float dt)
        {
            return LerpAngle(current, target, 1f - (float)Math.Exp(-lambda * dt));
        }

        public static Vec3 DampVec3(Vec3 current, Vec3 target, float lambda, float dt)
        {
            float k = 1f - (float)Math.Exp(-lambda * dt);
            return Vec3.Lerp(current, target, k);
        }

        // Orthographic projection with 22-degree camera elevation.
        // Local cat space: +X = forward, +Y = up, +Z = right side of cat.
        // World space before camera: X = screen-right, Y = up, Z = toward viewer (+Z closer to camera).
        public static void Project(Vec3 worldPos, float scale, float originX, float originY, out float sx, out float sy, out float depth)
        {
            sx = originX + worldPos.X * scale;
            sy = originY + (worldPos.Z * SIN_ELEV - worldPos.Y * COS_ELEV) * scale;
            // Higher depth = closer to camera (drawn later / on top)
            depth = worldPos.Z * COS_ELEV + worldPos.Y * SIN_ELEV;
        }

        // Rotate a cat-local vector (+X forward, +Y up, +Z right) into world space given yaw, pitch, roll.
        // Pitch and roll pivot cleanly around body center (0, pivotY, 0) so somersaults (Roll) and tumbles (SpinFall) stay grounded.
        public static Vec3 LocalToWorld(Vec3 local, float yaw, float pitch, float roll, Vec3 rootOffset, float pivotY)
        {
            Vec3 v = new Vec3(local.X, local.Y - pivotY, local.Z);
            if (Math.Abs(roll) > 1e-5f) v = Vec3.RotateX(v, roll);
            if (Math.Abs(pitch) > 1e-5f) v = Vec3.RotateZ(v, pitch);
            v.Y += pivotY;

            // Yaw around +Y: +X rotates toward +Z when yaw increases
            float cy = (float)Math.Cos(yaw);
            float sy = (float)Math.Sin(yaw);
            Vec3 rotated = new Vec3(
                v.X * cy - v.Z * sy,
                v.Y,
                v.X * sy + v.Z * cy
            );
            return rotated + rootOffset;
        }

        public static Vec3 LocalToWorld(Vec3 local, float yaw, float pitch, float roll, Vec3 rootOffset)
        {
            return LocalToWorld(local, yaw, pitch, roll, rootOffset, 12.0f);
        }

        // Analytical 2-bone IK solver in 3D space.
        // bendHint points in the desired bend direction of the middle joint (elbow/knee).
        public static Vec3 SolveTwoBoneIK(Vec3 root, Vec3 target, float len1, float len2, Vec3 bendHint)
        {
            Vec3 toTarget = target - root;
            float dist = toTarget.Length();
            float maxReach = (len1 + len2) * 0.998f;
            float minReach = Math.Abs(len1 - len2) + 0.05f;
            if (dist < 1e-5f)
            {
                Vec3 dirH = bendHint.Normalized();
                return root + dirH * len1;
            }

            float clampedDist = Clamp(dist, minReach, maxReach);
            Vec3 dir = toTarget / dist;

            // Law of cosines for angle at root
            float cosA = (len1 * len1 + clampedDist * clampedDist - len2 * len2) / (2f * len1 * clampedDist);
            cosA = Clamp(cosA, -1f, 1f);
            float sinA = (float)Math.Sqrt(Math.Max(0f, 1f - cosA * cosA));

            // Orthogonalize bendHint against dir
            Vec3 bend = bendHint - dir * Vec3.Dot(bendHint, dir);
            if (bend.LengthSq() < 1e-6f)
            {
                // Fallback perpendicular
                Vec3 fallback = Math.Abs(dir.Y) < 0.9f ? new Vec3(0f, 1f, 0f) : new Vec3(1f, 0f, 0f);
                bend = fallback - dir * Vec3.Dot(fallback, dir);
            }
            bend = bend.Normalized();

            return root + dir * (len1 * cosA) + bend * (len1 * sinA);
        }
    }
}
