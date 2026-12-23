using Game.Track;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class LapTrackerTests
    {
        [Test]
        public void CountsLapOnlyWhenAllCheckpointsPassedInOrder()
        {
            var go = new GameObject("Car");
            var tracker = go.AddComponent<LapTracker>();
            tracker.SetTrack(null, 4);

            tracker.PassCheckpoint(0);
            Assert.That(tracker.Started, Is.True);
            Assert.That(tracker.CompletedLaps, Is.EqualTo(0));

            tracker.PassCheckpoint(2);
            Assert.That(tracker.PassedCheckpoints, Is.EqualTo(0), "Чекпоинт не по порядку должен игнорироваться");

            tracker.PassCheckpoint(1);
            tracker.PassCheckpoint(2);
            tracker.PassCheckpoint(3);
            tracker.PassCheckpoint(0);
            Assert.That(tracker.CompletedLaps, Is.EqualTo(1));

            tracker.PassCheckpoint(0);
            Assert.That(tracker.CompletedLaps, Is.EqualTo(1), "Круг без промежуточных чекпоинтов не засчитывается");

            Object.DestroyImmediate(go);
        }

        [Test]
        public void IgnoresCheckpointsBeforeStart()
        {
            var go = new GameObject("Car");
            var tracker = go.AddComponent<LapTracker>();
            tracker.SetTrack(null, 4);

            tracker.PassCheckpoint(1);
            tracker.PassCheckpoint(2);
            Assert.That(tracker.Started, Is.False);
            Assert.That(tracker.PassedCheckpoints, Is.EqualTo(0));

            Object.DestroyImmediate(go);
        }
    }
}
