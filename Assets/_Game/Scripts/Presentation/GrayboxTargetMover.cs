using RoadCombat.Core;
using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Dev placeholder target until the vehicle motor lands (M1.05). Moves a transform from a sampled
    /// <see cref="VehicleInputFrame"/> so touch input and the camera can be exercised in the graybox arena.
    /// </summary>
    public sealed class GrayboxTargetMover : MonoBehaviour
    {
        public TouchInputDriver driver;
        public float maxSpeed = 14f;
        public float turnRateDegrees = 90f;
        public float acceleration = 30f;

        private float currentSpeed;
        private bool fireHeldLastFrame;

        public float CurrentSpeed => currentSpeed;
        public int SpecialPressCount { get; private set; }
        public int RecoverPressCount { get; private set; }
        public int FirePressCount { get; private set; }

        private void Update()
        {
            if (driver == null) return;

            VehicleInputFrame frame = driver.Sample();
            float dt = Time.deltaTime;

            transform.Rotate(0f, frame.Steer * turnRateDegrees * dt, 0f, Space.World);

            float targetSpeed = frame.Brake > 0f ? 0f : frame.Throttle * maxSpeed;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * dt);

            Vector3 next = transform.position + transform.forward * (currentSpeed * dt);
            next.y = transform.position.y;
            transform.position = next;

            if (frame.SpecialPressed) SpecialPressCount++;
            if (frame.RecoverPressed) RecoverPressCount++;
            if (frame.FireHeld && !fireHeldLastFrame) FirePressCount++;
            fireHeldLastFrame = frame.FireHeld;
        }
    }
}
