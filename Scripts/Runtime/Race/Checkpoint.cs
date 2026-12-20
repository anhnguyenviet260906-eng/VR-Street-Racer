using UnityEngine;

namespace VRRacing
{
    /// <summary>Điểm kiểm tra vòng đua trên đường (Trigger).</summary>
    [RequireComponent(typeof(Collider))]
    public class Checkpoint : MonoBehaviour
    {
        public int index;
        public LapManager lapManager;

        void Awake()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (lapManager == null) return;
            var car = other.GetComponentInParent<CarController>();
            if (car != null)
                lapManager.NotifyCheckpoint(car, index);
        }
    }
}
