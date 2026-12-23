using UnityEngine;

namespace Game.Car
{
    /// <summary>
    /// Контроллер машины на встроенных WheelCollider: двигатель, автоматическая КПП,
    /// руль, тормоза, ручной тормоз, нитро, сопротивление воздуха и прижим.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class WheelColliderCarController : MonoBehaviour, ICarController
    {
        private const float AirDensity = 1.225f;
        private const float KmhPerMs = 3.6f;
        private const float RpmToRadPerSecond = 2f * Mathf.PI / 60f;

        [Header("Config")]
        [SerializeField] private CarConfig config;

        [Header("Physics")]
        [SerializeField] private Rigidbody body;
        [SerializeField] private WheelCollider wheelFrontLeft;
        [SerializeField] private WheelCollider wheelFrontRight;
        [SerializeField] private WheelCollider wheelRearLeft;
        [SerializeField] private WheelCollider wheelRearRight;

        [Header("Visuals")]
        [SerializeField] private Transform visualFrontLeft;
        [SerializeField] private Transform visualFrontRight;
        [SerializeField] private Transform visualRearLeft;
        [SerializeField] private Transform visualRearRight;

        private WheelCollider[] _allWheels;
        private WheelCollider[] _frontWheels;
        private WheelCollider[] _rearWheels;
        private WheelCollider[] _drivenWheels;

        private float _throttle;
        private float _brake;
        private float _steer;
        private bool _handbrake;
        private bool _nitro;

        private float _steerAngle;
        private float _rpm;
        private int _gear = 1;
        private float _shiftTimer;
        private float _nitroAmount;
        private float _reverseTimer;
        private float _appliedRearGrip = -1f;

        public CarConfig Config => config;
        public Rigidbody Body => body;
        public float SpeedKmh => body != null ? body.linearVelocity.magnitude * KmhPerMs : 0f;
        public float ForwardSpeed => body != null ? Vector3.Dot(body.linearVelocity, transform.forward) : 0f;
        public float Rpm => _rpm;
        public float RpmNormalized => config != null ? Mathf.Clamp01(_rpm / config.maxRpm) : 0f;
        public int Gear => _gear;
        public float Nitro => _nitroAmount;
        public bool IsDrifting { get; private set; }
        public float Wheelbase { get; private set; } = 2f;
        public float MaxSteerAngle { get; private set; } = 30f;

        public void SetConfig(CarConfig value)
        {
            config = value;
            ApplyConfig();
        }

        private void Awake()
        {
            if (body == null) body = GetComponent<Rigidbody>();
            _allWheels = new[] { wheelFrontLeft, wheelFrontRight, wheelRearLeft, wheelRearRight };
            _frontWheels = new[] { wheelFrontLeft, wheelFrontRight };
            _rearWheels = new[] { wheelRearLeft, wheelRearRight };
            if (wheelFrontLeft != null && wheelRearLeft != null)
            {
                Wheelbase = Mathf.Abs(wheelFrontLeft.transform.localPosition.z - wheelRearLeft.transform.localPosition.z);
            }
            ApplyConfig();
        }

        public void ApplyConfig()
        {
            if (config == null || body == null) return;

            body.mass = config.mass;
            body.centerOfMass = config.centerOfMassOffset;
            body.linearDamping = 0f;
            body.angularDamping = 0.05f;

            foreach (var wheel in _allWheels)
            {
                if (wheel == null) continue;
                wheel.radius = config.wheelRadius;
                wheel.suspensionDistance = config.suspensionDistance;
                wheel.suspensionSpring = new JointSpring
                {
                    spring = config.suspensionSpring,
                    damper = config.suspensionDamper,
                    targetPosition = config.suspensionTargetPosition
                };

                var forward = wheel.forwardFriction;
                forward.extremumSlip = 0.4f;
                forward.extremumValue = 1f;
                forward.asymptoteSlip = 0.8f;
                forward.asymptoteValue = 0.75f;
                forward.stiffness = config.forwardFrictionStiffness;
                wheel.forwardFriction = forward;

                var sideways = wheel.sidewaysFriction;
                sideways.extremumSlip = 0.25f;
                sideways.extremumValue = 1f;
                sideways.asymptoteSlip = 0.5f;
                sideways.asymptoteValue = 0.8f;
                sideways.stiffness = config.sidewaysFrictionStiffness;
                wheel.sidewaysFriction = sideways;
            }

            switch (config.driveType)
            {
                case DriveType.AllWheelDrive:
                    _drivenWheels = _allWheels;
                    break;
                case DriveType.FrontWheelDrive:
                    _drivenWheels = _frontWheels;
                    break;
                default:
                    _drivenWheels = _rearWheels;
                    break;
            }

            _appliedRearGrip = -1f;
            _nitroAmount = config.nitroCapacity;
            _rpm = config.idleRpm;
        }

        public void SetInput(float throttle, float brake, float steer, bool handbrake, bool nitro)
        {
            _throttle = Mathf.Clamp01(throttle);
            _brake = Mathf.Clamp01(brake);
            _steer = Mathf.Clamp(steer, -1f, 1f);
            _handbrake = handbrake;
            _nitro = nitro;
        }

        private void FixedUpdate()
        {
            if (config == null || body == null || _allWheels == null) return;

            float dt = Time.fixedDeltaTime;
            float forwardSpeed = ForwardSpeed;
            float speed = body.linearVelocity.magnitude;

            UpdateBrakes(speed);
            UpdateGearAndDrive(dt, forwardSpeed);
            UpdateSteering(dt, speed);
            UpdateAerodynamics(speed);
            UpdateNitro(dt);
            UpdateDriftState(speed);
        }

        private void UpdateBrakes(float speed)
        {
            // В реверсе «газ» тормозит, а «тормоз» едет назад.
            float brakeInput = _gear >= 1 ? _brake : _throttle;

            float front = brakeInput * config.brakeTorque * config.frontBrakeBias;
            float rear = brakeInput * config.brakeTorque * (1f - config.frontBrakeBias);
            if (_handbrake) rear = Mathf.Max(rear, config.handbrakeTorque);

            // ABS: не даём колёсам заблокироваться на скорости.
            if (speed > 3f && brakeInput > 0.1f)
            {
                front = ApplyAbs(wheelFrontLeft, front, speed);
                front = ApplyAbs(wheelFrontRight, front, speed);
                rear = ApplyAbs(wheelRearLeft, rear, speed);
                rear = ApplyAbs(wheelRearRight, rear, speed);
            }

            wheelFrontLeft.brakeTorque = front;
            wheelFrontRight.brakeTorque = front;
            wheelRearLeft.brakeTorque = rear;
            wheelRearRight.brakeTorque = rear;

            // Ручной тормоз снижает поперечное сцепление задних колёс — машина уходит в занос.
            float rearGrip = _handbrake ? config.sidewaysFrictionStiffness * config.handbrakeRearGrip : config.sidewaysFrictionStiffness;
            if (!Mathf.Approximately(rearGrip, _appliedRearGrip))
            {
                SetSidewaysStiffness(wheelRearLeft, rearGrip);
                SetSidewaysStiffness(wheelRearRight, rearGrip);
                _appliedRearGrip = rearGrip;
            }
        }

        private static float ApplyAbs(WheelCollider wheel, float torque, float speed)
        {
            float wheelSpeed = Mathf.Abs(wheel.rpm) * RpmToRadPerSecond * wheel.radius;
            return wheelSpeed < speed * 0.5f ? torque * 0.3f : torque;
        }

        private static void SetSidewaysStiffness(WheelCollider wheel, float stiffness)
        {
            var curve = wheel.sidewaysFriction;
            curve.stiffness = stiffness;
            wheel.sidewaysFriction = curve;
        }

        private void UpdateGearAndDrive(float dt, float forwardSpeed)
        {
            // Переключение «вперёд ↔ назад».
            if (_gear >= 1)
            {
                if (_brake > 0.1f && _throttle < 0.1f && forwardSpeed < 0.5f)
                {
                    _reverseTimer += dt;
                    if (_reverseTimer > 0.25f)
                    {
                        _gear = -1;
                        _reverseTimer = 0f;
                    }
                }
                else
                {
                    _reverseTimer = 0f;
                }
            }
            else if (_throttle > 0.1f && forwardSpeed > -0.5f)
            {
                _gear = 1;
            }

            float driveInput = _gear >= 1 ? _throttle : _brake;
            float direction = _gear >= 1 ? 1f : -1f;
            float gearRatio = _gear == -1
                ? config.reverseRatio
                : config.gearRatios[Mathf.Clamp(_gear - 1, 0, config.gearRatios.Length - 1)];
            float ratio = gearRatio * config.finalDrive;
            // Обороты, соответствующие скорости машины (без учёта пробуксовки) — по ним выбирается передача.
            float rpmFromSpeed = Mathf.Abs(forwardSpeed) / (2f * Mathf.PI * config.wheelRadius) * 60f * ratio;

            // Обороты двигателя по скорости ведущих колёс.
            int drivenCount = _drivenWheels.Length;
            float drivenRpm = 0f;
            foreach (var wheel in _drivenWheels) drivenRpm += Mathf.Abs(wheel.rpm);
            drivenRpm /= drivenCount;

            float engineRpm = drivenRpm * ratio;
            float minRpm = Mathf.Lerp(config.idleRpm, config.launchRpm, driveInput);
            float targetRpm = Mathf.Clamp(Mathf.Max(engineRpm, minRpm), config.idleRpm, config.maxRpm);
            _rpm = Mathf.Lerp(_rpm, targetRpm, 1f - Mathf.Exp(-dt * 12f));

            // Автоматическая коробка передач.
            if (_shiftTimer > 0f)
            {
                _shiftTimer -= dt;
            }
            else if (_gear >= 1)
            {
                if (rpmFromSpeed > config.shiftUpRpm && _gear < config.gearRatios.Length && driveInput > 0.1f)
                {
                    _gear++;
                    _shiftTimer = config.shiftTime;
                }
                else if (rpmFromSpeed < config.shiftDownRpm && _gear > 1)
                {
                    _gear--;
                    _shiftTimer = config.shiftTime * 0.5f;
                }
            }

            // Крутящий момент на колёсах.
            float wheelTorque = 0f;
            if (_shiftTimer <= 0f)
            {
                float torque = config.peakTorque
                    * config.torqueCurve.Evaluate(Mathf.InverseLerp(config.idleRpm, config.maxRpm, _rpm))
                    * driveInput;
                wheelTorque = torque * ratio * config.drivetrainEfficiency * direction;
            }
            float perWheel = wheelTorque / drivenCount;

            // Противобуксовочная система: при пробуксовке момент снижается.
            float wheelSurfaceSpeed = drivenRpm * RpmToRadPerSecond * config.wheelRadius;
            float allowed = Mathf.Abs(forwardSpeed) + config.tractionControlSlip;
            if (Mathf.Abs(wheelSurfaceSpeed) > allowed && Mathf.Sign(wheelSurfaceSpeed) == Mathf.Sign(perWheel))
            {
                perWheel *= Mathf.Clamp01(allowed / Mathf.Abs(wheelSurfaceSpeed));
            }

            foreach (var wheel in _allWheels) wheel.motorTorque = 0f;
            foreach (var wheel in _drivenWheels) wheel.motorTorque = perWheel;

            // Торможение двигателем.
            if (driveInput < 0.05f)
            {
                float engineBrake = config.engineBrakeTorque * _rpm / config.maxRpm / drivenCount;
                foreach (var wheel in _drivenWheels) wheel.brakeTorque += engineBrake;
            }
        }

        private void UpdateSteering(float dt, float speed)
        {
            float t = Mathf.Clamp01(speed * KmhPerMs / config.steerReferenceSpeedKmh);
            float maxSteer = Mathf.Lerp(config.maxSteerAngle, config.maxSteerAngle * config.highSpeedSteerFactor, t);
            MaxSteerAngle = maxSteer;
            float target = _steer * maxSteer;
            _steerAngle = Mathf.MoveTowards(_steerAngle, target, config.steerSpeed * maxSteer * dt);
            wheelFrontLeft.steerAngle = _steerAngle;
            wheelFrontRight.steerAngle = _steerAngle;
        }

        private void UpdateAerodynamics(float speed)
        {
            Vector3 velocity = body.linearVelocity;
            if (speed > 0.1f)
            {
                body.AddForce(-velocity / speed * (0.5f * AirDensity * config.dragCoefficient * speed * speed), ForceMode.Force);
            }
            body.AddForce(-transform.up * (config.downforce * speed * speed), ForceMode.Force);
        }

        private void UpdateNitro(float dt)
        {
            if (_nitro && _nitroAmount > 0f && _gear >= 1 && _throttle > 0.1f)
            {
                body.AddForce(transform.forward * config.nitroForce, ForceMode.Force);
                _nitroAmount = Mathf.Max(0f, _nitroAmount - config.nitroDrainPerSecond * dt);
            }
            else
            {
                _nitroAmount = Mathf.Min(config.nitroCapacity, _nitroAmount + config.nitroRegenPerSecond * dt);
            }
        }

        private void UpdateDriftState(float speed)
        {
            bool drifting = false;
            if (speed > 8f)
            {
                if (wheelRearLeft.GetGroundHit(out var left) && Mathf.Abs(left.sidewaysSlip) > 0.3f) drifting = true;
                else if (wheelRearRight.GetGroundHit(out var right) && Mathf.Abs(right.sidewaysSlip) > 0.3f) drifting = true;
            }
            IsDrifting = drifting;
        }

        private void LateUpdate()
        {
            UpdateVisual(wheelFrontLeft, visualFrontLeft);
            UpdateVisual(wheelFrontRight, visualFrontRight);
            UpdateVisual(wheelRearLeft, visualRearLeft);
            UpdateVisual(wheelRearRight, visualRearRight);
        }

        private static void UpdateVisual(WheelCollider wheel, Transform visual)
        {
            if (wheel == null || visual == null) return;
            wheel.GetWorldPose(out var position, out var rotation);
            visual.SetPositionAndRotation(position, rotation);
        }

        public void ResetTo(Transform pose)
        {
            if (pose == null) return;
            ResetTo(pose.position, pose.rotation);
        }

        public void ResetTo(Vector3 position, Quaternion rotation)
        {
            if (body == null) return;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position, rotation);
            _gear = 1;
            _rpm = config != null ? config.idleRpm : 0f;
            _shiftTimer = 0f;
            _steerAngle = 0f;
            _reverseTimer = 0f;
            // Метод может быть вызван до Awake контроллера — тогда колёса ещё не собраны.
            if (_allWheels != null)
            {
                foreach (var wheel in _allWheels)
                {
                    if (wheel == null) continue;
                    wheel.motorTorque = 0f;
                    wheel.brakeTorque = 0f;
                    wheel.steerAngle = 0f;
                    wheel.rotationSpeed = 0f;
                }
            }
            Physics.SyncTransforms();
        }
    }
}
