using UnityEngine;

namespace RoadCombat.Combat
{
    /// <summary>
    /// Scene-local registry of damageable dummies (bounded fixed array, no per-frame allocations).
    /// Owns the shared <see cref="CombatFeedback"/> event hub (hit marker, camera shake hook).
    /// Kept in its own file: Unity only binds a MonoBehaviour to a scene when the file name
    /// matches the class name (otherwise the scene stores an embedded MonoScript and the player
    /// cannot resolve the serialized layout).
    /// </summary>
    public sealed class TargetRegistry : MonoBehaviour
    {
        public const int MaxTargets = 16;

        /// <summary>Serialized target list wired by the scene installer.</summary>
        public TargetDummy[] targets;

        private readonly TargetDummy[] _registered = new TargetDummy[MaxTargets];
        private readonly TargetCandidate[] _candidates = new TargetCandidate[MaxTargets];
        private int _count;
        private int _nextId = 1;

        public CombatFeedback Feedback { get; } = new CombatFeedback();
        public TargetCandidate[] Candidates => _candidates;
        public int Count => _count;

        private void Awake()
        {
            if (targets == null) return;
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] != null) Register(targets[i]);
            }
        }

        public void Register(TargetDummy target)
        {
            if (target == null || _count >= MaxTargets) return;
            for (int i = 0; i < _count; i++)
            {
                if (_registered[i] == target) return;
            }
            if (target.targetId <= 0) target.targetId = _nextId++;
            else if (target.targetId >= _nextId) _nextId = target.targetId + 1;
            _registered[_count++] = target;
        }

        public void Unregister(TargetDummy target)
        {
            if (target == null) return;
            for (int i = 0; i < _count; i++)
            {
                if (_registered[i] != target) continue;
                _registered[i] = _registered[_count - 1];
                _registered[--_count] = null;
                return;
            }
        }

        /// <summary>Copies the live registry into the preallocated candidate buffer.</summary>
        public int FillCandidates()
        {
            for (int i = 0; i < _count; i++)
            {
                TargetDummy dummy = _registered[i];
                bool alive = dummy != null && dummy.IsAlive;
                _candidates[i] = new TargetCandidate(
                    dummy != null ? dummy.targetId : 0,
                    dummy != null ? dummy.AimPoint : Vector3.zero,
                    alive,
                    dummy != null ? dummy.Team : -1);
            }
            return _count;
        }

        public TargetDummy FindById(int id)
        {
            if (id == 0) return null;
            for (int i = 0; i < _count; i++)
            {
                if (_registered[i] != null && _registered[i].targetId == id) return _registered[i];
            }
            return null;
        }
    }
}
