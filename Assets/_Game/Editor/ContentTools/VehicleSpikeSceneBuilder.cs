using RoadCombat.Gameplay.Input;
using RoadCombat.Presentation;
using RoadCombat.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RoadCombat.Editor
{
    /// <summary>
    /// M1.04 suspension spike: two isolated graybox scenes (RaycastVehicle vs WheelColliderVehicle)
    /// with the same spike track, touch input, debug HUD and a uGUI scene-switch button.
    /// Run headless with -executeMethod RoadCombat.Editor.VehicleSpikeSceneBuilder.BuildAll.
    /// </summary>
    public static class VehicleSpikeSceneBuilder
    {
        private const string RaycastScenePath = "Assets/Scenes/Dev/VehicleSpike_Raycast.unity";
        private const string WheelColliderScenePath = "Assets/Scenes/Dev/VehicleSpike_WheelCollider.unity";

        public static void BuildAll()
        {
            BuildScene(true, RaycastScenePath, "VehicleSpike_WheelCollider");
            BuildScene(false, WheelColliderScenePath, "VehicleSpike_Raycast");
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(RaycastScenePath, true),
                new EditorBuildSettingsScene(WheelColliderScenePath, true),
            };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RoadCombat.Scene] Vehicle spike scenes built.");
        }

        private static void BuildScene(bool raycast, string scenePath, string otherSceneName)
        {
            SceneBuilderKit.EnsureFolder("Assets/Scenes/Dev");
            SceneBuilderKit.EnsureFolder(SceneBuilderKit.MaterialDir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var groundMat = SceneBuilderKit.CreateOrUpdateMaterial("GrayGround", new Color(0.42f, 0.40f, 0.36f, 1f));
            var obstacleMat = SceneBuilderKit.CreateOrUpdateMaterial("GrayObstacle", new Color(0.30f, 0.33f, 0.38f, 1f));
            var rampMat = SceneBuilderKit.CreateOrUpdateMaterial("GrayRamp", new Color(0.50f, 0.46f, 0.34f, 1f));
            var vehicleMat = SceneBuilderKit.CreateOrUpdateMaterial("VehicleBody", new Color(0.15f, 0.55f, 0.95f, 1f));
            var wheelMat = SceneBuilderKit.CreateOrUpdateMaterial("VehicleWheel", new Color(0.10f, 0.10f, 0.12f, 1f));

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            CreateTrack(groundMat, obstacleMat, rampMat);

            var driver = SceneBuilderKit.CreateInputDriver();
            var vehicle = CreateVehicle(raycast, driver, vehicleMat, wheelMat, out var vehicleComponent);

            SceneBuilderKit.CreateCameraRig(
                vehicle.transform, new Vector3(0f, 5f, -9f),
                distance: 8.5f, height: 3.5f, lookHeight: 1.0f, lookAhead: 3f,
                collisionRadius: 0.5f, minDistance: 1.2f);

            SceneBuilderKit.CreateTouchCanvas(driver, includeSwitch: true, otherSceneName: otherSceneName);
            SceneBuilderKit.CreateEventSystem();
            SceneBuilderKit.CreateHud(driver, null, vehicleComponent);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log("[RoadCombat.Scene] Built " + (raycast ? "Raycast" : "WheelCollider") + " spike scene: " + scenePath);
        }

        private static void CreateTrack(Material groundMat, Material obstacleMat, Material rampMat)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(30f, 1f, 30f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            // Perimeter.
            SceneBuilderKit.CreateCube("Wall_N", new Vector3(0f, 4f, 150f), new Vector3(300f, 8f, 2f), Quaternion.identity, obstacleMat);
            SceneBuilderKit.CreateCube("Wall_S", new Vector3(0f, 4f, -150f), new Vector3(300f, 8f, 2f), Quaternion.identity, obstacleMat);
            SceneBuilderKit.CreateCube("Wall_E", new Vector3(150f, 4f, 0f), new Vector3(2f, 8f, 300f), Quaternion.identity, obstacleMat);
            SceneBuilderKit.CreateCube("Wall_W", new Vector3(-150f, 4f, 0f), new Vector3(2f, 8f, 300f), Quaternion.identity, obstacleMat);

            // Ramp up + landing beyond (slope test).
            SceneBuilderKit.CreateCube("Ramp_Up", new Vector3(0f, 2.2f, 30f), new Vector3(14f, 1f, 18f), Quaternion.Euler(-12f, 0f, 0f), rampMat);
            // Side slope (uneven ground).
            SceneBuilderKit.CreateCube("Side_Slope", new Vector3(-28f, 1.0f, 8f), new Vector3(16f, 1f, 16f), Quaternion.Euler(0f, 0f, 10f), rampMat);
            // Bumps strip.
            SceneBuilderKit.CreateCube("Bump_1", new Vector3(0f, 0.15f, -22f), new Vector3(14f, 0.3f, 1.4f), Quaternion.identity, rampMat);
            SceneBuilderKit.CreateCube("Bump_2", new Vector3(0f, 0.25f, -26f), new Vector3(14f, 0.5f, 1.4f), Quaternion.identity, rampMat);
            SceneBuilderKit.CreateCube("Bump_3", new Vector3(0f, 0.15f, -30f), new Vector3(14f, 0.3f, 1.4f), Quaternion.identity, rampMat);
            // Obstacles / collision walls.
            SceneBuilderKit.CreateCube("Pillar_A", new Vector3(18f, 5f, 14f), new Vector3(8f, 10f, 8f), Quaternion.identity, obstacleMat);
            SceneBuilderKit.CreateCube("Pillar_B", new Vector3(-16f, 4f, -10f), new Vector3(6f, 8f, 6f), Quaternion.identity, obstacleMat);
            SceneBuilderKit.CreateCube("Test_Wall", new Vector3(24f, 1.5f, -4f), new Vector3(10f, 3f, 1f), Quaternion.identity, obstacleMat);
        }

        private static GameObject CreateVehicle(
            bool raycast, TouchInputDriver driver, Material bodyMat, Material wheelMat, out MonoBehaviour vehicleComponent)
        {
            var root = new GameObject("Vehicle");
            root.transform.position = new Vector3(0f, 0.9f, 0f);

            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(1.8f, 0.5f, 4.2f);
            collider.center = Vector3.zero;

            var body = root.AddComponent<Rigidbody>();
            body.mass = 1200f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            SceneBuilderKit.CreateVisualCube(root.transform, "BodyMesh", Vector3.zero, new Vector3(1.7f, 0.45f, 4.0f), Quaternion.identity, bodyMat);

            Vector3[] mounts =
            {
                new Vector3(-0.85f, raycast ? -0.15f : -0.2f, 1.35f),
                new Vector3(0.85f, raycast ? -0.15f : -0.2f, 1.35f),
                new Vector3(-0.85f, raycast ? -0.15f : -0.2f, -1.35f),
                new Vector3(0.85f, raycast ? -0.15f : -0.2f, -1.35f),
            };
            string[] names = { "FL", "FR", "RL", "RR" };
            var visuals = new Transform[4];

            if (raycast)
            {
                for (int i = 0; i < 4; i++)
                {
                    var visualGo = new GameObject("Wheel_" + names[i]);
                    visualGo.transform.SetParent(root.transform, false);
                    visualGo.transform.localPosition = mounts[i];
                    SceneBuilderKit.CreateVisualCylinder(visualGo.transform, "Mesh", Vector3.zero, new Vector3(0.9f, 0.125f, 0.9f), wheelMat);
                    visuals[i] = visualGo.transform;
                }

                var raycastVehicle = root.AddComponent<RaycastVehicle>();
                raycastVehicle.driverSource = driver;
                raycastVehicle.visualWheels = visuals;
                vehicleComponent = raycastVehicle;
            }
            else
            {
                var wheels = new WheelCollider[4];
                for (int i = 0; i < 4; i++)
                {
                    var wheelGo = new GameObject("WheelCollider_" + names[i]);
                    wheelGo.transform.SetParent(root.transform, false);
                    wheelGo.transform.localPosition = mounts[i];

                    var wheel = wheelGo.AddComponent<WheelCollider>();
                    wheel.radius = 0.45f;
                    wheel.suspensionDistance = 0.25f;
                    wheel.mass = 20f;
                    wheel.suspensionSpring = new JointSpring { spring = 35000f, damper = 4500f, targetPosition = 0.5f };
                    wheel.forwardFriction = new WheelFrictionCurve
                    {
                        extremumSlip = 0.4f, extremumValue = 1f, asymptoteSlip = 0.8f, asymptoteValue = 0.75f, stiffness = 1.2f,
                    };
                    wheel.sidewaysFriction = new WheelFrictionCurve
                    {
                        extremumSlip = 0.2f, extremumValue = 1f, asymptoteSlip = 0.5f, asymptoteValue = 0.75f, stiffness = 1.15f,
                    };
                    wheels[i] = wheel;

                    var visualGo = new GameObject("WheelVisual_" + names[i]);
                    visualGo.transform.SetParent(root.transform, false);
                    visualGo.transform.localPosition = new Vector3(mounts[i].x, 0.45f, mounts[i].z);
                    SceneBuilderKit.CreateVisualCylinder(visualGo.transform, "Mesh", Vector3.zero, new Vector3(0.9f, 0.125f, 0.9f), wheelMat);
                    visuals[i] = visualGo.transform;
                }

                var wheelVehicle = root.AddComponent<WheelColliderVehicle>();
                wheelVehicle.driverSource = driver;
                wheelVehicle.wheels = wheels;
                wheelVehicle.visualWheels = visuals;
                vehicleComponent = wheelVehicle;
            }

            return root;
        }
    }
}
