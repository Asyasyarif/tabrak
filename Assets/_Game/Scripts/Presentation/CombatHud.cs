using RoadCombat.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Combat HUD (plan §11.2: target indicator, selected weapon/ammo, special cooldown) for the
    /// spike scenes. Builds its uGUI hierarchy and procedural sprites once in Awake; LateUpdate
    /// only touches fillAmount/color/enabled/anchoredPosition/localScale (no per-frame managed
    /// allocation). Owner round 13: the crosshair is the screen projection of the machine gun's
    /// actual aim point (first hit along the fixed gun line, else max range), smoothed and tinted
    /// when the gun line is on an enemy, with a small kick per shot; the lock ring is the rocket
    /// special's (violet + "RKT LOCK" label) so it never reads as machine gun auto-aim; the heat
    /// bar is cosmetic only (no overheat lockout). Every HUD graphic has raycastTarget = false so
    /// nothing in the HUD can block the Fire button.
    /// </summary>
    public sealed class CombatHud : MonoBehaviour
    {
        public VehicleWeapons weapons;
        public Camera worldCamera;

        /// <summary>Exponential smoothing for the projected aim point (1/s): no visible jitter.</summary>
        public float aimSharpness = 26f;
        /// <summary>Viewport margin for clamping an in-front, off-screen aim point.</summary>
        public float reticleMargin = 0.04f;
        public float kickSeconds = 0.11f;
        public float kickScale = 0.55f;

        private const float HitMarkerSeconds = 0.18f;

        private RectTransform _rootRect;
        private RectTransform _reticleRect;
        private Image _reticle;
        private RectTransform _hitMarkerRect;
        private Image _hitMarker;
        private RectTransform _lockRingRect;
        private Image _lockRing;
        private Text _lockLabel;
        private Image _heatFill;
        private Image _specialFill;
        private Image _specialFrame;

        private Sprite _ringSprite;
        private Sprite _discSprite;
        private Sprite _hitMarkerSprite;
        private Sprite _crosshairSprite;
        private Texture2D _ringTexture;
        private Texture2D _discTexture;
        private Texture2D _hitMarkerTexture;
        private Texture2D _crosshairTexture;

        private float _hitMarkerTimer;
        private bool _hitMarkerKill;
        private bool _hitMarkerVisible;
        private bool _lockVisible;
        private bool _reticleVisible;
        private bool _reticleInit;
        private bool _aimOnEnemy;
        private bool _subscribed;
        private Vector2 _smoothedViewport;
        private float _kick;
        private int _lastShotCount;

        private static readonly Color ReticleIdleColor = new Color(1f, 1f, 1f, 0.85f);
        private static readonly Color ReticleEnemyColor = new Color(1f, 0.32f, 0.22f, 0.98f);
        private static readonly Color RocketLockColor = new Color(0.72f, 0.42f, 1f, 0.95f);
        private static readonly Color HeatLow = new Color(0.25f, 0.8f, 0.3f, 0.95f);
        private static readonly Color HeatHigh = new Color(0.95f, 0.55f, 0.15f, 0.98f);
        private static readonly Color SpecialReadyColor = new Color(0.8f, 0.45f, 0.1f, 0.8f);
        private static readonly Color SpecialCoolingColor = new Color(0.15f, 0.15f, 0.17f, 0.75f);

        /// <summary>Anchored position of the crosshair (root-local, origin at screen centre).</summary>
        public Vector2 ReticleAnchoredPosition => _reticleRect != null ? _reticleRect.anchoredPosition : Vector2.zero;
        public bool ReticleVisible => _reticleVisible;
        public bool ReticleOnEnemy => _aimOnEnemy;
        public float ReticleScale => _reticleRect != null ? _reticleRect.localScale.x : 1f;
        public bool RocketLockVisible => _lockVisible;

        private void Awake()
        {
            _rootRect = (RectTransform)transform;
            _rootRect.anchorMin = Vector2.zero;
            _rootRect.anchorMax = Vector2.one;
            _rootRect.offsetMin = Vector2.zero;
            _rootRect.offsetMax = Vector2.zero;
            _rootRect.pivot = new Vector2(0.5f, 0.5f);

            BuildSprites();
            BuildHierarchy();
            ApplyVisibility();
        }

        private void Start()
        {
            Subscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            DestroySprite(ref _ringSprite, ref _ringTexture);
            DestroySprite(ref _discSprite, ref _discTexture);
            DestroySprite(ref _hitMarkerSprite, ref _hitMarkerTexture);
            DestroySprite(ref _crosshairSprite, ref _crosshairTexture);
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnEnable()
        {
            if (Application.isPlaying) Subscribe();
        }

        private void Subscribe()
        {
            if (_subscribed || weapons == null) return;
            weapons.Feedback.HitConfirmed += OnHitConfirmed;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || weapons == null) return;
            weapons.Feedback.HitConfirmed -= OnHitConfirmed;
            _subscribed = false;
        }

        private void OnHitConfirmed(Vector3 point, bool killed)
        {
            _hitMarkerTimer = HitMarkerSeconds;
            _hitMarkerKill = killed;
        }

        private void LateUpdate()
        {
            if (weapons == null) return;
            float dt = Time.deltaTime;

            UpdateReticle(dt);
            UpdateRocketLock();
            UpdateHeat();
            UpdateSpecial();
            UpdateHitMarker(dt);
        }

        private void UpdateReticle(float dt)
        {
            if (worldCamera == null)
            {
                HideReticle();
                return;
            }

            Vector3 viewport = worldCamera.WorldToViewportPoint(weapons.AimPoint);
            if (!AimMath.WorldAimToViewport(viewport, reticleMargin, out Vector2 clamped))
            {
                _reticleInit = false;
                _aimOnEnemy = false;
                HideReticle();
                return;
            }

            _smoothedViewport = _reticleInit
                ? AimMath.SmoothViewport(_smoothedViewport, clamped, dt, aimSharpness)
                : clamped;
            _reticleInit = true;

            var screenPoint = new Vector2(_smoothedViewport.x * Screen.width, _smoothedViewport.y * Screen.height);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rootRect, screenPoint, null, out Vector2 local);
            _reticleRect.anchoredPosition = local;
            _hitMarkerRect.anchoredPosition = local;

            _aimOnEnemy = weapons.AimOnEnemy;
            _reticle.color = _aimOnEnemy ? ReticleEnemyColor : ReticleIdleColor;

            int shots = weapons.ShotsFired;
            if (shots != _lastShotCount)
            {
                if (shots > _lastShotCount) _kick = 1f;
                _lastShotCount = shots;
            }
            _kick = AimMath.DecayKick(_kick, dt, kickSeconds);
            float scale = 1f + kickScale * _kick;
            _reticleRect.localScale = new Vector3(scale, scale, 1f);

            if (!_reticleVisible)
            {
                _reticleVisible = true;
                _reticle.enabled = true;
            }
        }

        private void HideReticle()
        {
            if (_reticleVisible)
            {
                _reticleVisible = false;
                _reticle.enabled = false;
            }
        }

        /// <summary>Rocket special lock ring (violet, labelled) — clearly the rocket's, not MG aim.</summary>
        private void UpdateRocketLock()
        {
            bool locked = weapons.HasLock && weapons.LockedTarget != null && worldCamera != null;
            Vector2 localPoint = Vector2.zero;
            bool onScreen = false;
            if (locked)
            {
                Vector3 worldPoint = weapons.LockedTarget.AimPoint + Vector3.up * 0.6f;
                Vector3 viewport = worldCamera.WorldToViewportPoint(worldPoint);
                if (viewport.z > 0.1f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f)
                {
                    Vector3 screenPoint = worldCamera.WorldToScreenPoint(worldPoint);
                    onScreen = RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        _rootRect, new Vector2(screenPoint.x, screenPoint.y), null, out localPoint);
                }
            }

            if (onScreen)
            {
                _lockRingRect.anchoredPosition = localPoint;
                _lockRing.color = RocketLockColor;
                _lockLabel.color = RocketLockColor;
            }
            if (onScreen != _lockVisible)
            {
                _lockVisible = onScreen;
                _lockRing.enabled = onScreen;
                _lockLabel.enabled = onScreen;
            }
        }

        private void UpdateHeat()
        {
            float heat = Mathf.Clamp01(weapons.Heat01);
            _heatFill.fillAmount = heat;
            _heatFill.color = Color.Lerp(HeatLow, HeatHigh, Mathf.Clamp01(heat * 1.1f));
        }

        private void UpdateSpecial()
        {
            _specialFill.fillAmount = weapons.SpecialCooldown01;
            _specialFrame.color = weapons.SpecialReady ? SpecialReadyColor : SpecialCoolingColor;
        }

        private void UpdateHitMarker(float dt)
        {
            if (_hitMarkerTimer > 0f && _reticleVisible)
            {
                _hitMarkerTimer -= dt;
                float alpha = Mathf.Clamp01(_hitMarkerTimer / HitMarkerSeconds);
                _hitMarker.color = _hitMarkerKill
                    ? new Color(1f, 0.25f, 0.2f, alpha)
                    : new Color(1f, 1f, 1f, alpha);
                if (!_hitMarkerVisible)
                {
                    _hitMarkerVisible = true;
                    _hitMarker.enabled = true;
                }
            }
            else if (_hitMarkerVisible)
            {
                _hitMarkerVisible = false;
                _hitMarker.enabled = false;
            }
        }

        private void ApplyVisibility()
        {
            _reticle.enabled = false;
            _lockRing.enabled = false;
            _lockLabel.enabled = false;
            _hitMarker.enabled = false;
            _lockVisible = false;
            _reticleVisible = false;
            _hitMarkerVisible = false;
        }

        // ---------------------------------------------------------------- hierarchy + sprites

        private void BuildHierarchy()
        {
            // Truthful crosshair: positioned at the projected gun-line aim point each frame.
            _reticle = CreateImage("Reticle", _crosshairSprite, ReticleIdleColor,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(56f, 56f));
            _reticleRect = (RectTransform)_reticle.transform;

            // Rocket special lock ring: violet with an RKT LOCK label so it reads as the rocket's.
            _lockRing = CreateImage("RocketLockRing", _ringSprite, RocketLockColor,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(132f, 132f));
            _lockRingRect = (RectTransform)_lockRing.transform;
            _lockLabel = CreateLabel(_lockRingRect, "RocketLockLabel", "RKT LOCK", 20, new Vector2(0f, 88f), new Vector2(170f, 26f), RocketLockColor);

            _hitMarker = CreateImage("HitMarker", _hitMarkerSprite, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(78f, 78f));
            _hitMarkerRect = (RectTransform)_hitMarker.transform;

            // Cosmetic heat bar, bottom centre between the steer stick and the right-hand buttons.
            var heatRoot = CreatePanel("HeatBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 72f), new Vector2(340f, 22f), new Color(0.08f, 0.08f, 0.1f, 0.7f));
            _heatFill = CreateFilledImage(heatRoot.transform, "HeatFill", _discSprite, HeatLow, Image.FillMethod.Horizontal);
            CreateLabel(heatRoot.transform, "HeatLabel", "HEAT", 20, new Vector2(0f, 24f), new Vector2(340f, 26f), new Color(1f, 1f, 1f, 0.85f));

            // Special cooldown indicator, top centre-left (next to Reset Cam).
            _specialFrame = CreatePanel("SpecialIndicator", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-270f, -40f), new Vector2(170f, 110f), SpecialCoolingColor);
            _specialFill = CreateFilledImage(_specialFrame.transform, "Cooldown", _discSprite,
                new Color(1f, 0.6f, 0.15f, 0.85f), Image.FillMethod.Radial360);
            CreateLabel(_specialFrame.transform, "SpecialLabel", "RKT", 30, Vector2.zero, new Vector2(170f, 110f), new Color(1f, 1f, 1f, 0.85f));
        }

        private Image CreatePanel(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.sprite = _discSprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Image CreateImage(string name, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image CreateFilledImage(Transform parent, string name, Sprite sprite, Color color, Image.FillMethod fillMethod)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.type = Image.Type.Filled;
            image.fillMethod = fillMethod;
            image.fillOrigin = fillMethod == Image.FillMethod.Radial360 ? (int)Image.Origin360.Top : (int)Image.OriginHorizontal.Left;
            image.fillClockwise = true;
            image.fillAmount = 0f;
            return image;
        }

        private static Text CreateLabel(Transform parent, string name, string text, int fontSize, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            var label = go.AddComponent<Text>();
            label.font = GetBuiltinFont();
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private static Font GetBuiltinFont()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font != null ? font : Font.CreateDynamicFontFromOSFont("Arial", 24);
        }

        private void BuildSprites()
        {
            _discTexture = BuildDiscTexture(32);
            _discSprite = Sprite.Create(_discTexture, new Rect(0f, 0f, 32f, 32f), new Vector2(0.5f, 0.5f));
            _ringTexture = BuildRingTexture(96);
            _ringSprite = Sprite.Create(_ringTexture, new Rect(0f, 0f, 96f, 96f), new Vector2(0.5f, 0.5f));
            _hitMarkerTexture = BuildHitMarkerTexture(64);
            _hitMarkerSprite = Sprite.Create(_hitMarkerTexture, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f));
            _crosshairTexture = BuildCrosshairTexture(64);
            _crosshairSprite = Sprite.Create(_crosshairTexture, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f));
        }

        private static Texture2D BuildDiscTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HudDisc", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((1f - r) * 8f + 0.15f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D BuildRingTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HudRing", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float band = 1f - Mathf.Clamp01(Mathf.Abs(r - 0.8f) / 0.075f);
                    // Four breaks so the ring reads as a lock bracket.
                    float angle = Mathf.Atan2(dy, dx);
                    bool cornerBreak = Mathf.Abs(Mathf.Abs(angle) - Mathf.PI * 0.25f) < 0.12f || Mathf.Abs(Mathf.Abs(angle) - Mathf.PI * 0.75f) < 0.12f;
                    float alpha = cornerBreak ? 0f : band;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D BuildHitMarkerTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HudHitMarker", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float diagonal = Mathf.Min(Mathf.Abs(dx - dy), Mathf.Abs(dx + dy)) * 0.7071f;
                    float tick = Mathf.Clamp01((0.11f - diagonal) / 0.05f);
                    float radial = Mathf.Clamp01((r - 0.33f) / 0.05f) * Mathf.Clamp01((0.86f - r) / 0.05f);
                    float alpha = Mathf.Clamp01(tick * radial);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>Crosshair sprite: centre dot + four gap ticks + faint outer ring.</summary>
        private static Texture2D BuildCrosshairTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HudCrosshair", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float ax = Mathf.Abs(dx);
                    float ay = Mathf.Abs(dy);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float dot = Mathf.Clamp01((0.1f - r) / 0.05f);
                    float hTick = Mathf.Clamp01((0.055f - ay) / 0.03f) * Mathf.Clamp01((ax - 0.3f) / 0.04f) * Mathf.Clamp01((0.82f - ax) / 0.05f);
                    float vTick = Mathf.Clamp01((0.055f - ax) / 0.03f) * Mathf.Clamp01((ay - 0.3f) / 0.04f) * Mathf.Clamp01((0.82f - ay) / 0.05f);
                    float ring = Mathf.Clamp01((0.05f - Mathf.Abs(r - 0.26f)) / 0.03f) * 0.35f;
                    float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(dot, hTick), Mathf.Max(vTick, ring)));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static void DestroySprite(ref Sprite sprite, ref Texture2D texture)
        {
            if (sprite != null)
            {
                if (Application.isPlaying) Destroy(sprite);
                else DestroyImmediate(sprite);
                sprite = null;
            }
            if (texture != null)
            {
                if (Application.isPlaying) Destroy(texture);
                else DestroyImmediate(texture);
                texture = null;
            }
        }
    }
}
