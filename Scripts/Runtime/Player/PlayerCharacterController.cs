using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace VRRacing
{
    /// <summary>
    /// Nhân vật người góc nhìn thứ 3: đi bộ/chạy có animation tay chân, tương tác mở cửa & ngồi vào xe.
    /// Khi vào xe sẽ chuyển sang tư thế ngồi lái, ẩn phần đầu (để camera góc nhìn thứ nhất không bị vướng)
    /// và giữ hai tay bám xoay theo vô-lăng.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerCharacterController : MonoBehaviour
    {
        [Header("Movement (Third-Person)")]
        public float walkSpeed = 4.2f;
        public float runSpeed = 6.8f;
        public float turnSpeed = 12f;
        public float gravity = -18f;

        [Header("Articulated Body Parts")]
        public Transform hipsPivot;
        public Transform torsoPivot;
        public GameObject headGroup;
        public Transform leftArmPivot;
        public Transform rightArmPivot;
        public Transform leftForearmPivot;
        public Transform rightForearmPivot;
        public Transform leftLegPivot;
        public Transform rightLegPivot;
        public Transform leftShinPivot;
        public Transform rightShinPivot;

        [Header("Seated Arm IK Lengths")]
        public float upperArmLength = 0.28f;
        public float forearmLength = 0.28f;

        [Header("Interaction")]
        public float interactDistance = 3.6f;

        public bool IsSeated { get; private set; }
        public float CurrentHorizontalSpeed { get; private set; }

        CharacterController m_Cc;
        Camera m_Cam;
        float m_VerticalVel;
        float m_WalkCycle;
        float m_DoorReachTimer;
        Renderer[] m_HeadRenderers;
        VRSteeringWheel m_ActiveWheel;

        void Awake()
        {
            m_Cc = GetComponent<CharacterController>();
            if (headGroup != null)
                m_HeadRenderers = headGroup.GetComponentsInChildren<Renderer>(true);
        }

        void Start()
        {
            m_Cam = Camera.main;
            if (m_HeadRenderers == null && headGroup != null)
                m_HeadRenderers = headGroup.GetComponentsInChildren<Renderer>(true);
        }

        void Update()
        {
            if (m_Cam == null) m_Cam = Camera.main;

            if (m_DoorReachTimer > 0f)
                m_DoorReachTimer = Mathf.Max(0f, m_DoorReachTimer - Time.deltaTime);

            if (IsSeated) return;

            HandleThirdPersonMovement();
            HandleDirectClickInteraction();
            AnimateOnFoot();
        }

        void LateUpdate()
        {
            if (IsSeated)
                AnimateSeatedDriving();
        }

        void HandleThirdPersonMovement()
        {
            Vector2 moveInput = Vector2.zero;
            bool sprint = false;

            if (!GameModeManager.IsMobile)
            {
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.y += 1f;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.y -= 1f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput.x += 1f;
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput.x -= 1f;
                    sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                }
            }
            else
            {
                moveInput = MobileInputBridge.WalkMove;
            }

            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

            Vector3 camFwd = m_Cam != null ? m_Cam.transform.forward : transform.forward;
            Vector3 camRight = m_Cam != null ? m_Cam.transform.right : transform.right;
            camFwd.y = 0f;
            camRight.y = 0f;
            if (camFwd.sqrMagnitude > 0.001f) camFwd.Normalize();
            if (camRight.sqrMagnitude > 0.001f) camRight.Normalize();

            Vector3 moveDir = camFwd * moveInput.y + camRight * moveInput.x;
            float targetSpeed = moveDir.magnitude * (sprint ? runSpeed : walkSpeed);
            CurrentHorizontalSpeed = Mathf.Lerp(CurrentHorizontalSpeed, targetSpeed, Time.deltaTime * 10f);

            if (moveDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
            }

            if (m_Cc.enabled)
            {
                if (m_Cc.isGrounded && m_VerticalVel < 0f) m_VerticalVel = -1.5f;
                m_VerticalVel += gravity * Time.deltaTime;
                Vector3 velocity = moveDir.normalized * targetSpeed + Vector3.up * m_VerticalVel;
                m_Cc.Move(velocity * Time.deltaTime);
            }
        }

        void HandleDirectClickInteraction()
        {
            if (GameModeManager.IsMobile) return;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || m_Cam == null) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Ray ray = m_Cam.ScreenPointToRay(mouse.position.ReadValue());
            if (!Physics.Raycast(ray, out var hit, 12f)) return;

            var door = hit.collider.GetComponentInParent<CarDoor>();
            if (door != null && Vector3.Distance(transform.position, door.transform.position) <= interactDistance + 1.2f)
            {
                door.Toggle();
                PlayDoorReach();
                return;
            }

            var entry = hit.collider.GetComponentInParent<VehicleEntryExit>();
            if (entry != null && entry.IsPlayerNear())
                entry.TryEnter();
        }

        public void PlayDoorReach()
        {
            m_DoorReachTimer = 0.45f;
        }

        public void EnterSeat(Transform characterSeatAnchor, VRSteeringWheel wheel)
        {
            IsSeated = true;
            CurrentHorizontalSpeed = 0f;
            m_ActiveWheel = wheel;

            if (m_Cc != null) m_Cc.enabled = false;
            if (characterSeatAnchor != null)
            {
                transform.SetParent(characterSeatAnchor, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }

            SetHeadVisible(false);
            AnimateSeatedDriving();
        }

        public void ExitSeat(Vector3 worldPos, float worldYaw)
        {
            IsSeated = false;
            m_ActiveWheel = null;
            transform.SetParent(null, true);
            transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, worldYaw, 0f));
            m_VerticalVel = 0f;

            if (m_Cc != null) m_Cc.enabled = true;
            SetHeadVisible(true);
            ResetLimbPoses();
        }

        void SetHeadVisible(bool visible)
        {
            if (m_HeadRenderers == null) return;
            foreach (var r in m_HeadRenderers)
                if (r != null) r.enabled = visible;
        }

        void AnimateOnFoot()
        {
            float speedNorm = Mathf.Clamp01(CurrentHorizontalSpeed / walkSpeed);
            if (speedNorm > 0.05f)
                m_WalkCycle += Time.deltaTime * (7.5f + speedNorm * 4f);

            float swing = speedNorm > 0.05f ? Mathf.Sin(m_WalkCycle) * 34f * speedNorm : 0f;
            float kneeL = speedNorm > 0.05f ? Mathf.Max(0f, -Mathf.Sin(m_WalkCycle)) * 38f * speedNorm : 0f;
            float kneeR = speedNorm > 0.05f ? Mathf.Max(0f, Mathf.Sin(m_WalkCycle)) * 38f * speedNorm : 0f;
            float breathe = Mathf.Sin(Time.time * 2.2f) * 1.5f;

            if (hipsPivot != null)
                hipsPivot.localPosition = new Vector3(0f, 0.90f + (speedNorm > 0.05f ? Mathf.Abs(Mathf.Cos(m_WalkCycle)) * 0.04f * speedNorm : 0f), 0f);
            if (torsoPivot != null)
                torsoPivot.localRotation = Quaternion.Euler(speedNorm * 6f + breathe * 0.5f, 0f, 0f);

            if (leftLegPivot != null) leftLegPivot.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (rightLegPivot != null) rightLegPivot.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (leftShinPivot != null) leftShinPivot.localRotation = Quaternion.Euler(kneeL, 0f, 0f);
            if (rightShinPivot != null) rightShinPivot.localRotation = Quaternion.Euler(kneeR, 0f, 0f);

            if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(-swing * 0.85f, 0f, 4f);
            if (leftForearmPivot != null) leftForearmPivot.localRotation = Quaternion.Euler(-16f - speedNorm * 18f, 0f, 0f);

            if (rightArmPivot != null)
            {
                if (m_DoorReachTimer > 0f)
                    rightArmPivot.localRotation = Quaternion.Euler(-72f, -15f, 0f);
                else
                    rightArmPivot.localRotation = Quaternion.Euler(swing * 0.85f, 0f, -4f);
            }
            if (rightForearmPivot != null)
                rightForearmPivot.localRotation = Quaternion.Euler(m_DoorReachTimer > 0f ? -12f : (-16f - speedNorm * 18f), 0f, 0f);
        }

        void AnimateSeatedDriving()
        {
            float steer = m_ActiveWheel != null ? m_ActiveWheel.NormalizedSteer : 0f;

            if (hipsPivot != null) hipsPivot.localPosition = new Vector3(0f, 0.04f, 0f);
            if (torsoPivot != null) torsoPivot.localRotation = Quaternion.Euler(-14f, 0f, 0f);

            if (leftLegPivot != null) leftLegPivot.localRotation = Quaternion.Euler(-84f, 0f, 5f);
            if (rightLegPivot != null) rightLegPivot.localRotation = Quaternion.Euler(-84f, 0f, -5f);
            if (leftShinPivot != null) leftShinPivot.localRotation = Quaternion.Euler(80f, 0f, 0f);
            if (rightShinPivot != null) rightShinPivot.localRotation = Quaternion.Euler(80f, 0f, 0f);

            // Nếu vô-lăng có gắn 2 điểm nắm (leftHandGrip/rightHandGrip), dùng 2-Bone IK để tay ôm & xoay theo vô-lăng thật!
            if (m_ActiveWheel != null && m_ActiveWheel.leftHandGrip != null && m_ActiveWheel.rightHandGrip != null)
            {
                Vector3 poleDirL = (-transform.up - transform.right * 0.6f - transform.forward * 0.2f).normalized;
                Vector3 poleDirR = (-transform.up + transform.right * 0.6f - transform.forward * 0.2f).normalized;
                SolveTwoBoneArmIK(leftArmPivot, leftForearmPivot, m_ActiveWheel.leftHandGrip.position, poleDirL);
                SolveTwoBoneArmIK(rightArmPivot, rightForearmPivot, m_ActiveWheel.rightHandGrip.position, poleDirR);
                return;
            }

            // Fallback nếu không có grip transform
            float steerTilt = steer * 26f;
            if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(-44f - steerTilt * 0.45f, 18f, -6f);
            if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(-44f + steerTilt * 0.45f, -18f, 6f);
            if (leftForearmPivot != null) leftForearmPivot.localRotation = Quaternion.Euler(-24f, 0f, 0f);
            if (rightForearmPivot != null) rightForearmPivot.localRotation = Quaternion.Euler(-24f, 0f, 0f);
        }

        void SolveTwoBoneArmIK(Transform shoulder, Transform elbow, Vector3 targetPos, Vector3 poleDir)
        {
            if (shoulder == null || elbow == null) return;

            Vector3 rootPos = shoulder.position;
            Vector3 toTarget = targetPos - rootPos;
            float dist = toTarget.magnitude;
            if (dist < 0.01f) return;

            float a = upperArmLength;
            float b = forearmLength;
            float maxReach = (a + b) * 0.995f;
            float minReach = Mathf.Abs(a - b) + 0.02f;
            float c = Mathf.Clamp(dist, minReach, maxReach);

            Vector3 dir = toTarget / dist;
            // Định lý cos tính góc tại vai (shoulder) và khuỷu tay (elbow)
            float cosShoulder = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f);
            float shoulderAngle = Mathf.Acos(cosShoulder);

            Vector3 bendPlaneNormal = Vector3.Cross(dir, poleDir);
            if (bendPlaneNormal.sqrMagnitude < 0.0001f)
                bendPlaneNormal = Vector3.Cross(dir, transform.right);
            bendPlaneNormal.Normalize();

            Vector3 bendAxis = Vector3.Cross(bendPlaneNormal, dir).normalized;
            Vector3 upperDir = (dir * Mathf.Cos(shoulderAngle) + bendAxis * Mathf.Sin(shoulderAngle)).normalized;

            Quaternion baseRot = transform.rotation;
            shoulder.rotation = Quaternion.FromToRotation(-transform.up, upperDir) * baseRot;

            Vector3 elbowWorldPos = rootPos + upperDir * a;
            elbow.position = elbowWorldPos;
            Vector3 lowerDir = (targetPos - elbowWorldPos).normalized;
            elbow.rotation = Quaternion.FromToRotation(-transform.up, lowerDir) * baseRot;
        }

        void ResetLimbPoses()
        {
            if (hipsPivot != null) hipsPivot.localPosition = new Vector3(0f, 0.90f, 0f);
            if (torsoPivot != null) torsoPivot.localRotation = Quaternion.identity;
            if (leftLegPivot != null) leftLegPivot.localRotation = Quaternion.identity;
            if (rightLegPivot != null) rightLegPivot.localRotation = Quaternion.identity;
            if (leftShinPivot != null) leftShinPivot.localRotation = Quaternion.identity;
            if (rightShinPivot != null) rightShinPivot.localRotation = Quaternion.identity;
            if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.identity;
            if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.identity;
            if (leftForearmPivot != null)
            {
                leftForearmPivot.localPosition = new Vector3(0f, -0.28f, 0f);
                leftForearmPivot.localRotation = Quaternion.identity;
            }
            if (rightForearmPivot != null)
            {
                rightForearmPivot.localPosition = new Vector3(0f, -0.28f, 0f);
                rightForearmPivot.localRotation = Quaternion.identity;
            }
        }
    }
}
