using System;
#if !STANDALONE_MATH_TEST
using UnityEngine;
#endif

namespace BetterPenetrationPro
{
    /// <summary>
    /// Pure-math, zero-allocation C1-continuous Cubic Bezier + anatomical spine-following Catmull-Rom
    /// internal canal + exact chord-marching + anti-poke-out elastic squish + twist-free parallel transport (Bishop frame).
    /// Supports normal partner penetration (any 3D angle, including forward-bent torsos) and 180-deg self-penetration U-loops.
    /// </summary>
    public static class PenetrationCurveSolver
    {
        public struct Vec3
        {
            public float x, y, z;

            public Vec3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }

            public float SqrMagnitude => x * x + y * y + z * z;
            public float Magnitude => (float)Math.Sqrt(x * x + y * y + z * z);

            public Vec3 Normalized
            {
                get
                {
                    float m = Magnitude;
                    return m > 1e-6f ? new Vec3(x / m, y / m, z / m) : new Vec3(0f, 0f, 1f);
                }
            }

            public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.x + b.x, a.y + b.y, a.z + b.z);
            public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.x - b.x, a.y - b.y, a.z - b.z);
            public static Vec3 operator -(Vec3 a) => new Vec3(-a.x, -a.y, -a.z);
            public static Vec3 operator *(Vec3 a, float s) => new Vec3(a.x * s, a.y * s, a.z * s);
            public static Vec3 operator *(float s, Vec3 a) => new Vec3(a.x * s, a.y * s, a.z * s);
            public static Vec3 operator /(Vec3 a, float s) => new Vec3(a.x / s, a.y / s, a.z / s);

            public static float Dot(Vec3 a, Vec3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
            public static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(
                a.y * b.z - a.z * b.y,
                a.z * b.x - a.x * b.z,
                a.x * b.y - a.y * b.x);
            public static float Distance(Vec3 a, Vec3 b) => (a - b).Magnitude;

#if !STANDALONE_MATH_TEST
            public static implicit operator Vec3(Vector3 v) => new Vec3(v.x, v.y, v.z);
            public static implicit operator Vector3(Vec3 v) => new Vector3(v.x, v.y, v.z);
#endif
        }

        public struct Quat
        {
            public float x, y, z, w;

            public Quat(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
            public static Quat Identity => new Quat(0f, 0f, 0f, 1f);

            public Quat Normalized
            {
                get
                {
                    float m = (float)Math.Sqrt(x * x + y * y + z * z + w * w);
                    return m > 1e-6f ? new Quat(x / m, y / m, z / m, w / m) : Identity;
                }
            }

            public Quat Inverse
            {
                get
                {
                    float sq = x * x + y * y + z * z + w * w;
                    if (sq < 1e-8f) return Identity;
                    float inv = 1f / sq;
                    return new Quat(-x * inv, -y * inv, -z * inv, w * inv);
                }
            }

            public static Quat operator *(Quat a, Quat b) => new Quat(
                a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
                a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
                a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
                a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);

            public static Vec3 operator *(Quat q, Vec3 v)
            {
                float tx = 2f * (q.y * v.z - q.z * v.y);
                float ty = 2f * (q.z * v.x - q.x * v.z);
                float tz = 2f * (q.x * v.y - q.y * v.x);
                return new Vec3(
                    v.x + q.w * tx + (q.y * tz - q.z * ty),
                    v.y + q.w * ty + (q.z * tx - q.x * tz),
                    v.z + q.w * tz + (q.x * ty - q.y * tx));
            }

            /// <summary>
            /// Unity left-handed LookRotation: maps local +Z to fwd and local +Y to orthogonalized up.
            /// Uses Shepperd's method for full numerical stability across all angles including 180 deg.
            /// </summary>
            public static Quat LookRotation(Vec3 forward, Vec3 upwards)
            {
                Vec3 z = forward.Normalized;
                Vec3 x = Vec3.Cross(upwards, z);
                if (x.SqrMagnitude < 1e-6f)
                {
                    Vec3 alt = Math.Abs(z.y) < 0.9f ? new Vec3(0f, 1f, 0f) : new Vec3(1f, 0f, 0f);
                    x = Vec3.Cross(alt, z);
                }
                x = x.Normalized;
                Vec3 y = Vec3.Cross(z, x);

                float m00 = x.x, m01 = y.x, m02 = z.x;
                float m10 = x.y, m11 = y.y, m12 = z.y;
                float m20 = x.z, m21 = y.z, m22 = z.z;

                float trace = m00 + m11 + m22;
                Quat q;
                if (trace > 0f)
                {
                    float s = (float)Math.Sqrt(trace + 1f) * 2f;
                    q = new Quat((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25f * s);
                }
                else if (m00 > m11 && m00 > m22)
                {
                    float s = (float)Math.Sqrt(1f + m00 - m11 - m22) * 2f;
                    q = new Quat(0.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s);
                }
                else if (m11 > m22)
                {
                    float s = (float)Math.Sqrt(1f + m11 - m00 - m22) * 2f;
                    q = new Quat((m01 + m10) / s, 0.25f * s, (m12 + m21) / s, (m02 - m20) / s);
                }
                else
                {
                    float s = (float)Math.Sqrt(1f + m22 - m00 - m11) * 2f;
                    q = new Quat((m02 + m20) / s, (m12 + m21) / s, 0.25f * s, (m10 - m01) / s);
                }
                return q.Normalized;
            }

#if !STANDALONE_MATH_TEST
            public static implicit operator Quat(Quaternion q) => new Quat(q.x, q.y, q.z, q.w);
            public static implicit operator Quaternion(Quat q) => new Quaternion(q.x, q.y, q.z, q.w);
#endif
        }

        public struct SolveParams
        {
            public Vec3 BasePos;
            public Vec3 BaseFwd;
            public Vec3 BaseUp;
            public Vec3 EntryPos;
            public Vec3 CanalDir;
            public float BendSmoothness;     // 0..1, default 0.65
            public bool IsSelfTarget;
            public float SelfLoopRadius;     // meters, default 0.075
            public bool EnableInternalSquish;// prevent long props from poking out of bent backs/bellies!
            public float MaxInternalDepth;   // optional hard anatomical cavity cap in meters (<=0 = auto from waypoints)
            public Vec3[] CanalWaypoints;    // optional live torso spine waypoints after EntryPos (e.g. waist01, waist02, spine01, spine02)
            public int CanalWaypointCount;   // 0..4
            public float TipOffset; // Signed axial distance from the last joint to the mesh end.
        }

        public struct SolveOutput
        {
            public float TotalLength;
            public float DistToEntry;
            public float CurveLengthToEntry;
            public float SafeCanalLimit;
            public float InternalSquishRatio; // 1.0 = uncompressed, <1.0 = elastically compressed inside torso
            public float DepthMeters;
            public bool ReachedCanal;
            public bool UsedSelfLoop;
            public Vec3 CanalDirection;
            public bool DirectionLimited;
            public Vec3 TipDir;
            public Vec3 P1;
            public Vec3 P2;
        }

        public const int BezierSteps = 48;
        public const int CanalSteps = 32;
        public const int PolylineCapacity = BezierSteps + CanalSteps + 2;

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public static Vec3 SlerpUnit(Vec3 a, Vec3 b, float t, Vec3 fallbackAxis)
        {
            t = Clamp01(t);
            a = a.Normalized;
            b = b.Normalized;
            if (t <= 1e-5f) return a;
            if (t >= 1f - 1e-5f) return b;

            float dot = Clamp(Vec3.Dot(a, b), -1f, 1f);
            if (dot > 0.99995f) return (a + (b - a) * t).Normalized;

            float theta = (float)Math.Acos(dot);
            Vec3 axis;
            if (dot < -0.9995f)
            {
                axis = Vec3.Cross(a, fallbackAxis);
                if (axis.SqrMagnitude < 1e-5f)
                    axis = Vec3.Cross(a, Math.Abs(a.y) < 0.9f ? new Vec3(0f, 1f, 0f) : new Vec3(1f, 0f, 0f));
                axis = axis.Normalized;
            }
            else
            {
                axis = Vec3.Cross(a, b).Normalized;
            }

            return RotateAroundAxis(a, axis, theta * t).Normalized;
        }

        public static Vec3 RotateAroundAxis(Vec3 v, Vec3 unitAxis, float radians)
        {
            float c = (float)Math.Cos(radians);
            float s = (float)Math.Sin(radians);
            return v * c + Vec3.Cross(unitAxis, v) * s + unitAxis * (Vec3.Dot(unitAxis, v) * (1f - c));
        }

        public static Vec3 OrthogonalizeUp(Vec3 dir, Vec3 refUp)
        {
            Vec3 u = refUp - dir * Vec3.Dot(refUp, dir);
            if (u.SqrMagnitude < 1e-6f)
            {
                Vec3 alt = Math.Abs(dir.y) < 0.9f ? new Vec3(0f, 1f, 0f) : new Vec3(1f, 0f, 0f);
                u = alt - dir * Vec3.Dot(alt, dir);
            }
            return u.Normalized;
        }

        public static Vec3 TransportUp(Vec3 prevDir, Vec3 nextDir, Vec3 prevUp)
        {
            prevDir = prevDir.Normalized;
            nextDir = nextDir.Normalized;
            float d = Clamp(Vec3.Dot(prevDir, nextDir), -1f, 1f);
            Vec3 curUp;
            if (d > 0.99999f) curUp = prevUp;
            else if (d < -0.99999f) curUp = -prevUp;
            else
            {
                Vec3 axis = Vec3.Cross(prevDir, nextDir).Normalized;
                curUp = RotateAroundAxis(prevUp, axis, (float)Math.Acos(d));
            }
            return OrthogonalizeUp(nextDir, curUp);
        }

        public static Vec3 EvalCubicBezier(Vec3 p0, Vec3 p1, Vec3 p2, Vec3 p3, float t)
        {
            float u = 1f - t;
            float tt = t * t;
            float uu = u * u;
            return p0 * (uu * u) + p1 * (3f * uu * t) + p2 * (3f * u * tt) + p3 * (tt * t);
        }

        /// <summary>
        /// True Centripetal Catmull-Rom (alpha = 0.5, Barry-Goldman algorithm):
        /// mathematically guaranteed zero cusps, zero self-intersections, and zero backward overshoot
        /// even with wildly uneven bone spacing (unlike uniform Catmull-Rom!).
        /// </summary>
        private static Vec3 EvalCentripetalCatmullRom(Vec3 p0, Vec3 p1, Vec3 p2, Vec3 p3, float u)
        {
            u = Clamp01(u);
            float d01 = (float)Math.Pow(Math.Max(1e-6f, Vec3.Distance(p0, p1)), 0.5f);
            float d12 = (float)Math.Pow(Math.Max(1e-6f, Vec3.Distance(p1, p2)), 0.5f);
            float d23 = (float)Math.Pow(Math.Max(1e-6f, Vec3.Distance(p2, p3)), 0.5f);

            float t0 = 0f;
            float t1 = t0 + d01;
            float t2 = t1 + d12;
            float t3 = t2 + d23;
            float t = Lerp(t1, t2, u);

            Vec3 A1 = p0 * ((t1 - t) / (t1 - t0)) + p1 * ((t - t0) / (t1 - t0));
            Vec3 A2 = p1 * ((t2 - t) / (t2 - t1)) + p2 * ((t - t1) / (t2 - t1));
            Vec3 A3 = p2 * ((t3 - t) / (t3 - t2)) + p3 * ((t - t2) / (t3 - t2));

            Vec3 B1 = A1 * ((t2 - t) / (t2 - t0)) + A2 * ((t - t0) / (t2 - t0));
            Vec3 B2 = A2 * ((t3 - t) / (t3 - t1)) + A3 * ((t - t1) / (t3 - t1));

            return B1 * ((t2 - t) / (t2 - t1)) + B2 * ((t - t1) / (t2 - t1));
        }

        /// <summary>
        /// Solves exact joint positions, twist-free world rotations, and optional anti-poke-out internal bone scale factors
        /// for an N-bone articulated shaft following both external C1 Bezier and anatomical spine-guided internal canal.
        /// </summary>
        public static SolveOutput SolveChain(
            in SolveParams p,
            float[] segLens,                  // length N-1 (uncompressed world lengths)
            Quat[] invRestFrameRots,          // length N
            int boneCount,                    // N >= 2
            Vec3[] polylineScratch,           // length >= PolylineCapacity
            Vec3[] outJointPos,               // length >= N
            Quat[] outWorldRot,               // length >= N
            float[] outDesiredWorldScale = null) // optional length >= N (1.0 outside, <=1.0 inside when anti-poke-out squishes!)
        {
            var res = new SolveOutput { InternalSquishRatio = 1f };
            if (boneCount < 2 || segLens == null || invRestFrameRots == null ||
                polylineScratch == null || polylineScratch.Length < PolylineCapacity ||
                outJointPos == null || outJointPos.Length < boneCount ||
                outWorldRot == null || outWorldRot.Length < boneCount)
            {
                return res;
            }

            float totalLen = 0f;
            float maxSeg = 0.045f;
            for (int i = 0; i < boneCount - 1; i++)
            {
                float sl = Math.Max(0.0005f, segLens[i]);
                totalLen += sl;
                if (sl > maxSeg) maxSeg = sl;
            }
            res.TotalLength = totalLen;

            Vec3 p0 = p.BasePos;
            Vec3 entryPos = p.EntryPos;
            Vec3 canalDir = p.CanalDir.Normalized;
            Vec3 baseFwd = p.BaseFwd.Normalized;
            Vec3 baseUp = OrthogonalizeUp(baseFwd, p.BaseUp);
            float bend = Clamp01(p.BendSmoothness);

            float dist = Vec3.Distance(p0, entryPos);
            res.DistToEntry = dist;

            // 1. Build C1-continuous Cubic Bezier (P0 -> E_pre) + coaxial lead-in (E_pre -> E)
            Vec3 p1, p2, bezierEnd;
            bool useSelfLoop = p.IsSelfTarget && dist < totalLen * 0.65f;
            res.UsedSelfLoop = useSelfLoop;
            Vec3 approach = dist > 1e-6f ? (entryPos - p0) / dist : baseFwd;
            bool guard = !p.IsSelfTarget && dist > 1e-6f;
            bool Advances(Vec3 step) => Vec3.Dot(step, approach) > 0f &&
                (Math.Abs(approach.y) < 0.001f || step.y * approach.y > 0f);

            // A backward collar puts its start beyond the entry. Fade to the approach before that happens.
            if (guard)
            {
                float alignment = Vec3.Dot(approach, canalDir);
                float weight = Clamp01((alignment - 0.15f) / 0.45f);
                if (!Advances(canalDir)) weight = 0f;
                res.DirectionLimited = weight < 1f;
                canalDir = (approach * (1f - weight) + canalDir * weight).Normalized;
            }
            res.CanalDirection = canalDir;

            float collar = 0f;
            if (useSelfLoop)
            {
                Vec3 outward = baseFwd - canalDir * Vec3.Dot(baseFwd, canalDir);
                if (outward.SqrMagnitude < 1e-4f)
                {
                    Vec3 fromE = p0 - entryPos;
                    outward = fromE - canalDir * Vec3.Dot(fromE, canalDir);
                    // Pose-invariant fallback using character-local baseUp (never hardcoded world +Z!)
                    if (outward.SqrMagnitude < 1e-4f) outward = OrthogonalizeUp(canalDir, baseUp);
                }
                outward = outward.Normalized;

                Vec3 tExit = (outward * 0.98f - canalDir * 0.20f).Normalized;
                collar = Math.Min(0.022f, totalLen * 0.085f);
                bezierEnd = entryPos - canalDir * collar;

                float maxSafeR = Math.Max(0.040f, (totalLen * 0.78f - collar - dist * 0.40f) / 2.20f);
                float r = Clamp(p.SelfLoopRadius, 0.036f, maxSafeR);

                p1 = p0 + tExit * (r * 1.45f);
                p2 = bezierEnd - canalDir * (r * 0.95f);
            }
            else if (dist < 0.005f)
            {
                bezierEnd = entryPos;
                p1 = p0;
                p2 = entryPos;
            }
            else
            {
                Vec3 toE = (entryPos - p0) / dist;

                float entryAlign = Clamp01((totalLen * 1.45f - dist) / Math.Max(0.02f, totalLen * 0.50f));
                float alignWeight = entryAlign;

                float turnAngle = (float)Math.Acos(Clamp(Vec3.Dot(toE, canalDir), -1f, 1f));
                float collarNeed = Clamp01((turnAngle - 0.15f) / 1.05f) * entryAlign;
                // Keep collar >= maxSeg when distance allows so bone chords never corner-cut EntryPos, while bounding by 0.48*dist at very close range.
                collar = Math.Min(maxSeg * 1.12f, dist * 0.48f) * collarNeed * Lerp(0.85f, 1.0f, bend);
                bezierEnd = entryPos - canalDir * collar;

                Vec3 toBezEnd = bezierEnd - p0;
                float bezDist = toBezEnd.Magnitude;
                Vec3 toEndDir = bezDist > 1e-4f ? (toBezEnd / bezDist) : toE;

                // Dampen baseFwd pull when base is close & angled away from target so shaft goes cleanly toward partner instead of looping back!
                float baseDot = Vec3.Dot(baseFwd, toEndDir);
                float nearDamp = Clamp01((dist - 0.04f) / 0.10f);
                float baseInfluence = 0.34f * bend * Clamp01((baseDot + 0.15f) / 1.15f) * Lerp(0.35f, 1.0f, nearDamp);
                Vec3 t0 = SlerpUnit(toEndDir, baseFwd, baseInfluence, baseUp);
                Vec3 t1 = SlerpUnit(toEndDir, canalDir, alignWeight, baseUp);

                float h0 = bezDist * Lerp(0.22f, 0.38f, bend) * bend * (baseDot < 0f ? 0.55f : 1.0f);
                float h1 = bezDist * Lerp(0.28f, 0.44f, bend) * Lerp(0.45f, 1.0f, bend);

                if (turnAngle > 1.05f && entryAlign > 0.25f)
                {
                    float hookFactor = Clamp01((turnAngle - 1.05f) / 1.40f);
                    float minHook = Math.Min(0.055f, totalLen * 0.22f) * Lerp(0.50f, 1.0f, bend) * entryAlign * hookFactor;
                    if (h1 < minHook) h1 = minHook;
                    float maxH = totalLen * 0.34f;
                    if (h0 > maxH) h0 = maxH;
                    if (h1 > maxH) h1 = maxH;
                }

                p1 = p0 + t0 * h0;
                p2 = bezierEnd - t1 * h1;
                // A cubic derivative is a nonnegative combination of the three control edges.
                if (guard && (!Advances(p1 - p0) || !Advances(p2 - p1) || !Advances(bezierEnd - p2)))
                {
                    collar = 0f;
                    bezierEnd = entryPos;
                    p1 = p0 + toE * (dist / 3f);
                    p2 = entryPos - toE * (dist / 3f);
                    canalDir = approach;
                    res.CanalDirection = canalDir;
                    res.DirectionLimited = true;
                }
            }

            res.P1 = p1;
            res.P2 = p2;

            // Sample Bezier (P0 -> bezierEnd) into polylineScratch[0..BezierSteps]
            float curveArcLen = 0f;
            polylineScratch[0] = p0;
            {
                for (int k = 1; k <= BezierSteps; k++)
                {
                    float t = (float)k / BezierSteps;
                    Vec3 pt = EvalCubicBezier(p0, p1, p2, bezierEnd, t);
                    curveArcLen += Vec3.Distance(polylineScratch[k - 1], pt);
                    polylineScratch[k] = pt;
                }
            }
            float totalCurveToEntry = curveArcLen + collar;
            res.CurveLengthToEntry = totalCurveToEntry;

            int entryPolyIdx = BezierSteps;
            if (collar > 0f)
            {
                entryPolyIdx = BezierSteps + 1;
                polylineScratch[entryPolyIdx] = entryPos;
            }

            // 2. Build Anatomical Spine-Guided Internal Canal (Centripetal Catmull-Rom, alpha=0.5, merging coincident knots)
            int maxPolyIdx = entryPolyIdx + CanalSteps;
            float safeCanalLimit = p.MaxInternalDepth;

            // Filter out near-coincident (< 5mm) AND backward-reversing waypoints (structural anti-zigzag guard!)
            Vec3 clean0 = default, clean1 = default, clean2 = default, clean3 = default;
            int wpCount = 0;
            if (p.CanalWaypoints != null && p.CanalWaypointCount > 0)
            {
                int rawN = Math.Min(p.CanalWaypoints.Length, Math.Min(4, p.CanalWaypointCount));
                Vec3 prevK = entryPos;
                Vec3 prevStep = canalDir;
                for (int w = 0; w < rawN; w++)
                {
                    Vec3 kw = p.CanalWaypoints[w];
                    Vec3 step = kw - prevK;
                    float stepLen = step.Magnitude;
                    if (stepLen < 0.005f) continue;
                    Vec3 stepDir = step / stepLen;
                    if (guard && (!Advances(step) || Vec3.Dot(stepDir, prevStep) < 0.5f))
                    {
                        res.DirectionLimited = true;
                        break;
                    }
                    if (wpCount > 0 && Vec3.Dot(stepDir, prevStep) < -0.35f) continue;
                    if (wpCount == 0) clean0 = kw;
                    else if (wpCount == 1) clean1 = kw;
                    else if (wpCount == 2) clean2 = kw;
                    else clean3 = kw;
                    wpCount++;
                    prevK = kw;
                    prevStep = stepDir;
                }
            }

            if (wpCount >= 2)
            {
                int knotCount = wpCount + 1;
                Vec3 k0 = entryPos;
                Vec3 k1 = clean0;
                Vec3 k2 = clean1;
                Vec3 k3 = wpCount >= 3 ? clean2 : (k2 + (k2 - k1));
                Vec3 k4 = wpCount >= 4 ? clean3 : (k3 + (k3 - k2));

                float seg0Len = Math.Max(0.02f, Vec3.Distance(k0, k1));
                Vec3 kPre = k0 - canalDir * seg0Len;
                Vec3 lastDir = (wpCount >= 4 ? (k4 - k3) : (wpCount == 3 ? (k3 - k2) : (k2 - k1))).Normalized;
                Vec3 kPost = (wpCount >= 4 ? k4 : (wpCount == 3 ? k3 : k2)) + lastDir * 0.08f;

                float spineArcLen = 0f;
                int spineSamples = CanalSteps - 4;
                int spans = knotCount - 1;
                Vec3 prevPt = entryPos;
                for (int j = 1; j <= spineSamples; j++)
                {
                    float u = (float)j / spineSamples * spans;
                    int spIdx = Math.Min(spans - 1, (int)u);
                    float lt = u - spIdx;
                    Vec3 a, b, c, d;
                    if (spIdx == 0) { a = kPre; b = k0; c = k1; d = k2; }
                    else if (spIdx == 1) { a = k0; b = k1; c = k2; d = (knotCount > 3 ? k3 : kPost); }
                    else if (spIdx == 2) { a = k1; b = k2; c = k3; d = (knotCount > 4 ? k4 : kPost); }
                    else { a = k2; b = k3; c = k4; d = kPost; }

                    Vec3 pt = EvalCentripetalCatmullRom(a, b, c, d, lt);
                    // Catmull-Rom can overshoot even with ordered knots.
                    if (guard && !Advances(pt - prevPt))
                    {
                        pt = prevPt + canalDir * (Vec3.Distance(b, c) * spans / spineSamples);
                        res.DirectionLimited = true;
                    }
                    spineArcLen += Vec3.Distance(prevPt, pt);
                    polylineScratch[entryPolyIdx + j] = pt;
                    prevPt = pt;
                }

                float extraExt = Math.Max(0.15f, totalLen);
                int tailSteps = CanalSteps - spineSamples;
                for (int t = 1; t <= tailSteps; t++)
                {
                    float frac = (float)t / tailSteps;
                    polylineScratch[entryPolyIdx + spineSamples + t] = prevPt + lastDir * (extraExt * frac);
                }

                if (safeCanalLimit <= 0.001f)
                    safeCanalLimit = Math.Max(0.06f, spineArcLen - 0.025f);
            }
            else
            {
                float canalExtend = totalLen * 1.30f + 0.12f;
                for (int j = 1; j <= CanalSteps; j++)
                {
                    float frac = (float)j / CanalSteps;
                    polylineScratch[entryPolyIdx + j] = entryPos + canalDir * (canalExtend * frac);
                }
                if (safeCanalLimit <= 0.001f)
                    safeCanalLimit = 0.18f;
            }
            res.SafeCanalLimit = safeCanalLimit;

            float tipOffset = p.TipOffset;
            float wantInsideLen = totalLen + tipOffset - totalCurveToEntry;
            float squishRatio = 1f;
            if (p.EnableInternalSquish && wantInsideLen > safeCanalLimit && safeCanalLimit > 0.03f)
            {
                squishRatio = Clamp(safeCanalLimit / wantInsideLen, 0.18f, 1.0f);
            }
            res.InternalSquishRatio = squishRatio;

            // 4. Exact Chord-Marching with strict per-segment remaining-safe-arc enforcement inside canal!
            outJointPos[0] = p0;
            int curPolyIdx = 0;
            float usedInsideArc = 0f;
            if (outDesiredWorldScale != null && outDesiredWorldScale.Length >= boneCount)
                for (int i = 0; i < boneCount; i++) outDesiredWorldScale[i] = 1f;

            for (int i = 0; i < boneCount - 1; i++)
            {
                float baseSegL = Math.Max(0.0005f, segLens[i]);
                float segScale = 1f;

                if (p.EnableInternalSquish && squishRatio < 0.999f)
                {
                    if (curPolyIdx >= entryPolyIdx)
                    {
                        segScale = squishRatio;
                    }
                    else
                    {
                        // Handle segment straddling the entrance: scale down smoothly proportional to its inside portion!
                        float distToEntryFromOrigin = Vec3.Distance(outJointPos[i], entryPos);
                        if (distToEntryFromOrigin < baseSegL)
                        {
                            float insidePortion = baseSegL - distToEntryFromOrigin;
                            float effectiveLen = distToEntryFromOrigin + insidePortion * squishRatio;
                            segScale = Clamp(effectiveLen / baseSegL, 0.18f, 1.0f);
                        }
                    }

                    // Strict hard-cap against remaining safe torso arc (reserving space for glans tip!)
                    if (curPolyIdx >= entryPolyIdx)
                    {
                        float glansReserve = Math.Max(0f, tipOffset) * squishRatio;
                        float remSafe = Math.Max(0.002f, safeCanalLimit - glansReserve - usedInsideArc);
                        int remSegs = (boneCount - 1) - i;
                        float maxAllowedThisSeg = remSafe / Math.Max(1, remSegs) * 1.05f;
                        if (baseSegL * segScale > maxAllowedThisSeg)
                            segScale = Clamp(maxAllowedThisSeg / baseSegL, 0.12f, segScale);
                    }
                }

                if (outDesiredWorldScale != null && outDesiredWorldScale.Length >= boneCount)
                    outDesiredWorldScale[i] = segScale;

                float segL = Math.Max(0.0005f, baseSegL * segScale);
                Vec3 origin = outJointPos[i];
                bool placed = false;
                int prevPolyIdx = curPolyIdx;

                for (int j = curPolyIdx; j < maxPolyIdx; j++)
                {
                    Vec3 a = polylineScratch[j];
                    Vec3 b = polylineScratch[j + 1];
                    float distB = Vec3.Distance(origin, b);
                    if (distB >= segL)
                    {
                        Vec3 d = b - a;
                        float aa = Vec3.Dot(d, d);
                        if (aa < 1e-10f)
                        {
                            outJointPos[i + 1] = b;
                            curPolyIdx = j + 1;
                            placed = true;
                            break;
                        }
                        Vec3 f = a - origin;
                        float bb = 2f * Vec3.Dot(f, d);
                        float cc = Vec3.Dot(f, f) - segL * segL;
                        float disc = bb * bb - 4f * aa * cc;
                        float root = disc > 0f ? (-bb + (float)Math.Sqrt(disc)) / (2f * aa) : 1f;
                        root = Clamp01(root);
                        outJointPos[i + 1] = a + d * root;
                        curPolyIdx = j;
                        placed = true;
                        break;
                    }
                }

                if (!placed)
                {
                    Vec3 endDir = (polylineScratch[maxPolyIdx] - polylineScratch[maxPolyIdx - 1]).Normalized;
                    outJointPos[i + 1] = origin + endDir * segL;
                    curPolyIdx = maxPolyIdx;
                }

                if (curPolyIdx >= entryPolyIdx)
                {
                    if (prevPolyIdx >= entryPolyIdx) usedInsideArc += Vec3.Distance(origin, outJointPos[i + 1]);
                    else usedInsideArc += Vec3.Distance(entryPos, outJointPos[i + 1]);
                }
            }
            if (outDesiredWorldScale != null && outDesiredWorldScale.Length >= boneCount)
                outDesiredWorldScale[boneCount - 1] = (curPolyIdx >= entryPolyIdx) ? outDesiredWorldScale[boneCount - 2] : 1f;

            // 5. Twist-free parallel transport (Bishop frame) + universal rest-frame bone rotation!
            Vec3 prevDir = baseFwd;
            Vec3 prevUp = baseUp;

            for (int i = 0; i < boneCount - 1; i++)
            {
                Vec3 segVec = outJointPos[i + 1] - outJointPos[i];
                Vec3 dir = segVec.SqrMagnitude > 1e-10f ? segVec.Normalized : prevDir;
                Vec3 curUp = TransportUp(prevDir, dir, prevUp);
                outWorldRot[i] = Quat.LookRotation(dir, curUp) * invRestFrameRots[i];
                prevDir = dir;
                prevUp = curUp;
            }
            outWorldRot[boneCount - 1] = Quat.LookRotation(prevDir, prevUp) * invRestFrameRots[boneCount - 1];
            res.TipDir = prevDir;

            // A terminal joint can extend beyond the last weighted vertex.
            float tipScale = outDesiredWorldScale != null && outDesiredWorldScale.Length >= boneCount
                ? outDesiredWorldScale[boneCount - 1] : squishRatio;
            float glansExtra = tipOffset * tipScale;
            if (curPolyIdx >= entryPolyIdx)
            {
                // Arc length along internal canal from entryPolyIdx to outJointPos[boneCount-1]
                float insideArc = 0f;
                for (int k = entryPolyIdx; k < curPolyIdx; k++)
                    insideArc += Vec3.Distance(polylineScratch[k], polylineScratch[k + 1]);
                insideArc += Vec3.Distance(polylineScratch[curPolyIdx], outJointPos[boneCount - 1]);
                res.DepthMeters = Math.Max(0f, insideArc + glansExtra);
                res.ReachedCanal = res.DepthMeters > 0f;
            }
            else
            {
                Vec3 glansTip = outJointPos[boneCount - 1] + prevDir * glansExtra;
                float dGlansToEntry = Vec3.Distance(outJointPos[boneCount - 1], entryPos);
                if (dGlansToEntry < glansExtra * 1.15f)
                {
                    float proj = Vec3.Dot(glansTip - entryPos, canalDir);
                    if (proj > 0f)
                    {
                        res.ReachedCanal = true;
                        res.DepthMeters = proj;
                    }
                }
            }

            return res;
        }
    }
}
