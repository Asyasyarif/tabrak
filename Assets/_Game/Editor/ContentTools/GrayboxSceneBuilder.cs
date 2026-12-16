using System.IO;
using RoadCombat.Gameplay.Input;
using RoadCombat.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RoadCombat.Editor
{
    /// <summary>
    /// Idempotent builder for the M1.02/M1.03 dev graybox arena: ground, perimeter, obstacles, ramps,
    /// placeholder target with touch input + debug HUD, uGUI two-thumb buttons and the chase camera.
    /// Run headless with -executeMethod RoadCombat.Editor.GrayboxSceneBuilder.Build.
    /// </summary>
    public static class GrayboxSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Dev/Graybox.unity";
        private const string MaterialDir = "Assets/_Game/Art/Materials";

        public static void Build()
        {
            EnsureFolder("Assets/Scenes/Dev");
            EnsureFolder("Assets/_Game/Art/Materials");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var groundMat = CreateOrUpdateMaterial("GrayGround", new Color(0.42f, 0.40f, 0.36f, 1f));
            var obstacleMat = CreateOrUpdateMaterial("GrayObstacle", new Color(0.30f, 0.33f, 0.38f, 1f));
            var rampMat = CreateOrUpdateMaterial("GrayRamp", new Color(0.50f, 0.46f, 0.34f, 1f));
            var playerMat = CreateOrUpdateMaterial("GrayPlayer", new Color(0.15f, 0.55f, 0.95f, 1f));

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // 300 x 300 m graybox floor (plan prototype arena 250-350 m).
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(30f, 1f, 30f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            // Perimeter walls.
            CreateCube("Wall_N", new Vector3(0f, 4f, 150f), new Vector3(300f, 8f, 2f), Quaternion.identity, obstacleMat);
            CreateCube("Wall_S", new Vector3(0f, 4f, -150f), new Vector3(300f, 8f, 2f), Quaternion.identity, obstacleMat);
            CreateCube("Wall_E", new Vector3(150f, 4f, 0f), new Vector3(2f, 8f, 300f), Quaternion.identity, obstacleMat);
            CreateCube("Wall_W", new Vector3(-150f, 4f, 0f), new Vector3(2f, 8f, 300f), Quaternion.identity, obstacleMat);

            // Obstacles / cover around the center so camera collision avoidance has real geometry.
            CreateCube("Pillar_A", new Vector3(18f, 5f, 22f), new Vector3(8f, 10f, 8f), Quaternion.identity, obstacleMat);
            CreateCube("Pillar_B", new Vector3(-24f, 4f, 14f), new Vector3(6f, 8f, 6f), Quaternion.identity, obstacleMat);
            CreateCube("Pillar_C", new Vector3(-12f, 6f, -28f), new Vector3(10f, 12f, 10f), Quaternion.identity, obstacleMat);
            CreateCube("Pillar_D", new Vector3(30f, 3f, -18f), new Vector3(12f, 6f, 6f), Quaternion.identity, obstacleMat);
            CreateCube("Cover_E", new Vector3(6f, 1.5f, 38f), new Vector3(10f, 3f, 4f), Quaternion.identity, obstacleMat);
            CreateCube("Cover_F", new Vector3(-38f, 1.5f, -8f), new Vector3(4f, 3f, 12f), Quaternion.identity, obstacleMat);

            // Simple ramps (rotated boxes).
            CreateCube("Ramp_N", new Vector3(0f, 2.2f, 34f), new Vector3(12f, 1f, 16f), Quaternion.Euler(-14f, 0f, 0f), rampMat);
            CreateCube("Ramp_S", new Vector3(-10f, 2.2f, -34f), new Vector3(12f, 1f, 16f), Quaternion.Euler(14f, 0f, 0f), rampMat);

            var inputGo = new GameObject("TouchInput");
            var driver = inputGo.AddComponent<TouchInputDriver>();
            driver.autoAccelerate = false;

            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "PlayerMarker";
            player.transform.position = new Vector3(0f, 1f, 0f);
            player.GetComponent<Renderer>().sharedMaterial = playerMat;
            var mover = player.AddComponent<GrayboxTargetMover>();
            mover.driver = driver;
            mover.bodyRenderer = player.GetComponent<Renderer>();
            mover.collisionRadius = 0.9f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 700f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 5.2f, -9f);
            var rig = camGo.AddComponent<CameraRig>();
            rig.target = player.transform;
            rig.distance = 9f;
            rig.height = 4f;
            rig.collisionRadius = 0.4f;
            rig.minDistance = 0.6f;
            rig.SnapToTarget();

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

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            var hudGo = new GameObject("DebugHud");
            var hud = hudGo.AddComponent<DebugHud>();
            hud.driver = driver;
            hud.mover = mover;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.Refresh();
            Debug.Log("[RoadCombat.Scene] Graybox scene built: " + ScenePath);
        }

        private static void EnsureFolder(string path)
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

        private static Material CreateOrUpdateMaterial(string name, Color color)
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

        private static void CreateCube(string name, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.position = position;
            cube.transform.rotation = rotation;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void CreateButton(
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
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Arial", 24);
            }
            text.font = font;
            text.fontSize = Mathf.Max(20, Mathf.RoundToInt(size.y * 0.17f));
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = name;
        }
    }
}
