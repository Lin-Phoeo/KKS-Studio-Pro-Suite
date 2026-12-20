using System;
#if !STANDALONE_MATH_TEST
using UnityEngine;
#endif

namespace BetterPenetrationPro
{
    /// <summary>
    /// Pure-math, zero-allocation C1-continuous Cubic Bezier + exact chord-marching
    /// multi-bone penetration curve solver with twist-free parallel transport (Bishop frame).
    /// Supports both normal partner penetration (any approach angle) and 180-degree self-penetration U-loops.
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
            public float BendSmoothness;   // 0..1, default 0.65
            public bool IsSelfTarget;
            public float SelfLoopRadius;   // meters, default 0.075
        }

        public struct SolveOutput
        {
            public float TotalLength;
            public float DistToEntry;
            public float CurveLengthToEntry;
            public float DepthMeters;
            public bool ReachedCanal;
            public bool UsedSelfLoop;
            public Vec3 TipDir;
            public Vec3 P1;
            public Vec3 P2;
        }

        public const int BezierSteps = 48;
        public const int CanalSteps = 16;
        public const int PolylineCapacity = BezierSteps + CanalSteps + 1;

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>
        /// Numerically safe spherical interpolation between two unit vectors, with fallback bend axis for 180-deg antiparallel vectors.
        /// </summary>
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

            float ang = theta * t;
            return RotateAroundAxis(a, axis, ang).Normalized;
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

        /// <summary>
        /// Twist-free parallel transport (Bishop frame) of normal up-vector from prevDir to nextDir.
        /// </summary>
        public static Vec3 TransportUp(Vec3 prevDir, Vec3 nextDir, Vec3 prevUp)
        {
            prevDir = prevDir.Normalized;
            nextDir = nextDir.Normalized;
            float d = Clamp(Vec3.Dot(prevDir, nextDir), -1f, 1f);
            Vec3 curUp;
            if (d > 0.99999f)
            {
                curUp = prevUp;
            }
            else if (d < -0.99999f)
            {
                curUp = -prevUp;
            }
            else
            {
                Vec3 axis = Vec3.Cross(prevDir, nextDir).Normalized;
                float theta = (float)Math.Acos(d);
                curUp = RotateAroundAxis(prevUp, axis, theta);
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
        /// Solves exact joint positions and twist-free world rotations for an N-bone articulated shaft
        /// with arbitrary per-segment rigid lengths and arbitrary local bone rest orientations.
        /// </summary>
        public static SolveOutput SolveChain(
            in SolveParams p,
            float[] segLens,             // length N-1
            Quat[] invRestFrameRots,     // length N
            int boneCount,               // N >= 2
            Vec3[] polylineScratch,      // length >= PolylineCapacity
            Vec3[] outJointPos,          // length >= N
            Quat[] outWorldRot)          // length >= N
        {
            var res = new SolveOutput();
            if (boneCount < 2 || segLens == null || invRestFrameRots == null ||
                polylineScratch == null || polylineScratch.Length < PolylineCapacity ||
                outJointPos == null || outJointPos.Length < boneCount ||
                outWorldRot == null || outWorldRot.Length < boneCount)
            {
                return res;
            }

            float totalLen = 0f;
            for (int i = 0; i < boneCount - 1; i++) totalLen += Math.Max(0.0005f, segLens[i]);
            res.TotalLength = totalLen;

            Vec3 p0 = p.BasePos;
            Vec3 entryPos = p.EntryPos;
            Vec3 canalDir = p.CanalDir.Normalized;
            Vec3 baseFwd = p.BaseFwd.Normalized;
            Vec3 baseUp = OrthogonalizeUp(baseFwd, p.BaseUp);
            float bend = Clamp01(p.BendSmoothness);

            float dist = Vec3.Distance(p0, entryPos);
            res.DistToEntry = dist;

            // 1. Build C1-continuous Cubic Bezier (P0 -> E_pre) + straight lead-in & internal canal (E_pre -> E -> E + C * ext)
            // Using a short coaxial lead-in collar E_pre = E - canalDir * collar guarantees that even rigid 4-5cm bone chords
            // pass DEAD-CENTER through the orifice E (< 1mm error) without corner-cutting on sharp or 180-deg bends!
            Vec3 p1, p2, bezierEnd;
            bool useSelfLoop = p.IsSelfTarget && dist < totalLen * 0.65f;
            res.UsedSelfLoop = useSelfLoop;

            float collar = 0f;
            if (useSelfLoop)
            {
                // Teardrop U-loop: exit cleanly forward out of the groin, sweep beneath entrance,
                // then align coaxially at E_pre before entering straight along +canalDir!
                Vec3 outward = baseFwd - canalDir * Vec3.Dot(baseFwd, canalDir);
                if (outward.SqrMagnitude < 1e-4f)
                {
                    Vec3 fromE = p0 - entryPos;
                    outward = fromE - canalDir * Vec3.Dot(fromE, canalDir);
                    if (outward.SqrMagnitude < 1e-4f) outward = new Vec3(0f, 0f, 1f);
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

                // Entry alignment ramps smoothly to 1.0 when within penetration reach, fades to 0 when far away
                float entryAlign = Clamp01((totalLen * 1.45f - dist) / Math.Max(0.02f, totalLen * 0.50f));
                float alignWeight = entryAlign;

                // Coaxial lead-in collar outside orifice: matches ~1 bone segment on steep approaches so rigid chords stay coaxial at E!
                float turnAngle = (float)Math.Acos(Clamp(Vec3.Dot(toE, canalDir), -1f, 1f));
                float collarNeed = Clamp01((turnAngle - 0.15f) / 1.05f) * entryAlign;
                float maxSeg = 0.045f;
                for (int si = 0; si < boneCount - 1; si++) if (segLens[si] > maxSeg) maxSeg = segLens[si];
                collar = Math.Min(maxSeg * 0.92f, dist * 0.44f) * collarNeed * Lerp(0.70f, 1.0f, bend);
                bezierEnd = entryPos - canalDir * collar;

                Vec3 toBezEnd = bezierEnd - p0;
                float bezDist = toBezEnd.Magnitude;
                Vec3 toEndDir = bezDist > 1e-4f ? (toBezEnd / bezDist) : toE;

                // Start tangent: gently respects natural crotch forward when facing partner, yields cleanly otherwise
                float baseDot = Vec3.Dot(baseFwd, toEndDir);
                float baseInfluence = 0.34f * bend * Clamp01((baseDot + 0.35f) / 1.35f);
                Vec3 t0 = SlerpUnit(toEndDir, baseFwd, baseInfluence, baseUp);

                // Arrival tangent at E_pre: matches canalDir cleanly so E_pre -> E -> inner is 100% coaxial & C1-continuous!
                Vec3 t1 = SlerpUnit(toEndDir, canalDir, alignWeight, baseUp);

                float h0 = bezDist * Lerp(0.28f, 0.42f, bend) * bend;
                float h1 = bezDist * Lerp(0.32f, 0.46f, bend) * Lerp(0.45f, 1.0f, bend);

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
            }

            res.P1 = p1;
            res.P2 = p2;

            // Sample Bezier (P0 -> bezierEnd) into polylineScratch[0..BezierSteps]
            float curveArcLen = 0f;
            polylineScratch[0] = p0;
            if (!useSelfLoop && dist < 0.005f)
            {
                for (int k = 1; k <= BezierSteps; k++)
                    polylineScratch[k] = entryPos;
            }
            else
            {
                for (int k = 1; k <= BezierSteps; k++)
                {
                    float t = (float)k / BezierSteps;
                    Vec3 pt = EvalCubicBezier(p0, p1, p2, bezierEnd, t);
                    curveArcLen += Vec3.Distance(polylineScratch[k - 1], pt);
                    polylineScratch[k] = pt;
                }
            }
            res.CurveLengthToEntry = curveArcLen + collar;

            // Sample coaxial lead-in + internal straight canal (bezierEnd -> entryPos -> entryPos + canalDir * ext)
            float canalExtend = totalLen * 1.30f + 0.12f;
            if (collar > 1e-4f)
            {
                // Index BezierSteps+1 is EXACTLY entryPos, remaining steps extend straight along canalDir!
                polylineScratch[BezierSteps + 1] = entryPos;
                int remain = CanalSteps - 1;
                for (int j = 1; j <= remain; j++)
                {
                    float frac = (float)j / remain;
                    polylineScratch[BezierSteps + 1 + j] = entryPos + canalDir * (canalExtend * frac);
                }
            }
            else
            {
                for (int j = 1; j <= CanalSteps; j++)
                {
                    float frac = (float)j / CanalSteps;
                    polylineScratch[BezierSteps + j] = entryPos + canalDir * (canalExtend * frac);
                }
            }
            int entryPolyIdx = collar > 1e-4f ? (BezierSteps + 1) : BezierSteps;

            // 2. Exact Chord-Marching: place every joint strictly on the curve at exact rigid segment length!
            int maxPolyIdx = BezierSteps + CanalSteps;
            outJointPos[0] = p0;
            int curPolyIdx = 0;

            for (int i = 0; i < boneCount - 1; i++)
            {
                float segL = Math.Max(0.0005f, segLens[i]);
                Vec3 origin = outJointPos[i];
                bool placed = false;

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
                    outJointPos[i + 1] = origin + canalDir * segL;
                    curPolyIdx = maxPolyIdx;
                }
            }

            // 3. Twist-free parallel transport (Bishop frame) + universal rest-frame bone rotation!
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
            // Tip bone follows final segment tangent smoothly (glans alignment!)
            outWorldRot[boneCount - 1] = Quat.LookRotation(prevDir, prevUp) * invRestFrameRots[boneCount - 1];
            res.TipDir = prevDir;

            // 4. Exact Penetration Depth along internal canal (glans mesh extends ~45% of last segment past tip bone!)
            float glansExtra = segLens[boneCount - 2] * 0.45f;
            if (curPolyIdx >= entryPolyIdx)
            {
                res.ReachedCanal = true;
                float boneTipInCanal = Math.Max(0f, Vec3.Dot(outJointPos[boneCount - 1] - entryPos, canalDir));
                res.DepthMeters = boneTipInCanal + glansExtra;
            }
            else
            {
                // Check if glans tip past last bone already crosses into the orifice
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
