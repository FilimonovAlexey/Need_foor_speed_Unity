using UnityEngine;

namespace Game.Car
{
    /// <summary>
    /// Управление машиной. Игрок и ИИ подают одинаковые команды.
    /// steer: -1 — влево, +1 — вправо.
    /// </summary>
    public interface ICarController
    {
        float SpeedKmh { get; }
        float RpmNormalized { get; }
        int Gear { get; }
        float Nitro { get; }
        bool IsDrifting { get; }
        float Wheelbase { get; }
        float MaxSteerAngle { get; }
        void SetInput(float throttle, float brake, float steer, bool handbrake, bool nitro);
        void ResetTo(Transform pose);
    }
}
