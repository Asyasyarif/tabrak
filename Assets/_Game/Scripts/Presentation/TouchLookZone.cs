using UnityEngine;
using UnityEngine.EventSystems;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Full-screen transparent free-look zone placed behind every touch control in the canvas
    /// (owner round 6). Only a pointer that starts here owns the orbit; that pointer id is tracked
    /// independently so steering + throttle + looking work at the same time. It never touches
    /// <see cref="TouchInputDriver"/>, so look swipes cannot leak into vehicle input. Release,
    /// pointer cancel (<see cref="CancelDrag"/>), focus loss, pause and disable all end the drag.
    /// </summary>
    public sealed class TouchLookZone : MonoBehaviour,
        IPointerDownHandler, IDragHandler, IPointerUpHandler, IInitializePotentialDragHandler
    {
        public CameraRig cameraRig;

        private bool active;
        private int pointerId;
        private Vector2 lastPosition;

        public bool IsActive => active;
        public int PointerId => pointerId;

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            // Track from the first pixel of travel, not after the EventSystem drag threshold.
            eventData.useDragThreshold = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (active || cameraRig == null) return;
            active = true;
            pointerId = eventData.pointerId;
            lastPosition = eventData.position;
            cameraRig.BeginLook();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!active || eventData.pointerId != pointerId) return;
            Vector2 delta = eventData.position - lastPosition;
            lastPosition = eventData.position;
            if (delta.sqrMagnitude > 0f) cameraRig.ApplyLookDelta(delta);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!active || eventData.pointerId != pointerId) return;
            CancelDrag();
        }

        /// <summary>Ends the active drag (release, pointer cancel, focus loss, pause, disable).</summary>
        public void CancelDrag()
        {
            if (!active) return;
            active = false;
            if (cameraRig != null) cameraRig.EndLook();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) CancelDrag();
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused) CancelDrag();
        }

        public void OnDisable() => CancelDrag();
    }
}
