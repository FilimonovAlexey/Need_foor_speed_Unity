using Game.Car;
using Game.Track;
using NUnit.Framework;
using UnityEditor;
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
