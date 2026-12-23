using UnityEngine;

namespace Game.Car
{
    public enum DriveType
    {
        RearWheelDrive,
        AllWheelDrive,
        FrontWheelDrive
    }

    [CreateAssetMenu(fileName = "CarConfig", menuName = "Game/Car Config")]
    public class CarConfig : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "Машина";
        public float visualScale = 1.5f;

        [Header("Body")]
        public float mass = 1300f;
        public Vector3 centerOfMassOffset = new Vector3(0f, 0.15f, 0f);

        [Header("Engine")]
        public float idleRpm = 900f;
        public float maxRpm = 7500f;
        public float launchRpm = 3000f;
        public float peakTorque = 420f;
        public AnimationCurve torqueCurve = new AnimationCurve(
            new Keyframe(0f, 0.55f),
            new Keyframe(0.35f, 0.9f),
            new Keyframe(0.7f, 1f),
            new Keyframe(1f, 0.8f));
        public float engineBrakeTorque = 60f;
        public float[] gearRatios = { 3.4f, 2.2f, 1.5f, 1.1f, 0.85f, 0.7f };
        public float reverseRatio = 3.2f;
        public float finalDrive = 3.7f;
        public float shiftUpRpm = 6800f;
        public float shiftDownRpm = 3200f;
        public float shiftTime = 0.22f;
        public float drivetrainEfficiency = 0.9f;
        public DriveType driveType = DriveType.RearWheelDrive;

        [Header("Wheels")]
        public float wheelRadius = 0.45f;
        public float suspensionDistance = 0.25f;
        public float suspensionSpring = 60000f;
        public float suspensionDamper = 5000f;
        public float suspensionTargetPosition = 0.5f;
        public float forwardFrictionStiffness = 1.3f;
        public float sidewaysFrictionStiffness = 1.6f;
        public float tractionControlSlip = 2.5f;

        [Header("Steering")]
        public float maxSteerAngle = 32f;
        public float steerSpeed = 5f;
        public float steerReferenceSpeedKmh = 180f;
        public float highSpeedSteerFactor = 0.3f;

        [Header("Brakes")]
        public float brakeTorque = 4200f;
        public float frontBrakeBias = 0.6f;
        public float handbrakeTorque = 6000f;
        [Range(0.1f, 1f)] public float handbrakeRearGrip = 0.45f;

        [Header("Aerodynamics")]
        public float dragCoefficient = 0.75f;
        public float downforce = 1.0f;

        [Header("Nitro")]
        public float nitroCapacity = 100f;
        public float nitroForce = 8000f;
        public float nitroDrainPerSecond = 25f;
        public float nitroRegenPerSecond = 5f;

        [Header("Stats (0..1)")]
        [Range(0f, 1f)] public float statSpeed = 0.5f;
        [Range(0f, 1f)] public float statAcceleration = 0.5f;
        [Range(0f, 1f)] public float statHandling = 0.5f;
        [Range(0f, 1f)] public float statDrift = 0.5f;
    }
}
