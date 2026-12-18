using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoadCombat.Presentation
{
    /// <summary>uGUI button that eases the free-look camera back to the default chase offset.</summary>
    public sealed class ResetCameraButton : MonoBehaviour, IPointerDownHandler
    {
        public CameraRig cameraRig;

        private Text shakeLabel;
        private Text hapticLabel;

        private void Start()
        {
            if (cameraRig == null || cameraRig.combatRegistry == null) return;
            var source = GetComponentInChildren<Text>();
            if (source == null) return;
            shakeLabel = AddControl("Shake", -121f, source.font, CycleShake);
            hapticLabel = AddControl("Haptic", 121f, source.font, ToggleHaptics);
            Refresh();
        }

        private Text AddControl(string label, float x, Font font, UnityEngine.Events.UnityAction onTap)
        {
            var go = new GameObject(label, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform.parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -164f);
            rect.sizeDelta = new Vector2(228f, 106f);
            var image = go.AddComponent<Image>();
            image.color = new Color(0.09f, 0.11f, 0.14f, 0.8f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onTap);
            var caption = new GameObject("Label", typeof(RectTransform));
            var rt = (RectTransform)caption.transform;
            rt.SetParent(rect, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var text = caption.AddComponent<Text>();
            text.raycastTarget = false;
            text.font = font;
            text.fontSize = 27;
            text.alignment = TextAnchor.MiddleCenter;
            return text;
        }

        private void CycleShake()
        {
            // From the default Low, one tap turns all camera effects off.
            var next = (CameraRig.ShakeLevel)(((int)cameraRig.Level + 3) % 4);
            cameraRig.SetShakeLevel(next, true);
            Refresh();
        }

        private void ToggleHaptics()
        {
            cameraRig.SetHaptics(!cameraRig.HapticsEnabled);
            Refresh();
        }

        private void Refresh()
        {
            shakeLabel.text = "Shake: " + cameraRig.Level;
            hapticLabel.text = cameraRig.HapticsEnabled ? "Haptic: On" : "Haptic: Off";
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (cameraRig != null) cameraRig.ResetOrbit();
        }
    }
}
