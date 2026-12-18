using System.Collections.Generic;
using RoadCombat.Core;

namespace RoadCombat.Gameplay.Input
{
    public sealed class TouchInputState
    {
        private const int ControlSlots = (int)TouchControl.Recover + 1;

        private readonly HashSet<int>[] _pointersByControl = new HashSet<int>[ControlSlots];
        private readonly InputLatch _latch = new InputLatch();

        // Analog drive stick (one finger owns it): steer in [-1, 1], throttle/brake in [0, 1].
        // Pointer ids can be negative (editor mouse), so a separate flag marks ownership.
        private bool _stickActive;
        private int _stickPointer;
        private float _stickSteer;
        private float _stickThrottle;
        private float _stickBrake;

        public TouchInputState()
        {
            for (int i = 0; i < ControlSlots; i++)
                _pointersByControl[i] = new HashSet<int>();
        }

        public void Press(TouchControl control, int pointerId)
        {
            var pointers = _pointersByControl[(int)control];
            if (!pointers.Add(pointerId)) return;

            // Only the not-held -> held transition raises an edge; extra fingers on the same control do not.
            if (pointers.Count != 1) return;
            if (control == TouchControl.Special) _latch.LatchSpecial();
            else if (control == TouchControl.Recover) _latch.LatchRecover();
        }

        public void Release(TouchControl control, int pointerId)
        {
            _pointersByControl[(int)control].Remove(pointerId);
        }

        /// <summary>
        /// Analog axes from the on-screen stick, already shaped: steer in [-1, 1], throttle and
        /// brake in [0, 1]. The first finger to grab the stick owns it until it is released; other
        /// pointers are ignored.
        /// </summary>
        public void SetStick(int pointerId, float steer, float throttle, float brake)
        {
            if (_stickActive && _stickPointer != pointerId) return;
            _stickActive = true;
            _stickPointer = pointerId;
            _stickSteer = ClampAxis(steer, -1f, 1f);
            _stickThrottle = ClampAxis(throttle, 0f, 1f);
            _stickBrake = ClampAxis(brake, 0f, 1f);
        }

        /// <summary>Steer-only shorthand for callers that do not drive through the stick.</summary>
        public void SetSteerStick(int pointerId, float steer) => SetStick(pointerId, steer, 0f, 0f);

        public void ReleaseStick(int pointerId)
        {
            if (!_stickActive || _stickPointer != pointerId) return;
            _stickActive = false;
            _stickSteer = 0f;
            _stickThrottle = 0f;
            _stickBrake = 0f;
        }

        public void ReleaseSteerStick(int pointerId) => ReleaseStick(pointerId);

        public bool IsSteerStickActive => _stickActive;

        /// <summary>Stick throttle axis without consuming any edge latch (safe for HUD reads).</summary>
        public float StickThrottle => _stickActive ? _stickThrottle : 0f;

        /// <summary>Stick brake axis without consuming any edge latch (safe for HUD reads).</summary>
        public float StickBrake => _stickActive ? _stickBrake : 0f;

        /// <summary>Current steer axis without consuming any edge latch (safe for HUD reads).</summary>
        public float Steer
        {
            get
            {
                if (_stickActive) return _stickSteer;
                return (IsHeld(TouchControl.SteerRight) ? 1f : 0f) - (IsHeld(TouchControl.SteerLeft) ? 1f : 0f);
            }
        }

        public void ReleasePointer(int pointerId)
        {
            for (int i = 0; i < ControlSlots; i++)
                _pointersByControl[i].Remove(pointerId);
            ReleaseStick(pointerId);
        }

        public void CancelAll()
        {
            for (int i = 0; i < ControlSlots; i++)
                _pointersByControl[i].Clear();
            _stickActive = false;
            _stickSteer = 0f;
            _stickThrottle = 0f;
            _stickBrake = 0f;
            _latch.Clear();
        }

        public bool IsHeld(TouchControl control) => _pointersByControl[(int)control].Count > 0;

        public int ActivePointerCount
        {
            get
            {
                // ponytail: O(controls^2) scan over 7 tiny sets, allocation-free; add a pointer->controls map if controls grow.
                int count = 0;
                for (int c = 0; c < ControlSlots; c++)
                {
                    foreach (int pointerId in _pointersByControl[c])
                    {
                        bool seenOnEarlierControl = false;
                        for (int earlier = 0; earlier < c && !seenOnEarlierControl; earlier++)
                            seenOnEarlierControl = _pointersByControl[earlier].Contains(pointerId);
                        if (!seenOnEarlierControl) count++;
                    }
                }

                if (_stickActive)
                {
                    bool counted = false;
                    for (int c = 0; c < ControlSlots && !counted; c++)
                        counted = _pointersByControl[c].Contains(_stickPointer);
                    if (!counted) count++;
                }

                return count;
            }
        }

        public VehicleInputFrame Compose(bool autoAccelerate = false)
        {
            float steer = Steer;
            // Buttons and the stick combine by max on each axis; brake overrides throttle.
            float brake = IsHeld(TouchControl.Brake) ? 1f : 0f;
            if (_stickActive && _stickBrake > brake) brake = _stickBrake;
            float throttle = IsHeld(TouchControl.Accelerate) || autoAccelerate ? 1f : 0f;
            if (_stickActive && _stickThrottle > throttle) throttle = _stickThrottle;
            // Deliberate two-pedal chord. Auto acceleration never triggers it.
            bool handbrake = brake >= 0.5f && (IsHeld(TouchControl.Accelerate) || StickThrottle >= 0.5f);
            if (brake > 0f) throttle = 0f;
            bool fireHeld = IsHeld(TouchControl.Fire);
            return _latch.Consume(steer, throttle, brake, fireHeld, handbrake);
        }

        private static float ClampAxis(float value, float min, float max)
        {
            if (float.IsNaN(value)) return 0f;
            return value < min ? min : (value > max ? max : value);
        }
    }
}
