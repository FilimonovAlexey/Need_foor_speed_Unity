using System.Collections;
using Game.AI;
using Game.Car;
using Game.Core;
using Game.Race;
using Game.Track;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests
{
    public class CarPlayModeTests
    {
        private const string RaceScene = "Race";

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameSettings.ResetToDefaults();
        }

        // Загружает сцену гонки и дожидается старта: до него машины удерживаются на решётке.
        private static IEnumerator LoadRaceScene()
        {
            GameSettings.Opponents = 0;
            GameSettings.CountdownSeconds = 0.3f;
            SceneManager.LoadScene(RaceScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
            var race = Object.FindAnyObjectByType<RaceManager>();
            if (race != null)
            {
                while (race.State != RaceState.Racing) yield return null;
            }
        }

        private static WheelColliderCarController GetPlayerCar()
        {
            var car = Object.FindAnyObjectByType<WheelColliderCarController>();
            Assert.That(car, Is.Not.Null, "В сцене гонки нет машины");
            var input = car.GetComponent<CarInput>();
            if (input != null) input.enabled = false;
            return car;
        }

        private static IEnumerator WaitGameSeconds(float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Car_SettlesOnRoadWithoutInput()
        {
            yield return LoadRaceScene();
            var car = GetPlayerCar();
            yield return WaitGameSeconds(1.5f);

            Assert.That(car.transform.position.y, Is.EqualTo(0f).Within(0.25f), "Машина должна стоять на дороге");
            Assert.That(car.SpeedKmh, Is.LessThan(3f), "Машина не должна катиться без ввода");
            Assert.That(car.Gear, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Throttle_AcceleratesForward()
        {
            yield return LoadRaceScene();
            var car = GetPlayerCar();
            Vector3 startPosition = car.transform.position;
            Vector3 forward = car.transform.forward;

            car.SetInput(1f, 0f, 0f, false, false);
            yield return WaitGameSeconds(3f);

            Assert.That(car.SpeedKmh, Is.GreaterThan(30f), "Машина должна разгоняться");
            Assert.That(Vector3.Dot(car.transform.position - startPosition, forward), Is.GreaterThan(5f), "Машина должна ехать вперёд");
        }

        [UnityTest]
        public IEnumerator PositiveSteer_TurnsCarRight()
        {
            yield return LoadRaceScene();
            var car = GetPlayerCar();
            Vector3 initialRight = car.transform.right;

            car.SetInput(0.6f, 0f, 1f, false, false);
            yield return WaitGameSeconds(0.8f);

            Assert.That(
                Vector3.Dot(car.transform.forward, initialRight),
                Is.GreaterThan(0.15f),
                "При steer = +1 машина должна поворачивать вправо");
        }

        [UnityTest]
        public IEnumerator Autopilot_CompletesLap()
        {
            yield return LoadRaceScene();
            var car = GetPlayerCar();
            var track = Object.FindAnyObjectByType<TrackPath>();
            var tracker = car.GetComponent<LapTracker>();
            Assert.That(track, Is.Not.Null, "В сцене нет трассы");
            Assert.That(tracker, Is.Not.Null);

            var driver = car.gameObject.AddComponent<AutopilotDriver>();
            driver.SetTrack(track);

            var trace = new System.Text.StringBuilder();
            float nextTrace = 0f;
            Time.timeScale = 6f;
            float start = Time.realtimeSinceStartup;
            const float timeout = 90f;
            while (tracker.CompletedLaps < 1 && Time.realtimeSinceStartup - start < timeout)
            {
                if (nextTrace <= 0f)
                {
                    nextTrace = 2f;
                    Vector3 p = car.transform.position;
                    trace.AppendLine($"progress={tracker.Progress:F0} speed={car.SpeedKmh:F0} vTarget={driver.TargetSpeedKmh:F0} gear={car.Gear} pos=({p.x:F1},{p.y:F2},{p.z:F1}) yaw={car.transform.eulerAngles.y:F0} lat={driver.LateralOffset:F1} head={driver.HeadingErrorDeg:F1} steer={driver.Steer:F2} thr={driver.Throttle:F1} brk={driver.Brake:F1}");
                }
                nextTrace -= Time.deltaTime;
                yield return null;
            }

            Assert.That(
                tracker.CompletedLaps,
                Is.GreaterThanOrEqualTo(1),
                $"Машина не проехала круг: прогресс {tracker.Progress:F0} м из {track.TotalLength:F0} м, скорость {car.SpeedKmh:F0} км/ч. Последние замеры:\n{trace}");
        }
    }
}