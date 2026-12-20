using UnityEngine;

namespace VRRacing
{
    /// <summary>
    /// AI đua xe thông minh:
    ///  - Bám đường cong liên tục (Dynamic Pure-Pursuit theo vận tốc xe).
    ///  - Quét độ cong đường phía trước 20–45m để giảm tốc đúng lúc trước khi vào cua.
    ///  - Quét 5 tia phía trước + 2 tia hai bên hông để vượt xe khác an toàn, không ép hông hoặc đâm rào.
    ///  - Tự căn lại làn nếu tiến sát rào chắn, và tự đưa về tâm đường nếu bị kẹt.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class AICarController : MonoBehaviour
    {
        public Transform[] waypoints;
        public float waypointReachRadius = 15f;
        public float targetCruiseSpeedKmh = 115f;
        public float cornerSlowdownSpeedKmh = 62f;
        public float steerSensitivity = 1.6f;
        public float laneOffset = 0f;
        public float maxLaneOffset = 8.2f;
        public bool alwaysCruise = false;

        CarController m_Car;
        int m_Index;
        float m_CurrentLaneOffset;
        float m_TargetLaneOffset;
        float m_StuckTimer;
        float m_MovingWellTimer;
        float m_SmoothedSteer;
        float m_SkillFactor;

        void Awake()
        {
            m_Car = GetComponent<CarController>();
            m_CurrentLaneOffset = laneOffset;
            m_TargetLaneOffset = laneOffset;
            // Mỗi xe có nhịp chạy hơi khác nhau nhẹ để tạo nhóm tranh chấp tự nhiên
            m_SkillFactor = 0.94f + (Mathf.Abs(gameObject.name.GetHashCode()) % 13) * 0.01f;
        }

        void Start()
        {
            if (alwaysCruise && m_Car != null)
                m_Car.controlsLocked = false;
        }

        public void SetInitialWaypoint(int index)
        {
            if (waypoints == null || waypoints.Length == 0) return;
            m_Index = ((index % waypoints.Length) + waypoints.Length) % waypoints.Length;
        }

        void FixedUpdate()
        {
            if (m_Car == null || waypoints == null || waypoints.Length < 6)
                return;

            if (alwaysCruise)
                m_Car.controlsLocked = false;

            if (m_Car.controlsLocked)
            {
                m_Car.SetInputs(0f, 0f, 1f, true);
                return;
            }

            int n = waypoints.Length;

            // 1. Cập nhật waypoint gần nhất phía trước
            for (int step = 0; step < 3; step++)
            {
                Vector3 toCur = waypoints[m_Index].position - transform.position;
                toCur.y = 0f;
                Vector3 nextDir = (waypoints[(m_Index + 1) % n].position - waypoints[m_Index].position);
                nextDir.y = 0f;
                if (toCur.magnitude <= waypointReachRadius || Vector3.Dot(toCur, nextDir) < -2f)
                    m_Index = (m_Index + 1) % n;
                else
                    break;
            }

            // 2. Xử lý khi bị lật hoặc đâm nhau đứng im -> tự reset về làn trống trên đường và chạy tiếp
            bool flipped = Vector3.Dot(transform.up, Vector3.up) < 0.6f;
            if (m_Car.currentSpeedKmh < 8.5f || flipped)
            {
                m_MovingWellTimer = 0f;
                m_StuckTimer += Time.fixedDeltaTime * (flipped ? 2.5f : 1f);
                if (m_StuckTimer >= 1.5f)
                {
                    ResetToTrack();
                    m_StuckTimer = 0f;
                    return;
                }
            }
            else
            {
                m_MovingWellTimer += Time.fixedDeltaTime;
                if (m_MovingWellTimer > 0.4f)
                    m_StuckTimer = 0f;
            }

            // 3. Nội suy điểm look-ahead liên tục theo vận tốc xe
            float speedNorm = Mathf.Clamp01(m_Car.currentSpeedKmh / 140f);
            float lookAheadSteps = Mathf.Lerp(1.6f, 3.6f, speedNorm);
            Vector3 lookPos = SampleTrackPoint(m_Index, lookAheadSteps, out Vector3 segFwd);
            Vector3 segRight = Vector3.Cross(Vector3.up, segFwd).normalized;

            // Tính độ lệch ngang hiện tại so với tâm đường để không lao ra ngoài rào
            Vector3 offsetFromCenter = transform.position - waypoints[m_Index].position;
            offsetFromCenter.y = 0f;
            float currentTrackLateral = Vector3.Dot(offsetFromCenter, segRight);

            // 4. Quét 5 tia phía trước + 2 tia hai bên hông để vượt xe & tránh rào
            m_TargetLaneOffset = laneOffset;
            Vector3 rayOrigin = transform.position + Vector3.up * 0.65f + transform.forward * 2.2f;
            float scanDist = Mathf.Lerp(10f, 22f, speedNorm);

            bool centerCar = CheckCarAhead(rayOrigin, transform.forward, scanDist, out float centerDist, out float aheadSpeed);
            bool wallAhead = !centerCar && Physics.Raycast(rayOrigin, transform.forward, out var wallHit, scanDist * 0.7f, ~0, QueryTriggerInteraction.Ignore)
                             && wallHit.collider.GetComponentInParent<CarController>() == null;

            bool sideLeftOccupied = Physics.Raycast(transform.position + Vector3.up * 0.65f, -transform.right, 3.0f, ~0, QueryTriggerInteraction.Ignore);
            bool sideRightOccupied = Physics.Raycast(transform.position + Vector3.up * 0.65f, transform.right, 3.0f, ~0, QueryTriggerInteraction.Ignore);

            if (centerCar)
            {
                bool leftClear = !sideLeftOccupied && !Physics.Raycast(rayOrigin, (transform.forward - transform.right * 0.25f).normalized, scanDist * 0.9f, ~0, QueryTriggerInteraction.Ignore);
                bool rightClear = !sideRightOccupied && !Physics.Raycast(rayOrigin, (transform.forward + transform.right * 0.25f).normalized, scanDist * 0.9f, ~0, QueryTriggerInteraction.Ignore);

                if (leftClear && currentTrackLateral - 3.8f > -maxLaneOffset)
                    m_TargetLaneOffset = Mathf.Clamp(currentTrackLateral - 4.2f, -maxLaneOffset, maxLaneOffset);
                else if (rightClear && currentTrackLateral + 3.8f < maxLaneOffset)
                    m_TargetLaneOffset = Mathf.Clamp(currentTrackLateral + 4.2f, -maxLaneOffset, maxLaneOffset);
                else
                    m_TargetLaneOffset = currentTrackLateral >= 0f ? -maxLaneOffset * 0.6f : maxLaneOffset * 0.6f;
            }
            else if (Mathf.Abs(currentTrackLateral) > maxLaneOffset)
            {
                // Đưa xe trở lại phần đường an toàn nếu bị văng sát rào
                m_TargetLaneOffset = Mathf.Sign(currentTrackLateral) * (maxLaneOffset * 0.45f);
            }

            m_CurrentLaneOffset = Mathf.Lerp(m_CurrentLaneOffset, Mathf.Clamp(m_TargetLaneOffset, -maxLaneOffset, maxLaneOffset), Time.fixedDeltaTime * 3.8f);
            Vector3 aimPoint = lookPos + segRight * m_CurrentLaneOffset;

            Vector3 toAim = aimPoint - transform.position;
            toAim.y = 0f;
            Vector3 localDir = transform.InverseTransformDirection(toAim.normalized);
            float rawSteer = Mathf.Clamp(localDir.x * steerSensitivity, -1f, 1f);
            m_SmoothedSteer = Mathf.Lerp(m_SmoothedSteer, rawSteer, Time.fixedDeltaTime * 11f);

            // 5. Dự đoán độ gắt khúc cua từ waypoint +1 đến +6 để giảm tốc sớm trước cua
            float maxCurveAngle = 0f;
            Vector3 baseFwd = (waypoints[(m_Index + 1) % n].position - waypoints[m_Index].position).normalized;
            for (int k = 2; k <= 5; k++)
            {
                Vector3 fAhead = (waypoints[(m_Index + k + 1) % n].position - waypoints[(m_Index + k) % n].position).normalized;
                maxCurveAngle = Mathf.Max(maxCurveAngle, Vector3.Angle(baseFwd, fAhead));
            }

            float cornerSeverity = Mathf.Clamp01(Mathf.Max(Mathf.Abs(m_SmoothedSteer) * 0.9f, maxCurveAngle / 72f));
            float desiredSpeed = Mathf.Lerp(targetCruiseSpeedKmh * m_SkillFactor, cornerSlowdownSpeedKmh, cornerSeverity);

            // Phanh nhẹ nếu có xe chắn sát phía trước hoặc tường sát mũi
            float avoidBrake = 0f;
            if (centerCar)
            {
                if (centerDist < 4.8f) avoidBrake = 0.78f;
                else if (centerDist < 9.5f) desiredSpeed = Mathf.Min(desiredSpeed, aheadSpeed + 6f);
            }
            else if (wallAhead)
            {
                avoidBrake = 0.85f;
            }

            float throttle = 0f;
            float brake = avoidBrake;
            if (avoidBrake < 0.1f)
            {
                if (m_Car.currentSpeedKmh < desiredSpeed)
                    throttle = Mathf.Lerp(1.0f, 0.5f, cornerSeverity * 0.65f);
                else if (m_Car.currentSpeedKmh > desiredSpeed + 14f)
                    brake = 0.55f;
            }

            m_Car.SetInputs(m_SmoothedSteer, throttle, brake, false);
        }

        Vector3 SampleTrackPoint(int startIdx, float stepsAhead, out Vector3 forwardDir)
        {
            int n = waypoints.Length;
            int i0 = (startIdx + Mathf.FloorToInt(stepsAhead)) % n;
            int i1 = (i0 + 1) % n;
            float frac = stepsAhead - Mathf.Floor(stepsAhead);
            Vector3 p0 = waypoints[i0].position;
            Vector3 p1 = waypoints[i1].position;
            forwardDir = (p1 - p0);
            forwardDir.y = 0f;
            if (forwardDir.sqrMagnitude < 0.001f) forwardDir = transform.forward;
            forwardDir.Normalize();
            return Vector3.Lerp(p0, p1, frac);
        }

        bool CheckCarAhead(Vector3 origin, Vector3 dir, float dist, out float hitDist, out float otherSpeed)
        {
            hitDist = dist;
            otherSpeed = 0f;
            if (Physics.Raycast(origin, dir, out var hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                var other = hit.collider.GetComponentInParent<CarController>();
                if (other != null && other != m_Car)
                {
                    hitDist = hit.distance;
                    otherSpeed = other.currentSpeedKmh;
                    return true;
                }
            }
            return false;
        }

        void ResetToTrack()
        {
            int n = waypoints.Length;
            m_Index = (m_Index + 1) % n;
            Vector3 p0 = waypoints[m_Index].position;
            Vector3 p1 = waypoints[(m_Index + 1) % n].position;
            Vector3 fwd = (p1 - p0);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = transform.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Quaternion targetRot = Quaternion.LookRotation(fwd, Vector3.up);

            // Tìm làn trống không chồng lên xe khác
            float[] candidateLanes = { Mathf.Clamp(laneOffset, -maxLaneOffset, maxLaneOffset), -6.5f, 6.5f, -2.5f, 2.5f, 0f };
            Vector3 bestPos = p0 + right * candidateLanes[0] + Vector3.up * 0.25f;

            foreach (float cand in candidateLanes)
            {
                Vector3 testPos = p0 + right * cand + Vector3.up * 0.25f;
                var hits = Physics.OverlapBox(testPos + Vector3.up * 0.9f, new Vector3(1.35f, 0.7f, 2.6f), targetRot, ~0, QueryTriggerInteraction.Ignore);
                bool blockedByCar = false;
                foreach (var h in hits)
                {
                    var other = h.GetComponentInParent<CarController>();
                    if (other != null && other != m_Car) { blockedByCar = true; break; }
                }
                if (!blockedByCar) { bestPos = testPos; break; }
            }

            transform.SetPositionAndRotation(bestPos, targetRot);
            m_CurrentLaneOffset = 0f;
            m_SmoothedSteer = 0f;

            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                // Đẩy nhẹ tốc độ khởi hành để xe vọt chạy tiếp mượt mà ngay lập tức
                rb.linearVelocity = fwd * 9f;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }
}
