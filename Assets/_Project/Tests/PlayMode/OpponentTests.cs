using System.Collections;
using System.Collections.Generic;
using System.Text;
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
    /// <summary>
    /// Проверки соперников: стартовая решётка, удержание до старта, проезд круга на всех сложностях,
    /// отсутствие застреваний и плотность результатов.
    /// </summary>
    public class OpponentTests
    {
        private const string RaceScene = "Race";

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameSettings.ResetToDefaults();
        }

        private static IEnumerator LoadRace(int opponents, float difficulty, float countdown)
        {
            GameSettings.Opponents = opponents;
            GameSettings.Difficulty = difficulty;
            GameSettings.Laps = 1;
            GameSettings.CountdownSeconds = countdown;
            SceneManager.LoadScene(RaceScene, LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static List<Racer> OpponentsOf(RaceManager race)
        {
            var list = new List<Racer>();
            foreach (var racer in race.Racers)
            {
                if (!racer.IsPlayer) list.Add(racer);
            }
            return list;
        }

        private static bool AllCompletedLap(List<Racer> racers)
        {
            foreach (var racer in racers)
            {
                if (racer.Tracker.CompletedLaps < 1) return false;
            }
            return true;
        }

        // Состояние машины одной строкой — для трассировки при падении теста.
        private static string Describe(Racer racer)
        {
            Vector3 p = racer.Tracker.transform.position;
            var pilot = racer.Tracker.GetComponent<AutopilotDriver>();
            string pilotInfo = pilot != null
                ? $", цель {pilot.TargetSpeedKmh:F0} км/ч, газ {pilot.Throttle:F1}, тормоз {pilot.Brake:F1}, смещение {pilot.LateralOffset:F1} м"
                : string.Empty;
            return $"{racer.Name}: прогресс {racer.Tracker.Progress:F0} м, кругов {racer.Tracker.CompletedLaps}, " +
                $"скорость {racer.Car.SpeedKmh:F1} км/ч{pilotInfo}, позиция ({p.x:F1}, {p.y:F2}, {p.z:F1})";
        }

        [UnityTest]
        public IEnumerator Opponents_SpawnOnGrid_PlayerStartsLast()
        {
            yield return LoadRace(3, 0.6f, 30f);
            var race = Object.FindAnyObjectByType<RaceManager>();
            Assert.That(race, Is.Not.Null, "В сцене гонки нет менеджера гонки");
            Assert.That(race.Racers.Count, Is.EqualTo(4), "Должно быть 4 участника: игрок и 3 соперника");

            var opponents = OpponentsOf(race);
            Assert.That(opponents.Count, Is.EqualTo(3));
            foreach (var opponent in opponents)
            {
                Assert.That(opponent.Tracker.GetComponent<AIDriver>(), Is.Not.Null, "У соперника должен быть AIDriver");
                Assert.That(opponent.Tracker.GetComponent<CarInput>(), Is.Null, "У соперника не должно быть ввода игрока");
                Assert.That(opponent.Car, Is.Not.Null, "У соперника должен быть контроллер машины");
                Assert.That(opponent.Name, Is.Not.EqualTo("Соперник"), "Сопернику должно быть задано имя");
            }

            Assert.That(race.Player, Is.Not.Null);
            Assert.That(race.Player.Tracker.GetComponent<CarInput>(), Is.Not.Null, "У игрока должен быть ввод");

            float playerProgress = race.Player.Tracker.Progress;
            Assert.That(playerProgress, Is.LessThan(-5f), "Решётка находится позади стартовой линии");
            foreach (var opponent in opponents)
            {
                Assert.That(
                    playerProgress,
                    Is.LessThanOrEqualTo(opponent.Tracker.Progress + 0.5f),
                    $"Игрок должен стартовать позади соперников: игрок {playerProgress:F1} м, {opponent.Name} {opponent.Tracker.Progress:F1} м");
            }
        }

        [UnityTest]
        public IEnumerator Opponents_HoldOnGridDuringCountdown()
        {
            yield return LoadRace(3, 0.6f, 1.5f);
            var race = Object.FindAnyObjectByType<RaceManager>();
            Assert.That(race.State, Is.EqualTo(RaceState.Countdown));

            var startPositions = new List<Vector3>();
            foreach (var racer in race.Racers) startPositions.Add(racer.Tracker.transform.position);

            var trace = new List<string>();
            float elapsed = 0f;
            float nextSample = 0f;
            while (elapsed < 1.0f)
            {
                elapsed += Time.deltaTime;
                if (elapsed >= nextSample)
                {
                    nextSample += 0.1f;
                    var line = new StringBuilder($"t={elapsed:F2}");
                    for (int i = 0; i < race.Racers.Count; i++)
                    {
                        var racer = race.Racers[i];
                        Vector3 p = racer.Tracker.transform.position;
                        line.Append($" | {racer.Name}: {racer.Car.SpeedKmh:F2} км/ч, сдвиг {Vector3.Distance(p, startPositions[i]):F2} м, y={p.y:F2}");
                    }
                    trace.Add(line.ToString());
                }
                yield return null;
            }

            Assert.That(race.State, Is.EqualTo(RaceState.Countdown));
            string traceText = string.Join("\n", trace);
            for (int i = 0; i < race.Racers.Count; i++)
            {
                var racer = race.Racers[i];
                Assert.That(racer.Car.SpeedKmh, Is.LessThan(1f), $"Машина «{racer.Name}» должна стоять до старта\n{traceText}");
                float moved = Vector3.Distance(racer.Tracker.transform.position, startPositions[i]);
                Assert.That(moved, Is.LessThan(0.5f), $"Машина «{racer.Name}» сдвинулась до старта на {moved:F2} м\n{traceText}");
            }

            yield return new WaitUntil(() => race.State == RaceState.Racing);
            Assert.That(race.State, Is.EqualTo(RaceState.Racing));
        }

        [UnityTest]
        public IEnumerator Opponents_CompleteLapOnEveryDifficulty()
        {
            foreach (float difficulty in GameSettings.DifficultyLevels)
            {
                yield return LoadRace(3, difficulty, 0.3f);
                var race = Object.FindAnyObjectByType<RaceManager>();
                yield return new WaitUntil(() => race.State == RaceState.Racing);
                var opponents = OpponentsOf(race);

                Time.timeScale = 6f;
                float start = Time.realtimeSinceStartup;
                while (!AllCompletedLap(opponents) && Time.realtimeSinceStartup - start < 120f)
                {
                    yield return null;
                }
                Time.timeScale = 1f;

                foreach (var opponent in opponents)
                {
                    float length = opponent.Tracker.Track.TotalLength;
                    Assert.That(
                        opponent.Tracker.CompletedLaps,
                        Is.GreaterThanOrEqualTo(1),
                        $"Сложность {difficulty}: «{opponent.Name}» не проехал круг — прогресс {opponent.Tracker.Progress:F0} м из {length:F0} м, скорость {opponent.Car.SpeedKmh:F0} км/ч");
                }
            }
        }

        [UnityTest]
        public IEnumerator Opponents_DoNotGetStuck()
        {
            yield return LoadRace(5, 0.6f, 0.3f);
            var race = Object.FindAnyObjectByType<RaceManager>();
            yield return new WaitUntil(() => race.State == RaceState.Racing);
            var opponents = OpponentsOf(race);

            const int windowSeconds = 12;
            var history = new Dictionary<Racer, Queue<float>>();
            foreach (var opponent in opponents) history[opponent] = new Queue<float>();
            var trace = new Queue<string>();

            Time.timeScale = 6f;
            float start = Time.realtimeSinceStartup;
            float nextSample = 0f;
            while (!AllCompletedLap(opponents) && Time.realtimeSinceStartup - start < 150f)
            {
                if (race.RaceTime >= nextSample)
                {
                    nextSample += 1f;
                    var line = new StringBuilder($"t={race.RaceTime:F0}");
                    foreach (var racer in race.Racers) line.Append(" | " + Describe(racer));
                    trace.Enqueue(line.ToString());
                    while (trace.Count > 24) trace.Dequeue();

                    foreach (var opponent in opponents)
                    {
                        var queue = history[opponent];
                        queue.Enqueue(opponent.Tracker.Progress);
                        if (queue.Count > windowSeconds) queue.Dequeue();
                        if (queue.Count < windowSeconds) continue;
                        float gain = opponent.Tracker.Progress - queue.Peek();
                        Assert.That(
                            gain,
                            Is.GreaterThan(2f),
                            $"«{opponent.Name}» застрял: за {windowSeconds} с прогресс вырос только на {gain:F1} м\n{string.Join("\n", trace)}");
                    }
                }
                yield return null;
            }
            Time.timeScale = 1f;

            foreach (var opponent in opponents)
            {
                Assert.That(opponent.Tracker.CompletedLaps, Is.GreaterThanOrEqualTo(1), $"«{opponent.Name}» не проехал круг");
            }
        }

        [UnityTest]
        public IEnumerator Race_WithOpponents_StaysTight()
        {
            yield return LoadRace(3, 0.6f, 0.3f);
            var race = Object.FindAnyObjectByType<RaceManager>();
            yield return new WaitUntil(() => race.State == RaceState.Racing);

            // Игроком управляет автопилот на тех же настройках, что и соперники средней сложности.
            var player = race.Player;
            player.Input.enabled = false;
            var driver = player.Tracker.gameObject.AddComponent<AutopilotDriver>();
            driver.SetTrack(player.Tracker.Track);

            var trace = new Queue<string>();
            float nextTrace = 0f;
            float gameTime = 0f;
            Time.timeScale = 6f;
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 150f)
            {
                gameTime += Time.deltaTime;
                if (gameTime >= nextTrace)
                {
                    nextTrace += 5f;
                    var line = new StringBuilder($"t={gameTime:F0}");
                    foreach (var racer in race.Racers) line.Append(" | " + Describe(racer) + $", финиш {racer.Finished}");
                    trace.Enqueue(line.ToString());
                    while (trace.Count > 40) trace.Dequeue();
                }

                bool allFinished = true;
                foreach (var racer in race.Racers)
                {
                    if (!racer.Finished) allFinished = false;
                }
                if (allFinished) break;
                yield return null;
            }
            Time.timeScale = 1f;

            float best = float.MaxValue;
            float worst = 0f;
            var times = new System.Text.StringBuilder();
            foreach (var racer in race.Racers)
            {
                Assert.That(racer.Finished, Is.True, $"«{racer.Name}» не финишировал: кругов {racer.Tracker.CompletedLaps}\n{string.Join("\n", trace)}");
                best = Mathf.Min(best, racer.FinishTime);
                worst = Mathf.Max(worst, racer.FinishTime);
                times.AppendLine($"{racer.Name}: {racer.FinishTime:F1} с, позиция {racer.Position}");
            }
            Debug.Log($"TIGHTNESS spread={worst - best:F1}s best={best:F1}s\n{times}");
            Assert.That(race.State, Is.EqualTo(RaceState.Finished));
            Assert.That(
                worst - best,
                Is.LessThan(25f),
                $"Разброс времени финиша {worst - best:F1} с при лучшем {best:F1} с — гонка не напряжённая:\n{times}");
        }
    }
}
