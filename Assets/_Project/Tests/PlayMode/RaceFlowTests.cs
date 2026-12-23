using System.Collections;
using Game.AI;
using Game.Car;
using Game.Core;
using Game.Race;
using Game.Track;
using Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests
{
    public class RaceFlowTests
    {
        private const string MenuScene = "Menu";
        private const string RaceScene = "Race";

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameSettings.ResetToDefaults();
        }

        private static IEnumerator LoadScene(string sceneName)
        {
            GameSettings.Opponents = 0;
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitForScene(string sceneName, float timeout = 20f)
        {
            float start = Time.realtimeSinceStartup;
            while (SceneManager.GetActiveScene().name != sceneName && Time.realtimeSinceStartup - start < timeout)
            {
                yield return null;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Menu_StartRace_LoadsRaceScene()
        {
            yield return LoadScene(MenuScene);
            var menu = Object.FindAnyObjectByType<MainMenu>();
            Assert.That(menu, Is.Not.Null, "В сцене меню нет MainMenu");

            menu.StartRace();
            yield return WaitForScene(RaceScene);

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(RaceScene));
            Assert.That(Object.FindAnyObjectByType<RaceManager>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<HudView>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator Race_HoldsCarsDuringCountdown_ThenStarts()
        {
            GameSettings.CountdownSeconds = 1.5f;
            yield return LoadScene(RaceScene);
            var race = Object.FindAnyObjectByType<RaceManager>();
            var car = Object.FindAnyObjectByType<WheelColliderCarController>();
            Assert.That(race.State, Is.EqualTo(RaceState.Countdown));

            car.SetInput(1f, 0f, 0f, false, false);
            yield return new WaitForSeconds(0.8f);
            Assert.That(race.State, Is.EqualTo(RaceState.Countdown));
            Assert.That(car.SpeedKmh, Is.LessThan(1f), "До старта машина должна стоять");

            yield return new WaitUntil(() => race.State == RaceState.Racing);
            Assert.That(race.State, Is.EqualTo(RaceState.Racing));
        }

        [UnityTest]
        public IEnumerator Race_PauseStopsTime()
        {
            GameSettings.CountdownSeconds = 0.3f;
            yield return LoadScene(RaceScene);
            var race = Object.FindAnyObjectByType<RaceManager>();
            var hud = Object.FindAnyObjectByType<HudView>();
            yield return new WaitUntil(() => race.State == RaceState.Racing);

            race.TogglePause();
            yield return null;
            Assert.That(race.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(hud.PauseVisible, Is.True, "На паузе должна показываться панель паузы");

            float time = race.RaceTime;
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(race.RaceTime, Is.EqualTo(time), "На паузе время гонки не идёт");

            race.TogglePause();
            yield return null;
            Assert.That(race.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(hud.PauseVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator Hud_ShowsSpeedLapAndPosition()
        {
            GameSettings.CountdownSeconds = 0.3f;
            yield return LoadScene(RaceScene);
            var race = Object.FindAnyObjectByType<RaceManager>();
            var car = Object.FindAnyObjectByType<WheelColliderCarController>();
            var hud = Object.FindAnyObjectByType<HudView>();
            yield return new WaitUntil(() => race.State == RaceState.Racing);

            Assert.That(hud.LapText, Is.EqualTo("Круг 1 / 3"));
            Assert.That(hud.PositionText, Is.EqualTo("1 / 1"));

            car.GetComponent<CarInput>().enabled = false;
            car.SetInput(1f, 0f, 0f, false, false);
            yield return new WaitForSeconds(2.5f);

            Assert.That(car.SpeedKmh, Is.GreaterThan(30f));
            Assert.That(float.Parse(hud.SpeedText), Is.GreaterThan(30f), "Спидометр должен показывать скорость");
        }

        [UnityTest]
        public IEnumerator Progress_IsContinuousAcrossStartFinishLine()
        {
            GameSettings.Laps = 1;
            GameSettings.CountdownSeconds = 0.3f;
            yield return LoadScene(RaceScene);
            var race = Object.FindAnyObjectByType<RaceManager>();
            var car = Object.FindAnyObjectByType<WheelColliderCarController>();
            var track = Object.FindAnyObjectByType<TrackPath>();
            var tracker = race.Player.Tracker;
            yield return new WaitUntil(() => race.State == RaceState.Racing);

            car.GetComponent<CarInput>().enabled = false;
            var driver = car.gameObject.AddComponent<AutopilotDriver>();
            driver.SetTrack(track);

            Time.timeScale = 6f;
            var history = new System.Collections.Generic.List<string>();
            float last = tracker.Progress;
            history.Add($"p={last:F1} laps={tracker.CompletedLaps} passed={tracker.PassedCheckpoints} started={tracker.Started}");
            float worstJump = 0f;
            float worstDrop = 0f;
            string jumpInfo = string.Empty;
            float start = Time.realtimeSinceStartup;
            while (race.State != RaceState.Finished && Time.realtimeSinceStartup - start < 90f)
            {
                yield return null;
                float now = tracker.Progress;
                float delta = now - last;
                if (delta > worstJump)
                {
                    worstJump = delta;
                    jumpInfo = $"с {last:F1} до {now:F1} м, кругов завершено {tracker.CompletedLaps}, начат {tracker.Started}";
                }
                if (delta < worstDrop) worstDrop = delta;
                history.Add($"p={now:F1} laps={tracker.CompletedLaps} passed={tracker.PassedCheckpoints} started={tracker.Started}");
                if (history.Count > 14) history.RemoveAt(0);
                last = now;
            }
            Time.timeScale = 1f;

            string trace = string.Join(" | ", history);
            Assert.That(worstDrop, Is.GreaterThan(-1.5f), $"Прогресс не должен убывать: откат {worstDrop:F1} м. Последние замеры: {trace}");
            Assert.That(worstJump, Is.LessThan(12f), $"Прогресс не должен расти скачком: {worstJump:F1} м ({jumpInfo})");
            Assert.That(last, Is.EqualTo(track.TotalLength).Within(6f), "После круга прогресс должен быть равен длине трассы");
        }

        [UnityTest]
        public IEnumerator Race_FullCycle_Results_Restart_ExitToMenu()
        {
            GameSettings.Laps = 1;
            GameSettings.CountdownSeconds = 0.3f;
            yield return LoadScene(RaceScene);
            var race = Object.FindAnyObjectByType<RaceManager>();
            var car = Object.FindAnyObjectByType<WheelColliderCarController>();
            var track = Object.FindAnyObjectByType<TrackPath>();
            var hud = Object.FindAnyObjectByType<HudView>();
            yield return new WaitUntil(() => race.State == RaceState.Racing);

            car.GetComponent<CarInput>().enabled = false;
            var driver = car.gameObject.AddComponent<AutopilotDriver>();
            driver.SetTrack(track);

            Time.timeScale = 6f;
            float start = Time.realtimeSinceStartup;
            while (race.State != RaceState.Finished && Time.realtimeSinceStartup - start < 90f)
            {
                yield return null;
            }
            Time.timeScale = 1f;

            Assert.That(race.State, Is.EqualTo(RaceState.Finished), "После последнего круга гонка должна завершиться");
            yield return null;
            Assert.That(hud.ResultsVisible, Is.True, "После финиша должна показываться таблица результатов");
            Assert.That(race.Player.Finished, Is.True);
            Assert.That(race.Player.Position, Is.EqualTo(1));

            race.Restart();
            yield return null;
            yield return null;
            var restarted = Object.FindAnyObjectByType<RaceManager>();
            Assert.That(restarted, Is.Not.Null, "После рестарта сцена гонки должна загрузиться заново");
            Assert.That(restarted.State, Is.EqualTo(RaceState.Countdown));
            Assert.That(restarted.RaceTime, Is.EqualTo(0f));

            restarted.ExitToMenu();
            yield return WaitForScene(MenuScene);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(MenuScene));
        }
    }
}