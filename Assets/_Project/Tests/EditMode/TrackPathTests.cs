using Game.Track;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class TrackPathTests
    {
        private static TrackPath CreateCircle(float radius, int count)
        {
            var go = new GameObject("Track");
            var path = go.AddComponent<TrackPath>();
            var points = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float a = 2f * Mathf.PI * i / count;
                points[i] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
            path.SetPoints(points, 14f);
            return path;
        }

        [Test]
        public void TotalLength_MatchesCircleCircumference()
        {
            var path = CreateCircle(100f, 314);
            Assert.That(path.TotalLength, Is.EqualTo(2f * Mathf.PI * 100f).Within(1f));
            Object.DestroyImmediate(path.gameObject);
        }

        [Test]
        public void GetProgress_FindsNearestPoint()
        {
            var path = CreateCircle(100f, 360);
            int hint = -1;
            float progress = path.GetProgress(new Vector3(100f, 0f, 5f), ref hint);
            Assert.That(hint, Is.EqualTo(3).Within(1));
            Assert.That(progress, Is.EqualTo(5f).Within(2f));
            Object.DestroyImmediate(path.gameObject);
        }

        [Test]
        public void GetProgress_WrapsAroundStartLine()
        {
            var path = CreateCircle(100f, 628);
            int hint = -1;
            float progress = path.GetProgress(new Vector3(100f, 0f, -3f), ref hint);
            Assert.That(progress, Is.EqualTo(path.TotalLength - 3f).Within(2f));
            Object.DestroyImmediate(path.gameObject);
        }

        [Test]
        public void Curvature_MatchesCircleRadius()
        {
            var path = CreateCircle(100f, 628);
            Assert.That(Mathf.Abs(path.GetCurvature(100)), Is.EqualTo(1f / 100f).Within(0.001f));
            Object.DestroyImmediate(path.gameObject);
        }

        [Test]
        public void GetPointAtDistance_ReturnsPointOnCircle()
        {
            var path = CreateCircle(100f, 628);
            Vector3 point = path.GetPointAtDistance(path.TotalLength * 0.25f);
            Assert.That(new Vector2(point.x, point.z).magnitude, Is.EqualTo(100f).Within(0.5f));
            Object.DestroyImmediate(path.gameObject);
        }
    }
}
