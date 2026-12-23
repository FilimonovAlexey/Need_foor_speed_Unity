using System;
using System.IO;
using Game.Car;
using Game.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Делает пять скриншотов из разных мест трассы и один вид сверху: машина ставится
    /// на осевую линию, камера — позади неё, как в игре. Запуск:
    /// Unity -batchmode -quit -projectPath <путь> -executeMethod Game.Editor.ScreenshotTour.Capture
    /// Префикс имён файлов задаётся переменной окружения SHOT_PREFIX (по умолчанию "stage").
    /// </summary>
    public static class ScreenshotTour
    {
        private const int Width = 1280;
        private const int Height = 720;

        [MenuItem("Tools/Game/Inspect Scene Meshes")]
        public static void InspectSceneMeshes()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Race.unity", OpenSceneMode.Single);
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                string info = mesh != null
                    ? $"verts={mesh.vertexCount} tris={mesh.triangles.Length / 3} bounds={mesh.bounds}"
                    : "no mesh";
                Debug.Log($"MESH {renderer.name} enabled={renderer.enabled} active={renderer.gameObject.activeInHierarchy} mat={(renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "null")} {info}");
            }
            Debug.Log("MESH_INSPECT_DONE");
        }

        [MenuItem("Tools/Game/Screenshot Tour")]
        public static void Capture()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Race.unity", OpenSceneMode.Single);

            var track = UnityEngine.Object.FindAnyObjectByType<TrackPath>();
            var car = UnityEngine.Object.FindAnyObjectByType<WheelColliderCarController>();
            if (track == null || car == null)
            {
                Debug.LogError("SHOT_ERROR: в сцене нет трассы или машины");
                return;
            }

            string prefix = Environment.GetEnvironmentVariable("SHOT_PREFIX");
            if (string.IsNullOrEmpty(prefix)) prefix = "stage";
            string outputFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "../docs/screenshots"));
            Directory.CreateDirectory(outputFolder);

            var cameraObject = new GameObject("ScreenshotCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 3000f;

            var renderTexture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4
            };
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);

            void RenderTo(string file)
            {
                camera.targetTexture = renderTexture;
                // Первый кадр прогревает шейдеры и текстуры, снимаем второй.
                camera.Render();
                camera.Render();
                RenderTexture.active = renderTexture;
                texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                texture.Apply();
                RenderTexture.active = null;
                camera.targetTexture = null;
                File.WriteAllBytes(file, texture.EncodeToPNG());
            }

            float[] fractions = { 0.0f, 0.2f, 0.4f, 0.6f, 0.8f };
            for (int i = 0; i < fractions.Length; i++)
            {
                float distance = track.TotalLength * fractions[i];
                int index = track.GetIndexAtDistance(distance);
                Vector3 position = track.GetPointAtDistance(distance) + track.GetRight(index) * -2.5f;
                Quaternion rotation = Quaternion.LookRotation(track.GetTangentAtDistance(distance), Vector3.up);
                car.transform.SetPositionAndRotation(position, rotation);

                // Камера погони: позади и выше машины, взгляд на капот.
                cameraObject.transform.SetPositionAndRotation(
                    position + rotation * new Vector3(0f, 2.6f, -7.5f),
                    rotation * Quaternion.Euler(12f, 0f, 0f));

                string file = Path.Combine(outputFolder, $"{prefix}_{i + 1:00}.png");
                RenderTo(file);
                Debug.Log($"SHOT_SAVED {file} distance={distance:F0}m");
            }

            // Вид сверху на всю трассу.
            var bounds = new Bounds(track.GetPoint(0), Vector3.zero);
            for (int i = 0; i < track.Count; i += 10) bounds.Encapsulate(track.GetPoint(i));
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(bounds.extents.z, bounds.extents.x * Height / Width) * 1.15f;
            cameraObject.transform.SetPositionAndRotation(bounds.center + Vector3.up * 800f, Quaternion.Euler(90f, 0f, 0f));
            string overview = Path.Combine(outputFolder, $"{prefix}_overview.png");
            RenderTo(overview);
            Debug.Log($"SHOT_SAVED {overview}");

            UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(renderTexture);
            UnityEngine.Object.DestroyImmediate(texture);
            Debug.Log("SHOT_DONE");
        }
    }
}