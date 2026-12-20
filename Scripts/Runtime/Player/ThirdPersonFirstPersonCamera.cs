using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace VRRacing
{
    /// <summary>
    /// Điều khiển Camera chuyển đổi mượt giữa:
    ///  - Góc nhìn thứ 3 (Third-Person): bám theo sau lưng nhân vật khi đi bộ ngoài xe.
    ///  - Góc nhìn thứ 1 (First-Person): đặt tại ghế lái trong buồng lái khi người chơi ngồi vào xe.
    /// </summary>
    public class ThirdPersonFirstPersonCamera : MonoBehaviour
    {
        [Header("Targets")]
        public PlayerCharacterController playerCharacter;
        public float thirdPersonDistance = 3.9f;
        public float thirdPersonHeight = 1.65f;
        public float orbitSensitivity = 0.24f;
        public float transitionSpeed = 12f;

        [Header("Collision")]
        public LayerMask collisionMask = ~0;

        public bool IsFirstPerson { get; private set; }

        Camera m_Cam;
        Transform m_FirstPersonAnchor;
        float m_ThirdYaw = 15f;
        float m_ThirdPitch = 16f;
        float m_CockpitYaw;
        float m_CockpitPitch;
        float m_FirstPersonBlend;
        Vector3 m_SmoothTargetPos;

        void Start()
        {
            m_Cam = GetComponent<Camera>();
            if (playerCharacter == null)
                playerCharacter = FindAnyObjectByType<PlayerCharacterController>();

            // Nếu không đeo kính VR thật -> tắt TrackedPoseDriver để không ghi đè camera góc nhìn thứ 3 / thứ 1.
            if (!XRSettings.isDeviceActive)
            {
                foreach (var b in GetComponents<Behaviour>())
                    if (b != null && b.GetType().Name.Contains("TrackedPoseDriver")) b.enabled = false;
            }

            if (playerCharacter != null)
            {
                m_ThirdYaw = playerCharacter.transform.eulerAngles.y;
                m_SmoothTargetPos = playerCharacter.transform.position + Vector3.up * thirdPersonHeight;
            }
        }

        public void SetFirstPersonInCar(Transform seatAnchor)
        {
            IsFirstPerson = true;
            m_FirstPersonAnchor = seatAnchor;
            m_CockpitYaw = 0f;
            m_CockpitPitch = 0f;
        }

        public void SetThirdPersonOnFoot()
        {
            IsFirstPerson = false;
            m_FirstPersonAnchor = null;
            if (playerCharacter != null)
                m_ThirdYaw = playerCharacter.transform.eulerAngles.y;
        }

        void LateUpdate()
        {
            if (XRSettings.isDeviceActive) return;

            Vector2 look = ReadLookDelta();
            bool isDragging = IsLookInputActive(look);

            m_FirstPersonBlend = Mathf.MoveTowards(m_FirstPersonBlend, IsFirstPerson ? 1f : 0f, Time.deltaTime * 4.5f);
            if (m_Cam != null)
            {
                float speedBoostFov = 0f;
                if (IsFirstPerson && VehicleEntryExit.ActiveVehicle != null && VehicleEntryExit.ActiveVehicle.carController != null)
                {
                    var cc = VehicleEntryExit.ActiveVehicle.carController;
                    speedBoostFov = Mathf.Clamp01(cc.currentSpeedKmh / 180f) * 8f + (cc.boostRemaining > 0.05f ? 7f : 0f);
                }
                float targetFov = Mathf.Lerp(60f, 68f + speedBoostFov, m_FirstPersonBlend);
                m_Cam.fieldOfView = Mathf.Lerp(m_Cam.fieldOfView, targetFov, Time.deltaTime * 8f);
            }

            if (IsFirstPerson && m_FirstPersonAnchor != null)
            {
                if (isDragging)
                {
                    m_CockpitYaw = Mathf.Clamp(m_CockpitYaw + look.x * orbitSensitivity, -85f, 85f);
                    m_CockpitPitch = Mathf.Clamp(m_CockpitPitch - look.y * orbitSensitivity, -42f, 52f);
                }
                else
                {
                    // Khi không xoay đầu, trả nhẹ tầm nhìn thẳng ra phía trước kính lái
                    m_CockpitYaw = Mathf.Lerp(m_CockpitYaw, 0f, Time.deltaTime * 2.5f);
                    m_CockpitPitch = Mathf.Lerp(m_CockpitPitch, 0f, Time.deltaTime * 2.5f);
                }

                Quaternion fpRot = m_FirstPersonAnchor.rotation * Quaternion.Euler(m_CockpitPitch, m_CockpitYaw, 0f);
                Vector3 fpPos = m_FirstPersonAnchor.position;

                if (m_FirstPersonBlend < 0.99f)
                {
                    transform.position = Vector3.Lerp(transform.position, fpPos, Time.deltaTime * transitionSpeed);
                    transform.rotation = Quaternion.Slerp(transform.rotation, fpRot, Time.deltaTime * transitionSpeed);
                }
                else
                {
                    transform.SetPositionAndRotation(fpPos, fpRot);
                }
                return;
            }

            if (playerCharacter == null) return;

            if (isDragging)
            {
                m_ThirdYaw += look.x * orbitSensitivity;
                m_ThirdPitch = Mathf.Clamp(m_ThirdPitch - look.y * orbitSensitivity, -12f, 65f);
            }

            var kb = Keyboard.current;
            if (kb != null && !GameModeManager.IsMobile)
            {
                if (kb.qKey.isPressed) m_ThirdYaw -= 110f * Time.deltaTime;
                if (kb.eKey.isPressed) m_ThirdYaw += 110f * Time.deltaTime;
            }

            Vector3 pivot = playerCharacter.transform.position + Vector3.up * thirdPersonHeight;
            m_SmoothTargetPos = Vector3.Lerp(m_SmoothTargetPos, pivot, Time.deltaTime * 14f);

            Quaternion orbitRot = Quaternion.Euler(m_ThirdPitch, m_ThirdYaw, 0f);
            Vector3 desiredOffset = orbitRot * new Vector3(0f, 0f, -thirdPersonDistance);
            float dist = thirdPersonDistance;

            if (Physics.SphereCast(m_SmoothTargetPos, 0.22f, desiredOffset.normalized, out var hit, thirdPersonDistance, collisionMask, QueryTriggerInteraction.Ignore))
            {
                // Bỏ qua collider của chính nhân vật
                if (!hit.collider.transform.IsChildOf(playerCharacter.transform))
                    dist = Mathf.Max(0.75f, hit.distance - 0.1f);
            }

            Vector3 targetCamPos = m_SmoothTargetPos + desiredOffset.normalized * dist;
            transform.position = Vector3.Lerp(transform.position, targetCamPos, Time.deltaTime * transitionSpeed);
            transform.rotation = Quaternion.LookRotation((m_SmoothTargetPos - transform.position).normalized, Vector3.up);
        }

        static Vector2 ReadLookDelta()
        {
            if (GameModeManager.IsMobile)
            {
                Vector2 d = MobileInputBridge.LookDelta;
                MobileInputBridge.LookDelta = Vector2.zero;
                return d;
            }

            var mouse = Mouse.current;
            if (mouse != null && (mouse.rightButton.isPressed || mouse.leftButton.isPressed))
                return mouse.delta.ReadValue();
            return Vector2.zero;
        }

        static bool IsLookInputActive(Vector2 delta)
        {
            if (GameModeManager.IsMobile) return delta.sqrMagnitude > 0.01f;
            var mouse = Mouse.current;
            return mouse != null && (mouse.rightButton.isPressed || (mouse.leftButton.isPressed && delta.sqrMagnitude > 1f));
        }
    }
}
