using System;
using System.Collections.Generic;
using System.IO;
using RoadCombat.Vehicles;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RoadCombat.Editor
{
    internal sealed class VehicleModelSettings : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(VehicleImport.Root, StringComparison.Ordinal) ||
                !File.Exists(Path.ChangeExtension(assetPath, "vehicle.json"))) return;
            var model = (ModelImporter)assetImporter;
            model.importAnimation = false;
            model.addCollider = false;
            model.bakeAxisConversion = true;
            model.useFileScale = true;
            model.globalScale = 1f;
        }
    }

    public sealed class VehicleImport : EditorWindow
    {
        internal const string Root = "Assets/_Game/Art/Vehicles/";
        private const string Suffix = ".vehicle.json";
        private static readonly string[] Parts = { "Body", "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
        private TextAsset sidecar;
        private VehicleHandlingProfile preset;

        [Serializable] private sealed class Socket
        {
            public string name = "";
            public Vector3 position = default;
        }

        [Serializable] private sealed class Model
        {
            public int version = 0, triangles = 0;
            public float radius = 0, archHeight = 0, wheelbase = 0, track = 0;
            public Vector3 size = default, center = default;
            public Vector3[] wheels = null;
            public Socket[] sockets = null;
        }

        [MenuItem("RoadCombat/Vehicle Import")]
        private static void Open() => GetWindow<VehicleImport>("Vehicle Import");

        private void OnGUI()
        {
            sidecar = (TextAsset)EditorGUILayout.ObjectField("Vehicle JSON", sidecar, typeof(TextAsset), false);
            preset = (VehicleHandlingProfile)EditorGUILayout.ObjectField("Initial profile", preset, typeof(VehicleHandlingProfile), false);
            using (new EditorGUI.DisabledScope(sidecar == null || preset == null))
                if (GUILayout.Button("Validate and build prefab")) Build(AssetDatabase.GetAssetPath(sidecar), preset);
        }

        private static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidDataException(message);
        }

        private static T Load<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Require(asset != null, "Missing or incompatible " + path);
            return asset;
        }

        private static Model Read(string path)
        {
            Require(path.StartsWith(Root, StringComparison.Ordinal) && path.EndsWith(Suffix, StringComparison.Ordinal)
                && !path.Contains(".."), "Select a vehicle sidecar under " + Root);
            Model m = JsonUtility.FromJson<Model>(File.ReadAllText(path));
            Require(m != null && m.version == 1 && m.triangles > 0 && m.triangles <= 25000, "Invalid version or triangle budget");
            Require(m.radius > 0.05f && m.archHeight >= 2f * m.radius && m.archHeight < 5f &&
                m.wheels?.Length == 4 && m.wheelbase > 0 && m.track > 0, "Invalid wheel dimensions");
            Require(m.size.x > 0 && m.size.y > 0 && m.size.z > 0 && m.size.sqrMagnitude < 400f &&
                m.center.sqrMagnitude < 100f && m.center.y > m.size.y / 2, "Invalid body bounds or ground clearance");
            for (int i = 0; i < 4; i++)
            {
                Vector3 w = m.wheels[i];
                Require(Mathf.Abs(w.y - m.radius) <= 0.01f && w.sqrMagnitude < 100f &&
                    (i % 2 == 0 ? w.x < 0 : w.x > 0) && (i < 2 ? w.z > 0 : w.z < 0), Parts[i + 1]);
            }
            Require(m.sockets != null, "Missing sockets");
            var names = new HashSet<string>();
            foreach (Socket socket in m.sockets)
                Require(socket != null && socket.name.StartsWith("Socket_", StringComparison.Ordinal) &&
                    !socket.name.Contains("/") && names.Add(socket.name) && socket.position.sqrMagnitude < 400f, "Invalid socket");
            Require(names.Contains("Socket_Weapon_MG") && names.Contains("Socket_CameraTarget") &&
                names.Contains("Socket_VFX_Exhaust"), "Required socket absent");
            return m;
        }

        public static void Build(string path, VehicleHandlingProfile preset)
        {
            Model data = Read(path);
            string stem = path.Substring(0, path.Length - Suffix.Length);
            string key = Path.GetFileName(stem);
            var source = Load<GameObject>(stem + ".fbx");
            string profilePath = stem + ".handling.asset";
            string definitionPath = stem + ".definition.asset";
            string prefabPath = stem + ".prefab";
            var def = File.Exists(definitionPath) ? Load<VehicleDefinition>(definitionPath) : null;
            Require(def == null || def.id == key, "Vehicle id conflict");
            Require(!File.Exists(prefabPath) || (def != null && def.prefab == Load<GameObject>(prefabPath)), "Prefab conflict");
            var profile = File.Exists(profilePath) ? Load<VehicleHandlingProfile>(profilePath) : preset;
            Require(profile != null && profile.IsValid(), "Invalid profile");
            float sag = profile.mass * 9.81f / (4f * profile.springStiffness);
            float extension = profile.suspensionRestLength - sag;
            Require(extension > 0f && sag < profile.suspensionRestLength * (1f - profile.bumpStopZoneFraction),
                "Design rest falls inside bump stop");
            Vector3 pivot = Vector3.up * (data.radius + extension);
            var root = new GameObject(key);
            root.SetActive(false);
            try
            {
                Transform Child(string label, Vector3 modelPosition)
                {
                    var child = new GameObject(label).transform;
                    child.SetParent(root.transform, false);
                    child.localPosition = modelPosition - pivot;
                    return child;
                }

                root.transform.position = pivot;
                var wheels = new Transform[4];
                long triangles = 0;
                var materials = new Dictionary<string, Material>();
                for (int i = 0; i < Parts.Length; i++)
                {
                    Transform part = VehicleSpikeSceneBuilder.FindModelMeshNode(source, Parts[i]);
                    Require(part != null, "Missing mesh " + Parts[i]);
                    Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
                    Require(mesh != null, Parts[i]);
                    for (int sub = 0; sub < mesh.subMeshCount; sub++) triangles += mesh.GetIndexCount(sub) / 3;
                    if (i == 0)
                        Require((mesh.bounds.size - data.size).magnitude < 0.02f, "FBX body scale or axes mismatch");
                    else
                        Require(Mathf.Abs(mesh.bounds.extents.y - data.radius) < 0.01f, "Wheel radius mismatch");
                    foreach (Material slot in part.GetComponent<MeshRenderer>().sharedMaterials)
                    {
                        Require(slot != null && !slot.name.Contains("/") && !slot.name.Contains(".."), "Invalid material");
                        materials[slot.name] = Load<Material>("Assets/_Game/Art/Materials/" + slot.name + ".mat");
                    }
                    Transform child = Child(Parts[i], i == 0 ? Vector3.zero : data.wheels[i - 1] + Vector3.up * extension);
                    VehicleSpikeSceneBuilder.AttachModelMesh(child.gameObject, part, materials);
                    if (i > 0) wheels[i - 1] = child;
                }
                Require(triangles == data.triangles, "FBX and JSON triangle counts differ");
                foreach (Socket socket in data.sockets) Child(socket.name, socket.position);
                var box = root.AddComponent<BoxCollider>();
                box.size = data.size;
                box.center = data.center - pivot;
                root.AddComponent<Rigidbody>().mass = profile.mass;
                var motor = root.AddComponent<RaycastVehicle>();
                motor.visualWheels = wheels;
                motor.wheelRadius = data.radius;
                motor.fenderLineY = data.archHeight - pivot.y;
                if (!File.Exists(profilePath))
                {
                    profile = Instantiate(profile);
                    AssetDatabase.CreateAsset(profile, profilePath);
                }
                motor.profile = profile;
                root.SetActive(true);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Require(prefab != null, "Prefab save failed");
                if (def == null)
                {
                    def = CreateInstance<VehicleDefinition>();
                    def.id = key;
                    def.displayNameKey = "vehicle." + key;
                    AssetDatabase.CreateAsset(def, definitionPath);
                }
                def.prefab = prefab;
                def.handlingProfile = profile;
                EditorUtility.SetDirty(def);
                AssetDatabase.SaveAssets();
                Selection.activeObject = def;
            }
            finally { DestroyImmediate(root); }
        }

        [MenuItem("CONTEXT/RaycastVehicle/Save runtime tuning to assigned profile")]
        private static void SaveTuning(MenuCommand command)
        {
            var car = (RaycastVehicle)command.context;
            Require(Application.isPlaying && car.profile != null, "Choose a running vehicle with a profile");
            var copy = Instantiate(car.profile);
            try
            {
                var properties = typeof(VehicleHandlingProfile).GetFields();
                foreach (var field in properties)
                {
                    var runtime = typeof(RaycastVehicle).GetField(field.Name);
                    if (runtime != null && runtime.FieldType == field.FieldType)
                        field.SetValue(copy, runtime.GetValue(car));
                }
                Require(copy.IsValid(), "Invalid handling values. Profile unchanged.");
                Undo.RecordObject(car.profile, "Save vehicle tuning");
                EditorUtility.CopySerializedManagedFieldsOnly(copy, car.profile);
                EditorUtility.SetDirty(car.profile);
                AssetDatabase.SaveAssetIfDirty(car.profile);
            }
            finally { DestroyImmediate(copy); }
        }

        [MenuItem("RoadCombat/Validate Vehicles")]
        public static void ValidateAll()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:VehicleHandlingProfile", new[] { Root.TrimEnd('/') }))
                Require(Load<VehicleHandlingProfile>(AssetDatabase.GUIDToAssetPath(guid)).IsValid(), guid);
            foreach (string path in Directory.GetFiles(Root, "*" + Suffix, SearchOption.AllDirectories))
            {
                Model m = Read(path);
                string stem = path.Substring(0, path.Length - Suffix.Length);
                var def = Load<VehicleDefinition>(stem + ".definition.asset");
                var car = Load<GameObject>(stem + ".prefab").GetComponent<RaycastVehicle>();
                Require(car != null && car.profile != null && car.profile.IsValid() && car.profile == def.handlingProfile &&
                    car.gameObject == def.prefab && car.visualWheels.Length == 4 &&
                    Mathf.Abs(car.wheelRadius - m.radius) < 0.001f, path);
                foreach (Socket socket in m.sockets) Require(car.transform.Find(socket.name) != null, socket.name);
            }
        }
    }
}
