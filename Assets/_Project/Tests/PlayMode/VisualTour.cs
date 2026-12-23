using System.Collections;
using System.IO;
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
    /// Съёмка кадров гонки в режиме игры: пять мест трассы и экран результатов.
    /// Запускается вручную с графикой: -testFilter Game.Tests.VisualTour.CaptureRaceScreenshots
    /// </summary>
    public class VisualTour
    {
        private const int Width = 1280;
        private const int Height = 720;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameSettings.ResetToDefaults();
        }

        [UnityTest]
        [Explicit]
        public IEnumerator CaptureRaceScreenshots()
        {
            string prefix = System.Environment.GetEnvironmentVariable("SHOT_PREFIX");
            if (string.IsNullOrEmpty(prefix)) prefix = "stage";
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../docs/screenshots"));
            Directory.CreateDirectory(folder);

            GameSettings.Laps = 1;
            GameSettings.Opponents = 3;
            GameSettings.Difficulty = 0.6f;
            GameSettings.CountdownSeconds = 0.5f;
            SceneManager.LoadScene("Race", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var race = Object.FindAnyObjectByType<RaceManager>();
            var track = Object.FindAnyObjectByType<TrackPath>();
            var camera = Camera.main;
            Assert.That(race, Is.Not.Null);
            Assert.That(race.Player, Is.Not.Null, "В гонке нет игрока");
            Assert.That(track, Is.Not.Null);
            Assert.That(camera, Is.Not.Null);

            yield return new WaitUntil(() => race.State == RaceState.Racing);
            // Игроком управляет автопилот: машину берём из менеджера гонки, поиск мог вернуть соперника.
            var player = race.Player;
            player.Input.enabled = false;
            var driver = player.Tracker.gameObject.AddComponent<AutopilotDriver>();
            driver.SetTrack(track);

            float[] fractions = { 0.05f, 0.25f, 0.45f, 0.65f, 0.85f };
            for (int i = 0; i < fractions.Length; i++)
            {
                float target = track.TotalLength * fractions[i];
                Time.timeScale = 4f;
                float start = Time.realtimeSinceStartup;
                while (LapDistance(race, track) < target && race.State == RaceState.Racing && Time.realtimeSinceStartup - start < 60f)
                {
                    yield return null;
                }
                Time.timeScale = 1f;
                yield return null;
                string file = Path.Combine(folder, $"{prefix}_{i + 1:00}.png");
                Capture(camera, file);
                Debug.Log($"TOUR_SHOT {file} distance={LapDistance(race, track):F0}");
            }

            Time.timeScale = 4f;
            float finishStart = Time.realtimeSinceStartup;
            while (race.State != RaceState.Finished && Time.realtimeSinceStartup - finishStart < 60f)
            {
                yield return null;
            }
            Time.timeScale = 1f;
            // Ждём финиша соперников, чтобы в таблице были их времена (но не дольше 10 с).
            float wait = 0f;
            while (wait < 10f)
            {
                bool allFinished = true;
                foreach (var racer in race.Racers)
                {
                    if (!racer.Finished) allFinished = false;
                }
                if (allFinished) break;
                wait += Time.deltaTime;
                yield return null;
            }
            yield return null;
            string results = Path.Combine(folder, $"{prefix}_results.png");
            Capture(camera, results);
            Debug.Log($"TOUR_SHOT {results}");
            Debug.Log("TOUR_DONE");
        }

        // Расстояние внутри текущего круга: прогресс без учёта завершённых кругов.
        private static float LapDistance(RaceManager race, TrackPath track)
        {
            var tracker = race.Player.Tracker;
            return tracker.Progress - tracker.CompletedLaps * track.TotalLength;
        }

        private static void Capture(Camera camera, string file)
        {
            var renderTexture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4
            };
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            camera.targetTexture = renderTexture;
            camera.Render();
            camera.Render();
            RenderTexture.active = renderTexture;
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            texture.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            File.WriteAllBytes(file, texture.EncodeToPNG());
            Object.Destroy(renderTexture);
            Object.Destroy(texture);
        }
    }
}