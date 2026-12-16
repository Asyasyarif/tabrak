using System.Collections.Generic;
using RoadCombat.Core;

namespace RoadCombat.Gameplay.Input
{
    public sealed class TouchInputState
    {
        private const int ControlSlots = (int)TouchControl.Recover + 1;

        private readonly HashSet<int>[] _pointersByControl = new HashSet<int>[ControlSlots];
        private readonly InputLatch _latch = new InputLatch();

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

        public void ReleasePointer(int pointerId)
        {
            for (int i = 0; i < ControlSlots; i++)
                _pointersByControl[i].Remove(pointerId);
        }

        public void CancelAll()
        {
            for (int i = 0; i < ControlSlots; i++)
                _pointersByControl[i].Clear();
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

                return count;
            }
        }

        public VehicleInputFrame Compose(bool autoAccelerate = false)
        {
            float steer = (IsHeld(TouchControl.SteerRight) ? 1f : 0f) - (IsHeld(TouchControl.SteerLeft) ? 1f : 0f);
            float brake = IsHeld(TouchControl.Brake) ? 1f : 0f;
            bool wantsThrottle = IsHeld(TouchControl.Accelerate) || autoAccelerate;
            float throttle = brake <= 0f && wantsThrottle ? 1f : 0f;
            bool fireHeld = IsHeld(TouchControl.Fire);
            return _latch.Consume(steer, throttle, brake, fireHeld);
        }
    }
}
