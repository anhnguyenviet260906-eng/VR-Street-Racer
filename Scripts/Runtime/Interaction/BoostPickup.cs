using UnityEngine;

namespace VRRacing
{
    /// <summary>Item tăng tốc (Nitro orb) trên đường đua: chạm xe sẽ nạp Nitro + kích hoạt boost ngắn, tự hồi lại.</summary>
    [RequireComponent(typeof(Collider))]
    public class BoostPickup : MonoBehaviour
    {
        public float refillAmount = 55f;
        public float respawnDelay = 6f;
        public float spinSpeed = 110f;

        Collider m_Col;
        Renderer[] m_Renderers;
        Vector3 m_BasePos;
        bool m_Available = true;

        void Awake()
        {
            m_Col = GetComponent<Collider>();
            m_Col.isTrigger = true;
            m_Renderers = GetComponentsInChildren<Renderer>();
            m_BasePos = transform.position;
        }

        void Update()
        {
            if (!m_Available) return;
            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
            transform.position = m_BasePos + Vector3.up * (Mathf.Sin(Time.time * 2.6f) * 0.18f);
        }

        void OnTriggerEnter(Collider other)
        {
            if (!m_Available) return;
            var car = other.GetComponentInParent<CarController>();
            if (car == null) return;

            car.RefillBoost(refillAmount);
            car.TryActivateBoost();

            if (VehicleEntryExit.ActiveVehicle != null && VehicleEntryExit.ActiveVehicle.carController == car)
            {
                Haptics.Both(0.65f, 0.18f);
                Haptics.PhoneVibrate();
            }

            SetVisible(false);
            Invoke(nameof(Respawn), respawnDelay);
        }

        void Respawn() => SetVisible(true);

        void SetVisible(bool visible)
        {
            m_Available = visible;
            if (m_Col != null) m_Col.enabled = visible;
            foreach (var r in m_Renderers)
                if (r != null) r.enabled = visible;
        }
    }
}
