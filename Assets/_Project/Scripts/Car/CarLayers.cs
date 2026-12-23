using UnityEngine;

namespace Game.Car
{
    /// <summary>
    /// Слои машин. Кузов и колёса разнесены по слоям, чтобы машины контактировали только кузовами:
    /// колесо, ударившее в нижнюю кромку чужого кузова, подбрасывает машину, и она заезжает на соседнюю.
    /// </summary>
    public static class CarLayers
    {
        public const int Body = 8;
        public const int Wheel = 9;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void ApplyCollisionMatrix()
        {
            Physics.IgnoreLayerCollision(Body, Wheel, true);
            Physics.IgnoreLayerCollision(Wheel, Wheel, true);
        }
    }
}
