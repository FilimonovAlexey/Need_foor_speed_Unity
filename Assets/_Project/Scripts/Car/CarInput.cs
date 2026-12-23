using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Car
{
    /// <summary>
    /// Ввод игрока через Input System. ИИ и тесты управляют машиной напрямую через ICarController.
    /// </summary>
    [RequireComponent(typeof(WheelColliderCarController))]
    public class CarInput : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private string actionMapName = "Driving";
        [SerializeField] private Transform resetPose;

        private InputActionMap _map;
        private InputAction _steer;
        private InputAction _throttle;
        private InputAction _brake;
        private InputAction _handbrake;
        private InputAction _nitro;
        private InputAction _reset;
        private ICarController _car;

        public void SetResetPose(Transform pose) => resetPose = pose;

        private void Awake()
        {
            _car = GetComponent<ICarController>();
        }

        private void OnEnable()
        {
            if (actions == null) return;
            _map = actions.FindActionMap(actionMapName, false);
            if (_map == null) return;
            _steer = _map.FindAction("Steer");
            _throttle = _map.FindAction("Throttle");
            _brake = _map.FindAction("Brake");
            _handbrake = _map.FindAction("Handbrake");
            _nitro = _map.FindAction("Nitro");
            _reset = _map.FindAction("Reset");
            _map.Enable();
        }

        private void OnDisable()
        {
            // Карта действий общая для игрока и менеджера гонки (пауза), поэтому не выключаем её:
            // отключение одного компонента лишало бы ввода остальные.
            _map = null;
        }

        private void Update()
        {
            if (_map == null || _car == null) return;
            if (_reset != null && _reset.WasPressedThisFrame() && resetPose != null)
            {
                _car.ResetTo(resetPose);
                return;
            }
            _car.SetInput(
                _throttle != null ? _throttle.ReadValue<float>() : 0f,
                _brake != null ? _brake.ReadValue<float>() : 0f,
                _steer != null ? _steer.ReadValue<float>() : 0f,
                _handbrake != null && _handbrake.IsPressed(),
                _nitro != null && _nitro.IsPressed());
        }
    }
}
