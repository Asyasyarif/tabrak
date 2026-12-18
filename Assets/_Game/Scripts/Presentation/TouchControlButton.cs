using System.Collections.Generic;
using RoadCombat.Gameplay.Input;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// uGUI adapter: forwards raw pointer down/up to the shared <see cref="TouchInputDriver"/>.
    /// A held button stays held while the finger drifts slightly off the rect (only pointer up
    /// releases it), which is far more forgiving on a phone than exiting the button bounds.
    /// </summary>
    public sealed class TouchControlButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public TouchInputDriver driver;
        public TouchControl control;

        public RoadCombat.Vehicles.RaycastVehicle recoveryVehicle;
        private CanvasGroup recoveryGroup;

        private void Start()
        {
            if (control != TouchControl.Recover || recoveryVehicle == null) return;
            recoveryGroup = gameObject.AddComponent<CanvasGroup>();
            UpdateVisibility();
        }

        private void LateUpdate()
        {
            if (recoveryGroup != null) UpdateVisibility();
        }

        private void UpdateVisibility()
        {
            bool ready = recoveryVehicle != null && recoveryVehicle.CanRecover;
            if (recoveryGroup.blocksRaycasts == ready && recoveryGroup.alpha == (ready ? 1f : 0f)) return;
            recoveryGroup.alpha = ready ? 1f : 0f;
            recoveryGroup.blocksRaycasts = ready;
        }

        private readonly List<int> pressedPointers = new List<int>();

        public void OnPointerDown(PointerEventData eventData)
        {
            if (driver == null) return;
            int pointerId = eventData.pointerId;
            if (pressedPointers.Contains(pointerId)) return;
            pressedPointers.Add(pointerId);
            driver.Press(control, pointerId);
        }

        public void OnPointerUp(PointerEventData eventData) => ReleasePointer(eventData.pointerId);

        private void ReleasePointer(int pointerId)
        {
            if (!pressedPointers.Remove(pointerId)) return;
            if (driver != null) driver.Release(control, pointerId);
        }

        private void OnDisable()
        {
            if (driver != null)
            {
                for (int i = 0; i < pressedPointers.Count; i++) driver.Release(control, pressedPointers[i]);
            }
            pressedPointers.Clear();
        }
    }
}
