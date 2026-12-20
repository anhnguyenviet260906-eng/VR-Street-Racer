using UnityEngine;
using UnityEngine.InputSystem;

namespace VRRacing
{
    /// <summary>
    /// Tổng hợp input lái xe khi đang ngồi trong xe (góc nhìn thứ nhất):
    ///  - PC: W/S hoặc Mũi tên Lên/Xuống (ga/phanh-lùi), A/D hoặc Mũi tên Trái/Phải (lái),
    ///        Space (phanh tay), B / Shift (Nitro), H (Còi), R / Backspace (Lật xe), F (Ra xe), O (Cửa).
    ///  - VR: vô-lăng cầm tay + trigger phải/trái + nút tay cầm.
    ///  - Điện thoại: đọc từ MobileInputBridge.
    /// </summary>
    public class VehicleInput : MonoBehaviour
    {
        [Header("References")]
        public CarController carController;
        public VRSteeringWheel steeringWheel;
        public VehicleEntryExit entryExit;
        public InputActionAsset xriInputActions;

        [Header("Horn")]
        public float hornCooldown = 0.4f;

        InputAction m_RightTrigger;
        InputAction m_LeftTrigger;
        InputAction m_RightPrimary;
        InputAction m_RightSecondary;
        InputAction m_LeftPrimary;
        float m_NextHornTime;

        void Awake()
        {
            if (carController == null) carController = GetComponent<CarController>();
            if (entryExit == null) entryExit = GetComponent<VehicleEntryExit>();

            if (xriInputActions != null)
            {
                m_RightTrigger = xriInputActions.FindAction("XRI Right Interaction/Activate Value");
                m_LeftTrigger = xriInputActions.FindAction("XRI Left Interaction/Activate Value");
                m_RightPrimary = xriInputActions.FindAction("XRI Right Interaction/Primary Button");
                m_RightSecondary = xriInputActions.FindAction("XRI Right Interaction/Secondary Button");
                m_LeftPrimary = xriInputActions.FindAction("XRI Left Interaction/Primary Button");
            }
        }

        void Update()
        {
            var kb = Keyboard.current;

            if (entryExit != null)
            {
                if (kb != null && kb.fKey.wasPressedThisFrame)
                {
                    if (entryExit.IsPlayerInside) entryExit.Exit();
                    else if (entryExit.IsPlayerNear()) entryExit.TryEnter();
                }

                if (kb != null && kb.oKey.wasPressedThisFrame && entryExit.driverDoor != null)
                {
                    if (entryExit.IsPlayerInside || entryExit.IsPlayerNear())
                    {
                        entryExit.driverDoor.Toggle();
                        if (entryExit.playerCharacter != null) entryExit.playerCharacter.PlayDoorReach();
                    }
                }

                if (m_RightSecondary != null && m_RightSecondary.WasPressedThisFrame() && entryExit.IsPlayerInside)
                    entryExit.Exit();
            }

            if (carController == null) return;

            bool driving = entryExit == null || entryExit.IsPlayerInside;
            if (!driving)
            {
                carController.SetInputs(0f, 0f, 1f, true);
                return;
            }

            float gas = m_RightTrigger != null ? m_RightTrigger.ReadValue<float>() : 0f;
            float brake = m_LeftTrigger != null ? m_LeftTrigger.ReadValue<float>() : 0f;
            bool handbrake = false;
            float keySteer = 0f;

            if (kb != null && !GameModeManager.IsMobile)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) gas = Mathf.Max(gas, 1f);
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) brake = Mathf.Max(brake, 1f);
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keySteer -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keySteer += 1f;
                if (kb.spaceKey.isPressed) handbrake = true;

                if (kb.bKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame)
                    if (carController.TryActivateBoost()) Haptics.Both(0.5f, 0.15f);

                if (kb.hKey.wasPressedThisFrame) TryHorn();
                if (kb.rKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) carController.ResetUpright();
            }

            if (m_RightPrimary != null && m_RightPrimary.WasPressedThisFrame())
                if (carController.TryActivateBoost()) Haptics.Both(0.5f, 0.15f);

            if (m_LeftPrimary != null && m_LeftPrimary.WasPressedThisFrame())
                TryHorn();

            float mobileSteer = 0f;
            if (GameModeManager.IsMobile)
            {
                gas = Mathf.Max(gas, MobileInputBridge.Gas);
                brake = Mathf.Max(brake, MobileInputBridge.Brake);
                mobileSteer = MobileInputBridge.Steer;
                if (MobileInputBridge.ConsumeBoost()) carController.TryActivateBoost();
                if (MobileInputBridge.ConsumeHorn()) TryHorn();
                if (MobileInputBridge.ConsumeReset()) carController.ResetUpright();
                if (MobileInputBridge.ConsumeExit() && entryExit != null) entryExit.Exit();
            }

            float finalSteer;
            if (steeringWheel != null)
            {
                bool hasExternal = Mathf.Abs(keySteer) > 0.01f || Mathf.Abs(mobileSteer) > 0.01f;
                float ext = Mathf.Abs(mobileSteer) > 0.01f ? mobileSteer : keySteer;
                steeringWheel.SetExternalSteer(ext, hasExternal && !steeringWheel.IsGrabbed);
                finalSteer = steeringWheel.NormalizedSteer;
            }
            else
            {
                finalSteer = Mathf.Abs(mobileSteer) > 0.01f ? mobileSteer : keySteer;
            }

            carController.SetInputs(finalSteer, gas, brake, handbrake);
        }

        void TryHorn()
        {
            if (Time.time < m_NextHornTime) return;
            m_NextHornTime = Time.time + hornCooldown;
            ProceduralSfx.PlayAt(ProceduralSfx.BeepLow, transform.position, 0.85f);
            Haptics.Pulse(UnityEngine.XR.XRNode.LeftHand, 0.25f, 0.1f);
        }
    }
}
