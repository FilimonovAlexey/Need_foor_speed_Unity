using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.UI
{
    /// <summary>
    /// Главное меню: название, настройки заезда и кнопки «Начать гонку» и «Выход».
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private string raceSceneName = "Race";

        private static readonly int[] LapOptions = { 1, 3, 5 };
        private static readonly int[] OpponentOptions = { 1, 3, 5, 7 };

        private int _difficultyIndex = 1;
        private int _opponentIndex = 1;
        private int _lapIndex = 1;
        private TextMeshProUGUI _difficultyLabel;
        private TextMeshProUGUI _opponentLabel;
        private TextMeshProUGUI _lapLabel;

        private void Awake()
        {
            var canvas = UiFactory.CreateCanvas("MenuCanvas");
            var root = canvas.transform;

            var titleRect = UiFactory.CreateRect("Title", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1400f, 160f));
            UiFactory.CreateText("Value", titleRect, "Ночной город: гонка", 110f, TextAlignmentOptions.Center, Color.white);

            _difficultyLabel = AddOption(root, "Сложность", 120f, NextDifficulty);
            _opponentLabel = AddOption(root, "Соперники", 20f, NextOpponents);
            _lapLabel = AddOption(root, "Кругов", -80f, NextLaps);
            RefreshLabels();

            var start = UiFactory.CreateButton("Start", root, "Начать гонку", new Vector2(520f, 90f), StartRace);
            Place(start.transform, -220f);
            var quit = UiFactory.CreateButton("Quit", root, "Выход", new Vector2(520f, 90f), QuitGame);
            Place(quit.transform, -330f);
        }

        private TextMeshProUGUI AddOption(Transform root, string title, float offsetY, UnityEngine.Events.UnityAction onClick)
        {
            var button = UiFactory.CreateButton(title, root, title, new Vector2(520f, 80f), onClick);
            Place(button.transform, offsetY);
            var rect = (RectTransform)button.transform;
            var label = UiFactory.CreateText("Value", rect, title, 40f, TextAlignmentOptions.Center, Color.white);
            return label;
        }

        private static void Place(Transform button, float offsetY)
        {
            var rect = (RectTransform)button;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, offsetY);
        }

        private void NextDifficulty()
        {
            _difficultyIndex = (_difficultyIndex + 1) % GameSettings.DifficultyLevels.Length;
            RefreshLabels();
        }

        private void NextOpponents()
        {
            _opponentIndex = (_opponentIndex + 1) % OpponentOptions.Length;
            RefreshLabels();
        }

        private void NextLaps()
        {
            _lapIndex = (_lapIndex + 1) % LapOptions.Length;
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            _difficultyLabel.text = "Сложность: " + GameSettings.DifficultyNames[_difficultyIndex];
            _opponentLabel.text = "Соперники: " + OpponentOptions[_opponentIndex];
            _lapLabel.text = "Кругов: " + LapOptions[_lapIndex];
        }

        public void StartRace()
        {
            GameSettings.Difficulty = GameSettings.DifficultyLevels[_difficultyIndex];
            GameSettings.Opponents = OpponentOptions[_opponentIndex];
            GameSettings.Laps = LapOptions[_lapIndex];
            SceneManager.LoadScene(raceSceneName);
        }

        public void QuitGame()
        {
            Application.Quit();
        }
    }
}