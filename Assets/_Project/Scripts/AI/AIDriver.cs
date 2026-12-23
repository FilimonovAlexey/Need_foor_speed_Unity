using Game.Car;
using Game.Race;
using Game.Track;
using UnityEngine;

namespace Game.AI
{
    /// <summary>
    /// Соперник под управлением ИИ: едет по трассе, объезжает машины, подстраивается под игрока
    /// («резиновая лента») и изредка ошибается. Параметры задаются сложностью заезда.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class AIDriver : AutopilotDriver
    {
        [SerializeField] private float lookAheadDistance = 150f;
        [SerializeField] private float passDistance = 40f;
        [SerializeField] private float alongsideDistance = 6f;
        [SerializeField] private float aheadBlockedDistance = 10f;
        [SerializeField] private float passOffset = 3f;
        [SerializeField] private float laneClearance = 2.6f;
        [SerializeField] private float lateralChangeSpeed = 3f;
        [SerializeField] private float safeGap = 8f;
        [SerializeField] private float obstacleDeceleration = 6f;
        [SerializeField] private float mistakeExtraOffset = 0.8f;
        [SerializeField] private float creepSpeed = 4f;
        [SerializeField] private float blockedTime = 2f;
        [SerializeField] private float escapeTime = 4f;
        [SerializeField] private float reverseTime = 1.5f;
        [SerializeField] private float respawnTime = 6f;

        private readonly float[] _otherLaterals = new float[16];
        private RaceManager _race;
        private LapTracker _tracker;
        private int _otherCount;
        private float _offset;
        private float _bandStrength = 0.15f;
        private float _mistakeChance = 0.3f;
        private float _nextMistakeCheck = 15f;
        private float _mistakeDuration;
        private float _mistakeSide;
        private float _speedLimit = float.MaxValue;
        private float _blockedTimer;
        private float _escapeTimer;
        private bool _sideFree;
        private float _bestProgress = float.NegativeInfinity;
        private float _noProgressTimer;

        public string DriverName { get; private set; } = "Соперник";

        public void Configure(RaceManager race, string driverName, float skill, float difficulty)
        {
            _race = race;
            _tracker = GetComponent<LapTracker>();
            DriverName = driverName;
            SetMaxSpeedKmh(Mathf.Lerp(150f, 200f, difficulty) * skill);
            SetLateralAcceleration(Mathf.Lerp(5f, 7.5f, difficulty));
            _mistakeChance = Mathf.Lerp(0.7f, 0.15f, difficulty);
            _bandStrength = Mathf.Lerp(0.12f, 0.2f, difficulty);
            _nextMistakeCheck = Random.Range(10f, 25f);
            _bestProgress = float.NegativeInfinity;
        }

        // До старта соперник стоит на решётке; после финиша игрока продолжает ехать.
        protected override bool CanDrive =>
            _race == null || _race.State == RaceState.Racing || _race.State == RaceState.Finished;

        protected override float TargetLateralOffset => _offset;

        // Пройденная дистанция с учётом кругов — в тех же единицах, что и прогресс игрока.
        private float TotalProgress => _tracker != null ? _tracker.Progress : CurrentProgress;

        protected override void OnFixedUpdate(float dt)
        {
            UpdateAvoidance(dt);
            UpdateMistakes(dt);
            UpdateRespawn(dt);
        }

        protected override float AdjustTargetSpeed(float targetSpeed)
        {
            if (_race != null && _race.Player != null)
            {
                // «Резиновая лента»: отстал от игрока — прибавляю, сильно ушёл вперёд — сбрасываю.
                float gap = -GapTo(_race.Player);
                float band = Mathf.Clamp(gap / 250f, -1f, 1f);
                targetSpeed *= 1f - band * _bandStrength;
            }
            if (_mistakeDuration > 0f) targetSpeed *= 0.7f;

            float limit = _speedLimit;
            // Объезд остановившейся машины: еду вперёд на малой скорости, пока не смещусь в сторону.
            if (_escapeTimer > 0f && _sideFree) limit = Mathf.Max(limit, creepSpeed);
            return Mathf.Min(targetSpeed, limit);
        }

        private void UpdateAvoidance(float dt)
        {
            float desired = 0f;
            _speedLimit = float.MaxValue;
            _sideFree = false;
            _otherCount = 0;

            if (_race != null && Track != null)
            {
                float myLateral = LateralOffset;
                bool inLane = false;
                float inLaneRelative = 0f;
                bool centerBlocked = false;

                foreach (var other in _race.Racers)
                {
                    if (other.Tracker == null || other.Tracker.transform == transform) continue;
                    float gap = GapTo(other);
                    if (gap < -alongsideDistance || gap > lookAheadDistance) continue;

                    int otherIndex = Track.GetClosestIndex(other.Tracker.transform.position, -1);
                    Vector3 toOther = other.Tracker.transform.position - Track.GetPoint(otherIndex);
                    toOther.y = 0f;
                    float otherLateral = Vector3.Dot(toOther, Track.GetRight(otherIndex));
                    float relative = otherLateral - myLateral;
                    float otherSpeed = other.Car != null ? other.Car.SpeedKmh / 3.6f : 0f;

                    // Ограничивают только машины впереди в моей полосе: иначе два соседа
                    // блокируют друг друга и встают. Уходящая вперёд машина помехой не считается.
                    if (gap > 1f && Mathf.Abs(relative) < 2.4f && otherSpeed < Speed + 1f)
                    {
                        // Скорость, с которой успею затормозить до скорости машины впереди.
                        float room = Mathf.Max(0f, gap - safeGap);
                        _speedLimit = Mathf.Min(_speedLimit, Mathf.Sqrt(otherSpeed * otherSpeed + 2f * obstacleDeceleration * room));
                        if (gap < passDistance)
                        {
                            inLane = true;
                            inLaneRelative = relative;
                        }
                    }

                    // Машины рядом (от alongsideDistance позади до aheadBlockedDistance впереди) занимают полосы.
                    if (gap < aheadBlockedDistance && _otherCount < _otherLaterals.Length)
                    {
                        _otherLaterals[_otherCount++] = otherLateral;
                        if (Mathf.Abs(otherLateral) < laneClearance) centerBlocked = true;
                    }
                }

                if (inLane)
                {
                    // Объезд: сначала сторона, противоположная машине впереди.
                    float leaderLateral = myLateral + inLaneRelative;
                    bool preferLeft = inLaneRelative > 0f;
                    float first = preferLeft ? leaderLateral - passOffset : leaderLateral + passOffset;
                    float second = preferLeft ? leaderLateral + passOffset : leaderLateral - passOffset;
                    bool firstFree = IsLaneFree(first) && Mathf.Abs(first) <= LaneLimit;
                    bool secondFree = IsLaneFree(second) && Mathf.Abs(second) <= LaneLimit;
                    if (firstFree) desired = first;
                    else if (secondFree) desired = second;
                    else desired = myLateral;
                    _sideFree = firstFree || secondFree;
                }
                else if (centerBlocked)
                {
                    // Осевая занята машиной рядом — держу свою линию.
                    desired = myLateral;
                }

                desired = Mathf.Clamp(desired, -LaneLimit, LaneLimit);
            }

            _offset = Mathf.MoveTowards(_offset, desired, lateralChangeSpeed * dt);

            if (_escapeTimer > 0f) _escapeTimer -= dt;
            if (_speedLimit < 1f && Speed < 1f)
            {
                // Стою за остановившейся машиной: отъезжаю назад и объезжаю.
                _blockedTimer += dt;
                if (_blockedTimer > blockedTime)
                {
                    _blockedTimer = 0f;
                    if (_sideFree)
                    {
                        _escapeTimer = escapeTime;
                        RequestReverse(reverseTime);
                    }
                }
            }
            else
            {
                _blockedTimer = 0f;
            }
        }

        private void UpdateMistakes(float dt)
        {
            _nextMistakeCheck -= dt;
            if (_nextMistakeCheck <= 0f)
            {
                _nextMistakeCheck = Random.Range(15f, 35f);
                if (Random.value < _mistakeChance)
                {
                    _mistakeDuration = Random.Range(1.2f, 2.2f);
                    _mistakeSide = Random.value < 0.5f ? -1f : 1f;
                }
            }

            if (_mistakeDuration <= 0f) return;
            _mistakeDuration -= dt;
            // Ошибка: машина уходит в сторону и теряет скорость.
            float target = Mathf.Clamp(_mistakeSide * (passOffset + mistakeExtraOffset), -LaneLimit, LaneLimit);
            _offset = Mathf.MoveTowards(_offset, target, lateralChangeSpeed * dt);
        }

        // Расстояние до другой машины вдоль трассы (положительное — она впереди).
        // У стартовой линии прогресс перескакивает с конца круга на начало, поэтому разницу
        // приводим к диапазону ±полкруга: иначе машина на решётке кажется находящейся за кругом позади.
        private float GapTo(Racer other)
        {
            float gap = other.Tracker.Progress - TotalProgress;
            if (Track == null) return gap;
            float length = Track.TotalLength;
            if (gap < -length * 0.5f) gap += length;
            else if (gap > length * 0.5f) gap -= length;
            return gap;
        }

        // Страховка: если машина долго не продвигается вперёд, возвращаем её на осевую линию.
        private void UpdateRespawn(float dt)
        {
            if (Track == null) return;

            float progress = TotalProgress;
            if (progress > _bestProgress + 3f)
            {
                _bestProgress = progress;
                _noProgressTimer = 0f;
                return;
            }

            _noProgressTimer += dt;
            if (_noProgressTimer < respawnTime) return;
            _noProgressTimer = 0f;

            float distance = CurrentProgress;
            var car = GetComponent<WheelColliderCarController>();
            if (car != null)
            {
                car.ResetTo(
                    Track.GetPointAtDistance(distance) + Vector3.up * 0.05f,
                    Quaternion.LookRotation(Track.GetTangentAtDistance(distance), Vector3.up));
            }
            _offset = 0f;
            _bestProgress = TotalProgress;
        }

        // Свободна ли линия на указанном смещении от осевой: нет ли рядом машин ближе laneClearance.
        private bool IsLaneFree(float lateral)
        {
            for (int i = 0; i < _otherCount; i++)
            {
                if (Mathf.Abs(_otherLaterals[i] - lateral) < laneClearance) return false;
            }
            return true;
        }

        // Дальше этого смещения от осевой линии ехать нельзя: стена.
        private float LaneLimit => Track != null ? Track.TrackWidth * 0.5f - 2.8f : passOffset;
    }
}
