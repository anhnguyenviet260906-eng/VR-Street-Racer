using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRacing
{
    /// <summary>
    /// Cửa xe tương tác: có thể kéo mở bằng tay cầm VR (XRGrabInteractable)
    /// hoặc bấm/nhấn nút để đóng/mở mượt quanh bản lề.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class CarDoor : MonoBehaviour
    {
        [Header("Hinge Settings")]
        public Vector3 hingeAxis = Vector3.up;
        public float openAngle = -68f;
        public float smoothSpeed = 8f;
        public Transform handlePoint;

        public bool IsOpen { get; private set; }
        public float CurrentAngle { get; private set; }

        XRGrabInteractable m_Grab;
        IXRSelectInteractor m_SelectingInteractor;
        Quaternion m_ClosedLocalRot;
        float m_TargetAngle;
        bool m_Dragging;
        float m_GrabStartAngle;
        Vector3 m_GrabStartDir;

        void Awake()
        {
            m_ClosedLocalRot = transform.localRotation;
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Grab.trackPosition = false;
            m_Grab.trackRotation = false;
            m_Grab.throwOnDetach = false;

            var rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            m_Grab.selectEntered.AddListener(OnGrabStart);
            m_Grab.selectExited.AddListener(OnGrabEnd);
            m_Grab.activated.AddListener(_ => Toggle());
        }

        void OnDestroy()
        {
            if (m_Grab == null) return;
            m_Grab.selectEntered.RemoveListener(OnGrabStart);
            m_Grab.selectExited.RemoveListener(OnGrabEnd);
        }

        public void Toggle()
        {
            SetOpen(!IsOpen);
        }

        public void SetOpen(bool open)
        {
            if (IsOpen == open && Mathf.Abs(m_TargetAngle - (open ? openAngle : 0f)) < 1f) return;
            IsOpen = open;
            m_TargetAngle = open ? openAngle : 0f;
            ProceduralSfx.PlayAt(open ? ProceduralSfx.DoorOpen : ProceduralSfx.DoorClose, transform.position, 0.85f);
            Haptics.Both(0.2f, 0.05f);
        }

        void OnGrabStart(SelectEnterEventArgs args)
        {
            m_SelectingInteractor = args.interactorObject;
            m_Dragging = true;
            m_GrabStartAngle = CurrentAngle;
            m_GrabStartDir = GetInteractorOffsetOnPlane(m_SelectingInteractor);
            ProceduralSfx.PlayAt(ProceduralSfx.Click, transform.position, 0.5f);
        }

        void OnGrabEnd(SelectExitEventArgs args)
        {
            if (args.interactorObject == m_SelectingInteractor)
            {
                m_SelectingInteractor = null;
                m_Dragging = false;

                // Nếu kéo ít hơn 3 độ (giống click nhanh) -> tự toggle đóng/mở.
                if (Mathf.Abs(CurrentAngle - m_GrabStartAngle) < 3f)
                    Toggle();
                else
                    SetOpen(Mathf.Abs(CurrentAngle) > Mathf.Abs(openAngle) * 0.35f);
            }
        }

        void Update()
        {
            Vector3 axis = hingeAxis.sqrMagnitude > 0.001f ? hingeAxis.normalized : Vector3.up;

            if (m_Dragging && m_SelectingInteractor != null)
            {
                Vector3 curDir = GetInteractorOffsetOnPlane(m_SelectingInteractor);
                if (curDir.sqrMagnitude > 0.0001f && m_GrabStartDir.sqrMagnitude > 0.0001f)
                {
                    float delta = Vector3.SignedAngle(m_GrabStartDir, curDir, axis);
                    float minA = Mathf.Min(0f, openAngle);
                    float maxA = Mathf.Max(0f, openAngle);
                    m_TargetAngle = Mathf.Clamp(m_GrabStartAngle + delta, minA, maxA);
                    CurrentAngle = m_TargetAngle;
                    IsOpen = Mathf.Abs(CurrentAngle) > Mathf.Abs(openAngle) * 0.35f;
                }
            }
            else
            {
                CurrentAngle = Mathf.Lerp(CurrentAngle, m_TargetAngle, Time.deltaTime * smoothSpeed);
            }

            transform.localRotation = m_ClosedLocalRot * Quaternion.AngleAxis(CurrentAngle, axis);
        }

        Vector3 GetInteractorOffsetOnPlane(IXRSelectInteractor interactor)
        {
            Transform parent = transform.parent != null ? transform.parent : transform;
            Vector3 worldPos = interactor.GetAttachTransform(m_Grab).position;
            Vector3 localPos = parent.InverseTransformPoint(worldPos) - transform.localPosition;
            Vector3 axis = hingeAxis.sqrMagnitude > 0.001f ? hingeAxis.normalized : Vector3.up;
            return Vector3.ProjectOnPlane(localPos, axis).normalized;
        }
    }
}
