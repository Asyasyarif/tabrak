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

        internal static void CreateTouchCanvas(TouchInputDriver driver, bool includeSwitch = false, string otherSceneName = null)
        {
            var canvasGo = new GameObject("TouchCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var bottomLeft = new Vector2(0f, 0f);
            var bottomRight = new Vector2(1f, 0f);
            CreateButton(canvasGo.transform, "SteerLeft", TouchControl.SteerLeft, driver, bottomLeft, bottomLeft, new Vector2(40f, 40f), new Vector2(200f, 200f), new Color(0.2f, 0.45f, 0.9f, 0.35f));
            CreateButton(canvasGo.transform, "SteerRight", TouchControl.SteerRight, driver, bottomLeft, bottomLeft, new Vector2(260f, 40f), new Vector2(200f, 200f), new Color(0.2f, 0.45f, 0.9f, 0.35f));
            CreateButton(canvasGo.transform, "Recover", TouchControl.Recover, driver, bottomRight, bottomRight, new Vector2(-520f, 40f), new Vector2(160f, 200f), new Color(0.5f, 0.5f, 0.5f, 0.35f));
            CreateButton(canvasGo.transform, "Fire", TouchControl.Fire, driver, bottomRight, bottomRight, new Vector2(-280f, 40f), new Vector2(200f, 200f), new Color(0.9f, 0.25f, 0.2f, 0.35f));
            CreateButton(canvasGo.transform, "Special", TouchControl.Special, driver, bottomRight, bottomRight, new Vector2(-280f, 260f), new Vector2(200f, 200f), new Color(0.6f, 0.3f, 0.9f, 0.35f));
            CreateButton(canvasGo.transform, "Accelerate", TouchControl.Accelerate, driver, bottomRight, bottomRight, new Vector2(-40f, 40f), new Vector2(200f, 200f), new Color(0.2f, 0.7f, 0.3f, 0.35f));
            CreateButton(canvasGo.transform, "Brake", TouchControl.Brake, driver, bottomRight, bottomRight, new Vector2(-40f, 260f), new Vector2(200f, 200f), new Color(0.9f, 0.55f, 0.15f, 0.35f));

            if (includeSwitch)
            {
                CreateSwitchButton(canvasGo.transform, otherSceneName);
            }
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
