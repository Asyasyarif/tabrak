#if DEVELOPMENT_BUILD || UNITY_EDITOR
using RoadCombat.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace RoadCombat.Presentation
{
    /// <summary>
    /// Dev-only on-device tuning overlay (owner round 7, plan §8.7 "optional dev-only on-device
    /// tuning panel behind a development flag, stripped from release builds"). The whole file is
    /// compiled out of release players: the scene keeps an inert TuningPanelRoot whose toggle and
    /// panel children stay inactive, so nothing renders and no touch is blocked.
    /// Sliders apply live to the active vehicle (RaycastVehicle, or WheelColliderVehicle where the
    /// WheelCollider exposes the value) and show the current numeric value. No persistence.
    /// </summary>
    public sealed class VehicleTuningPanel : MonoBehaviour
    {
        public MonoBehaviour vehicleBehaviour;
        public CameraRig cameraRig;
        public GameObject toggleButton;
        public GameObject panel;
        public Slider fallGravitySlider;
        public Slider riseGravitySlider;
        public Slider airAssistSlider;
        public Slider springSlider;
        public Slider bumpDamperSlider;
        public Slider reboundDamperSlider;
        // Round 11 camera page (owner: tune camera lag and framing on device). Round 11
        // integration split the 6-row vehicle page into VehiclePage (4 rows) + DamperPage (2 rows)
        // and added TyrePage (round 12 relaxation controls) so the 640x340 panel clears the Special
        // button on tall phone canvases (landscape 2556x1179 -> 978-unit canvas height).
        public GameObject vehiclePage;
        public GameObject damperPage;
        public GameObject cameraPage;
        public GameObject tyrePage;
        public Slider cameraDistanceSlider;
        public Slider cameraHeightSlider;
        public Slider cameraYawSmoothSlider;
        public Slider cameraFovBoostSlider;
        // Round 12 vehicle page: tyre relaxation on/off and the lateral/longitudinal lengths (raycast
        // only; WheelColliderVehicle uses PhysX tyres). Optional references: null-safe for older scenes.
        public Toggle relaxationToggle;
        public Slider lateralRelaxationSlider;
        public Slider longitudinalRelaxationSlider;
        public Text fallGravityValue;
        public Text riseGravityValue;
        public Text airAssistValue;
        public Text springValue;
        public Text bumpDamperValue;
        public Text reboundDamperValue;
        public Text cameraDistanceValue;
        public Text cameraHeightValue;
        public Text cameraYawSmoothValue;
        public Text cameraFovBoostValue;
        public Text lateralRelaxationValue;
        public Text longitudinalRelaxationValue;
        public Button resetButton;
        public Button pageButton;
        public Text pageLabel;

        private float defaultFallGravity = 1.55f;
        private float defaultRiseGravity = 1.15f;
        private float defaultAirAssist = 4f;
        private float defaultSpring = 26000f;
        // Round 10 landing rebound defaults (also captured live from the active vehicle in Start;
        // the hard-coded values are the fallbacks only). Raycast defaults are 1800 / 1300.
        private float defaultBumpDamper = 1800f;
        private float defaultReboundDamper = 1300f;
        private float defaultCameraDistance = CameraOrbitMath.DefaultChaseDistance;
        private float defaultCameraHeight = CameraOrbitMath.DefaultChaseHeight;
        private float defaultCameraYawSmoothTime = CameraOrbitMath.DefaultYawSmoothTime;
        private float defaultCameraFovBoost = CameraOrbitMath.DefaultSpeedFovBoost;
        // Round 12 tyre relaxation defaults (captured live from the active raycast vehicle in Start).
        private bool defaultUseTyreRelaxation = true;
        private float defaultLateralRelaxation = 0.3f;
        private float defaultLongitudinalRelaxation = 0.05f;
        private readonly GameObject[] pages = new GameObject[7];
        private event System.Action resetAids;
        private Transform wheelsPage;
        private Text[,] wheelCells;
        private static readonly string[] Gears = { "Gear 0", "Gear 1", "Gear 2", "Gear 3" };
        private int pageCount;
        private int pageIndex;

        // Capture defaults after RaycastVehicle.Awake applies the selected profile.
        private void Start() => Initialize();

        public void Initialize()
        {
            if (pageCount != 0) return;
            if (panel != null) panel.SetActive(false);
            CaptureDefaults();
            FitSliderRanges();

            if (toggleButton != null)
            {
                toggleButton.SetActive(true);
                Button toggle = toggleButton.GetComponent<Button>();
                if (toggle != null)
                {
                    toggle.onClick.RemoveListener(Toggle);
                    toggle.onClick.AddListener(Toggle);
                }
            }

            AddListener(fallGravitySlider, OnSliderChanged);
            AddListener(riseGravitySlider, OnSliderChanged);
            AddListener(airAssistSlider, OnSliderChanged);
            AddListener(springSlider, OnSliderChanged);
            AddListener(bumpDamperSlider, OnSliderChanged);
            AddListener(reboundDamperSlider, OnSliderChanged);
            AddListener(cameraDistanceSlider, OnSliderChanged);
            AddListener(cameraHeightSlider, OnSliderChanged);
            AddListener(cameraYawSmoothSlider, OnSliderChanged);
            AddListener(cameraFovBoostSlider, OnSliderChanged);
            AddListener(lateralRelaxationSlider, OnSliderChanged);
            AddListener(longitudinalRelaxationSlider, OnSliderChanged);
            if (relaxationToggle != null)
            {
                relaxationToggle.onValueChanged.RemoveListener(OnToggleChanged);
                relaxationToggle.onValueChanged.AddListener(OnToggleChanged);
            }

            if (resetButton != null)
            {
                resetButton.onClick.RemoveListener(ResetDefaults);
                resetButton.onClick.AddListener(ResetDefaults);
            }
            if (pageButton != null)
            {
                pageButton.onClick.RemoveListener(TogglePage);
                pageButton.onClick.AddListener(TogglePage);
            }

            CollectPages();
            ApplyPage();
            SetSlidersToDefaults();
            Apply();
        }

        private void CollectPages()
        {
            pageCount = 0;
            if (vehiclePage != null) pages[pageCount++] = vehiclePage;
            if (damperPage != null) pages[pageCount++] = damperPage;
            if (cameraPage != null) pages[pageCount++] = cameraPage;
            if (tyrePage != null) pages[pageCount++] = tyrePage;
            if (vehicleBehaviour is RaycastVehicle car && car.driveSettings != null &&
                vehiclePage != null && fallGravitySlider != null && fallGravityValue != null)
            {
                DriveSettings settings = car.driveSettings;
                Transform aids = AddPage("Aids");
                AddAid(aids, "ABS", settings.abs, v => car.driveSettings.abs = v);
                AddAid(aids, "Traction", settings.tractionControl, v => car.driveSettings.tractionControl = v);
                AddAid(aids, "Steer assist", settings.steeringAssist, v => car.driveSettings.steeringAssist = v);
                AddAid(aids, "Drift assist", settings.driftAssist, v => car.driveSettings.driftAssist = v);
                Transform drive = AddPage("Drive");
                AddAid(drive, "Rear bias", settings.rearBias, v => car.driveSettings.rearBias = v);
                AddAid(drive, "Diff strength", settings.differentialStrength, v => car.driveSettings.differentialStrength = v);
                AddAid(drive, "AWD drift", settings.driftBias, v => car.driveSettings.driftBias = v);
                AddAid(drive, "Differential", (int)settings.differential,
                    v => car.driveSettings.differential = (DifferentialMode)(int)v, true);
                wheelsPage = AddPage("Wheels");
                BuildWheelTable();
            }
            if (pageCount == 0) pageCount = 1;
            pageIndex = 0;
        }

        private Transform AddPage(string title)
        {
            var page = new GameObject(title, typeof(RectTransform));
            var rect = (RectTransform)page.transform;
            rect.SetParent(vehiclePage.transform.parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            pages[pageCount++] = page;
            return rect;
        }

        // Reuse the existing SceneBuilderKit slider row so older spike scenes need no rebake.
        private void AddAid(Transform page, string title, float initial, System.Action<float> apply, bool differential = false)
        {
            int index = page.childCount;
            var row = Instantiate((RectTransform)fallGravitySlider.transform.parent, page, false);
            row.name = title;
            row.anchoredPosition += Vector2.down * (index * 58f);
            var labels = row.GetComponentsInChildren<Text>(true);
            labels[0].text = title;
            var slider = row.GetComponentInChildren<Slider>(true);
            slider.minValue = 0f;
            slider.maxValue = differential ? 2f : 1f;
            slider.wholeNumbers = differential;
            string Label(float value) => differential
                ? (value == 0f ? "Open" : value == 1f ? "Brake" : "LSD")
                : value.ToString("0.00");
            slider.SetValueWithoutNotify(initial);
            labels[1].text = Label(slider.value);
            slider.onValueChanged.AddListener(value =>
            {
                apply(value);
                labels[1].text = Label(value);
            });
            resetAids += () => slider.value = initial;
        }

        private void BuildWheelTable()
        {
            string[] headers = { "Gear", "Travel mm", "Slip %", "Nm", "Steer deg" };
            string[] corners = { "FL", "FR", "RL", "RR" };
            wheelCells = new Text[5, 5];
            for (int row = 0; row < 5; row++)
            for (int col = 0; col < 5; col++)
            {
                Text cell = Instantiate(fallGravityValue, wheelsPage, false);
                RectTransform rect = cell.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(8f + col * 125f, -8f - row * 48f);
                rect.sizeDelta = new Vector2(125f, 44f);
                cell.fontSize = 23;
                cell.alignment = TextAnchor.MiddleCenter;
                cell.text = row == 0 ? headers[col] : col == 0 ? corners[row - 1] : "";
                wheelCells[row, col] = cell;
            }
        }

        private void LateUpdate() => RefreshTelemetry();

        public void RefreshTelemetry()
        {
            if (wheelsPage == null || !wheelsPage.gameObject.activeInHierarchy ||
                !(vehicleBehaviour is RaycastVehicle car)) return;

            wheelCells[0, 0].text = (uint)car.Gear < Gears.Length ? Gears[car.Gear] : "Gear ?";
            for (int i = 0; i < 4; i++)
            {
                wheelCells[i + 1, 1].text = Readout.Format(car.WheelTravel(i) * 1000f);
                wheelCells[i + 1, 2].text = Readout.Format(car.WheelSlip(i) * 100f);
                wheelCells[i + 1, 3].text = Readout.Format(car.WheelTorque(i));
                wheelCells[i + 1, 4].text = Readout.Format(car.WheelSteer(i));
            }
        }

        // uGUI Text requires strings. Warm once when telemetry opens, then reuse whole
        // numbers up to 999 and round larger readings to the nearest ten.
        private static class Readout
        {
            private const int Offset = 1900;
            private static readonly string[] Values = new string[Offset * 2 + 1];

            static Readout()
            {
                for (int i = -Offset; i <= Offset; i++)
                {
                    int value = Mathf.Abs(i) < 1000 ? i : (Mathf.Abs(i) - 900) * 10 * (i < 0 ? -1 : 1);
                    Values[i + Offset] = value.ToString();
                }
            }

            public static string Format(float value)
            {
                if (float.IsNaN(value)) return "NaN";
                if (value > 10000f) return ">10000";
                if (value < -10000f) return "<-10000";
                int index = Mathf.Abs(value) < 1000f ? Mathf.RoundToInt(value)
                    : Mathf.RoundToInt(value / 10f) + (value < 0 ? -900 : 900);
                return Values[index + Offset];
            }
        }

        private void OnDestroy()
        {
            if (toggleButton != null)
            {
                Button toggle = toggleButton.GetComponent<Button>();
                if (toggle != null) toggle.onClick.RemoveListener(Toggle);
            }
            if (resetButton != null) resetButton.onClick.RemoveListener(ResetDefaults);
            if (pageButton != null) pageButton.onClick.RemoveListener(TogglePage);
            RemoveListener(fallGravitySlider);
            RemoveListener(riseGravitySlider);
            RemoveListener(airAssistSlider);
            RemoveListener(springSlider);
            RemoveListener(bumpDamperSlider);
            RemoveListener(reboundDamperSlider);
            RemoveListener(cameraDistanceSlider);
            RemoveListener(cameraHeightSlider);
            RemoveListener(cameraYawSmoothSlider);
            RemoveListener(cameraFovBoostSlider);
            RemoveListener(lateralRelaxationSlider);
            RemoveListener(longitudinalRelaxationSlider);
            if (relaxationToggle != null) relaxationToggle.onValueChanged.RemoveListener(OnToggleChanged);
        }

        private static void AddListener(Slider slider, UnityEngine.Events.UnityAction<float> action)
        {
            if (slider == null) return;
            slider.onValueChanged.RemoveListener(action);
            slider.onValueChanged.AddListener(action);
        }

        private static void RemoveListener(Slider slider)
        {
            if (slider != null) slider.onValueChanged.RemoveAllListeners();
        }

        private void Toggle()
        {
            if (panel == null) return;
            panel.SetActive(!panel.activeSelf);
            if (panel.activeSelf) RefreshLabels();
        }

        private void TogglePage()
        {
            pageIndex = (pageIndex + 1) % pageCount;
            ApplyPage();
        }

        private void ApplyPage()
        {
            for (int i = 0; i < pageCount; i++)
                if (pages[i] != null) pages[i].SetActive(i == pageIndex);
            if (pageLabel != null)
            {
                GameObject next = pages[(pageIndex + 1) % pageCount];
                pageLabel.text = PageName(next);
            }
        }

        private string PageName(GameObject page)
        {
            if (page == null) return "";
            if (page == vehiclePage) return "Vehicle";
            if (page == damperPage) return "Dampers";
            if (page == cameraPage) return "Camera";
            if (page == tyrePage) return "Tyres";
            return page.name;
        }

        private void OnSliderChanged(float _)
        {
            Apply();
            RefreshLabels();
        }

        private void OnToggleChanged(bool _)
        {
            Apply();
            RefreshLabels();
        }

        private void ResetDefaults()
        {
            resetAids?.Invoke();
            SetSlidersToDefaults();
            Apply();
            RefreshLabels();
        }

        private void SetSlidersToDefaults()
        {
            SetSlider(fallGravitySlider, defaultFallGravity);
            SetSlider(riseGravitySlider, defaultRiseGravity);
            SetSlider(airAssistSlider, defaultAirAssist);
            SetSlider(springSlider, defaultSpring);
            SetSlider(bumpDamperSlider, defaultBumpDamper);
            SetSlider(reboundDamperSlider, defaultReboundDamper);
            SetSlider(cameraDistanceSlider, defaultCameraDistance);
            SetSlider(cameraHeightSlider, defaultCameraHeight);
            SetSlider(cameraYawSmoothSlider, defaultCameraYawSmoothTime);
            SetSlider(cameraFovBoostSlider, defaultCameraFovBoost);
            if (relaxationToggle != null) relaxationToggle.SetIsOnWithoutNotify(defaultUseTyreRelaxation);
            SetSlider(lateralRelaxationSlider, defaultLateralRelaxation);
            SetSlider(longitudinalRelaxationSlider, defaultLongitudinalRelaxation);
        }

        private static void SetSlider(Slider slider, float value)
        {
            if (slider == null) return;
            slider.SetValueWithoutNotify(value);
        }

        private void CaptureDefaults()
        {
            if (vehicleBehaviour is RaycastVehicle raycast)
            {
                defaultFallGravity = raycast.airFallGravityMultiplier;
                defaultRiseGravity = raycast.airRiseGravityMultiplier;
                defaultAirAssist = raycast.airUprightStrength;
                defaultSpring = raycast.springStiffness;
                defaultBumpDamper = raycast.bumpDamper;
                defaultReboundDamper = raycast.reboundDamper;
                defaultUseTyreRelaxation = raycast.useTyreRelaxation;
                defaultLateralRelaxation = raycast.lateralRelaxationLength;
                defaultLongitudinalRelaxation = raycast.longitudinalRelaxationLength;
            }
            else if (vehicleBehaviour is WheelColliderVehicle wheelVehicle)
            {
                defaultFallGravity = wheelVehicle.airFallGravityMultiplier;
                defaultRiseGravity = wheelVehicle.airRiseGravityMultiplier;
                defaultAirAssist = wheelVehicle.airUprightStrength;
                defaultBumpDamper = wheelVehicle.bumpDamper;
                defaultReboundDamper = wheelVehicle.reboundDamper;
                if (wheelVehicle.wheels != null && wheelVehicle.wheels.Length > 0 && wheelVehicle.wheels[0] != null)
                {
                    defaultSpring = wheelVehicle.wheels[0].suspensionSpring.spring;
                }
            }
            if (cameraRig != null)
            {
                defaultCameraDistance = cameraRig.distance;
                defaultCameraHeight = cameraRig.height;
                defaultCameraYawSmoothTime = cameraRig.yawSmoothTime;
                defaultCameraFovBoost = cameraRig.speedFovBoost;
            }
        }

        /// <summary>Widens the serialized slider ranges if a scene value falls outside them.</summary>
        private void FitSliderRanges()
        {
            Fit(fallGravitySlider, defaultFallGravity);
            Fit(riseGravitySlider, defaultRiseGravity);
            Fit(airAssistSlider, defaultAirAssist);
            Fit(springSlider, defaultSpring);
            Fit(bumpDamperSlider, defaultBumpDamper);
            Fit(reboundDamperSlider, defaultReboundDamper);
            Fit(cameraDistanceSlider, defaultCameraDistance);
            Fit(cameraHeightSlider, defaultCameraHeight);
            Fit(cameraYawSmoothSlider, defaultCameraYawSmoothTime);
            Fit(cameraFovBoostSlider, defaultCameraFovBoost);
            Fit(lateralRelaxationSlider, defaultLateralRelaxation);
            Fit(longitudinalRelaxationSlider, defaultLongitudinalRelaxation);
        }

        private static void Fit(Slider slider, float value)
        {
            if (slider == null) return;
            if (value < slider.minValue) slider.minValue = value;
            if (value > slider.maxValue) slider.maxValue = value;
        }

        /// <summary>Pushes the slider values into the active vehicle (live, no rebuild).</summary>
        public void Apply()
        {
            float fall = fallGravitySlider != null ? fallGravitySlider.value : defaultFallGravity;
            float rise = riseGravitySlider != null ? riseGravitySlider.value : defaultRiseGravity;
            float air = airAssistSlider != null ? airAssistSlider.value : defaultAirAssist;
            float spring = springSlider != null ? springSlider.value : defaultSpring;
            float bump = bumpDamperSlider != null ? bumpDamperSlider.value : defaultBumpDamper;
            float rebound = reboundDamperSlider != null ? reboundDamperSlider.value : defaultReboundDamper;

            if (vehicleBehaviour is RaycastVehicle raycast)
            {
                raycast.airFallGravityMultiplier = fall;
                raycast.airRiseGravityMultiplier = rise;
                raycast.airUprightStrength = air;
                raycast.springStiffness = spring;
                raycast.bumpDamper = bump;
                raycast.reboundDamper = rebound;
                raycast.useTyreRelaxation = relaxationToggle != null ? relaxationToggle.isOn : defaultUseTyreRelaxation;
                raycast.lateralRelaxationLength = lateralRelaxationSlider != null
                    ? lateralRelaxationSlider.value : defaultLateralRelaxation;
                raycast.longitudinalRelaxationLength = longitudinalRelaxationSlider != null
                    ? longitudinalRelaxationSlider.value : defaultLongitudinalRelaxation;
            }
            else if (vehicleBehaviour is WheelColliderVehicle wheelVehicle)
            {
                wheelVehicle.airFallGravityMultiplier = fall;
                wheelVehicle.airRiseGravityMultiplier = rise;
                wheelVehicle.airUprightStrength = air;
                wheelVehicle.bumpDamper = bump;
                wheelVehicle.reboundDamper = rebound;
                // WheelCollider has a single symmetric damper: it carries the rebound value and the
                // script adds the bump-only difference (bumpDamper - reboundDamper) on compression,
                // mirroring the raycast vehicle's asymmetric damping.
                if (wheelVehicle.wheels != null)
                {
                    for (int i = 0; i < wheelVehicle.wheels.Length; i++)
                    {
                        WheelCollider wheel = wheelVehicle.wheels[i];
                        if (wheel == null) continue;
                        JointSpring joint = wheel.suspensionSpring;
                        joint.spring = spring;
                        joint.damper = rebound;
                        wheel.suspensionSpring = joint;
                    }
                }
            }

            if (cameraRig != null)
            {
                cameraRig.distance = cameraDistanceSlider != null ? cameraDistanceSlider.value : defaultCameraDistance;
                cameraRig.height = cameraHeightSlider != null ? cameraHeightSlider.value : defaultCameraHeight;
                cameraRig.yawSmoothTime = cameraYawSmoothSlider != null ? cameraYawSmoothSlider.value : defaultCameraYawSmoothTime;
                cameraRig.speedFovBoost = cameraFovBoostSlider != null ? cameraFovBoostSlider.value : defaultCameraFovBoost;
            }
        }

        private void RefreshLabels()
        {
            SetLabel(fallGravityValue, fallGravitySlider != null ? fallGravitySlider.value.ToString("0.00") + "x" : "-");
            SetLabel(riseGravityValue, riseGravitySlider != null ? riseGravitySlider.value.ToString("0.00") + "x" : "-");
            SetLabel(airAssistValue, airAssistSlider != null ? airAssistSlider.value.ToString("0.0") : "-");
            SetLabel(springValue, springSlider != null ? (springSlider.value / 1000f).ToString("0.0") + "k" : "-");
            SetLabel(bumpDamperValue, bumpDamperSlider != null ? bumpDamperSlider.value.ToString("0") : "-");
            SetLabel(reboundDamperValue, reboundDamperSlider != null ? reboundDamperSlider.value.ToString("0") : "-");
            SetLabel(cameraDistanceValue, cameraDistanceSlider != null ? cameraDistanceSlider.value.ToString("0.0") + " m" : "-");
            SetLabel(cameraHeightValue, cameraHeightSlider != null ? cameraHeightSlider.value.ToString("0.0") + " m" : "-");
            SetLabel(cameraYawSmoothValue, cameraYawSmoothSlider != null ? cameraYawSmoothSlider.value.ToString("0.00") + " s" : "-");
            SetLabel(cameraFovBoostValue, cameraFovBoostSlider != null ? "+" + cameraFovBoostSlider.value.ToString("0.0") + " deg" : "-");
            SetLabel(lateralRelaxationValue, lateralRelaxationSlider != null
                ? lateralRelaxationSlider.value.ToString("0.00") + " m" : "-");
            SetLabel(longitudinalRelaxationValue, longitudinalRelaxationSlider != null
                ? longitudinalRelaxationSlider.value.ToString("0.00") + " m" : "-");
        }

        private static void SetLabel(Text label, string text)
        {
            if (label != null) label.text = text;
        }
    }
}
#endif
