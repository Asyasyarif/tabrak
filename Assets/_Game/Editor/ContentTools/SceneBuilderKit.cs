using System.IO;
using RoadCombat.Gameplay.Input;
using RoadCombat.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RoadCombat.Editor
{
    /// <summary>Shared helpers for the dev/spike scene builders (materials, primitives, touch UI, camera, HUD).</summary>
    internal static class SceneBuilderKit
    {
        internal const string MaterialDir = "Assets/_Game/Art/Materials";

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            var name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                Directory.CreateDirectory(parent);
                AssetDatabase.Refresh();
            }
            AssetDatabase.CreateFolder(parent, name);
        }

        internal static Material CreateOrUpdateMaterial(string name, Color color)
        {
            var path = MaterialDir + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    throw new System.InvalidOperationException("URP Lit shader not found.");
                }
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static void CreateCube(string name, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.position = position;
            cube.transform.rotation = rotation;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;
        }

        internal static GameObject CreateVisualCube(Transform parent, string name, Vector3 localPosition, Vector3 scale, Quaternion localRotation, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            var collider = cube.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPosition;
            cube.transform.localRotation = localRotation;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            return cube;
        }

        internal static GameObject CreateVisualCylinder(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material)
        {
            var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = name;
            var collider = cylinder.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            cylinder.transform.SetParent(parent, false);
            cylinder.transform.localPosition = localPosition;
            cylinder.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            cylinder.transform.localScale = scale;
            cylinder.GetComponent<Renderer>().sharedMaterial = material;
            return cylinder;
        }

        internal static TouchInputDriver CreateInputDriver()
        {
            var go = new GameObject("TouchInput");
            var driver = go.AddComponent<TouchInputDriver>();
            driver.autoAccelerate = false;
            return driver;
        }

        internal static void CreateTouchCanvas(TouchInputDriver driver, CameraRig cameraRig, MonoBehaviour vehicleBehaviour, bool includeSwitch = false, string otherSceneName = null)
        {
            var canvasGo = new GameObject("TouchCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // First sibling = bottom of the raycast order, so controls are always hit first.
            CreateLookZone(canvasGo.transform, cameraRig);

            var bottomLeft = new Vector2(0f, 0f);
            var bottomRight = new Vector2(1f, 0f);
            CreateSteerStick(canvasGo.transform, driver);
            CreateButton(canvasGo.transform, "Recover", TouchControl.Recover, driver, bottomRight, bottomRight, new Vector2(-520f, 40f), new Vector2(160f, 200f), new Color(0.5f, 0.5f, 0.5f, 0.35f));
            if (vehicleBehaviour is RoadCombat.Vehicles.RaycastVehicle motor)
                canvasGo.transform.Find("Recover").GetComponent<TouchControlButton>().recoveryVehicle = motor;
            CreateButton(canvasGo.transform, "Fire", TouchControl.Fire, driver, bottomRight, bottomRight, new Vector2(-280f, 40f), new Vector2(200f, 200f), new Color(0.9f, 0.25f, 0.2f, 0.35f));
            CreateButton(canvasGo.transform, "Special", TouchControl.Special, driver, bottomRight, bottomRight, new Vector2(-280f, 260f), new Vector2(200f, 200f), new Color(0.6f, 0.3f, 0.9f, 0.35f));
            CreateButton(canvasGo.transform, "Accelerate", TouchControl.Accelerate, driver, bottomRight, bottomRight, new Vector2(-40f, 40f), new Vector2(200f, 200f), new Color(0.2f, 0.7f, 0.3f, 0.35f));
            CreateButton(canvasGo.transform, "Brake", TouchControl.Brake, driver, bottomRight, bottomRight, new Vector2(-40f, 260f), new Vector2(200f, 200f), new Color(0.9f, 0.55f, 0.15f, 0.35f));

            if (includeSwitch)
            {
                CreateSwitchButton(canvasGo.transform, otherSceneName);
            }

            CreateResetCameraButton(canvasGo.transform, cameraRig);
            CreateTuningPanel(canvasGo.transform, vehicleBehaviour, cameraRig);
        }

        /// <summary>
        /// Dev-only on-device tuning overlay (owner round 7, plan §8.7): a "Tune" toggle at the top
        /// and a slider panel below the scene-switch button. Both toggle and panel are created
        /// inactive; <see cref="VehicleTuningPanel.Initialize"/> (compiled only in development builds and
        /// the editor, see the #if in VehicleTuningPanel.cs) activates the toggle. In a release
        /// player the script is stripped and the inactive objects render nothing and block no touch.
        /// </summary>
        internal static VehicleTuningPanel CreateTuningPanel(Transform canvas, MonoBehaviour vehicleBehaviour, CameraRig cameraRig)
        {
            var rootGo = new GameObject("TuningPanelRoot", typeof(RectTransform));
            rootGo.transform.SetParent(canvas, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            var tuning = rootGo.AddComponent<VehicleTuningPanel>();
            tuning.vehicleBehaviour = vehicleBehaviour;
            tuning.cameraRig = cameraRig;

            // Toggle: top area, between Reset Cam (top-centre) and SwitchScene (top-right).
            var toggleGo = new GameObject("TuneToggle", typeof(RectTransform));
            toggleGo.transform.SetParent(rootGo.transform, false);
            var toggleRt = (RectTransform)toggleGo.transform;
            var topCentre = new Vector2(0.5f, 1f);
            toggleRt.anchorMin = topCentre;
            toggleRt.anchorMax = topCentre;
            toggleRt.pivot = topCentre;
            toggleRt.anchoredPosition = new Vector2(210f, -40f);
            toggleRt.sizeDelta = new Vector2(170f, 110f);
            var toggleImage = toggleGo.AddComponent<Image>();
            toggleImage.color = new Color(0.1f, 0.38f, 0.5f, 0.75f);
            toggleImage.raycastTarget = true;
            var toggleButton = toggleGo.AddComponent<Button>();
            toggleButton.targetGraphic = toggleImage;
            CreateCenteredLabel(toggleGo.transform, "Tune", 32);

            // Panel under SwitchScene on the right. Height 340 (was 440): on the landscape iPhone
            // 14 Pro canvas (2556x1179 with CanvasScaler match 0.5 -> 2120x978 reference units) a
            // 440-tall panel reaches down to y 368 and overlaps the Special button (top y 460);
            // 340 leaves an 8-unit gap above Special and clears the Brake button on 16:9 too.
            var panelGo = new GameObject("TuningPanel", typeof(RectTransform));
            panelGo.transform.SetParent(rootGo.transform, false);
            var panelRt = (RectTransform)panelGo.transform;
            var topRight = new Vector2(1f, 1f);
            panelRt.anchorMin = topRight;
            panelRt.anchorMax = topRight;
            panelRt.pivot = topRight;
            panelRt.anchoredPosition = new Vector2(-40f, -170f);
            panelRt.sizeDelta = new Vector2(640f, 340f);
            var panelImage = panelGo.AddComponent<Image>();
            panelImage.color = new Color(0.08f, 0.08f, 0.1f, 0.85f);
            panelImage.raycastTarget = true; // while open it blocks the look zone underneath

            // Four pages share the 640x340 panel (max 4 rows each, all clear of the bottom buttons):
            // 0 vehicle air/spring sliders, 1 bump/rebound dampers, 2 camera sliders (r11-A, intact),
            // 3 round 12 tyre relaxation toggle + lateral/longitudinal lengths.
            var vehiclePageGo = new GameObject("VehiclePage", typeof(RectTransform));
            vehiclePageGo.transform.SetParent(panelGo.transform, false);
            var vehiclePageRt = (RectTransform)vehiclePageGo.transform;
            vehiclePageRt.anchorMin = Vector2.zero;
            vehiclePageRt.anchorMax = Vector2.one;
            vehiclePageRt.offsetMin = Vector2.zero;
            vehiclePageRt.offsetMax = Vector2.zero;
            tuning.vehiclePage = vehiclePageGo;

            tuning.fallGravitySlider = CreateSliderRow(vehiclePageGo.transform, 0, "Fall gravity", 1f, 2.5f, out tuning.fallGravityValue);
            tuning.riseGravitySlider = CreateSliderRow(vehiclePageGo.transform, 1, "Rise gravity", 0.8f, 2f, out tuning.riseGravityValue);
            tuning.airAssistSlider = CreateSliderRow(vehiclePageGo.transform, 2, "Air assist", 0f, 12f, out tuning.airAssistValue);
            tuning.springSlider = CreateSliderRow(vehiclePageGo.transform, 3, "Spring kN/m", 8000f, 60000f, out tuning.springValue);

            var damperPageGo = new GameObject("DamperPage", typeof(RectTransform));
            damperPageGo.transform.SetParent(panelGo.transform, false);
            var damperPageRt = (RectTransform)damperPageGo.transform;
            damperPageRt.anchorMin = Vector2.zero;
            damperPageRt.anchorMax = Vector2.one;
            damperPageRt.offsetMin = Vector2.zero;
            damperPageRt.offsetMax = Vector2.zero;
            tuning.damperPage = damperPageGo;

            tuning.bumpDamperSlider = CreateSliderRow(damperPageGo.transform, 0, "Bump damper", 500f, 12000f, out tuning.bumpDamperValue);
            tuning.reboundDamperSlider = CreateSliderRow(damperPageGo.transform, 1, "Rebound damper", 500f, 12000f, out tuning.reboundDamperValue);

            var cameraPageGo = new GameObject("CameraPage", typeof(RectTransform));
            cameraPageGo.transform.SetParent(panelGo.transform, false);
            var cameraPageRt = (RectTransform)cameraPageGo.transform;
            cameraPageRt.anchorMin = Vector2.zero;
            cameraPageRt.anchorMax = Vector2.one;
            cameraPageRt.offsetMin = Vector2.zero;
            cameraPageRt.offsetMax = Vector2.zero;
            tuning.cameraPage = cameraPageGo;

            tuning.cameraDistanceSlider = CreateSliderRow(cameraPageGo.transform, 0, "Distance", 3f, 10f, out tuning.cameraDistanceValue);
            tuning.cameraHeightSlider = CreateSliderRow(cameraPageGo.transform, 1, "Height", 1f, 5f, out tuning.cameraHeightValue);
            tuning.cameraYawSmoothSlider = CreateSliderRow(cameraPageGo.transform, 2, "Yaw smooth", 0.1f, 1f, out tuning.cameraYawSmoothValue);
            tuning.cameraFovBoostSlider = CreateSliderRow(cameraPageGo.transform, 3, "FOV boost", 0f, 12f, out tuning.cameraFovBoostValue);

            var tyrePageGo = new GameObject("TyrePage", typeof(RectTransform));
            tyrePageGo.transform.SetParent(panelGo.transform, false);
            var tyrePageRt = (RectTransform)tyrePageGo.transform;
            tyrePageRt.anchorMin = Vector2.zero;
            tyrePageRt.anchorMax = Vector2.one;
            tyrePageRt.offsetMin = Vector2.zero;
            tyrePageRt.offsetMax = Vector2.zero;
            tuning.tyrePage = tyrePageGo;

            tuning.relaxationToggle = CreateToggleRow(tyrePageGo.transform, 0, "Tyre relax");
            tuning.lateralRelaxationSlider = CreateSliderRow(tyrePageGo.transform, 1, "Lat relax", 0.05f, 1.5f, out tuning.lateralRelaxationValue);
            tuning.longitudinalRelaxationSlider = CreateSliderRow(tyrePageGo.transform, 2, "Long relax", 0.01f, 0.5f, out tuning.longitudinalRelaxationValue);

            var resetGo = new GameObject("ResetDefaults", typeof(RectTransform));
            resetGo.transform.SetParent(panelGo.transform, false);
            var resetRt = (RectTransform)resetGo.transform;
            var bottomCentre = new Vector2(0.5f, 0f);
            resetRt.anchorMin = bottomCentre;
            resetRt.anchorMax = bottomCentre;
            resetRt.pivot = bottomCentre;
            resetRt.anchoredPosition = new Vector2(0f, 12f);
            resetRt.sizeDelta = new Vector2(260f, 60f);
            var resetImage = resetGo.AddComponent<Image>();
            resetImage.color = new Color(0.35f, 0.18f, 0.18f, 0.9f);
            resetImage.raycastTarget = true;
            var resetButton = resetGo.AddComponent<Button>();
            resetButton.targetGraphic = resetImage;
            CreateCenteredLabel(resetGo.transform, "Reset defaults", 26);
            tuning.resetButton = resetButton;

            // Page switch at the bottom-right of the panel (fits beside the centred Reset button).
            var pageGo = new GameObject("PageButton", typeof(RectTransform));
            pageGo.transform.SetParent(panelGo.transform, false);
            var pageRt = (RectTransform)pageGo.transform;
            var bottomRightCorner = new Vector2(1f, 0f);
            pageRt.anchorMin = bottomRightCorner;
            pageRt.anchorMax = bottomRightCorner;
            pageRt.pivot = bottomRightCorner;
            pageRt.anchoredPosition = new Vector2(-16f, 12f);
            pageRt.sizeDelta = new Vector2(150f, 60f);
            var pageImage = pageGo.AddComponent<Image>();
            pageImage.color = new Color(0.16f, 0.3f, 0.4f, 0.9f);
            pageImage.raycastTarget = true;
            var pageButton = pageGo.AddComponent<Button>();
            pageButton.targetGraphic = pageImage;
            tuning.pageLabel = CreateCenteredLabel(pageGo.transform, "Camera", 26);
            tuning.pageButton = pageButton;

            tuning.toggleButton = toggleGo;
            tuning.panel = panelGo;
            damperPageGo.SetActive(false);
            cameraPageGo.SetActive(false);
            tyrePageGo.SetActive(false);
            toggleGo.SetActive(false);
            panelGo.SetActive(false);
            return tuning;
        }

        private static Toggle CreateToggleRow(Transform parent, int index, string label)
        {
            var rowGo = new GameObject("Row_" + index, typeof(RectTransform));
            rowGo.transform.SetParent(parent, false);
            var rowRt = (RectTransform)rowGo.transform;
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(0f, 1f);
            rowRt.pivot = new Vector2(0f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, -8f - index * 58f);
            rowRt.sizeDelta = new Vector2(640f, 52f);

            CreateRowLabel(rowGo.transform, label, 18f, 240f, TextAnchor.MiddleLeft);

            var toggleGo = new GameObject("Toggle", typeof(RectTransform));
            toggleGo.transform.SetParent(rowGo.transform, false);
            var toggleRt = (RectTransform)toggleGo.transform;
            toggleRt.anchorMin = new Vector2(0f, 0.5f);
            toggleRt.anchorMax = new Vector2(0f, 0.5f);
            toggleRt.pivot = new Vector2(0f, 0.5f);
            toggleRt.anchoredPosition = new Vector2(280f, 0f);
            toggleRt.sizeDelta = new Vector2(64f, 36f);
            var background = toggleGo.AddComponent<Image>();
            background.color = new Color(0.28f, 0.28f, 0.32f, 0.95f);
            background.raycastTarget = true;

            var checkGo = new GameObject("Checkmark", typeof(RectTransform));
            checkGo.transform.SetParent(toggleGo.transform, false);
            var checkRt = (RectTransform)checkGo.transform;
            checkRt.anchorMin = new Vector2(0.5f, 0.5f);
            checkRt.anchorMax = new Vector2(0.5f, 0.5f);
            checkRt.pivot = new Vector2(0.5f, 0.5f);
            checkRt.anchoredPosition = Vector2.zero;
            checkRt.sizeDelta = new Vector2(40f, 24f);
            var check = checkGo.AddComponent<Image>();
            check.color = new Color(0.25f, 0.75f, 0.85f, 0.95f);
            check.raycastTarget = false;

            var toggle = toggleGo.AddComponent<Toggle>();
            toggle.targetGraphic = background;
            toggle.graphic = check;
            toggle.isOn = true;
            return toggle;
        }

        private static Text CreateCenteredLabel(Transform parent, string label, int fontSize)
        {
            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(parent, false);
            var labelRt = (RectTransform)labelGo.transform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            var text = labelGo.AddComponent<Text>();
            text.font = GetBuiltinFont();
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = label;
            return text;
        }

        private static Text CreateRowLabel(Transform parent, string name, float x, float width, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(width, 44f);
            var text = go.AddComponent<Text>();
            text.font = GetBuiltinFont();
            text.fontSize = 26;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = name;
            return text;
        }

        private static Slider CreateSliderRow(Transform parent, int index, string label, float min, float max, out Text valueText)
        {
            var rowGo = new GameObject("Row_" + index, typeof(RectTransform));
            rowGo.transform.SetParent(parent, false);
            var rowRt = (RectTransform)rowGo.transform;
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(0f, 1f);
            rowRt.pivot = new Vector2(0f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, -8f - index * 58f);
            rowRt.sizeDelta = new Vector2(640f, 52f);

            CreateRowLabel(rowGo.transform, label, 18f, 168f, TextAnchor.MiddleLeft);
            valueText = CreateRowLabel(rowGo.transform, "-", 460f, 160f, TextAnchor.MiddleLeft);

            var sliderGo = new GameObject("Slider", typeof(RectTransform));
            sliderGo.transform.SetParent(rowGo.transform, false);
            var sliderRt = (RectTransform)sliderGo.transform;
            sliderRt.anchorMin = new Vector2(0f, 0.5f);
            sliderRt.anchorMax = new Vector2(0f, 0.5f);
            sliderRt.pivot = new Vector2(0f, 0.5f);
            sliderRt.anchoredPosition = new Vector2(186f, 0f);
            sliderRt.sizeDelta = new Vector2(262f, 30f);

            var backgroundGo = new GameObject("Background", typeof(RectTransform));
            backgroundGo.transform.SetParent(sliderGo.transform, false);
            var backgroundRt = (RectTransform)backgroundGo.transform;
            backgroundRt.anchorMin = new Vector2(0f, 0.5f);
            backgroundRt.anchorMax = new Vector2(1f, 0.5f);
            backgroundRt.pivot = new Vector2(0.5f, 0.5f);
            backgroundRt.anchoredPosition = Vector2.zero;
            backgroundRt.sizeDelta = new Vector2(0f, 12f);
            var backgroundImage = backgroundGo.AddComponent<Image>();
            backgroundImage.color = new Color(0.28f, 0.28f, 0.32f, 0.95f);
            backgroundImage.raycastTarget = false;

            var fillAreaGo = new GameObject("Fill Area", typeof(RectTransform));
            fillAreaGo.transform.SetParent(sliderGo.transform, false);
            var fillAreaRt = (RectTransform)fillAreaGo.transform;
            fillAreaRt.anchorMin = new Vector2(0f, 0.5f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.5f);
            fillAreaRt.pivot = new Vector2(0.5f, 0.5f);
            fillAreaRt.anchoredPosition = Vector2.zero;
            fillAreaRt.sizeDelta = new Vector2(-20f, 12f);

            var fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(fillAreaGo.transform, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(1f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImage = fillGo.AddComponent<Image>();
            fillImage.color = new Color(0.25f, 0.75f, 0.85f, 0.95f);
            fillImage.raycastTarget = false;

            var handleAreaGo = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaGo.transform.SetParent(sliderGo.transform, false);
            var handleAreaRt = (RectTransform)handleAreaGo.transform;
            handleAreaRt.anchorMin = new Vector2(0f, 0.5f);
            handleAreaRt.anchorMax = new Vector2(1f, 0.5f);
            handleAreaRt.pivot = new Vector2(0.5f, 0.5f);
            handleAreaRt.anchoredPosition = Vector2.zero;
            handleAreaRt.sizeDelta = new Vector2(-20f, 30f);

            var handleGo = new GameObject("Handle", typeof(RectTransform));
            handleGo.transform.SetParent(handleAreaGo.transform, false);
            var handleRt = (RectTransform)handleGo.transform;
            handleRt.anchorMin = new Vector2(0f, 0f);
            handleRt.anchorMax = new Vector2(1f, 1f);
            handleRt.offsetMin = Vector2.zero;
            handleRt.offsetMax = Vector2.zero;
            handleRt.sizeDelta = new Vector2(34f, 0f);
            var handleImage = handleGo.AddComponent<Image>();
            handleImage.color = new Color(0.95f, 0.95f, 0.95f, 0.95f);
            handleImage.raycastTarget = true;

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = false;
            slider.value = min;
            return slider;
        }

        /// <summary>
        /// Full-screen transparent free-look zone behind every control. Only pointers that START on
        /// empty screen reach it; controls above it receive their own touches first.
        /// </summary>
        internal static TouchLookZone CreateLookZone(Transform canvas, CameraRig cameraRig)
        {
            var go = new GameObject("TouchLookZone", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f); // invisible but still a raycast target
            image.raycastTarget = true;
            var zone = go.AddComponent<TouchLookZone>();
            zone.cameraRig = cameraRig;
            return zone;
        }

        /// <summary>Reset button for the free-look camera, top-centre between HUD and scene switch.</summary>
        internal static void CreateResetCameraButton(Transform canvas, CameraRig cameraRig)
        {
            var go = new GameObject("ResetCamera", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform;
            var anchor = new Vector2(0.5f, 1f);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = new Vector2(0f, -40f);
            rt.sizeDelta = new Vector2(220f, 110f); // >= 48 dp equivalent after CanvasScaler

            var image = go.AddComponent<Image>();
            image.color = new Color(0.15f, 0.15f, 0.15f, 0.65f);
            image.raycastTarget = true;

            var button = go.AddComponent<ResetCameraButton>();
            button.cameraRig = cameraRig;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var labelRt = (RectTransform)labelGo.transform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            var text = labelGo.AddComponent<Text>();
            text.font = GetBuiltinFont();
            text.fontSize = 32;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = "Reset Cam";
        }

        /// <summary>
        /// Floating analog steer stick in the bottom-left zone (replaces the SteerLeft/SteerRight
        /// hold-buttons). Ring and knob sprites are generated at runtime by <see cref="TouchSteerStick"/>.
        /// </summary>
        internal static TouchSteerStick CreateSteerStick(Transform canvas, TouchInputDriver driver)
        {
            var zeroAnchor = Vector2.zero;

            var zoneGo = new GameObject("SteerStickZone", typeof(RectTransform));
            zoneGo.transform.SetParent(canvas, false);
            var zoneRt = (RectTransform)zoneGo.transform;
            zoneRt.anchorMin = zeroAnchor;
            zoneRt.anchorMax = zeroAnchor;
            zoneRt.pivot = zeroAnchor;
            zoneRt.anchoredPosition = Vector2.zero;
            zoneRt.sizeDelta = new Vector2(760f, 620f);
            var zoneImage = zoneGo.AddComponent<Image>();
            zoneImage.color = new Color(0f, 0f, 0f, 0f); // invisible but still a raycast target
            zoneImage.raycastTarget = true;

            var baseGo = new GameObject("StickBase", typeof(RectTransform));
            baseGo.transform.SetParent(zoneGo.transform, false);
            var baseRt = (RectTransform)baseGo.transform;
            baseRt.anchorMin = zeroAnchor;
            baseRt.anchorMax = zeroAnchor;
            baseRt.pivot = new Vector2(0.5f, 0.5f);
            baseRt.sizeDelta = new Vector2(320f, 320f);
            baseRt.anchoredPosition = new Vector2(230f, 210f);
            var baseImage = baseGo.AddComponent<Image>();
            baseImage.raycastTarget = false;

            var knobGo = new GameObject("StickKnob", typeof(RectTransform));
            knobGo.transform.SetParent(baseGo.transform, false);
            var knobRt = (RectTransform)knobGo.transform;
            knobRt.anchorMin = new Vector2(0.5f, 0.5f);
            knobRt.anchorMax = new Vector2(0.5f, 0.5f);
            knobRt.pivot = new Vector2(0.5f, 0.5f);
            knobRt.sizeDelta = new Vector2(190f, 190f);
            knobRt.anchoredPosition = Vector2.zero;
            var knobImage = knobGo.AddComponent<Image>();
            knobImage.raycastTarget = false;

            var stick = zoneGo.AddComponent<TouchSteerStick>();
            stick.driver = driver;
            stick.stickBase = baseRt;
            stick.knob = knobRt;
            stick.baseImage = baseImage;
            stick.knobImage = knobImage;
            stick.radius = RoadCombat.Gameplay.Input.SteerStickMath.DefaultRadius;
            stick.deadzone = RoadCombat.Gameplay.Input.SteerStickMath.DefaultSteerDeadzone;
            stick.throttleDeadzone = RoadCombat.Gameplay.Input.SteerStickMath.DefaultThrottleDeadzone;
            stick.brakeDeadzone = RoadCombat.Gameplay.Input.SteerStickMath.DefaultBrakeDeadzone;
            stick.responseExponent = RoadCombat.Gameplay.Input.SteerStickMath.DefaultResponseExponent;
            return stick;
        }

        internal static void CreateSwitchButton(Transform canvas, string otherSceneName)
        {
            var go = new GameObject("SwitchScene", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform;
            var anchor = new Vector2(1f, 1f);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = new Vector2(-40f, -40f);
            rt.sizeDelta = new Vector2(360f, 110f);

            var image = go.AddComponent<Image>();
            image.color = new Color(0.15f, 0.15f, 0.15f, 0.65f);
            image.raycastTarget = true;

            var switchButton = go.AddComponent<SceneSwitchButton>();
            switchButton.otherSceneName = otherSceneName;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var labelRt = (RectTransform)labelGo.transform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            var text = labelGo.AddComponent<Text>();
            text.font = GetBuiltinFont();
            text.fontSize = 32;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = "Switch: " + otherSceneName;
        }

        internal static void CreateButton(
            Transform canvas, string name, TouchControl control, TouchInputDriver driver,
            Vector2 anchor, Vector2 pivot, Vector2 anchoredPosition, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;

            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;

            var button = go.AddComponent<TouchControlButton>();
            button.driver = driver;
            button.control = control;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var labelRt = (RectTransform)labelGo.transform;
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;

            var text = labelGo.AddComponent<Text>();
            text.font = GetBuiltinFont();
            text.fontSize = Mathf.Max(20, Mathf.RoundToInt(size.y * 0.17f));
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = name;
        }

        private static Font GetBuiltinFont()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font != null ? font : Font.CreateDynamicFontFromOSFont("Arial", 24);
        }

        internal static void CreateEventSystem()
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        internal static CameraRig CreateCameraRig(
            Transform target, Vector3 position, float distance, float height, float lookHeight, float lookAhead,
            float collisionRadius, float minDistance)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 700f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = position;
            var rig = camGo.AddComponent<CameraRig>();
            rig.target = target;
            rig.distance = distance;
            rig.height = height;
            rig.lookHeight = lookHeight;
            rig.lookAhead = lookAhead;
            rig.collisionRadius = collisionRadius;
            rig.minDistance = minDistance;
            rig.SnapToTarget();
            return rig;
        }

        internal static DebugHud CreateHud(TouchInputDriver driver, GrayboxTargetMover mover, MonoBehaviour vehicleBehaviour)
        {
            var hudGo = new GameObject("DebugHud");
            var hud = hudGo.AddComponent<DebugHud>();
            hud.driver = driver;
            hud.mover = mover;
            hud.vehicleBehaviour = vehicleBehaviour;
            return hud;
        }
    }
}
