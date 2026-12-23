using System.Text;
using Game.Car;
using Game.Race;
using Game.Track;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Интерфейс гонки: скорость, обороты, передача, нитро, круг, позиция, время, миникарта,
    /// отсчёт, пауза и результаты. Собирается из кода при запуске сцены.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        private RaceManager _race;
        private WheelColliderCarController _playerCar;
        private TrackPath _track;
        private Minimap _minimap;

        private TextMeshProUGUI _speedText;
        private TextMeshProUGUI _gearText;
        private TextMeshProUGUI _lapText;
        private TextMeshProUGUI _positionText;
        private TextMeshProUGUI _lapTimeText;
        private TextMeshProUGUI _bestLapText;
        private TextMeshProUGUI _centerText;
        private TextMeshProUGUI _resultsText;
        private Image _rpmFill;
        private Image _nitroFill;
        private GameObject _resultsPanel;
        private GameObject _pausePanel;
        private bool _built;

        public bool ResultsVisible => _resultsPanel != null && _resultsPanel.activeSelf;
        public bool PauseVisible => _pausePanel != null && _pausePanel.activeSelf;
        public string SpeedText => _speedText != null ? _speedText.text : string.Empty;
        public string LapText => _lapText != null ? _lapText.text : string.Empty;
        public string PositionText => _positionText != null ? _positionText.text : string.Empty;
        public string CenterText => _centerText != null ? _centerText.text : string.Empty;

        private void Start()
        {
            _race = FindAnyObjectByType<RaceManager>();
            _track = FindAnyObjectByType<TrackPath>();
            foreach (var car in FindObjectsByType<WheelColliderCarController>(FindObjectsSortMode.None))
            {
                if (car.GetComponent<CarInput>() != null)
                {
                    _playerCar = car;
                    break;
                }
            }
            Build();
        }

        private void Build()
        {
            var canvas = UiFactory.CreateCanvas("HudCanvas");
            var root = canvas.transform;
            var white = Color.white;

            // Правый нижний угол: скорость, передача, обороты, нитро.
            var speedRect = UiFactory.CreateRect("Speed", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 60f), new Vector2(360f, 130f));
            _speedText = UiFactory.CreateText("Value", speedRect, "0", 110f, TextAlignmentOptions.BottomRight, white);
            var unitRect = UiFactory.CreateRect("Unit", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 190f), new Vector2(360f, 30f));
            UiFactory.CreateText("Label", unitRect, "км/ч", 26f, TextAlignmentOptions.TopRight, new Color(0.8f, 0.8f, 0.8f));

            var gearRect = UiFactory.CreateRect("Gear", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-450f, 60f), new Vector2(110f, 130f));
            _gearText = UiFactory.CreateText("Value", gearRect, "1", 110f, TextAlignmentOptions.Bottom, new Color(1f, 0.85f, 0.2f));

            var rpmRect = UiFactory.CreateRect("Rpm", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 232f), new Vector2(500f, 22f));
            _rpmFill = UiFactory.CreateBar("RpmBar", rpmRect, new Vector2(500f, 22f), new Color(0f, 0f, 0f, 0.6f), new Color(0.95f, 0.3f, 0.15f));

            var nitroRect = UiFactory.CreateRect("Nitro", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 264f), new Vector2(500f, 14f));
            _nitroFill = UiFactory.CreateBar("NitroBar", nitroRect, new Vector2(500f, 14f), new Color(0f, 0f, 0f, 0.6f), new Color(0.2f, 0.7f, 1f));

            // Левый верхний угол: круг и позиция.
            var lapRect = UiFactory.CreateRect("Lap", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -50f), new Vector2(500f, 60f));
            _lapText = UiFactory.CreateText("Value", lapRect, "Круг 1 / 3", 46f, TextAlignmentOptions.TopLeft, white);
            var positionRect = UiFactory.CreateRect("Position", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -115f), new Vector2(500f, 90f));
            _positionText = UiFactory.CreateText("Value", positionRect, "1 / 1", 76f, TextAlignmentOptions.TopLeft, new Color(1f, 0.85f, 0.2f));

            // Правый верхний угол: время круга и лучший круг.
            var lapTimeRect = UiFactory.CreateRect("LapTime", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -50f), new Vector2(500f, 60f));
            _lapTimeText = UiFactory.CreateText("Value", lapTimeRect, "00:00.00", 46f, TextAlignmentOptions.TopRight, white);
            var bestRect = UiFactory.CreateRect("BestLap", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -115f), new Vector2(500f, 40f));
            _bestLapText = UiFactory.CreateText("Value", bestRect, "Лучший --:--.--", 28f, TextAlignmentOptions.TopRight, new Color(0.8f, 0.8f, 0.8f));

            // Левый нижний угол: миникарта.
            var mapPanel = UiFactory.CreatePanel("MinimapPanel", root, new Color(0f, 0f, 0f, 0.45f));
            var mapRect = (RectTransform)mapPanel.transform;
            mapRect.anchorMin = new Vector2(0f, 0f);
            mapRect.anchorMax = new Vector2(0f, 0f);
            mapRect.pivot = new Vector2(0f, 0f);
            mapRect.anchoredPosition = new Vector2(60f, 60f);
            mapRect.sizeDelta = new Vector2(280f, 280f);
            mapPanel.raycastTarget = false;
            if (_track != null)
            {
                // У панели уже есть Image, поэтому RawImage миникарты кладём на отдельный дочерний объект.
                var mapImageRect = UiFactory.CreateRect("Minimap", mapPanel.transform, Vector2.zero, Vector2.zero, Vector2.zero, mapRect.sizeDelta);
                _minimap = mapPanel.gameObject.AddComponent<Minimap>();
                _minimap.Initialize(_track, mapImageRect);
                if (_race != null)
                {
                    foreach (var racer in _race.Racers)
                    {
                        _minimap.AddDot(racer.IsPlayer ? new Color(1f, 0.85f, 0.2f) : new Color(0.3f, 0.8f, 1f), racer.IsPlayer ? 14f : 10f);
                    }
                }
            }

            // Центр: отсчёт и надписи.
            var centerRect = UiFactory.CreateRect("Center", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 260f));
            _centerText = UiFactory.CreateText("Value", centerRect, string.Empty, 180f, TextAlignmentOptions.Center, white);

            BuildPausePanel(root);
            BuildResultsPanel(root);
            _built = true;
        }

        private void BuildPausePanel(Transform root)
        {
            var panel = UiFactory.CreatePanel("PausePanel", root, new Color(0f, 0f, 0f, 0.8f));
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(620f, 560f);
            UiFactory.CreateText("Title", rect, "Пауза", 72f, TextAlignmentOptions.Top, Color.white);
            PlaceButton(rect, "Продолжить", 40f, () => _race?.TogglePause());
            PlaceButton(rect, "Заново", -80f, () => _race?.Restart());
            PlaceButton(rect, "В меню", -200f, () => _race?.ExitToMenu());
            _pausePanel = panel.gameObject;
            _pausePanel.SetActive(false);
        }

        private void BuildResultsPanel(Transform root)
        {
            var panel = UiFactory.CreatePanel("ResultsPanel", root, new Color(0f, 0f, 0f, 0.85f));
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(900f, 640f);
            UiFactory.CreateText("Title", rect, "Результаты", 72f, TextAlignmentOptions.Top, Color.white);

            var textRect = UiFactory.CreateRect("Table", rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(820f, 300f));
            _resultsText = UiFactory.CreateText("Value", textRect, string.Empty, 44f, TextAlignmentOptions.TopLeft, Color.white);

            PlaceButton(rect, "Ещё раз", -200f, () => _race?.Restart());
            PlaceButton(rect, "В меню", -280f, () => _race?.ExitToMenu());
            _resultsPanel = panel.gameObject;
            _resultsPanel.SetActive(false);
        }

        private static void PlaceButton(Transform parent, string label, float offsetY, UnityEngine.Events.UnityAction onClick)
        {
            var button = UiFactory.CreateButton(label, parent, label, new Vector2(420f, 76f), onClick);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, offsetY);
        }

        private void Update()
        {
            if (_race == null || !_built) return;

            if (_playerCar != null)
            {
                _speedText.text = $"{_playerCar.SpeedKmh:0}";
                _gearText.text = _playerCar.Gear < 0 ? "R" : _playerCar.Gear.ToString();
                _rpmFill.fillAmount = _playerCar.RpmNormalized;
                _nitroFill.fillAmount = _playerCar.Config != null && _playerCar.Config.nitroCapacity > 0f
                    ? _playerCar.Nitro / _playerCar.Config.nitroCapacity
                    : 0f;
            }

            var player = _race.Player;
            if (player != null)
            {
                int lap = Mathf.Clamp(player.Tracker.CompletedLaps + 1, 1, _race.TotalLaps);
                _lapText.text = $"Круг {lap} / {_race.TotalLaps}";
                _positionText.text = $"{player.Position} / {_race.Racers.Count}";
                _lapTimeText.text = UiFactory.FormatTime(player.Tracker.Started ? player.Tracker.CurrentLapTime : 0f);
                _bestLapText.text = "Лучший " + UiFactory.FormatTime(player.Tracker.BestLapTime);
            }

            if (_minimap != null)
            {
                for (int i = 0; i < _race.Racers.Count; i++)
                {
                    _minimap.SetDotPosition(i, _race.Racers[i].Tracker.transform.position);
                }
            }

            switch (_race.State)
            {
                case RaceState.Countdown:
                    _centerText.text = Mathf.CeilToInt(_race.CountdownRemaining).ToString();
                    break;
                case RaceState.Racing:
                    _centerText.text = _race.ShowGoBanner ? "СТАРТ!" : string.Empty;
                    break;
                case RaceState.Finished:
                    _centerText.text = string.Empty;
                    break;
            }

            bool finished = _race.State == RaceState.Finished;
            if (finished)
            {
                // Таблица обновляется, пока соперники финишируют после игрока.
                _resultsText.text = BuildResultsText();
                if (!_resultsPanel.activeSelf) _resultsPanel.SetActive(true);
            }
            else if (_resultsPanel.activeSelf)
            {
                _resultsPanel.SetActive(false);
            }

            if (_pausePanel.activeSelf != _race.IsPaused) _pausePanel.SetActive(_race.IsPaused);
        }

        private string BuildResultsText()
        {
            var builder = new StringBuilder();
            var racers = new System.Collections.Generic.List<Racer>(_race.Racers);
            racers.Sort((a, b) => a.Position.CompareTo(b.Position));
            foreach (var racer in racers)
            {
                string time = racer.Finished ? UiFactory.FormatTime(racer.FinishTime) : "не финишировал";
                builder.AppendLine($"{racer.Position}.  {racer.Name}  —  {time}");
            }
            return builder.ToString();
        }
    }
}
