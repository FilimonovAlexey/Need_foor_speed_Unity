using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Object = UnityEngine.Object;
using Game.Car;
using Game.Race;
using Game.Track;
using Game.UI;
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
            CarLayers.ApplyCollisionMatrix();
            ImportTmpEssentials();
            var input = BuildInputActions();
            var config = BuildDefaultCarConfig();
            var roadMaterial = CreateMaterial("Road", new Color(0.12f, 0.12f, 0.13f), 0.3f);
            var wallMaterial = CreateMaterial("Wall", new Color(0.85f, 0.5f, 0.1f), 0.1f);
            var lineMaterial = CreateMaterial("StartLine", Color.white, 0.1f);
            var groundMaterial = CreateMaterial("Ground", new Color(0.05f, 0.05f, 0.06f), 0.1f);
            var carPrefab = BuildCarPrefab(config, input, "sedan-sports", "Car_Player", true);
            var opponentPrefabs = BuildOpponentPrefabs(config);
            BuildRaceScene(carPrefab, opponentPrefabs, input, roadMaterial, wallMaterial, lineMaterial, groundMaterial);
            BuildMenuScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("BUILD_ALL_DONE");
        }

        [MenuItem("Tools/Game/Build Windows Player")]
        public static void BuildWindowsPlayer()
        {
            var scenes = new List<string>();
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled) scenes.Add(scene.path);
            }

            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Build/NightCityRace.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? output);
            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"BUILD_PLAYER result={report.summary.result} size={report.summary.totalSize} path={output}");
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

        // Шрифты и настройки TextMeshPro лежат в пакете uGUI отдельным архивом — импортируем один раз.
        private static void ImportTmpEssentials()
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/TextMesh Pro/Resources/TMP Settings.asset") != null) return;

            string cache = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/PackageCache"));
            string package = null;
            foreach (var directory in Directory.GetDirectories(cache, "com.unity.ugui@*"))
            {
                string candidate = Path.Combine(directory, "Package Resources", "TMP Essential Resources.unitypackage");
                if (File.Exists(candidate)) package = candidate;
            }
            if (package == null)
            {
                Debug.LogWarning("BUILD_WARN: архив TMP Essential Resources не найден");
                return;
            }

            string extracted = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/TmpEssentials"));
            ExtractUnityPackage(package, extracted);
            PlacePackageAssets(extracted, Path.GetFullPath(Path.Combine(Application.dataPath, "..")));
            AssetDatabase.Refresh();
            bool ok = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/TextMesh Pro/Resources/TMP Settings.asset") != null;
            Debug.Log("BUILD_TMP_IMPORTED ok=" + ok);
        }

        // Распаковывает .unitypackage (архив tar.gz) и раскладывает ассеты по путям из файлов pathname.
        private static void ExtractUnityPackage(string archivePath, string destination)
        {
            Directory.CreateDirectory(destination);
            using var fileStream = File.OpenRead(archivePath);
            using var gzip = new GZipStream(fileStream, CompressionMode.Decompress);
            var header = new byte[512];
            var buffer = new byte[8192];
            while (ReadFully(gzip, header, 512) == 512)
            {
                string name = Encoding.UTF8.GetString(header, 0, 100).TrimEnd('\0');
                if (string.IsNullOrEmpty(name)) break;
                string sizeText = Encoding.ASCII.GetString(header, 124, 12).Trim('\0', ' ');
                int size = string.IsNullOrEmpty(sizeText) ? 0 : Convert.ToInt32(sizeText, 8);
                char type = (char)header[156];

                if (type == '0' || type == '\0')
                {
                    string target = Path.Combine(destination, name.Replace('/', Path.DirectorySeparatorChar));
                    string directory = Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    using var output = File.Create(target);
                    int remaining = size;
                    while (remaining > 0)
                    {
                        int chunk = gzip.Read(buffer, 0, Math.Min(buffer.Length, remaining));
                        if (chunk <= 0) break;
                        output.Write(buffer, 0, chunk);
                        remaining -= chunk;
                    }
                }
                else
                {
                    Skip(gzip, size);
                }
                Skip(gzip, (512 - (size % 512)) % 512);
            }
        }

        // Раскладывает распакованные ассеты по путям из файлов pathname.
        private static void PlacePackageAssets(string extractedRoot, string projectRoot)
        {
            foreach (var directory in Directory.GetDirectories(extractedRoot))
            {
                string pathnameFile = Path.Combine(directory, "pathname");
                if (!File.Exists(pathnameFile)) continue;

                string assetPath = File.ReadAllText(pathnameFile).Trim();
                string source = Path.Combine(directory, "asset");
                if (string.IsNullOrEmpty(assetPath) || !File.Exists(source)) continue;

                string target = Path.GetFullPath(Path.Combine(projectRoot, assetPath));
                if (!target.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase)) continue;

                string targetDirectory = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(targetDirectory)) Directory.CreateDirectory(targetDirectory);
                File.Copy(source, target, true);

                string meta = Path.Combine(directory, "asset.meta");
                if (File.Exists(meta)) File.Copy(meta, target + ".meta", true);
            }
        }

        private static int ReadFully(Stream stream, byte[] buffer, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0) break;
                total += read;
            }
            return total;
        }

        private static void Skip(Stream stream, int count)
        {
            var buffer = new byte[4096];
            int remaining = count;
            while (remaining > 0)
            {
                int read = stream.Read(buffer, 0, Math.Min(buffer.Length, remaining));
                if (read <= 0) break;
                remaining -= read;
            }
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

            var pause = map.AddAction("Pause", InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape");
            pause.AddBinding("<Gamepad>/start");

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

        private static GameObject BuildCarPrefab(CarConfig config, InputActionAsset input, string modelName, string prefabName, bool withInput)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Art/Cars/KenneyCarKit/" + modelName + ".fbx");
            if (model == null)
            {
                Debug.LogError("BUILD_ERROR: модель машины не найдена: " + modelName);
                return null;
            }

            var root = new GameObject(prefabName) { layer = CarLayers.Body };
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
                    Debug.LogError("BUILD_ERROR: колесо не найдено: " + wheelNames[i] + " в модели " + modelName);
                    Object.DestroyImmediate(root);
                    return null;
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
                var go = new GameObject("WheelCollider_" + wheelNames[i]) { layer = CarLayers.Wheel };
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(center.x, colliderY, center.z);
                var wheelCollider = go.AddComponent<WheelCollider>();
                wheelCollider.mass = 20f;
                wheelCollider.radius = config.wheelRadius;
                wheelCollider.suspensionDistance = config.suspensionDistance;
                colliders[i] = wheelCollider;
            }

            var box = root.AddComponent<BoxCollider>();
            FitBodyCollider(box, visual);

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

            if (withInput)
            {
                var carInput = root.AddComponent<CarInput>();
                var inputSo = new SerializedObject(carInput);
                inputSo.FindProperty("actions").objectReferenceValue = input;
                inputSo.ApplyModifiedPropertiesWithoutUndo();
            }

            root.AddComponent<LapTracker>();

            string path = PrefabsFolder + "/" + prefabName + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // Префабы соперников: разные модели набора, без ввода игрока.
        private static GameObject[] BuildOpponentPrefabs(CarConfig config)
        {
            string[] models = { "race", "hatchback-sports", "sedan", "suv-luxury", "race-future" };
            var prefabs = new List<GameObject>();
            foreach (string model in models)
            {
                var prefab = BuildCarPrefab(config, null, model, "Car_Opponent_" + model, false);
                if (prefab != null) prefabs.Add(prefab);
            }
            if (prefabs.Count == 0) Debug.LogWarning("BUILD_WARN: не собран ни один префаб соперника");
            return prefabs.ToArray();
        }

        // Габариты кузова по визуальной модели: колёса уже перенесены в корень и в расчёт не входят.
        private static void FitBodyCollider(BoxCollider box, GameObject visual)
        {
            var renderers = visual.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                box.size = new Vector3(1.85f, 0.9f, 3.7f);
                box.center = new Vector3(0f, 0.95f, 0f);
                return;
            }

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

            // Границы в мировых координатах; корень префаба стоит в начале координат без поворота.
            // Низ коллайдера — не ниже 0,5 м: на такой высоте удар колеса о кузов другой машины
            // даёт горизонтальный контакт, и машины не заезжают друг на друга.
            float bottom = Mathf.Max(0.5f, bounds.min.y);
            box.size = new Vector3(bounds.size.x * 0.95f, Mathf.Max(0.5f, bounds.max.y - bottom), bounds.size.z * 0.97f);
            box.center = new Vector3(bounds.center.x, (bounds.max.y + bottom) * 0.5f, bounds.center.z);
            Debug.Log($"BUILD_CAR_BOUNDS model={visual.name} size={box.size} center={box.center}");
        }

        private static void BuildRaceScene(
            GameObject carPrefab,
            GameObject[] opponentPrefabs,
            InputActionAsset inputActions,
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

            // Соперник вплотную позади игрока не должен закрывать обзор.
            cameraObject.AddComponent<ChaseCameraGuard>();

            cameraObject.transform.position = car.transform.position + car.transform.rotation * new Vector3(0f, 2.6f, -7.5f);
            cameraObject.transform.rotation = car.transform.rotation;

            // Менеджер гонки и интерфейс.
            var raceObject = new GameObject("Race");
            var raceManager = raceObject.AddComponent<RaceManager>();
            var raceSo = new SerializedObject(raceManager);
            raceSo.FindProperty("actions").objectReferenceValue = inputActions;
            var opponents = raceSo.FindProperty("opponentPrefabs");
            opponents.arraySize = opponentPrefabs.Length;
            for (int i = 0; i < opponentPrefabs.Length; i++)
            {
                opponents.GetArrayElementAtIndex(i).objectReferenceValue = opponentPrefabs[i];
            }
            raceSo.ApplyModifiedPropertiesWithoutUndo();
            new GameObject("HUD").AddComponent<HudView>();

            string scenePath = ScenesFolder + "/Race.unity";
            EditorSceneManager.SaveScene(scene, scenePath);

            Debug.Log($"BUILD_SCENE_DONE path={scenePath} length={track.TotalLength:F0}m points={track.Count} checkpoints={checkpointCount}");
        }

        private static void BuildMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("MainMenu").AddComponent<MainMenu>();
            string scenePath = ScenesFolder + "/Menu.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(scenePath, true),
                new EditorBuildSettingsScene(ScenesFolder + "/Race.unity", true)
            };
            Debug.Log($"BUILD_MENU_DONE path={scenePath}");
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
