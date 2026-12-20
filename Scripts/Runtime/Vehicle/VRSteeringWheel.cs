using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VRRacing
{
    /// <summary>
    /// Vô-lăng VR dựa trên XRGrabInteractable (hỗ trợ cầm 1 hoặc 2 tay).
    /// Tắt trackPosition/trackRotation của XRI để vô-lăng chỉ xoay quanh trục cục bộ.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class VRSteeringWheel : MonoBehaviour
    {
        [Header("Steering Settings")]
        public float maxSteeringAngle = 240f;
        public float returnSpeed = 950f;
        public float externalSteerSpeed = 1050f;
        public Vector3 localAxis = Vector3.forward;

        [Header("Driver Hand Grips (Optional)")]
        public Transform leftHandGrip;
        public Transform rightHandGrip;

        [Header("Haptic Feedback")]
        public float detentStepDegrees = 45f;

        public float CurrentAngle { get; private set; }
        public float NormalizedSteer => Mathf.Clamp(CurrentAngle / Mathf.Max(1f, maxSteeringAngle), -1f, 1f);
        public bool IsGrabbed => m_Grab != null && m_Grab.interactorsSelecting.Count > 0;

        XRGrabInteractable m_Grab;
        Quaternion m_BaseLocalRotation;
        readonly Dictionary<IXRSelectInteractor, Vector3> m_PrevLocalDirs = new Dictionary<IXRSelectInteractor, Vector3>();
        float m_ExternalSteerTarget;
        bool m_HasExternalOverride;
        int m_LastDetentBucket;

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Grab.trackPosition = false;
            m_Grab.trackRotation = false;
            m_Grab.throwOnDetach = false;
            m_Grab.selectMode = InteractableSelectMode.Multiple;
            m_BaseLocalRotation = transform.localRotation;

            var rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            m_Grab.selectEntered.AddListener(OnSelectEntered);
            m_Grab.selectExited.AddListener(OnSelectExited);
        }

        void OnDestroy()
        {
            if (m_Grab == null) return;
            m_Grab.selectEntered.RemoveListener(OnSelectEntered);
            m_Grab.selectExited.RemoveListener(OnSelectExited);
        }

        public void SetExternalSteer(float normalizedSteer, bool active)
        {
            m_HasExternalOverride = active;
            m_ExternalSteerTarget = Mathf.Clamp(normalizedSteer, -1f, 1f) * maxSteeringAngle;
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            m_PrevLocalDirs[args.interactorObject] = GetLocalDirection(args.interactorObject);
            Haptics.Both(0.15f, 0.04f);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            m_PrevLocalDirs.Remove(args.interactorObject);
        }

        void Update()
        {
            Vector3 axis = localAxis.sqrMagnitude > 0.001f ? localAxis.normalized : Vector3.forward;

            if (IsGrabbed)
            {
                float deltaSum = 0f;
                int count = 0;

                foreach (var interactor in m_Grab.interactorsSelecting)
                {
                    Vector3 cur = GetLocalDirection(interactor);
                    if (cur.sqrMagnitude < 0.0001f) continue;

                    if (m_PrevLocalDirs.TryGetValue(interactor, out Vector3 prev) && prev.sqrMagnitude > 0.0001f)
                    {
                        float angle = Vector3.SignedAngle(prev, cur, axis);
                        deltaSum += angle;
                        count++;
                    }
                    m_PrevLocalDirs[interactor] = cur;
                }

                if (count > 0)
                {
                    CurrentAngle = Mathf.Clamp(CurrentAngle + deltaSum / count, -maxSteeringAngle, maxSteeringAngle);
                    int bucket = Mathf.RoundToInt(CurrentAngle / Mathf.Max(5f, detentStepDegrees));
                    if (bucket != m_LastDetentBucket)
                    {
                        m_LastDetentBucket = bucket;
                        Haptics.Both(0.08f, 0.02f);
                    }
                }
            }
            else if (m_HasExternalOverride)
            {
                CurrentAngle = Mathf.MoveTowards(CurrentAngle, m_ExternalSteerTarget, externalSteerSpeed * Time.deltaTime);
            }
            else
            {
                CurrentAngle = Mathf.MoveTowards(CurrentAngle, 0f, returnSpeed * Time.deltaTime);
            }

            // Quy ước: xoay phải (CurrentAngle > 0) khi nhìn dọc trục +Z.
            transform.localRotation = m_BaseLocalRotation * Quaternion.AngleAxis(CurrentAngle, axis);
        }

        Vector3 GetLocalDirection(IXRSelectInteractor interactor)
        {
            Transform parent = transform.parent != null ? transform.parent : transform;
            Vector3 worldPos = interactor.GetAttachTransform(m_Grab).position;
            Vector3 localPos = parent.InverseTransformPoint(worldPos) - transform.localPosition;
            Vector3 axis = localAxis.sqrMagnitude > 0.001f ? localAxis.normalized : Vector3.forward;
            return Vector3.ProjectOnPlane(localPos, axis).normalized;
        }
    }
}
