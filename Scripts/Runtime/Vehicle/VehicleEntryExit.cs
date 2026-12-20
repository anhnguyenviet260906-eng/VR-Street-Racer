using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace VRRacing
{
    /// <summary>
    /// Quản lý vào/ra xe:
    ///  - Ngoài xe: Nhân vật người ở góc nhìn thứ 3.
    ///  - Vào xe: Nhân vật ngồi vào ghế lái (ẩn đầu, 2 tay cầm vô-lăng) + Camera chuyển sang góc nhìn thứ 1.
    /// </summary>
    public class VehicleEntryExit : MonoBehaviour
    {
        [Header("References")]
        public CarController carController;
        public CarDoor driverDoor;
        public VRSteeringWheel steeringWheel;
        public XRSimpleInteractable seatInteractable;
        public Transform seatAnchor;
        public Transform characterSeatAnchor;
        public Transform exitPoint;
        public Camera rearViewCamera;
        public float interactDistance = 3.8f;

        [Header("Player Rig")]
        public PlayerCharacterController playerCharacter;
        public ThirdPersonFirstPersonCamera playerCamera;

        [Header("Comfort")]
        public bool autoOpenDoorOnEnter = true;
        public bool autoCloseDoorInside = true;

        public bool IsPlayerInside { get; private set; }
        public static VehicleEntryExit ActiveVehicle { get; private set; }

        XROrigin m_Origin;
        readonly List<Behaviour> m_LocomotionBehaviours = new List<Behaviour>();
        Transform m_OriginalOriginParent;

        void Awake()
        {
            if (carController == null) carController = GetComponent<CarController>();
            if (steeringWheel == null) steeringWheel = GetComponentInChildren<VRSteeringWheel>(true);
            if (seatInteractable != null)
                seatInteractable.selectEntered.AddListener(_ => TryEnter());
        }

        void Start()
        {
            ResolvePlayerRefs();
            if (carController != null) carController.controlsLocked = true;
            if (rearViewCamera != null) rearViewCamera.enabled = false;
        }

        void ResolvePlayerRefs()
        {
            if (playerCharacter == null) playerCharacter = FindAnyObjectByType<PlayerCharacterController>();
            if (playerCamera == null) playerCamera = FindAnyObjectByType<ThirdPersonFirstPersonCamera>();
            if (m_Origin == null)
            {
                m_Origin = FindAnyObjectByType<XROrigin>();
                if (m_Origin != null)
                {
                    m_LocomotionBehaviours.Clear();
                    foreach (var lp in m_Origin.GetComponentsInChildren<LocomotionProvider>(true))
                        m_LocomotionBehaviours.Add(lp);
                }
            }
        }

        public bool IsPlayerNear()
        {
            ResolvePlayerRefs();
            Vector3 refPos = seatAnchor != null ? seatAnchor.position : transform.position;
            if (playerCharacter != null)
                return Vector3.Distance(playerCharacter.transform.position, refPos) <= interactDistance;
            if (m_Origin != null)
                return Vector3.Distance(m_Origin.transform.position, refPos) <= interactDistance;
            return false;
        }

        public bool TryEnter()
        {
            if (IsPlayerInside) return false;
            ResolvePlayerRefs();
            if (seatAnchor == null) return false;

            if (driverDoor != null && !driverDoor.IsOpen)
            {
                if (autoOpenDoorOnEnter)
                {
                    driverDoor.SetOpen(true);
                    if (playerCharacter != null) playerCharacter.PlayDoorReach();
                }
                else return false;
            }

            IsPlayerInside = true;
            ActiveVehicle = this;

            if (playerCharacter != null)
            {
                Transform targetSeat = characterSeatAnchor != null ? characterSeatAnchor : seatAnchor;
                playerCharacter.EnterSeat(targetSeat, steeringWheel);
            }

            if (playerCamera != null)
                playerCamera.SetFirstPersonInCar(seatAnchor);
            if (rearViewCamera != null)
                rearViewCamera.enabled = true;

            if (XRSettings.isDeviceActive && m_Origin != null)
            {
                m_OriginalOriginParent = m_Origin.transform.parent;
                foreach (var b in m_LocomotionBehaviours) if (b != null) b.enabled = false;
                m_Origin.transform.SetParent(seatAnchor, false);
                m_Origin.transform.localPosition = Vector3.zero;
                m_Origin.transform.localRotation = Quaternion.identity;
            }

            if (carController != null)
            {
                carController.engineRunning = true;
                var rm = FindAnyObjectByType<RaceManager>();
                carController.controlsLocked = rm != null && rm.IsCountdownActive;
                if (rm != null && rm.State == RaceState.WaitingForPlayer)
                    rm.StartRaceCountdown();
            }

            if (driverDoor != null && autoCloseDoorInside)
                driverDoor.SetOpen(false);

            ProceduralSfx.PlayAt(ProceduralSfx.Click, seatAnchor.position, 0.7f);
            Haptics.Both(0.25f, 0.08f);
            return true;
        }

        public void Exit()
        {
            if (!IsPlayerInside) return;
            ResolvePlayerRefs();
            IsPlayerInside = false;
            if (ActiveVehicle == this) ActiveVehicle = null;

            if (driverDoor != null && !driverDoor.IsOpen)
                driverDoor.SetOpen(true);

            if (carController != null)
            {
                carController.SetInputs(0f, 0f, 1f, true);
                carController.controlsLocked = true;
            }

            Vector3 targetPos = exitPoint != null
                ? exitPoint.position
                : transform.position - transform.right * 2.2f + Vector3.up * 0.1f;
            float targetYaw = exitPoint != null ? exitPoint.eulerAngles.y : transform.eulerAngles.y;

            if (playerCharacter != null)
                playerCharacter.ExitSeat(targetPos, targetYaw);

            if (playerCamera != null)
                playerCamera.SetThirdPersonOnFoot();
            if (rearViewCamera != null)
                rearViewCamera.enabled = false;

            if (XRSettings.isDeviceActive && m_Origin != null)
            {
                m_Origin.transform.SetParent(m_OriginalOriginParent, true);
                m_Origin.transform.SetPositionAndRotation(targetPos, Quaternion.Euler(0f, targetYaw, 0f));
                foreach (var b in m_LocomotionBehaviours) if (b != null) b.enabled = true;
            }

            Haptics.Both(0.2f, 0.06f);
        }
    }
}
