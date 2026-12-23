using UnityEngine;

namespace Game.Track
{
    [RequireComponent(typeof(BoxCollider))]
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField] private int index;

        public int Index => index;

        public void SetIndex(int value) => index = value;

        private void OnTriggerEnter(Collider other)
        {
            var tracker = other.GetComponentInParent<LapTracker>();
            if (tracker != null) tracker.PassCheckpoint(index);
        }
    }
}
