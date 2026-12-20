using System.Collections.Generic;
using UnityEngine;

namespace VRRacing
{
    /// <summary>
    /// Đoạn đường tăng tốc (Boost Pad) đặt sát mặt đường: xe chạy qua sẽ được đẩy tăng tốc ngay lập tức.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class BoostPad : MonoBehaviour
    {
        public float refillAmount = 45f;
        public float cooldownPerCar = 1.5f;

        readonly Dictionary<CarController, float> m_LastTriggerTime = new Dictionary<CarController, float>();
        Light m_PadLight;

        void Awake()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
            m_PadLight = GetComponentInChildren<Light>();
        }

        void Update()
        {
            if (m_PadLight != null)
                m_PadLight.intensity = 5.5f + Mathf.Sin(Time.time * 5f) * 2.0f;
        }

        void OnTriggerEnter(Collider other)
        {
            var car = other.GetComponentInParent<CarController>();
            if (car == null) return;

            if (m_LastTriggerTime.TryGetValue(car, out float t) && Time.time - t < cooldownPerCar)
                return;
            m_LastTriggerTime[car] = Time.time;

            car.RefillBoost(refillAmount);
            car.TryActivateBoost();

            if (VehicleEntryExit.ActiveVehicle != null && VehicleEntryExit.ActiveVehicle.carController == car)
            {
                Haptics.Both(0.55f, 0.16f);
                Haptics.PhoneVibrate();
            }
        }
    }
}
