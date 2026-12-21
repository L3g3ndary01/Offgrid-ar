using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>One hostile player body for aim and hit tests, in match-local space (metres, Y up).</summary>
    public struct AimCandidate
    {
        public long Id;
        public float X;
        public float Y;
        public float Z;
    }

    /// <summary>Result of a target pick. Id is -1 and Hit is false when no body is close enough to the aim line.</summary>
    public struct TargetPick
    {
        public long Id;
        public bool Hit;
        /// <summary>Perpendicular distance from the ray to the body axis.</summary>
        public float Distance;
        /// <summary>Distance along the ray to the closest point on the body axis (used for range falloff).</summary>
        public float Along;
    }

    /// <summary>
    /// Precise PvP target selection. Each player body is a vertical capsule from AnkleHeight to HeadHeight.
    /// The ray is compared with the body axis, not with one sphere, so the hit goes to the player that the
    /// aim line passes closest to. Two players side by side: the one nearer the aim line wins. Two players
    /// in one line: the nearer one blocks the shot. A client target hint wins unless another body is clearly
    /// closer to the aim line (guards against stale hints and false hints).
    /// </summary>
    public static class TargetingMath
    {
        /// <summary>Body radius used for pellet hits.</summary>
        public const float BodyRadius = 0.46f;
        /// <summary>Generous radius used to lock a shot on the player under the crosshair (aim assist).</summary>
        public const float LockRadius = 0.72f;
        public const float AnkleHeight = 0.05f;
        public const float HeadHeight = 1.85f;
        /// <summary>A hinted player that is slightly farther from the aim line than the best other body still wins inside this margin.</summary>
        public const float HintDominance = 0.22f;
        public const float TieMargin = 0.03f;

        /// <summary>
        /// Closest distance between a ray (origin, direction, clamped to 0..maxRange) and a vertical body axis
        /// at feet position (px, py, pz). Returns the perpendicular distance and the ray distance to the closest point.
        /// </summary>
        public static float ClosestBodyDistance(float ox, float oy, float oz, float dx, float dy, float dz,
            float px, float py, float pz, float maxRange, out float along)
        {
            along = 0f;
            float len = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-5f) return float.MaxValue;
            dx /= len; dy /= len; dz /= len;
            float height = HeadHeight - AnkleHeight;
            float bx = px, bz = pz;
            float by = py + AnkleHeight;
            // Ray-to-segment closest approach, segment direction is (0, height, 0).
            float wx = bx - ox, wy = by - oy, wz = bz - oz;
            float d = wx * dx + wy * dy + wz * dz;
            float e = wy * height;
            float b = dy * height;
            float c = height * height;
            float denom = c - b * b;
            float s = denom > 1e-6f ? (b * e - c * d) / denom : 0.5f;
            if (s < 0f) s = 0f; else if (s > 1f) s = 1f;
            float t = d + s * b;
            if (t < 0f) t = 0f; else if (t > maxRange) t = maxRange;
            // Re-clamp the height on the body for the clamped ray point.
            s = (oy + t * dy - by) / height;
            if (s < 0f) s = 0f; else if (s > 1f) s = 1f;
            float cx = ox + t * dx - bx;
            float cy = oy + t * dy - (by + s * height);
            float cz = oz + t * dz - bz;
            along = t;
            return (float)System.Math.Sqrt(cx * cx + cy * cy + cz * cz);
        }

        /// <summary>
        /// Picks the player that the ray should hit. Candidates with a body distance above hitRadius are ignored.
        /// preferredId is the client's target hint (pass -1 for no hint, or to ask for the plain best target).
        /// </summary>
        public static TargetPick Pick(float ox, float oy, float oz, float dx, float dy, float dz, float maxRange,
            float hitRadius, IList<AimCandidate> candidates, long preferredId)
        {
            var none = new TargetPick { Id = -1, Hit = false, Distance = float.MaxValue, Along = 0f };
            if (candidates == null || candidates.Count == 0) return none;
            float len = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-5f) return none;
            bool havePref = false;
            float prefD = 0f, prefAlong = 0f;
            bool haveOther = false;
            long otherId = -1;
            float otherD = 0f, otherAlong = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                AimCandidate c = candidates[i];
                float along;
                float dist = ClosestBodyDistance(ox, oy, oz, dx, dy, dz, c.X, c.Y, c.Z, maxRange, out along);
                if (c.Id == preferredId)
                {
                    if (!havePref || Better(dist, along, prefD, prefAlong))
                    {
                        havePref = true;
                        prefD = dist;
                        prefAlong = along;
                    }
                    continue;
                }
                if (!haveOther || Better(dist, along, otherD, otherAlong))
                {
                    haveOther = true;
                    otherId = c.Id;
                    otherD = dist;
                    otherAlong = along;
                }
            }
            bool prefValid = havePref && prefD <= hitRadius;
            bool otherValid = haveOther && otherD <= hitRadius;
            if (prefValid)
            {
                if (!otherValid) return Make(preferredId, prefD, prefAlong);
                if (prefD < otherD - TieMargin) return Make(preferredId, prefD, prefAlong);
                if (prefD > otherD + TieMargin)
                {
                    // Hinted body is a little farther from the aim line: honor the lock only inside the dominance band.
                    if (prefD - otherD <= HintDominance) return Make(preferredId, prefD, prefAlong);
                }
                else if (prefAlong <= otherAlong + TieMargin)
                {
                    // Equally close to the aim line: the nearer body along the ray is hit.
                    return Make(preferredId, prefD, prefAlong);
                }
            }
            if (otherValid) return Make(otherId, otherD, otherAlong);
            return none;
        }

        private static TargetPick Make(long id, float distance, float along)
        {
            return new TargetPick { Id = id, Hit = true, Distance = distance, Along = along };
        }

        private static bool Better(float dist, float along, float bestDist, float bestAlong)
        {
            if (dist < bestDist - TieMargin) return true;
            if (dist > bestDist + TieMargin) return false;
            return along < bestAlong;
        }
    }
}
