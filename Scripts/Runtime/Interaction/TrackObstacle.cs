using UnityEngine;

namespace VRRacing
{
    /// <summary>Vật cản vật lý (cọc tiêu / thùng dầu): va chạm bị văng, phát tiếng nổ nhẹ và rung tay cầm.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TrackObstacle : MonoBehaviour
    {
        public float minImpactSpeed = 2.5f;
        float m_LastSfxTime;

        void OnCollisionEnter(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (speed < minImpactSpeed || Time.time - m_LastSfxTime < 0.25f) return;
            m_LastSfxTime = Time.time;

            ProceduralSfx.PlayAt(ProceduralSfx.Crash, transform.position, Mathf.Clamp01(speed / 18f) * 0.85f);

            var car = collision.collider.GetComponentInParent<CarController>();
            if (car != null && VehicleEntryExit.ActiveVehicle != null && VehicleEntryExit.ActiveVehicle.carController == car)
            {
                float amp = Mathf.Clamp01(speed / 20f);
                Haptics.Both(amp, 0.16f);
                if (amp > 0.35f) Haptics.PhoneVibrate();
            }
        }
    }
}
