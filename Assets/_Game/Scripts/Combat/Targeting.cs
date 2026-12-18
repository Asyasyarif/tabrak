using System;
using UnityEngine;

namespace RoadCombat.Combat
{
    /// <summary>Flat, allocation-free snapshot of one possible lock target.</summary>
    public readonly struct TargetCandidate
    {
        public readonly int Id;
        public readonly Vector3 Position;
        public readonly bool Alive;
        public readonly int Team;

        public TargetCandidate(int id, Vector3 position, bool alive, int team)
        {
            Id = id;
            Position = position;
            Alive = alive;
            Team = team;
        }
    }

    /// <summary>
    /// Pure target selection (plan §10.1 step 3): nearest living enemy inside the forward cone and
    /// range with line of sight, keeping the current lock with hysteresis while it stays valid.
    /// </summary>
    public static class TargetingMath
    {
        public static int SelectTarget(
            Vector3 origin,
            Vector3 forward,
            TargetCandidate[] candidates,
            int count,
            in TargetingConfig config,
            int selfTeam,
            int currentLockId,
            Func<Vector3, Vector3, bool> hasLineOfSight)
        {
            if (candidates == null || count <= 0) return 0;
            if (count > candidates.Length) count = candidates.Length;

            Vector3 aim = forward;
            if (aim.sqrMagnitude < 1e-8f) aim = Vector3.forward;
            else aim.Normalize();

            // Hysteresis: keep the current lock while it is still alive, in the relaxed cone/range
            // (covers close-range crossing and small strafes) and still visible.
            if (currentLockId != 0)
            {
                for (int i = 0; i < count; i++)
                {
                    TargetCandidate candidate = candidates[i];
                    if (candidate.Id != currentLockId) continue;
                    if (IsValid(candidate, origin, aim, config.range + config.keepRangeBonus,
                            config.coneDegrees + config.keepConeBonusDegrees, selfTeam)
                        && (hasLineOfSight == null || hasLineOfSight(origin, candidate.Position)))
                    {
                        return currentLockId;
                    }
                    break;
                }
            }

            int bestId = 0;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                TargetCandidate candidate = candidates[i];
                if (!IsValid(candidate, origin, aim, config.range, config.coneDegrees, selfTeam)) continue;
                float sqr = (candidate.Position - origin).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                if (hasLineOfSight != null && !hasLineOfSight(origin, candidate.Position)) continue;
                bestSqr = sqr;
                bestId = candidate.Id;
            }
            return bestId;
        }

        public static bool IsValid(
            in TargetCandidate candidate,
            Vector3 origin,
            Vector3 forward,
            float range,
            float coneDegrees,
            int selfTeam)
        {
            if (!candidate.Alive || candidate.Team == selfTeam) return false;
            Vector3 offset = candidate.Position - origin;
            float sqr = offset.sqrMagnitude;
            if (sqr < 1e-6f || sqr > range * range) return false;
            float angle = Vector3.Angle(forward, offset);
            return angle <= coneDegrees;
        }
    }

}
