using RoadCombat.Core;
using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Dev placeholder target until the vehicle motor lands (M1.05). Moves a transform from a sampled
    /// <see cref="VehicleInputFrame"/> with simple obstacle blocking so touch input, the camera and
    /// the graybox arena can be exercised on device.
    /// </summary>
    public sealed class GrayboxTargetMover : MonoBehaviour
    {
        public TouchInputDriver driver;
        public Renderer bodyRenderer;
        public float maxSpeed = 14f;
        public float turnRateDegrees = 90f;
        public float acceleration = 30f;
        public float collisionRadius = 0.9f;
        public Color normalColor = new Color(0.15f, 0.55f, 0.95f, 1f);
        public Color fireColor = new Color(1f, 0.35f, 0.2f, 1f);
        public Color specialColor = new Color(0.7f, 0.3f, 1f, 1f);
        public float specialFlashSeconds = 0.25f;

        private readonly RaycastHit[] hits = new RaycastHit[8];
        private float currentSpeed;
        private bool fireHeldLastFrame;
        private float specialFlashTimer;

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

            if (frame.SpecialPressed) SpecialPressCount++;
            if (frame.RecoverPressed) RecoverPressCount++;
            if (frame.FireHeld && !fireHeldLastFrame) FirePressCount++;
            fireHeldLastFrame = frame.FireHeld;
            if (specialFlashTimer > 0f) specialFlashTimer -= dt;
            if (frame.SpecialPressed) specialFlashTimer = specialFlashSeconds;

            MoveWithCollision(currentSpeed * dt);
            UpdateBodyColor(frame.FireHeld);
        }

        private void MoveWithCollision(float moveDistance)
        {
            if (Mathf.Abs(moveDistance) < 0.0001f) return;

            Vector3 direction = currentSpeed >= 0f ? transform.forward : -transform.forward;
            float distance = Mathf.Abs(moveDistance);
            float allowed = distance;

            int count = Physics.SphereCastNonAlloc(
                transform.position, collisionRadius, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null) continue;
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance < allowed) allowed = hit.distance;
            }

            if (allowed < distance)
            {
                currentSpeed = 0f;
            }

            Vector3 next = transform.position + direction * allowed;
            next.y = transform.position.y;
            transform.position = next;
        }

        private void UpdateBodyColor(bool fireHeld)
        {
            if (bodyRenderer == null) return;
            Color color = fireHeld ? fireColor : specialFlashTimer > 0f ? specialColor : normalColor;
            bodyRenderer.material.SetColor("_BaseColor", color);
        }
    }
}
