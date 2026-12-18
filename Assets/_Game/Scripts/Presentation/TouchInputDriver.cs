using RoadCombat.Core;
using RoadCombat.Gameplay.Input;
using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// MonoBehaviour seam over <see cref="TouchInputState"/>. Player and bot both produce
    /// <see cref="VehicleInputFrame"/> through <see cref="IDriverInput"/> (plan §7.2).
    /// </summary>
    public sealed class TouchInputDriver : MonoBehaviour, IDriverInput
    {
        public bool autoAccelerate;

        private TouchInputState state = new TouchInputState();

        public void Press(TouchControl control, int pointerId) => state.Press(control, pointerId);

        public void Release(TouchControl control, int pointerId) => state.Release(control, pointerId);

        public void SetStick(int pointerId, float steer, float throttle, float brake) => state.SetStick(pointerId, steer, throttle, brake);

        public void ReleaseStick(int pointerId) => state.ReleaseStick(pointerId);

        public void SetSteerStick(int pointerId, float steer) => state.SetSteerStick(pointerId, steer);

        public void ReleaseSteerStick(int pointerId) => state.ReleaseSteerStick(pointerId);

        public float Steer => state.Steer;

        public float StickThrottle => state.StickThrottle;

        public float StickBrake => state.StickBrake;

        public bool IsSteerStickActive => state.IsSteerStickActive;

        public void CancelAllInput() => state.CancelAll();

        public VehicleInputFrame Sample() => state.Compose(autoAccelerate);

        public bool IsHeld(TouchControl control) => state.IsHeld(control);

        public int ActivePointerCount => state.ActivePointerCount;

        // Stuck-input safety (plan §7.5, §11.1): focus loss, pause and disable drop every held touch.
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) CancelAllInput();
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused) CancelAllInput();
        }

        private void OnDisable() => CancelAllInput();
    }
}
