using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.UI
{
    /// <summary>
    /// Главное меню: название и кнопки «Начать гонку» и «Выход».
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private string raceSceneName = "Race";

        private void Awake()
        {
            var canvas = UiFactory.CreateCanvas("MenuCanvas");
            var root = canvas.transform;

            var titleRect = UiFactory.CreateRect("Title", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1400f, 160f));
            UiFactory.CreateText("Value", titleRect, "Ночной город: гонка", 110f, TextAlignmentOptions.Center, Color.white);

            var start = UiFactory.CreateButton("Start", root, "Начать гонку", new Vector2(520f, 90f), StartRace);
            Place(start.transform, -20f);
            var quit = UiFactory.CreateButton("Quit", root, "Выход", new Vector2(520f, 90f), QuitGame);
            Place(quit.transform, -140f);
        }

        private static void Place(Transform button, float offsetY)
        {
            var rect = (RectTransform)button;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, offsetY);
        }

        public void StartRace()
        {
            GameSettings.ResetToDefaults();
            SceneManager.LoadScene(raceSceneName);
        }

        public void QuitGame()
        {
            Application.Quit();
        }
    }
}
