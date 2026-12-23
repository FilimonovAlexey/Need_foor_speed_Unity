using System;
using UnityEngine;

namespace Game.Track
{
    /// <summary>
    /// Считает круги и время по чекпоинтам, хранит пройденную дистанцию для позиций.
    /// </summary>
    public class LapTracker : MonoBehaviour
    {
        [SerializeField] private TrackPath track;
        [SerializeField] private int checkpointCount;
        [SerializeField] private float frontOffset = 1.85f;

        private int _hint = -1;

        public TrackPath Track => track;
        public int CompletedLaps { get; private set; }
        public int PassedCheckpoints { get; private set; }
        public bool Started { get; private set; }
        public float CurrentLapTime { get; private set; }
        public float LastLapTime { get; private set; }
        public float BestLapTime { get; private set; } = float.MaxValue;
        public float TotalTime { get; private set; }

        public event Action<LapTracker, float> LapCompleted;

        public void SetTrack(TrackPath value, int checkpoints)
        {
            track = value;
            checkpointCount = checkpoints;
        }

        /// <summary>
        /// Пройденная дистанция в метрах от стартовой линии с учётом кругов.
        /// До пересечения стартовой линии значение отрицательное.
        /// </summary>
        public float Progress
        {
            get
            {
                if (track == null || track.Count == 0) return 0f;
                // Прогресс считается по переднему бамперу: чекпоинт срабатывает, когда кузов касается линии.
                Vector3 front = transform.position + transform.forward * frontOffset;
                float d = track.GetProgress(front, ref _hint);
                // Чекпоинт линии срабатывает чуть раньше, чем бампер пересечёт её. Пока в текущем круге
                // не пройден ни один чекпоинт, а бампер ещё за линией (стартовая решётка или момент
                // засчитанного круга), расстояние отрицательное.
                if (PassedCheckpoints == 0 && d > track.TotalLength - 40f) d -= track.TotalLength;
                return CompletedLaps * track.TotalLength + d;
            }
        }

        private void Update()
        {
            if (!Started) return;
            CurrentLapTime += Time.deltaTime;
            TotalTime += Time.deltaTime;
        }

        public void PassCheckpoint(int index)
        {
            if (checkpointCount <= 0) return;

            if (index == 0)
            {
                if (!Started)
                {
                    Started = true;
                    CurrentLapTime = 0f;
                    PassedCheckpoints = 0;
                    return;
                }

                if (PassedCheckpoints >= checkpointCount - 1)
                {
                    CompletedLaps++;
                    LastLapTime = CurrentLapTime;
                    if (CurrentLapTime < BestLapTime) BestLapTime = CurrentLapTime;
                    CurrentLapTime = 0f;
                    PassedCheckpoints = 0;
                    LapCompleted?.Invoke(this, LastLapTime);
                }
            }
            else if (Started && index == PassedCheckpoints + 1)
            {
                PassedCheckpoints = index;
            }
        }
    }
}
