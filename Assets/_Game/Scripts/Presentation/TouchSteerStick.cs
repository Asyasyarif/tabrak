using RoadCombat.Gameplay.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Floating analog drive stick (owner playtest: left/right hold-buttons felt digital).
    /// Touching anywhere in the zone recentres the ring under the thumb; the horizontal knob
    /// offset becomes the steer axis and the vertical offset becomes throttle (up) / brake (down)
    /// through <see cref="SteerStickMath"/>. Brake has a larger deadzone so a thumb drifting down
    /// while steering hard does not brake. Releasing (or focus loss / disable) snaps the stick home
    /// and zeroes all axes. Ring/knob sprites are generated once in Awake so the scene needs no
    /// extra texture assets.
    /// </summary>
    public sealed class TouchSteerStick : MonoBehaviour,
        IPointerDownHandler, IDragHandler, IPointerUpHandler, IInitializePotentialDragHandler
    {
        public TouchInputDriver driver;
        public RectTransform stickBase;
        public RectTransform knob;
        public Image baseImage;
        public Image knobImage;
        public float radius = SteerStickMath.DefaultRadius;          // canvas units of knob travel for full lock
        public float deadzone = SteerStickMath.DefaultSteerDeadzone; // steer deadzone, fraction of radius
        public float throttleDeadzone = SteerStickMath.DefaultThrottleDeadzone; // throttle (push up) deadzone
        public float brakeDeadzone = SteerStickMath.DefaultBrakeDeadzone;  // brake (push down) deadzone: larger so a low thumb drift never brakes
        public float responseExponent = SteerStickMath.DefaultResponseExponent;
        public float idleAlpha = 0.55f;
        public float activeAlpha = 0.95f;

        private RectTransform zone;
        private Vector2 homePosition;
        private bool active;
        private int pointerId;
        private Texture2D ringTexture;
        private Texture2D knobTexture;

        private void Awake()
        {
            zone = (RectTransform)transform;
            if (stickBase != null) homePosition = stickBase.anchoredPosition;

            if (baseImage != null && baseImage.sprite == null)
            {
                ringTexture = BuildRingTexture(256, 0.075f, new Color(0.24f, 0.30f, 0.35f, 1f));
                baseImage.sprite = Sprite.Create(ringTexture, new Rect(0, 0, 256, 256), new Vector2(0.5f, 0.5f));
            }
            if (knobImage != null && knobImage.sprite == null)
            {
                knobTexture = BuildKnobTexture(256);
                knobImage.sprite = Sprite.Create(knobTexture, new Rect(0, 0, 256, 256), new Vector2(0.5f, 0.5f));
            }
            SetAlpha(idleAlpha);
        }

        private void OnDestroy()
        {
            if (ringTexture != null) Destroy(ringTexture);
            if (knobTexture != null) Destroy(knobTexture);
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            // Respond to the first pixel of thumb travel, not after the EventSystem drag threshold.
            eventData.useDragThreshold = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (active || stickBase == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    zone, eventData.position, eventData.pressEventCamera, out Vector2 local)) return;

            active = true;
            pointerId = eventData.pointerId;

            // Recentre the ring under the thumb, kept fully inside the zone.
            Rect r = zone.rect;
            float half = stickBase.rect.width * 0.5f;
            local.x = Mathf.Clamp(local.x, r.xMin + half, r.xMax - half);
            local.y = Mathf.Clamp(local.y, r.yMin + half, r.yMax - half);
            stickBase.anchoredPosition = LocalToAnchored(local);
            if (knob != null) knob.anchoredPosition = Vector2.zero;

            SetAlpha(activeAlpha);
            if (driver != null) driver.SetStick(pointerId, 0f, 0f, 0f);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!active || eventData.pointerId != pointerId || stickBase == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    stickBase, eventData.position, eventData.pressEventCamera, out Vector2 offset)) return;

            float travel = Mathf.Max(1f, radius);
            if (knob != null) knob.anchoredPosition = Vector2.ClampMagnitude(offset, travel);
            if (driver == null) return;

            float steer = SteerStickMath.Evaluate(offset.x, travel, deadzone, responseExponent);
            SteerStickMath.EvaluateDrive(
                offset.y, travel, throttleDeadzone, brakeDeadzone, responseExponent, out float throttle, out float brake);
            driver.SetStick(pointerId, steer, throttle, brake);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!active || eventData.pointerId != pointerId) return;
            ResetStick();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetStick();
        }

        private void OnDisable() => ResetStick();

        private void ResetStick()
        {
            if (active && driver != null) driver.ReleaseStick(pointerId);
            active = false;
            if (stickBase != null) stickBase.anchoredPosition = homePosition;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            SetAlpha(idleAlpha);
        }

        // Zone-local point (pivot space) -> anchoredPosition of a child anchored at the zone's
        // bottom-left corner.
        private Vector2 LocalToAnchored(Vector2 local)
        {
            Rect r = zone.rect;
            return new Vector2(local.x - r.xMin, local.y - r.yMin);
        }

        private void SetAlpha(float alpha)
        {
            if (baseImage != null) { Color c = baseImage.color; c.a = alpha; baseImage.color = c; }
            if (knobImage != null) { Color c = knobImage.color; c.a = alpha; knobImage.color = c; }
        }

        private static Texture2D BuildRingTexture(int size, float thickness, Color color)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float centre = (size - 1) * 0.5f;
            float outer = centre;
            float inner = centre * (1f - thickness * 2f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre));
                    float a = Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - inner);
                    Color c = color;
                    c.a *= a;
                    pixels[y * size + x] = c;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D BuildKnobTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float centre = (size - 1) * 0.5f;
            float innerRadius = centre * 0.78f;
            var rimDark = new Color(0.17f, 0.21f, 0.25f, 1f);
            var rimLight = new Color(0.33f, 0.40f, 0.46f, 1f);
            var faceDark = new Color(0.13f, 0.17f, 0.21f, 1f);
            var faceLight = new Color(0.42f, 0.52f, 0.60f, 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - centre;
                    float dy = y - centre;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    // Diagonal gradient: dark top-left -> light bottom-right.
                    float g = Mathf.Clamp01(0.5f + (dx - dy) / (4f * centre));
                    Color c = d <= innerRadius ? Color.Lerp(faceDark, faceLight, g) : Color.Lerp(rimDark, rimLight, g);
                    c.a = Mathf.Clamp01(centre - d);
                    pixels[y * size + x] = c;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
