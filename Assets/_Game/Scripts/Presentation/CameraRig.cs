using UnityEngine;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Third-person chase camera (plan §11.3). Follows the target transform, keeps the forward
    /// route readable with look-ahead, and pulls in on collisions instead of clipping through walls.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Transform target;
        public float distance = 9f;
        public float height = 4f;
        public float lookHeight = 1.2f;
        public float lookAhead = 2f;
        public float positionSharpness = 10f;
        public float collisionRadius = 0.4f;
        public float minDistance = 0.6f;
        public LayerMask collisionMask = ~0;
        public float snapDistanceThreshold = 15f;

        // ponytail: 8 hits is plenty for one chase camera; switch to SphereCastAll if a scene ever exceeds it.
        private readonly RaycastHit[] hits = new RaycastHit[8];
        private bool snapRequested = true;

        /// <summary>Snap on the next LateUpdate instead of interpolating (respawn/teleport).</summary>
        public void SnapToTarget() => snapRequested = true;

        /// <summary>
        /// Camera position behind the target. The pivot is targetPosition + up * lookHeight; the camera
        /// sits <paramref name="distance"/> behind that pivot along the target yaw and
        /// <paramref name="height"/> above it.
        /// </summary>
        public static Vector3 ComputeDesiredPosition(Vector3 targetPosition, float targetYaw, float distance, float height, float lookHeight)
        {
            Vector3 pivot = targetPosition + Vector3.up * lookHeight;
            Vector3 forward = Quaternion.Euler(0f, targetYaw, 0f) * Vector3.forward;
            return pivot + Vector3.up * height - forward * distance;
        }

        /// <summary>
        /// Allowed distance along the pivot-to-camera ray. No hit (hitDistance &lt;= 0) or a hit at or
        /// beyond <paramref name="desiredDistance"/> returns <paramref name="desiredDistance"/>. Otherwise the
        /// hit is pulled in by <paramref name="radius"/> and clamped into
        /// [min(minDistance, desiredDistance), desiredDistance].
        /// </summary>
        public static float ResolveCollisionDistance(float desiredDistance, float hitDistance, float radius, float minDistance)
        {
            if (hitDistance <= 0f || hitDistance >= desiredDistance) return desiredDistance;
            float floor = Mathf.Min(minDistance, desiredDistance);
            return Mathf.Clamp(hitDistance - radius, floor, desiredDistance);
        }

        private void LateUpdate()
        {
            if (target == null) return;

            Vector3 pivot = target.position + Vector3.up * lookHeight;
            Vector3 desired = ComputeDesiredPosition(target.position, target.eulerAngles.y, distance, height, lookHeight);

            Vector3 toDesired = desired - pivot;
            float desiredLength = toDesired.magnitude;
            if (desiredLength > 0.0001f)
            {
                Vector3 direction = toDesired / desiredLength;
                float hitDistance = ClosestBlockingHit(pivot, direction, desiredLength);
                float allowed = ResolveCollisionDistance(desiredLength, hitDistance, collisionRadius, minDistance);
                desired = pivot + direction * allowed;
            }

            float dt = Time.deltaTime;
            float blend = dt > 0f ? 1f - Mathf.Exp(-positionSharpness * dt) : 0f;
            bool teleported = Vector3.Distance(transform.position, desired) > snapDistanceThreshold;
            transform.position = snapRequested || teleported
                ? desired
                : Vector3.Lerp(transform.position, desired, blend);
            snapRequested = false;

            Vector3 lookDirection = pivot + target.forward * lookAhead - transform.position;
            if (lookDirection.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(lookDirection, Vector3.up);
            }
        }

        /// <summary>Closest blocking hit distance along the ray; 0 means nothing blocks it.</summary>
        private float ClosestBlockingHit(Vector3 origin, Vector3 direction, float maxDistance)
        {
            int count = Physics.SphereCastNonAlloc(origin, collisionRadius, direction, hits, maxDistance, collisionMask, QueryTriggerInteraction.Ignore);
            float closest = 0f;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.distance <= 0f) continue;
                if (target != null && hit.collider.transform.IsChildOf(target)) continue;
                if (closest <= 0f || hit.distance < closest) closest = hit.distance;
            }
            return closest;
        }
    }
}
