using System.Text;
using Game.Track;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Tests
{
    public class TrackProgressContinuityTests
    {
        private static TrackPath OpenTrack()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Race.unity", OpenSceneMode.Single);
            return Object.FindAnyObjectByType<TrackPath>();
        }

        [Test]
        public void GetProgress_IsContinuousNearStartLine()
        {
            var path = OpenTrack();
            float total = path.TotalLength;
            foreach (float lateral in new[] { 0f, -5f, 5f })
            {
                int hint = -1;
                float previous = path.GetProgress(path.GetPointAtDistance(total - 30f), ref hint);
                var log = new StringBuilder();
                for (float d = total - 30f; d <= total + 30f; d += 0.1f)
                {
                    int index = path.GetIndexAtDistance(d);
                    Vector3 point = path.GetPointAtDistance(d) + path.GetRight(index) * lateral;
                    float now = path.GetProgress(point, ref hint);
                    float delta = now - previous;
                    if (delta < -total * 0.5f) delta += total;
                    if (delta < -0.05f || delta > 0.3f) log.AppendLine($"lateral={lateral} d={d:F1} progress={now:F2} delta={delta:F2} hint={hint}");
                    previous = now;
                }
                Assert.That(log.ToString(), Is.Empty, "Скачки расстояния у стартовой линии");
            }
        }

        [Test]
        public void GetProgress_DoesNotDependOnHintNearStartLine()
        {
            var path = OpenTrack();
            float total = path.TotalLength;
            var log = new StringBuilder();
            foreach (float lateral in new[] { 0f, -5f, 5f })
            {
                foreach (float offset in new[] { -1.9f, -1.5f, -1.2f, -1.0f, -0.5f, 0.5f, 1.5f })
                {
                    int index = path.GetIndexAtDistance(total + offset);
                    Vector3 point = path.GetPointAtDistance(total + offset) + path.GetRight(index) * lateral;
                    int freshHint = -1;
                    float expected = path.GetProgress(point, ref freshHint);
                    int hint = path.GetIndexAtDistance(total - 10f);
                    float actual = path.GetProgress(point, ref hint);
                    float difference = actual - expected;
                    if (difference < -total * 0.5f) difference += total;
                    if (difference > total * 0.5f) difference -= total;
                    if (Mathf.Abs(difference) > 0.05f)
                    {
                        log.AppendLine($"lateral={lateral} offset={offset:F1} expected={expected:F2} actual={actual:F2}");
                    }
                }
            }
            Assert.That(log.ToString(), Is.Empty, "Расстояние у линии зависит от подсказки");
        }
    }
}