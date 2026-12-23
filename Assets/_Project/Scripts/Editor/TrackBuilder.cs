using System.Collections.Generic;
using Game.Track;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Генерирует трассу из примитивов: полотно, стены, чекпоинты и стартовую решётку.
    /// </summary>
    public static class TrackBuilder
    {
        public const float DefaultWidth = 14f;
        public const float WallHeight = 1.2f;
        public const float WallColliderHeight = 4f;
        public const float WallOffset = 0.4f;
        public const float SampleSpacing = 2f;
        public const float CheckpointSpacing = 150f;
        public const int GridSlots = 8;

        public static Vector3[] SampleClosedCatmullRom(Vector3[] control, float spacing)
        {
            int n = control.Length;
            var result = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = control[(i - 1 + n) % n];
                Vector3 p1 = control[i];
                Vector3 p2 = control[(i + 1) % n];
                Vector3 p3 = control[(i + 2) % n];
                int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(p1, p2) / spacing));
                for (int s = 0; s < steps; s++)
                {
                    result.Add(CatmullRom(p0, p1, p2, p3, (float)s / steps));
                }
            }
            return result.ToArray();
        }

        // Центрипетальный Catmull-Rom (alpha = 0.5), форма Барри — Голдмана.
        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            const float alpha = 0.5f;
            float t0 = 0f;
            float t1 = t0 + Knot(p0, p1, alpha);
            float t2 = t1 + Knot(p1, p2, alpha);
            float t3 = t2 + Knot(p2, p3, alpha);
            float u = Mathf.Lerp(t1, t2, t);

            Vector3 a1 = ((t1 - u) / (t1 - t0)) * p0 + ((u - t0) / (t1 - t0)) * p1;
            Vector3 a2 = ((t2 - u) / (t2 - t1)) * p1 + ((u - t1) / (t2 - t1)) * p2;
            Vector3 a3 = ((t3 - u) / (t3 - t2)) * p2 + ((u - t2) / (t3 - t2)) * p3;
            Vector3 b1 = ((t2 - u) / (t2 - t0)) * a1 + ((u - t0) / (t2 - t0)) * a2;
            Vector3 b2 = ((t3 - u) / (t3 - t1)) * a2 + ((u - t1) / (t3 - t1)) * a3;
            return ((t2 - u) / (t2 - t1)) * b1 + ((u - t1) / (t2 - t1)) * b2;
        }

        private static float Knot(Vector3 a, Vector3 b, float alpha)
        {
            return Mathf.Pow(Mathf.Max(Vector3.Distance(a, b), 1e-4f), alpha);
        }

        public static TrackPath Build(
            Transform parent,
            Vector3[] control,
            float width,
            Material roadMaterial,
            Material wallMaterial,
            Material lineMaterial,
            string meshFolder,
            out int checkpointCount)
        {
            Vector3[] points = SampleClosedCatmullRom(control, SampleSpacing);
            var path = parent.gameObject.AddComponent<TrackPath>();
            path.SetPoints(points, width);

            var road = new GameObject("Road");
            road.transform.SetParent(parent, false);
            var roadMesh = SaveMesh(BuildRoadMesh(path), meshFolder + "/TrackRoad.asset");
            road.AddComponent<MeshFilter>().sharedMesh = roadMesh;
            road.AddComponent<MeshRenderer>().sharedMaterial = roadMaterial;
            road.AddComponent<MeshCollider>().sharedMesh = roadMesh;

            // Стены: видимая часть с двумя гранями и отдельный высокий коллайдер с одной гранью.
            var walls = new GameObject("Walls");
            walls.transform.SetParent(parent, false);
            var wallMesh = SaveMesh(BuildWallMesh(path, WallHeight, true), meshFolder + "/TrackWalls.asset");
            walls.AddComponent<MeshFilter>().sharedMesh = wallMesh;
            walls.AddComponent<MeshRenderer>().sharedMaterial = wallMaterial;
            var wallColliderMesh = SaveMesh(BuildWallMesh(path, WallColliderHeight, false), meshFolder + "/TrackWallsCollider.asset");
            walls.AddComponent<MeshCollider>().sharedMesh = wallColliderMesh;

            // Стартовая линия.
            Vector3 startTangent = path.GetTangent(0);
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = "StartLine";
            line.transform.SetParent(parent, false);
            line.transform.SetPositionAndRotation(path.GetPoint(0) + Vector3.up * 0.01f, Quaternion.LookRotation(startTangent, Vector3.up));
            line.transform.localScale = new Vector3(width, 0.02f, 0.6f);
            line.GetComponent<MeshRenderer>().sharedMaterial = lineMaterial;
            Object.DestroyImmediate(line.GetComponent<Collider>());

            // Чекпоинты.
            checkpointCount = Mathf.Max(2, Mathf.RoundToInt(path.TotalLength / CheckpointSpacing));
            var checkpoints = new GameObject("Checkpoints");
            checkpoints.transform.SetParent(parent, false);
            for (int i = 0; i < checkpointCount; i++)
            {
                float d = path.TotalLength * i / checkpointCount;
                Vector3 tangent = path.GetTangentAtDistance(d);
                var go = new GameObject("Checkpoint_" + i);
                go.transform.SetParent(checkpoints.transform, false);
                go.transform.SetPositionAndRotation(path.GetPointAtDistance(d) + Vector3.up * 2f, Quaternion.LookRotation(tangent, Vector3.up));
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(width + 4f, 4f, 1.5f);
                go.AddComponent<Checkpoint>().SetIndex(i);
            }

            // Стартовая решётка: два ряда по бокам от оси, позади стартовой линии.
            var grid = new GameObject("StartGrid");
            grid.transform.SetParent(parent, false);
            for (int i = 0; i < GridSlots; i++)
            {
                int row = i / 2;
                float side = (i % 2 == 0) ? -1f : 1f;
                float d = path.TotalLength - 8f - row * 8f;
                int index = path.GetIndexAtDistance(d);
                Vector3 position = path.GetPointAtDistance(d) + path.GetRight(index) * (side * 2.5f);
                var slot = new GameObject("GridSlot_" + i);
                slot.transform.SetParent(grid.transform, false);
                slot.transform.SetPositionAndRotation(position, Quaternion.LookRotation(path.GetTangentAtDistance(d), Vector3.up));
            }

            return path;
        }

        private static Mesh BuildRoadMesh(TrackPath path)
        {
            int n = path.Count;
            var vertices = new Vector3[n * 2];
            var uvs = new Vector2[n * 2];
            var triangles = new int[n * 6];
            float half = path.TrackWidth * 0.5f;

            for (int i = 0; i < n; i++)
            {
                Vector3 p = path.GetPoint(i);
                Vector3 r = path.GetRight(i);
                vertices[i * 2] = p - r * half;
                vertices[i * 2 + 1] = p + r * half;
                float v = path.GetDistance(i) / 8f;
                uvs[i * 2] = new Vector2(0f, v);
                uvs[i * 2 + 1] = new Vector2(1f, v);

                int j = (i + 1) % n;
                int left = i * 2;
                int right = i * 2 + 1;
                int nextLeft = j * 2;
                int nextRight = j * 2 + 1;
                // Нормали смотрят вверх.
                triangles[i * 6] = left;
                triangles[i * 6 + 1] = nextLeft;
                triangles[i * 6 + 2] = right;
                triangles[i * 6 + 3] = right;
                triangles[i * 6 + 4] = nextLeft;
                triangles[i * 6 + 5] = nextRight;
            }

            var mesh = new Mesh { name = "TrackRoad" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Стены по краям трассы. У видимой части две грани с собственными вершинами
        /// (внутренняя и внешняя), у коллайдера — только внутренняя грань, обращённая к дороге.
        /// </summary>
        private static Mesh BuildWallMesh(TrackPath path, float height, bool withOuterFace)
        {
            int n = path.Count;
            float offset = path.TrackWidth * 0.5f + WallOffset;
            var vertices = new List<Vector3>(n * 8);
            var triangles = new List<int>(n * 12);

            for (int side = 0; side < 2; side++)
            {
                float innerSign = side == 0 ? 1f : -1f;

                int innerStart = vertices.Count;
                AppendWallVertices(vertices, path, height, offset, side);
                AddWallStrip(triangles, vertices, innerStart, n, path, innerSign);

                if (!withOuterFace) continue;

                int outerStart = vertices.Count;
                AppendWallVertices(vertices, path, height, offset, side);
                AddWallStrip(triangles, vertices, outerStart, n, path, -innerSign);
            }

            var mesh = new Mesh { name = withOuterFace ? "TrackWalls" : "TrackWallsCollider" };
            mesh.vertices = vertices.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AppendWallVertices(List<Vector3> vertices, TrackPath path, float height, float offset, int side)
        {
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 p = path.GetPoint(i);
                Vector3 outward = path.GetRight(i) * (side == 0 ? -1f : 1f);
                Vector3 basePoint = p + outward * offset;
                vertices.Add(basePoint);
                vertices.Add(basePoint + Vector3.up * height);
            }
        }

        private static void AddWallStrip(List<int> triangles, List<Vector3> vertices, int start, int count, TrackPath path, float desiredNormalSign)
        {
            int first = triangles.Count;
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                int bottom0 = start + i * 2;
                int top0 = bottom0 + 1;
                int bottom1 = start + j * 2;
                int top1 = bottom1 + 1;
                triangles.Add(bottom0); triangles.Add(top0); triangles.Add(bottom1);
                triangles.Add(bottom1); triangles.Add(top0); triangles.Add(top1);
            }

            // Нормаль лицевой стороны в Unity: Cross(b - a, c - a). Она должна смотреть в нужную сторону.
            Vector3 a = vertices[triangles[first]];
            Vector3 b = vertices[triangles[first + 1]];
            Vector3 c = vertices[triangles[first + 2]];
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(normal, path.GetRight(0)) * desiredNormalSign < 0f)
            {
                for (int k = first; k < triangles.Count; k += 3)
                {
                    (triangles[k + 1], triangles[k + 2]) = (triangles[k + 2], triangles[k + 1]);
                }
            }
        }

        // Возвращает постоянный меш-ассет, который можно безопасно назначать сцене.
        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}