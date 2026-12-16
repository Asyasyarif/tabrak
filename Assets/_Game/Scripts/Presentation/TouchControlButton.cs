using System.Collections.Generic;
using RoadCombat.Gameplay.Input;
using UnityEngine;
using UnityEngine.EventSystems;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// uGUI adapter: forwards raw pointer down/up/exit/cancel to the shared <see cref="TouchInputDriver"/>.
    /// Tracks its own pointer ids so up/exit/cancel never double-release.
    /// </summary>
    public sealed class TouchControlButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public TouchInputDriver driver;
        public TouchControl control;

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

        public void OnPointerExit(PointerEventData eventData) => ReleasePointer(eventData.pointerId);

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
