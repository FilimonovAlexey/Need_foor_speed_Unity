using Unity.Cinemachine;
using UnityEngine;

namespace Game.Race
{
    /// <summary>
    /// Расширение камеры погони: поднимает её, когда между камерой и игроком оказывается машина соперника,
    /// чтобы соперник не закрывал обзор.
    /// </summary>
    public class ChaseCameraGuard : CinemachineExtension
    {
        [SerializeField] private float corridorDepth = 9f;
        [SerializeField] private float corridorHalfWidth = 1.7f;
        [SerializeField] private float lookAtHeight = 1f;
        [SerializeField] private float lift = 2f;
        [SerializeField] private float liftSpeed = 5f;

        private RaceManager _race;
        private float _lift;

        protected override void PostPipelineStageCallback(
            CinemachineVirtualCameraBase vcam,
            CinemachineCore.Stage stage,
            ref CameraState state,
            float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Finalize) return;

            var target = vcam.Follow;
            if (target == null) return;
            if (_race == null) _race = FindAnyObjectByType<RaceManager>();

            bool blocked = false;
            if (_race != null)
            {
                foreach (var racer in _race.Racers)
                {
                    if (racer.Tracker == null || racer.Tracker.transform == target) continue;
                    Vector3 local = target.InverseTransformPoint(racer.Tracker.transform.position);
                    if (local.z < 0.5f && local.z > -corridorDepth && Mathf.Abs(local.x) < corridorHalfWidth)
                    {
                        blocked = true;
                        break;
                    }
                }
            }

            _lift = Mathf.MoveTowards(_lift, blocked ? lift : 0f, liftSpeed * Mathf.Max(0f, deltaTime));
            if (_lift <= 0f) return;

            // Поднимаем камеру и заново наводим на игрока, чтобы он остался в кадре.
            state.RawPosition += Vector3.up * _lift;
            Vector3 lookPoint = target.position + Vector3.up * lookAtHeight;
            Vector3 direction = lookPoint - state.RawPosition;
            if (direction.sqrMagnitude > 0.01f) state.RawOrientation = Quaternion.LookRotation(direction, Vector3.up);
        }
    }
}
