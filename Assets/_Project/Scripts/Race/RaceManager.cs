using System;
using System.Collections.Generic;
using Game.AI;
using Game.Car;
using Game.Core;
using Game.Track;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Game.Race
{
    public enum RaceState
    {
        Grid,
        Countdown,
        Racing,
        Finished
    }

    public class Racer
    {
        public string Name;
        public LapTracker Tracker;
        public ICarController Car;
        public CarInput Input;
        public bool IsPlayer;
        public bool Finished;
        public float FinishTime;
        public int Position = 1;
    }

    /// <summary>
    /// Ведёт гонку: стартовая решётка, отсчёт, заезд, финиш, позиции, пауза, рестарт.
    /// </summary>
    public class RaceManager : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private GameObject[] opponentPrefabs;
        [SerializeField] private string menuSceneName = "Menu";
        [SerializeField] private float goBannerSeconds = 1.5f;
        [SerializeField] private string[] opponentNames = { "Рэй", "Ника", "Тень", "Вектор", "Искра", "Торпеда", "Блик" };

        private readonly List<Racer> _racers = new List<Racer>();
        private readonly List<Racer> _sorted = new List<Racer>();
        private InputAction _pauseAction;
        private float _goBanner;

        public RaceState State { get; private set; } = RaceState.Grid;
        public float CountdownRemaining { get; private set; }
        public float RaceTime { get; private set; }
        public bool IsPaused { get; private set; }
        public int TotalLaps { get; private set; } = 3;
        public IReadOnlyList<Racer> Racers => _racers;
        public Racer Player { get; private set; }
        public bool ShowGoBanner => _goBanner > 0f;

        public event Action<RaceState> StateChanged;
        public event Action PauseChanged;

        private void Awake()
        {
            TotalLaps = Mathf.Max(1, GameSettings.Laps);
            CountdownRemaining = Mathf.Max(0.1f, GameSettings.CountdownSeconds);
            SpawnOpponents();
            CollectRacers();
        }

        private void OnEnable()
        {
            if (actions == null) return;
            var map = actions.FindActionMap("Driving", false);
            if (map == null) return;
            _pauseAction = map.FindAction("Pause");
            if (_pauseAction != null) _pauseAction.performed += OnPausePerformed;
            map.Enable();
        }

        private void OnDisable()
        {
            if (_pauseAction != null) _pauseAction.performed -= OnPausePerformed;
            Time.timeScale = 1f;
        }

        private void OnPausePerformed(InputAction.CallbackContext context)
        {
            TogglePause();
        }

        // Соперники создаются на стартовой решётке, игрок стартует последним.
        private void SpawnOpponents()
        {
            int count = Mathf.Clamp(GameSettings.Opponents, 0, 7);
            var track = FindAnyObjectByType<TrackPath>();
            if (count == 0 || opponentPrefabs == null || opponentPrefabs.Length == 0 || track == null) return;
            var grid = track.transform.Find("StartGrid");
            if (grid == null) return;

            var player = FindAnyObjectByType<CarInput>();
            int checkpoints = FindObjectsByType<Checkpoint>(FindObjectsSortMode.None).Length;
            for (int i = 0; i < count; i++)
            {
                var slot = grid.Find("GridSlot_" + i);
                var prefab = opponentPrefabs[i % opponentPrefabs.Length];
                if (slot == null || prefab == null) break;

                var car = Instantiate(prefab, slot.position + Vector3.up * 0.05f, slot.rotation);
                car.name = "Opponent_" + i;
                var input = car.GetComponent<CarInput>();
                if (input != null) DestroyImmediate(input);
                car.GetComponent<LapTracker>().SetTrack(track, checkpoints);

                var driver = car.AddComponent<AIDriver>();
                driver.SetTrack(track);
                float skill = 1f + UnityEngine.Random.Range(-0.04f, 0.04f);
                driver.Configure(this, opponentNames[i % opponentNames.Length], skill, GameSettings.Difficulty);
            }

            var playerSlot = grid.Find("GridSlot_" + count);
            if (player != null && playerSlot != null)
            {
                // Перенос машины игрока на своё место решётки — через контроллер, чтобы сбросить скорости.
                var playerCar = player.GetComponent<WheelColliderCarController>();
                if (playerCar != null) playerCar.ResetTo(playerSlot.position + Vector3.up * 0.05f, playerSlot.rotation);
                else player.transform.SetPositionAndRotation(playerSlot.position + Vector3.up * 0.05f, playerSlot.rotation);
                player.SetResetPose(playerSlot);
            }
        }

        private void CollectRacers()
        {
            _racers.Clear();
            foreach (var tracker in FindObjectsByType<LapTracker>(FindObjectsSortMode.None))
            {
                var input = tracker.GetComponent<CarInput>();
                var ai = tracker.GetComponent<AIDriver>();
                var racer = new Racer
                {
                    Name = input != null ? "Игрок" : (ai != null ? ai.DriverName : tracker.gameObject.name),
                    Tracker = tracker,
                    Car = tracker.GetComponent<ICarController>(),
                    Input = input,
                    IsPlayer = input != null
                };
                if (racer.IsPlayer) Player = racer;
                tracker.LapCompleted += (_, _) => OnRacerLap(racer);
                _racers.Add(racer);
            }
        }

        private void Update()
        {
            if (IsPaused) return;

            switch (State)
            {
                case RaceState.Grid:
                    HoldCars();
                    SetState(RaceState.Countdown);
                    break;

                case RaceState.Countdown:
                    HoldCars();
                    CountdownRemaining -= Time.deltaTime;
                    if (CountdownRemaining <= 0f)
                    {
                        _goBanner = goBannerSeconds;
                        ReleaseCars();
                        SetState(RaceState.Racing);
                    }
                    break;

                case RaceState.Racing:
                    RaceTime += Time.deltaTime;
                    if (_goBanner > 0f) _goBanner -= Time.deltaTime;
                    UpdatePositions();
                    break;

                case RaceState.Finished:
                    // Время продолжает идти: соперники финишируют позже игрока.
                    RaceTime += Time.deltaTime;
                    UpdatePositions();
                    break;
            }
        }

        private void SetState(RaceState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }

        private void HoldCars()
        {
            foreach (var racer in _racers)
            {
                if (racer.Input != null) racer.Input.enabled = false;
                // Держим ручным тормозом: нажатие тормоза на стоящей машине включило бы задний ход.
                racer.Car?.SetInput(0f, 0f, 0f, true, false);
            }
        }

        private void ReleaseCars()
        {
            foreach (var racer in _racers)
            {
                if (racer.Input != null) racer.Input.enabled = true;
            }
        }

        private void OnRacerLap(Racer racer)
        {
            if (racer.Finished || racer.Tracker.CompletedLaps < TotalLaps) return;
            racer.Finished = true;
            racer.FinishTime = RaceTime;
            if (racer.IsPlayer)
            {
                if (racer.Input != null) racer.Input.enabled = false;
                SetState(RaceState.Finished);
            }
        }

        private void UpdatePositions()
        {
            _sorted.Clear();
            _sorted.AddRange(_racers);
            _sorted.Sort((a, b) =>
            {
                if (a.Finished != b.Finished) return a.Finished ? -1 : 1;
                if (a.Finished) return a.FinishTime.CompareTo(b.FinishTime);
                return b.Tracker.Progress.CompareTo(a.Tracker.Progress);
            });
            for (int i = 0; i < _sorted.Count; i++) _sorted[i].Position = i + 1;
        }

        public void TogglePause()
        {
            if (State == RaceState.Finished) return;
            IsPaused = !IsPaused;
            Time.timeScale = IsPaused ? 0f : 1f;
            PauseChanged?.Invoke();
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void ExitToMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(menuSceneName);
        }
    }
}