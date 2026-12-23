using Game.Car;
using Game.Track;
using UnityEngine;

namespace Game.AI
{
    /// <summary>
    /// Простой водитель: держится осевой линии трассы и сбрасывает скорость перед поворотами.
    /// Руль — по схеме Стэнли: упреждение по кривизне, ошибка курса и боковое смещение.
    /// Используется в тестах и как основа ИИ-соперников.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class AutopilotDriver : MonoBehaviour
    {
        [SerializeField] private TrackPath track;
        [SerializeField] private float maxSpeedKmh = 180f;
        [SerializeField] private float lateralAcceleration = 6.5f;
        [SerializeField] private float brakingDeceleration = 7f;
        [SerializeField] private float brakeLookAhead = 160f;
        [SerializeField] private float brakeLookAheadStep = 8f;
        [SerializeField] private float lateralGain = 2f;
        [SerializeField] private float speedFloor = 4f;
        [SerializeField] private float understeer = 0.0012f;
        [SerializeField] private float stuckSpeed = 1f;
        [SerializeField] private float stuckTime = 1.5f;
        [SerializeField] private float reverseTime = 2f;

        private ICarController _car;
        private Rigidbody _body;
        private int _hint = -1;
        private float _stuckTimer;
        private float _reverseTimer;

        // Телеметрия для отладки и тестов.
        public float Steer { get; private set; }
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public float TargetSpeedKmh { get; private set; }
        public float LateralOffset { get; private set; }
        public float HeadingErrorDeg { get; private set; }

        protected ICarController Car => _car;
        protected float Speed => _body != null ? _body.linearVelocity.magnitude : 0f;
        protected float CurrentProgress { get; private set; }
        protected int CurrentIndex { get; private set; }

        public TrackPath Track => track;
        public void SetTrack(TrackPath value) => track = value;
        public void SetMaxSpeedKmh(float value) => maxSpeedKmh = value;
        public void SetLateralAcceleration(float value) => lateralAcceleration = value;

        /// <summary>Разрешено ли управлять машиной. Соперник до старта держит ручной тормоз.</summary>
        protected virtual bool CanDrive => true;

        /// <summary>Отъехать назад на указанное время (объезд препятствия).</summary>
        protected void RequestReverse(float seconds)
        {
            _stuckTimer = 0f;
            _reverseTimer = Mathf.Max(_reverseTimer, seconds);
        }

        /// <summary>Желаемое смещение от осевой линии вправо в метрах (для объезда).</summary>
        protected virtual float TargetLateralOffset => 0f;

        /// <summary>Позволяет изменить целевую скорость (например, из-за машины впереди).</summary>
        protected virtual float AdjustTargetSpeed(float targetSpeed) => targetSpeed;

        /// <summary>Вызывается каждый физический шаг перед расчётом управления.</summary>
        protected virtual void OnFixedUpdate(float dt) { }

        // Кривизна траектории при смещении от осевой линии: k' = k / (1 + k·o), где o — смещение вправо.
        // Ближе к внутренней стене поворот круче, поэтому скорость там должна быть ниже.
        private static float CurvatureAtOffset(float curvature, float lateralOffset)
        {
            return curvature / Mathf.Max(0.3f, 1f + curvature * lateralOffset);
        }

        private void Awake()
        {
            _car = GetComponent<ICarController>();
            _body = GetComponent<Rigidbody>();
        }

        private void FixedUpdate()
        {
            if (track == null || track.Count == 0 || _car == null || _body == null) return;

            if (!CanDrive)
            {
                Steer = 0f;
                Throttle = 0f;
                Brake = 0f;
                TargetSpeedKmh = 0f;
                _car.SetInput(0f, 0f, 0f, true, false);
                return;
            }

            float dt = Time.fixedDeltaTime;
            OnFixedUpdate(dt);

            float speed = Speed;
            float progress = track.GetProgress(transform.position, ref _hint);
            int index = track.GetClosestIndex(transform.position, _hint);
            CurrentProgress = progress;
            CurrentIndex = index;

            // Руль по схеме Стэнли.
            Vector3 pathPoint = track.GetPoint(index);
            Vector3 tangent = track.GetTangent(index);
            Vector3 right = track.GetRight(index);
            Vector3 toCar = transform.position - pathPoint;
            toCar.y = 0f;
            float lateral = Vector3.Dot(toCar, right);

            Vector3 forward = transform.forward;
            forward.y = 0f;
            float headingError = 0f;
            if (forward.sqrMagnitude > 0.01f)
            {
                float sinHeading = Vector3.Cross(tangent, forward.normalized).y;
                headingError = Mathf.Asin(Mathf.Clamp(sinHeading, -1f, 1f));
            }

            float curvature = CurvatureAtOffset(track.GetCurvature(track.GetIndexAtDistance(progress + speed * 0.25f)), TargetLateralOffset);
            float delta = Mathf.Atan(_car.Wheelbase * curvature) * (1f + understeer * speed * speed)
                - headingError
                - Mathf.Atan(lateralGain * (lateral - TargetLateralOffset) / (speed + speedFloor));
            // delta — в радианах, MaxSteerAngle — в градусах.
            float steer = Mathf.Clamp(delta * Mathf.Rad2Deg / Mathf.Max(1f, _car.MaxSteerAngle), -1f, 1f);

            LateralOffset = lateral;
            HeadingErrorDeg = headingError * Mathf.Rad2Deg;

            // Скорость: минимум по кривизне впереди с учётом тормозного пути.
            float targetSpeed = maxSpeedKmh / 3.6f;
            for (float d = 0f; d <= brakeLookAhead; d += brakeLookAheadStep)
            {
                float k = Mathf.Abs(CurvatureAtOffset(track.GetCurvature(track.GetIndexAtDistance(progress + d)), TargetLateralOffset));
                if (k < 1e-4f) continue;
                float cornerSpeed = Mathf.Sqrt(lateralAcceleration / k);
                float allowed = Mathf.Sqrt(cornerSpeed * cornerSpeed + 2f * brakingDeceleration * d);
                targetSpeed = Mathf.Min(targetSpeed, allowed);
            }
            targetSpeed = AdjustTargetSpeed(targetSpeed);

            float throttle = 0f;
            float brake = 0f;
            if (speed < targetSpeed - 1f) throttle = 1f;
            else if (speed > targetSpeed + 2f) brake = Mathf.Clamp01((speed - targetSpeed) / 8f);

            Steer = steer;
            Throttle = throttle;
            Brake = brake;
            TargetSpeedKmh = targetSpeed * 3.6f;

            // Застрял — отъезжаем назад с обратным рулём: так нос разворачивается к трассе, а не в стену.
            if (_reverseTimer > 0f)
            {
                _reverseTimer -= dt;
                _car.SetInput(0f, 1f, -steer, false, false);
                return;
            }

            if (throttle > 0.5f && speed < stuckSpeed)
            {
                _stuckTimer += dt;
                if (_stuckTimer > stuckTime)
                {
                    _stuckTimer = 0f;
                    _reverseTimer = reverseTime;
                }
            }
            else
            {
                _stuckTimer = 0f;
            }

            _car.SetInput(throttle, brake, steer, false, false);
        }
    }
}