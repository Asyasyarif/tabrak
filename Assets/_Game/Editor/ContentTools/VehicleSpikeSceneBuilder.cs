using System.Collections.Generic;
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
        // Real model placeholder (owner-supplied camaro.blend, converted by Blender 5.3.1 export,
        // metres, Y-up / +Z forward, identity transforms on import; prefab WastelandCoupe > Body,
        // Wheel_FL/FR/RL/RR). Round 10 dropped the round-9 0.26 m body lift, so the body keeps the
        // designer's wheel/arch relationship (the car no longer sits high).
        // Measured import bounds: Body x [-1.015, 0.956], y(up) [0.1825, 1.3891] (mesh origin = the
        // design ground plane), z(fwd) [-2.198, 2.366] (nose +Z); wheels radius 0.3477 m (mesh +-0.35
        // after decimation), width x [-0.146, 0.146], mounts x +-0.80 / z +-1.355 (track 1.60 m,
        // wheelbase 2.71 m). Design hub heights: front axle 0.3371 m, rear axle 0.3583 m — the
        // 0.3477 m uniform wheel radius is their mean, so at rest every wheel is within 1.1 cm of
        // its design position (front +1.06, rear -1.06 cm) and the body is at 0.0 cm. The lowest
        // body surface directly above the wheel band is the rear deck at 0.9108 m.
        private const string CarModelPath = "Assets/_Game/Art/Vehicles/WastelandCoupe.fbx";
        private const float CarWheelRadius = 0.3477f;
        // Visual-wheel guard line: the lowest body surface directly above the wheels (rear deck
        // 0.9108 m above the design ground). Normal compression leaves the tyre inside the wheel
        // well; only a landing deeper than ~0.22 m would push the tyre through this line.
        private const float CarBodyTopOverWheelY = 0.9108f;
        // Static sag per wheel: m*g/4/k = 1200*9.81/4/26000 = 0.1132 m.
        private const float CarStaticSag = 0.1132f;
        // Rigid body centre height above flat ground at rest, raycast: rest 0.48 + radius 0.3477 +
        // mount 0.15 - sag 0.1132 = 0.8645 m. The body mesh child sits at -restRootHeight so its
        // origin (the design ground plane) lands at world y = 0 at static rest.
        private const float RaycastRestRootHeight = 0.48f + CarWheelRadius + 0.15f - CarStaticSag;
        // WheelCollider: the round-8 radius 0.45 m stays (see WheelColliderVehicle.fenderLineY) and
        // the settled root height is 0.980 m (0.45 hub + 0.60 travel * (1 - 0.45 target) + 0.20
        // mount; round 8/9 was 0.940 with 0.45 / 0.35), measured in the round 10 PlayMode drop logs;
        // the FBX wheel mesh is offset -(0.45 - 0.3477) under the visual hub.
        private const float WheelColliderRestRootHeight = 0.980f;
        private const float WheelColliderRadius = 0.45f;
        private const float WheelColliderMeshOffsetY = -(WheelColliderRadius - CarWheelRadius); // -0.1023 m
        // Body collider: the model's real lower-body footprint (x -1.015..0.956, z -2.198..2.366,
        // 1.97 x 4.56 m). The bottom is kept 0.42 m above the ground at rest (the real floor pan is
        // at 0.1825 m) so the body box still clears the ground on a 5 m landing while the suspension
        // is free to squash; it covers the sills to just above the beltline.
        private const float BodyColliderWidth = 1.97f;
        private const float BodyColliderLength = 4.56f;
        private const float BodyColliderHeight = 0.6f;
        private const float BodyColliderBottomY = 0.42f;
        private const float BodyColliderCenterX = -0.03f;
        private const float BodyColliderCenterZ = 0.084f;
        private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };

        // Round 11 lights (owner: brake lights while braking, lights while reversing). The FBX
        // `RearLights` material slot (4576 tiny faces) sits INSIDE the tail-light housings at
        // mesh-local y 0.78..0.90 and is hidden behind the visible `Glass` lens, so emission on the
        // RearLights slot is not visible from behind (raycast from behind: 1 of 655 rays in the
        // right lamp area hits RearLights, the visible lens faces are Glass). The visible lens is a
        // curved band per side in Body-mesh local space (Body origin = design ground plane, +Z nose).
        // Blender -> Unity mapping of the FBX (verified against the imported RearLights submesh
        // bounds): Unity x = -Blender x, Unity y = Blender z, Unity z = -Blender y. The lens is
        //   Unity left  x -0.678..-0.257, right x 0.310..0.731, height y 0.789..0.897,
        //   rear surface z -2.282 (inner) .. -2.080 (outer).
        // A body-colour trunk seam crosses the lens at x 0.44..0.49 (right) / -0.49..-0.44 (left),
        // so each side gets an inner and an outer lamp strip. Strips follow the measured lens slope
        // and sit LampRearOffset metres rearward (-Z) of it; white reverse quads sit inside the
        // inner strips ReverseRearOffset metres rearward. Generated meshes are tiny (16 / 8 verts),
        // have no colliders, and are saved as assets next to the FBX.
        private const string TailLampMeshPath = "Assets/_Game/Art/Vehicles/WastelandCoupe_TailLights.asset";
        private const string ReverseLampMeshPath = "Assets/_Game/Art/Vehicles/WastelandCoupe_ReverseLights.asset";
        private const float LampBottomY = 0.797f;      // lens glass is 0.789..0.897; body lip covers >= 0.885
        private const float LampTopY = 0.881f;
        private const float LampRearOffset = 0.008f;   // metres rearward (-Z) of the measured lens surface
        private const float ReverseRearOffset = 0.012f;
        // Each strip: Unity x0, lens rear distance (-Unity z), Unity x1, lens rear distance.
        private static readonly float[] TailLampStrips =
        {
            0.310f, 2.282f, 0.490f, 2.207f,   // right inner lamp (trunk)
            0.550f, 2.202f, 0.725f, 2.110f,   // right outer lamp (fender)
            -0.430f, 2.211f, -0.265f, 2.280f, // left inner lamp (trunk)
            -0.675f, 2.110f, -0.500f, 2.200f, // left outer lamp (fender)
        };
        // Reverse quads: x0, x1 inside the inner strips (right then left).
        private static readonly float[] ReverseLampQuads = { 0.330f, 0.450f, -0.420f, -0.300f };
        private const float ReverseBottomY = 0.805f;
        private const float ReverseTopY = 0.873f;
        private static readonly Color TailLampBaseColor = new Color(0.24f, 0.025f, 0.02f, 1f);
        private static readonly Color TailLampIdleEmission = new Color(0.18f, 0.02f, 0.015f, 1f);
        private static readonly Color ReverseLampBaseColor = new Color(0.55f, 0.55f, 0.52f, 1f);
        // Nearly black but non-zero so URP's material postprocessor (Unity 6.7, MaterialEditor.FixupEmissiveFlag)
        // keeps emission enabled and the _EMISSION variant in the build; VehicleLights sets the real
        // off/on emission on the runtime instance in Awake.
        private static readonly Color ReverseLampAssetEmission = new Color(0.02f, 0.02f, 0.02f, 1f);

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
            Dictionary<string, Material> carMaterials = CreateCarMaterials();

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            CreateTrack(groundMat, obstacleMat, rampMat);

            var driver = SceneBuilderKit.CreateInputDriver();
            var vehicle = CreateVehicle(raycast, driver, carMaterials, out var vehicleComponent);

            var cameraRig = SceneBuilderKit.CreateCameraRig(
                vehicle.transform, new Vector3(0f, 3.4f, -6f),
                distance: 6f, height: 2.3f, lookHeight: 1.1f, lookAhead: 3f,
                collisionRadius: 0.5f, minDistance: 1.2f);

            SceneBuilderKit.CreateTouchCanvas(driver, cameraRig, vehicleComponent, includeSwitch: true, otherSceneName: otherSceneName);
            SceneBuilderKit.CreateEventSystem();
            SceneBuilderKit.CreateHud(driver, null, vehicleComponent);
            CombatSpikeSetup.Install(vehicle, driver, cameraRig);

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

            // Ramp up + landing beyond (slope test). Center y = 9*sin12 - 0.5*cos12 = 1.382 puts the
            // leading edge's top surface at ground level: a wedge, not a 0.8 m step that flips cars.
            SceneBuilderKit.CreateCube("Ramp_Up", new Vector3(0f, 1.382f, 30f), new Vector3(14f, 1f, 18f), Quaternion.Euler(-12f, 0f, 0f), rampMat);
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

        /// <summary>
        /// Round 9 FBX model materials in Assets/_Game/Art/Materials, named to match the FBX slot
        /// names (Chrome, DarkMetal, Rubber, Glass, RearLights, CarPaint, Stripe; round 11 livery:
        /// saturated yellow paint + twin black stripes). URP/Lit; the glass is
        /// deliberately opaque dark blue-grey for now so there is no transparent sorting.
        /// </summary>
        private static Dictionary<string, Material> CreateCarMaterials()
        {
            var materials = new Dictionary<string, Material>();
            // Round 11 livery (owner reference): saturated yellow paint, modest smoothness so the
            // bright blue scene skybox does not wash the paint out; matte/gloss black stripes.
            materials["CarPaint"] = CreateCarMaterial("CarPaint", new Color(0.95f, 0.72f, 0.0f, 1f), 0f, 0.35f);
            materials["Stripe"] = CreateCarMaterial("Stripe", new Color(0.02f, 0.02f, 0.022f, 1f), 0f, 0.4f);
            materials["Chrome"] = CreateCarMaterial("Chrome", new Color(0.82f, 0.84f, 0.88f, 1f), 1f, 0.85f);
            materials["DarkMetal"] = CreateCarMaterial("DarkMetal", new Color(0.12f, 0.12f, 0.13f, 1f), 0.5f, 0.3f);
            materials["Rubber"] = CreateCarMaterial("Rubber", new Color(0.045f, 0.045f, 0.05f, 1f), 0f, 0.08f);
            materials["Glass"] = CreateCarMaterial("Glass", new Color(0.07f, 0.10f, 0.15f, 1f), 0f, 0.75f);
            materials["RearLights"] = CreateCarMaterial("RearLights", new Color(0.32f, 0.03f, 0.03f, 1f), 0f, 0.35f);
            // Round 11 lamp overlays (scene renderers reference these assets).
            materials["TailLights"] = CreateLampMaterial("TailLights", TailLampBaseColor, TailLampIdleEmission);
            materials["ReverseLights"] = CreateLampMaterial("ReverseLights", ReverseLampBaseColor, ReverseLampAssetEmission);
            return materials;
        }

        /// <summary>
        /// Round 11 lamp materials: URP/Lit with the _EMISSION keyword enabled on the ASSET so the
        /// emission shader variant is included in builds (URP strips shader_feature variants that no
        /// material in the build references; the scene renderers reference these assets). Unity 6.7
        /// URP drives _EMISSION from the material's globalIlluminationFlags: RealtimeDirectEmission
        /// must be set (same as URP's Emissive.mat template, m_LightmapFlags 10 = RealtimeDirectEmission
        /// | BakedEmission), otherwise URP's material postprocessor disables the keyword on reimport.
        /// Emission starts at the idle/off value and is driven per vehicle at runtime by VehicleLights
        /// on an instance copy of the material.
        /// </summary>
        private static Material CreateLampMaterial(string name, Color baseColor, Color emission)
        {
            Material material = CreateCarMaterial(name, baseColor, 0f, 0.45f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission
                | MaterialGlobalIlluminationFlags.BakedEmission;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Round 11: create/update only the lamp materials and meshes under Assets/_Game/Art (no
        /// scene rebuild). BuildAll calls the same helpers while rebuilding the scenes.
        /// </summary>
        public static void BuildLampAssets()
        {
            SceneBuilderKit.EnsureFolder(SceneBuilderKit.MaterialDir);
            SceneBuilderKit.EnsureFolder("Assets/_Game/Art/Vehicles");
            CreateLampMaterial("TailLights", TailLampBaseColor, TailLampIdleEmission);
            CreateLampMaterial("ReverseLights", ReverseLampBaseColor, ReverseLampAssetEmission);
            Mesh tail = BuildAndSaveTailLampMesh();
            Mesh reverse = BuildAndSaveReverseLampMesh();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RoadCombat.Scene] Lamp assets built: tail verts=" + tail.vertexCount
                + " reverse verts=" + reverse.vertexCount);
        }

        private static float LampSurfaceZ(float x, float x0, float surface0, float x1, float surface1, float offset)
        {
            float t = Mathf.InverseLerp(x0, x1, x);
            return -Mathf.Lerp(surface0, surface1, t) - offset;
        }

        private static void AppendLampQuad(
            List<Vector3> vertices, List<int> triangles, float x0, float z0, float x1, float z1, float yBottom, float yTop)
        {
            int start = vertices.Count;
            vertices.Add(new Vector3(x0, yBottom, z0));
            vertices.Add(new Vector3(x1, yBottom, z1));
            vertices.Add(new Vector3(x1, yTop, z1));
            vertices.Add(new Vector3(x0, yTop, z0));
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        private static Mesh SaveLampMesh(string assetPath, string meshName, List<Vector3> vertices, List<int> triangles)
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = meshName };
            else mesh.Clear();
            mesh.name = meshName;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // Rear-facing quads: the overlay is viewed from behind (-Z), so the normal must point -Z.
            if (mesh.normals.Length > 0 && mesh.normals[0].z > 0f)
            {
                for (int i = 0; i + 2 < triangles.Count; i += 3)
                {
                    int swap = triangles[i + 1];
                    triangles[i + 1] = triangles[i + 2];
                    triangles[i + 2] = swap;
                }
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, assetPath);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Mesh BuildAndSaveTailLampMesh()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i + 3 < TailLampStrips.Length; i += 4)
            {
                float x0 = TailLampStrips[i];
                float surface0 = TailLampStrips[i + 1];
                float x1 = TailLampStrips[i + 2];
                float surface1 = TailLampStrips[i + 3];
                float z0 = LampSurfaceZ(x0, x0, surface0, x1, surface1, LampRearOffset);
                float z1 = LampSurfaceZ(x1, x0, surface0, x1, surface1, LampRearOffset);
                AppendLampQuad(vertices, triangles, x0, z0, x1, z1, LampBottomY, LampTopY);
            }
            return SaveLampMesh(TailLampMeshPath, "WastelandCoupe_TailLights", vertices, triangles);
        }

        private static Mesh BuildAndSaveReverseLampMesh()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            // Right then left: each reverse quad follows the inner lamp strip's slope.
            for (int side = 0; side < 2; side++)
            {
                float xA = ReverseLampQuads[side * 2];
                float xB = ReverseLampQuads[side * 2 + 1];
                int strip = side == 0 ? 0 : 8;
                float stripX0 = TailLampStrips[strip];
                float stripS0 = TailLampStrips[strip + 1];
                float stripX1 = TailLampStrips[strip + 2];
                float stripS1 = TailLampStrips[strip + 3];
                float zA = LampSurfaceZ(xA, stripX0, stripS0, stripX1, stripS1, ReverseRearOffset);
                float zB = LampSurfaceZ(xB, stripX0, stripS0, stripX1, stripS1, ReverseRearOffset);
                AppendLampQuad(vertices, triangles, xA, zA, xB, zB, ReverseBottomY, ReverseTopY);
            }
            return SaveLampMesh(ReverseLampMeshPath, "WastelandCoupe_ReverseLights", vertices, triangles);
        }

        private static Renderer CreateLampRenderer(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private static Material CreateCarMaterial(string name, Color color, float metallic, float smoothness)
        {
            Material material = SceneBuilderKit.CreateOrUpdateMaterial(name, color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Finds the imported FBX node that owns the named mesh (root prefab WastelandCoupe with
        /// children Body, Wheel_FL/FR/RL/RR). Used only to read the Mesh asset and the source
        /// material slot names; the scene gets its own GameObjects (see AttachModelMesh).
        /// </summary>
        internal static Transform FindModelMeshNode(GameObject modelRoot, string name)
        {
            if (modelRoot == null) return null;
            foreach (Transform node in modelRoot.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == name && node.GetComponent<MeshFilter>() != null && node.GetComponent<MeshRenderer>() != null)
                {
                    return node;
                }
            }
            return null;
        }

        /// <summary>
        /// Copies the FBX Mesh asset onto a new scene GameObject and maps the FBX material slot
        /// names to the created URP materials (the embedded FBX materials are left untouched).
        /// Missing/None slots fall back to DarkMetal and log a warning.
        /// </summary>
        internal static void AttachModelMesh(GameObject target, Transform source, Dictionary<string, Material> carMaterials)
        {
            var sourceFilter = source.GetComponent<MeshFilter>();
            var sourceRenderer = source.GetComponent<MeshRenderer>();
            target.AddComponent<MeshFilter>().sharedMesh = sourceFilter.sharedMesh;
            var renderer = target.AddComponent<MeshRenderer>();
            Material[] sourceMaterials = sourceRenderer.sharedMaterials;
            var mapped = new Material[sourceMaterials.Length];
            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                Material sourceMaterial = sourceMaterials[i];
                string slot = sourceMaterial != null ? sourceMaterial.name : null;
                if (string.IsNullOrEmpty(slot) || !carMaterials.TryGetValue(slot, out mapped[i]))
                {
                    Debug.LogWarning("[RoadCombat.Scene] FBX mesh '" + source.name + "' material slot " + i
                        + " is '" + (string.IsNullOrEmpty(slot) ? "<none>" : slot) + "'; falling back to DarkMetal.");
                    mapped[i] = carMaterials["DarkMetal"];
                }
            }
            renderer.sharedMaterials = mapped;
        }

        internal static void AttachEnemyModel(Transform root)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CarModelPath);
            var materials = CreateCarMaterials();
            materials["CarPaint"] = CreateCarMaterial("EnemyPaint", new Color(0.82f, 0.035f, 0.015f), 0f, 0.4f);
            void AddPart(string part, Vector3 offset)
            {
                var child = new GameObject(part);
                child.transform.SetParent(root, false);
                child.transform.localPosition = offset - Vector3.up * 0.65f;
                AttachModelMesh(child, FindModelMeshNode(model, part), materials);
            }
            AddPart("Body", Vector3.zero);
            for (int i = 0; i < WheelNames.Length; i++)
                AddPart("Wheel_" + WheelNames[i], new Vector3(i % 2 == 0 ? -0.8f : 0.8f,
                    CarWheelRadius, i < 2 ? 1.355f : -1.355f));
        }

        private static GameObject CreateVehicle(
            bool raycast, TouchInputDriver driver, Dictionary<string, Material> carMaterials, out MonoBehaviour vehicleComponent)
        {
            var root = new GameObject("Vehicle");
            float restRootHeight = raycast ? RaycastRestRootHeight : WheelColliderRestRootHeight;
            root.transform.position = new Vector3(0f, restRootHeight, 0f);

            // Round 10: single lower-body box matching the model footprint (was the 1.8 x 0.5 x 4.2
            // graybox box at the root origin). Bottom 0.42 m above the ground at rest.
            var collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(BodyColliderWidth, BodyColliderHeight, BodyColliderLength);
            collider.center = new Vector3(
                BodyColliderCenterX,
                BodyColliderBottomY + BodyColliderHeight * 0.5f - restRootHeight,
                BodyColliderCenterZ);

            var body = root.AddComponent<Rigidbody>();
            body.mass = 1200f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CarModelPath);
            if (model == null) throw new System.InvalidOperationException("Car model not found: " + CarModelPath);
            Transform bodySource = FindModelMeshNode(model, "Body");
            if (bodySource == null) throw new System.InvalidOperationException("FBX node 'Body' not found in " + CarModelPath);
            var wheelSources = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                wheelSources[i] = FindModelMeshNode(model, "Wheel_" + WheelNames[i]);
                if (wheelSources[i] == null)
                {
                    throw new System.InvalidOperationException("FBX node 'Wheel_" + WheelNames[i] + "' not found in " + CarModelPath);
                }
            }

            // Round 10: model origin is the design ground plane (no lift), so the body child at
            // -restRootHeight puts it back at world y = 0 at static rest — the design ride height.
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(root.transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, -restRootHeight, 0f);
            AttachModelMesh(bodyGo, bodySource, carMaterials);

            // Round 11: brake/reverse lamp overlays on the rear light area (no colliders), driven by
            // VehicleLights. Body-local vertices from the FBX lens measurements above.
            Renderer tailLightsRenderer = CreateLampRenderer(
                bodyGo.transform, "TailLights", BuildAndSaveTailLampMesh(), carMaterials["TailLights"]);
            Renderer reverseLightsRenderer = CreateLampRenderer(
                bodyGo.transform, "ReverseLights", BuildAndSaveReverseLampMesh(), carMaterials["ReverseLights"]);

            Vector3[] mounts =
            {
                new Vector3(-0.80f, raycast ? -0.15f : -0.2f, 1.355f),
                new Vector3(0.80f, raycast ? -0.15f : -0.2f, 1.355f),
                new Vector3(-0.80f, raycast ? -0.15f : -0.2f, -1.355f),
                new Vector3(0.80f, raycast ? -0.15f : -0.2f, -1.355f),
            };
            var visuals = new Transform[4];
            // Round 10 root-local visual-wheel guard line from CarBodyTopOverWheelY (0.9108 m):
            // Raycast: the hub IS the mesh centre and the clamp maxLocalY = fenderLineY - radius, so
            // fenderLineY = bodyTop root-local = 0.9108 - 0.8645 = 0.0463 (0.215 m of compression
            // headroom from rest). WheelCollider: the clamp targets the 0.45 m hub carrying the FBX
            // mesh offset -(0.45 - 0.3477), so reaching the same mesh top needs
            // fenderLineY = bodyTop - rest + 2 * (0.45 - 0.3477) = -0.0692 + 0.2046 = 0.1354.
            float fenderLineY = raycast
                ? CarBodyTopOverWheelY - RaycastRestRootHeight
                : CarBodyTopOverWheelY - WheelColliderRestRootHeight + 2f * (WheelColliderRadius - CarWheelRadius);

            if (raycast)
            {
                for (int i = 0; i < 4; i++)
                {
                    var visualGo = new GameObject("Wheel_" + WheelNames[i]);
                    visualGo.transform.SetParent(root.transform, false);
                    visualGo.transform.localPosition = mounts[i];
                    AttachModelMesh(visualGo, wheelSources[i], carMaterials);
                    visuals[i] = visualGo.transform;
                }

                var raycastVehicle = root.AddComponent<RaycastVehicle>();
                raycastVehicle.profile = AssetDatabase.LoadAssetAtPath<VehicleHandlingProfile>("Assets/_Game/Art/Vehicles/Coupe.asset");
                raycastVehicle.driverSource = driver;
                raycastVehicle.visualWheels = visuals;
                // Round 9: shocks dropped - the FBX body has closed wheel wells/arches to hide them.
                raycastVehicle.shockVisuals = null;
                raycastVehicle.fenderLineY = fenderLineY;
                vehicleComponent = raycastVehicle;
            }
            else
            {
                var wheels = new WheelCollider[4];
                for (int i = 0; i < 4; i++)
                {
                    var wheelGo = new GameObject("WheelCollider_" + WheelNames[i]);
                    wheelGo.transform.SetParent(root.transform, false);
                    wheelGo.transform.localPosition = mounts[i];

                    var wheel = wheelGo.AddComponent<WheelCollider>();
                    // Round 10: radius 0.45 m stays (round-8 WC physics); the FBX mesh (0.3477 m)
                    // hangs 0.1023 m lower under the visual hub so it still touches the ground.
                    wheel.radius = WheelColliderRadius;
                    // The single WheelCollider damper carries the rebound value (2400); the script adds
                    // the bump-only difference on compression plus a progressive bump stop.
                    // Round 10: travel 0.45 -> 0.60 m and targetPosition 0.35 -> 0.45 (rest root
                    // height 0.940 -> 0.980 m: the WheelCollider rests at travel * (1 - target))
                    // keeps ~0.33 m of bump room so a 5 m drop at the 60 Hz step stops at ~93% of
                    // travel while the 2 m drop rebounds visibly. The body child still sits at
                    // -restRootHeight, i.e. the design ride height.
                    wheel.suspensionDistance = 0.60f;
                    wheel.mass = 20f;
                    wheel.suspensionSpring = new JointSpring { spring = 26000f, damper = 2400f, targetPosition = 0.45f };
                    // Forward/sideways stiffness 1.8 -> peak grip ~1.8 x load, matching
                    // RaycastVehicle.lateralGrip so the two spike vehicles compare fairly. The higher
                    // forward stiffness also cuts wheelspin to a fraction of the old 1.2 slip (which
                    // stored wheel energy that lurched the car forward a step when the brake hit).
                    wheel.forwardFriction = new WheelFrictionCurve
                    {
                        extremumSlip = 0.4f, extremumValue = 1f, asymptoteSlip = 0.8f, asymptoteValue = 0.75f, stiffness = 1.8f,
                    };
                    wheel.sidewaysFriction = new WheelFrictionCurve
                    {
                        extremumSlip = 0.2f, extremumValue = 1f, asymptoteSlip = 0.5f, asymptoteValue = 0.75f, stiffness = 1.8f,
                    };
                    wheels[i] = wheel;

                    var visualGo = new GameObject("WheelVisual_" + WheelNames[i]);
                    visualGo.transform.SetParent(root.transform, false);
                    // Rest hub pose (WC wheel centre = ground + radius) so the editor preview is
                    // correct too; LateUpdate then drives it from WheelCollider.GetWorldPose.
                    visualGo.transform.localPosition = new Vector3(
                        mounts[i].x, WheelColliderRadius - WheelColliderRestRootHeight, mounts[i].z);
                    var meshGo = new GameObject("Mesh");
                    meshGo.transform.SetParent(visualGo.transform, false);
                    meshGo.transform.localPosition = new Vector3(0f, WheelColliderMeshOffsetY, 0f);
                    AttachModelMesh(meshGo, wheelSources[i], carMaterials);
                    visuals[i] = visualGo.transform;
                }

                var wheelVehicle = root.AddComponent<WheelColliderVehicle>();
                wheelVehicle.driverSource = driver;
                wheelVehicle.wheels = wheels;
                wheelVehicle.visualWheels = visuals;
                wheelVehicle.shockVisuals = null;
                wheelVehicle.fenderLineY = fenderLineY;
                vehicleComponent = wheelVehicle;
            }

            // Round 11: brake/reverse light presentation (per-vehicle material instances, no
            // per-frame allocation, no real-time Light components).
            var lights = root.AddComponent<VehicleLights>();
            lights.vehicleBehaviour = vehicleComponent;
            lights.tailLightsRenderer = tailLightsRenderer;
            lights.reverseLightsRenderer = reverseLightsRenderer;

            return root;
        }
    }
}
