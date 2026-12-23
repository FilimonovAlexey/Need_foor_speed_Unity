using System.IO;
using Game.Car;
using Game.Race;
using Game.Track;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Tests
{
    public class GeneratedAssetsTests
    {
        [Test]
        public void RoadMesh_NormalsPointUp()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Generated/TrackRoad.asset");
            Assert.That(mesh, Is.Not.Null);
            Assert.That(mesh.vertexCount, Is.GreaterThan(1000));
            foreach (var normal in mesh.normals)
            {
                Assert.That(normal.y, Is.GreaterThan(0.9f));
            }
        }

        [Test]
        public void CarPrefab_HasControllerWithAllReferences()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Car_Player.prefab");
            Assert.That(prefab, Is.Not.Null);
            var controller = prefab.GetComponent<WheelColliderCarController>();
            Assert.That(controller, Is.Not.Null);
            Assert.That(prefab.GetComponent<Rigidbody>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<LapTracker>(), Is.Not.Null);

            var so = new SerializedObject(controller);
            string[] names =
            {
                "config", "body",
                "wheelFrontLeft", "wheelFrontRight", "wheelRearLeft", "wheelRearRight",
                "visualFrontLeft", "visualFrontRight", "visualRearLeft", "visualRearRight"
            };
            foreach (var name in names)
            {
                Assert.That(so.FindProperty(name).objectReferenceValue, Is.Not.Null, name);
            }
        }

        [Test]
        public void CarPrefab_HasWheelCollidersAtWheelPositions()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Car_Player.prefab");
            var colliders = prefab.GetComponentsInChildren<WheelCollider>();
            Assert.That(colliders.Length, Is.EqualTo(4));
            foreach (var collider in colliders)
            {
                Assert.That(collider.radius, Is.EqualTo(0.45f).Within(0.01f));
                Assert.That(collider.transform.localPosition.y, Is.GreaterThan(0.45f));
            }
        }

        [Test]
        public void RaceScene_HasOpponentPrefabs()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Race.unity", OpenSceneMode.Single);
            RaceManager race = null;
            foreach (var candidate in Object.FindObjectsByType<RaceManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene == scene) race = candidate;
            }
            Assert.That(race, Is.Not.Null, "В сцене гонки нет менеджера гонки");

            var prefabs = new SerializedObject(race).FindProperty("opponentPrefabs");
            Assert.That(prefabs.arraySize, Is.GreaterThan(0), "В сцене гонки должны быть назначены префабы соперников");
            for (int i = 0; i < prefabs.arraySize; i++)
            {
                var prefab = prefabs.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                Assert.That(prefab, Is.Not.Null, $"Префаб соперника {i} не назначен");
                Assert.That(prefab.GetComponent<WheelColliderCarController>(), Is.Not.Null, prefab.name);
                Assert.That(prefab.GetComponent<LapTracker>(), Is.Not.Null, prefab.name);
                Assert.That(prefab.GetComponent<CarInput>(), Is.Null, "В префабе соперника не должно быть ввода игрока: " + prefab.name);
            }
        }

        [Test]
        public void OpponentPrefabs_HaveControllerWithAllReferences()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs" });
            int checkedCount = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileName(path).StartsWith("Car_Opponent_")) continue;
                checkedCount++;

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var controller = prefab.GetComponent<WheelColliderCarController>();
                Assert.That(controller, Is.Not.Null, path);
                var so = new SerializedObject(controller);
                string[] names =
                {
                    "config", "body",
                    "wheelFrontLeft", "wheelFrontRight", "wheelRearLeft", "wheelRearRight",
                    "visualFrontLeft", "visualFrontRight", "visualRearLeft", "visualRearRight"
                };
                foreach (string name in names)
                {
                    Assert.That(so.FindProperty(name).objectReferenceValue, Is.Not.Null, $"{path}: {name}");
                }
            }
            Assert.That(checkedCount, Is.GreaterThan(0), "Не найдено ни одного префаба соперника");
        }

        [Test]
        public void CarPrefab_UsesCarLayers()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Car_Player.prefab");
            Assert.That(prefab.layer, Is.EqualTo(CarLayers.Body), "Кузов машины должен быть на слое кузовов");
            foreach (var collider in prefab.GetComponentsInChildren<WheelCollider>())
            {
                Assert.That(collider.gameObject.layer, Is.EqualTo(CarLayers.Wheel), collider.name);
            }
        }

        [Test]
        public void InputAsset_HasDrivingActions()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Project/Config/DrivingControls.inputactions");
            Assert.That(asset, Is.Not.Null);
            var map = asset.FindActionMap("Driving", false);
            Assert.That(map, Is.Not.Null);
            foreach (var action in new[] { "Steer", "Throttle", "Brake", "Handbrake", "Nitro", "Reset" })
            {
                Assert.That(map.FindAction(action), Is.Not.Null, action);
            }
            Assert.That(map.FindAction("Throttle").bindings.Count, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void DefaultCarConfig_IsValid()
        {
            var config = AssetDatabase.LoadAssetAtPath<CarConfig>("Assets/_Project/Config/Cars/Car_Default.asset");
            Assert.That(config, Is.Not.Null);
            Assert.That(config.mass, Is.GreaterThan(500f));
            Assert.That(config.gearRatios.Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(config.maxRpm, Is.GreaterThan(config.shiftUpRpm));
            Assert.That(config.shiftUpRpm, Is.GreaterThan(config.shiftDownRpm));
        }
    }
}
