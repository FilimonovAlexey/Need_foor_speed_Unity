using System.IO;
using Game.Car;
using Game.Track;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Editor
{
    /// <summary>
    /// Собирает игровые ассеты и сцены из кода: управление, конфиг машины, материалы,
    /// префаб машины и сцену гонки. Запуск: меню Tools/Game/Build All или
    /// Unity -batchmode -quit -projectPath &lt;путь&gt; -executeMethod Game.Editor.ProjectBuilder.BuildAll
    /// </summary>
    public static class ProjectBuilder
    {
        private const string Root = "Assets/_Project";
        private const string GeneratedFolder = Root + "/Art/Generated";
        private const string MaterialsFolder = Root + "/Art/Materials";
        private const string ConfigFolder = Root + "/Config";
        private const string CarsFolder = ConfigFolder + "/Cars";
        private const string PrefabsFolder = Root + "/Prefabs";
        private const string ScenesFolder = Root + "/Scenes";
        private const float TrackScale = 1.4f;

        [MenuItem("Tools/Game/Build All")]
        public static void BuildAll()
        {
            EnsureFolders();
            var input = BuildInputActions();
            var config = BuildDefaultCarConfig();
            var roadMaterial = CreateMaterial("Road", new Color(0.12f, 0.12f, 0.13f), 0.3f);
            var wallMaterial = CreateMaterial("Wall", new Color(0.85f, 0.5f, 0.1f), 0.1f);
            var lineMaterial = CreateMaterial("StartLine", Color.white, 0.1f);
            var groundMaterial = CreateMaterial("Ground", new Color(0.05f, 0.05f, 0.06f), 0.1f);
            var carPrefab = BuildCarPrefab(config, input);
            BuildRaceScene(carPrefab, roadMaterial, wallMaterial, lineMaterial, groundMaterial);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("BUILD_ALL_DONE");
        }

        private static void EnsureFolders()
        {
            EnsureFolder(GeneratedFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(ConfigFolder);
            EnsureFolder(CarsFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(ScenesFolder);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "Assets";
            string name = Path.GetFileName(path);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static InputActionAsset BuildInputActions()
        {
            string path = ConfigFolder + "/DrivingControls.inputactions";

            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "DrivingControls";
            var map = asset.AddActionMap("Driving");

            var steer = map.AddAction("Steer", InputActionType.Value, expectedControlLayout: "Axis");
            steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            steer.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/left").With("Positive", "<Keyboard>/right");
            steer.AddBinding("<Gamepad>/leftStick/x");

            var throttle = map.AddAction("Throttle", InputActionType.Value, expectedControlLayout: "Axis");
            throttle.AddBinding("<Keyboard>/w");
            throttle.AddBinding("<Keyboard>/up");
            throttle.AddBinding("<Gamepad>/rightTrigger");

            var brake = map.AddAction("Brake", InputActionType.Value, expectedControlLayout: "Axis");
            brake.AddBinding("<Keyboard>/s");
            brake.AddBinding("<Keyboard>/down");
            brake.AddBinding("<Gamepad>/leftTrigger");

            var handbrake = map.AddAction("Handbrake", InputActionType.Button);
            handbrake.AddBinding("<Keyboard>/space");
            handbrake.AddBinding("<Gamepad>/buttonSouth");

            var nitro = map.AddAction("Nitro", InputActionType.Button);
            nitro.AddBinding("<Keyboard>/leftShift");
            nitro.AddBinding("<Gamepad>/buttonEast");

            var reset = map.AddAction("Reset", InputActionType.Button);
            reset.AddBinding("<Keyboard>/r");
            reset.AddBinding("<Gamepad>/buttonNorth");

            File.WriteAllText(path, asset.ToJson());
            Object.DestroyImmediate(asset);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
        }

        private static CarConfig BuildDefaultCarConfig()
        {
            string path = CarsFolder + "/Car_Default.asset";
            var config = AssetDatabase.LoadAssetAtPath<CarConfig>(path);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<CarConfig>();
                AssetDatabase.CreateAsset(config, path);
            }
            // Значения по умолчанию берутся из кода, чтобы конфиг не расходился с CarConfig.
            var defaults = ScriptableObject.CreateInstance<CarConfig>();
            EditorUtility.CopySerialized(defaults, config);
            Object.DestroyImmediate(defaults);
            config.displayName = "Седан Спорт";
            EditorUtility.SetDirty(config);
            return config;
        }

        private static Material CreateMaterial(string name, Color color, float smoothness)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Cull", 2f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject BuildCarPrefab(CarConfig config, InputActionAsset input)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Art/Cars/KenneyCarKit/sedan-sports.fbx");
            if (model == null)
            {
                Debug.LogError("BUILD_ERROR: модель машины не найдена");
                return null;
            }

            var root = new GameObject("Car_Player");
            var body = root.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = Vector3.one * config.visualScale;

            string[] wheelNames = { "wheel-front-left", "wheel-front-right", "wheel-back-left", "wheel-back-right" };
            var wheelVisuals = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var wheel = visual.transform.Find(wheelNames[i]);
                if (wheel == null)
                {
                    Debug.LogError("BUILD_ERROR: колесо не найдено: " + wheelNames[i]);
                    continue;
                }
                wheel.SetParent(root.transform, true);
                wheelVisuals[i] = wheel;
            }

            // Центр колеса в покое должен совпасть с визуальным колесом:
            // под действием веса подвеска проседает на load / spring.
            float load = config.mass * 9.81f / 4f;
            float tEq = Mathf.Clamp(
                config.suspensionTargetPosition - load / (config.suspensionSpring * config.suspensionDistance),
                0.05f, 1f);
            float colliderY = config.wheelRadius + tEq * config.suspensionDistance;

            var colliders = new WheelCollider[4];
            for (int i = 0; i < 4; i++)
            {
                if (wheelVisuals[i] == null) continue;
                Vector3 center = wheelVisuals[i].position;
                var go = new GameObject("WheelCollider_" + wheelNames[i]);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(center.x, colliderY, center.z);
                var wheelCollider = go.AddComponent<WheelCollider>();
                wheelCollider.mass = 20f;
                wheelCollider.radius = config.wheelRadius;
                wheelCollider.suspensionDistance = config.suspensionDistance;
                colliders[i] = wheelCollider;
            }

            var box = root.AddComponent<BoxCollider>();
            box.size = new Vector3(1.85f, 0.9f, 3.7f);
            box.center = new Vector3(0f, 0.95f, 0f);

            var controller = root.AddComponent<WheelColliderCarController>();
            var so = new SerializedObject(controller);
            so.FindProperty("config").objectReferenceValue = config;
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("wheelFrontLeft").objectReferenceValue = colliders[0];
            so.FindProperty("wheelFrontRight").objectReferenceValue = colliders[1];
            so.FindProperty("wheelRearLeft").objectReferenceValue = colliders[2];
            so.FindProperty("wheelRearRight").objectReferenceValue = colliders[3];
            so.FindProperty("visualFrontLeft").objectReferenceValue = wheelVisuals[0];
            so.FindProperty("visualFrontRight").objectReferenceValue = wheelVisuals[1];
            so.FindProperty("visualRearLeft").objectReferenceValue = wheelVisuals[2];
            so.FindProperty("visualRearRight").objectReferenceValue = wheelVisuals[3];
            so.ApplyModifiedPropertiesWithoutUndo();

            var carInput = root.AddComponent<CarInput>();
            var inputSo = new SerializedObject(carInput);
            inputSo.FindProperty("actions").objectReferenceValue = input;
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<LapTracker>();

            string path = PrefabsFolder + "/Car_Player.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void BuildRaceScene(
            GameObject carPrefab,
            Material roadMaterial,
            Material wallMaterial,
            Material lineMaterial,
            Material groundMaterial)
        {
            if (carPrefab == null) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var trackRoot = new GameObject("Track");
            var track = TrackBuilder.Build(
                trackRoot.transform,
                CreateControlPoints(),
                TrackBuilder.DefaultWidth,
                roadMaterial,
                wallMaterial,
                lineMaterial,
                GeneratedFolder,
                out int checkpointCount);

            // Страховочная земля под трассой.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetPositionAndRotation(new Vector3(0f, -0.05f, -200f), Quaternion.identity);
            ground.transform.localScale = new Vector3(200f, 1f, 200f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMaterial;

            var light = Object.FindAnyObjectByType<Light>();
            if (light != null)
            {
                light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                light.intensity = 1.1f;
            }

            var slot = trackRoot.transform.Find("StartGrid/GridSlot_0");
            var car = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab);
            car.transform.SetPositionAndRotation(slot.position + Vector3.up * 0.05f, slot.rotation);

            var tracker = car.GetComponent<LapTracker>();
            var trackerSo = new SerializedObject(tracker);
            trackerSo.FindProperty("track").objectReferenceValue = track;
            trackerSo.FindProperty("checkpointCount").intValue = checkpointCount;
            trackerSo.ApplyModifiedPropertiesWithoutUndo();

            var carInput = car.GetComponent<CarInput>();
            var inputSo = new SerializedObject(carInput);
            inputSo.FindProperty("resetPose").objectReferenceValue = slot;
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            // Камера погони на Cinemachine.
            var mainCamera = Camera.main;
            if (mainCamera != null && mainCamera.GetComponent<CinemachineBrain>() == null)
            {
                mainCamera.gameObject.AddComponent<CinemachineBrain>();
            }

            var cameraObject = new GameObject("ChaseCamera");
            var cinemachineCamera = cameraObject.AddComponent<CinemachineCamera>();
            cinemachineCamera.Follow = car.transform;
            cinemachineCamera.LookAt = car.transform;
            cinemachineCamera.Lens.FieldOfView = 60f;

            var follow = cameraObject.AddComponent<CinemachineFollow>();
            follow.FollowOffset = new Vector3(0f, 2.6f, -7.5f);
            follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LockToTargetWithWorldUp;
            follow.TrackerSettings.PositionDamping = new Vector3(0.3f, 0.5f, 0.2f);

            var aim = cameraObject.AddComponent<CinemachineRotationComposer>();
            aim.TargetOffset = new Vector3(0f, 1.0f, 0f);
            aim.Damping = new Vector2(0.3f, 0.3f);

            cameraObject.transform.position = car.transform.position + car.transform.rotation * new Vector3(0f, 2.6f, -7.5f);
            cameraObject.transform.rotation = car.transform.rotation;

            string scenePath = ScenesFolder + "/Race.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };

            Debug.Log($"BUILD_SCENE_DONE path={scenePath} length={track.TotalLength:F0}m points={track.Count} checkpoints={checkpointCount}");
        }

        // Контрольные точки трассы (x, z) в метрах до масштабирования. Замкнутый контур против часовой стрелки.
        private static Vector3[] CreateControlPoints()
        {
            Vector2[] layout =
            {
                new Vector2(60f, 0f),      // стартовая прямая
                new Vector2(300f, 0f),
                new Vector2(420f, -30f),   // восточный поворот
                new Vector2(470f, -120f),
                new Vector2(430f, -215f),
                new Vector2(300f, -245f),  // нижняя прямая
                new Vector2(160f, -245f),
                new Vector2(90f, -290f),   // шикана
                new Vector2(10f, -255f),
                new Vector2(-70f, -300f),
                new Vector2(-170f, -335f),
                new Vector2(-300f, -335f),
                new Vector2(-400f, -315f), // западная петля
                new Vector2(-470f, -250f),
                new Vector2(-455f, -165f),
                new Vector2(-385f, -128f),
                new Vector2(-290f, -120f), // внутренняя прямая
                new Vector2(-200f, -128f),
                new Vector2(-130f, -118f),
                new Vector2(-92f, -62f),   // выход на стартовую прямую
                new Vector2(-78f, -18f),
                new Vector2(-30f, 0f)
            };

            var points = new Vector3[layout.Length];
            for (int i = 0; i < layout.Length; i++)
            {
                points[i] = new Vector3(layout[i].x * TrackScale, 0f, layout[i].y * TrackScale);
            }
            return points;
        }
    }
}
