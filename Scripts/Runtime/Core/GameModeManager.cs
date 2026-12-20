using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace VRRacing
{
    public enum ControlMode { Desktop, XRHeadset, Mobile }

    /// <summary>
    /// Quản lý chế độ điều khiển:
    ///  - Desktop (mặc định trên PC): Nhân vật góc nhìn thứ 3 ngoài xe -> vào xe chuyển góc nhìn thứ 1.
    ///  - XRHeadset: Khi đeo kính VR thật có OpenXR runtime.
    ///  - Mobile: Điện thoại (cảm ứng góc nhìn thứ 3 -> thứ 1 trong xe).
    /// Bấm F9 trên PC để bật/tắt XR Interaction Simulator nếu muốn test tay cầm VR giả lập.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GameModeManager : MonoBehaviour
    {
        public static ControlMode Mode { get; private set; } = ControlMode.Desktop;
        public static bool IsMobile => Mode == ControlMode.Mobile;
        public static bool IsXRHeadset => Mode == ControlMode.XRHeadset;

        [Tooltip("Bật để test giao diện điện thoại ngay trong Editor.")]
        public bool forceMobileInEditor = false;

        [Tooltip("Bật XR Interaction Simulator thay cho điều khiển nhân vật góc nhìn thứ 3.")]
        public bool useXRSimulatorInEditor = false;

        GameObject m_SimulatorObj;

        void Awake()
        {
            bool mobile;
#if UNITY_EDITOR
            mobile = forceMobileInEditor;
#else
            mobile = Application.isMobilePlatform && !XRSettings.isDeviceActive;
#endif
            if (mobile) Mode = ControlMode.Mobile;
            else if (XRSettings.isDeviceActive) Mode = ControlMode.XRHeadset;
            else Mode = ControlMode.Desktop;

            Debug.Log("[VRRacing] Control mode = " + Mode);

            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (mb == null) continue;
                var n = mb.GetType().Name;
                if (n == "XRInteractionSimulator" || n == "XRDeviceSimulator")
                {
                    m_SimulatorObj = mb.gameObject;
                    break;
                }
            }

            if (m_SimulatorObj != null)
                m_SimulatorObj.SetActive(!IsMobile && !IsXRHeadset && useXRSimulatorInEditor);

            if (!IsXRHeadset)
            {
                var origin = FindAnyObjectByType<XROrigin>();
                if (origin != null)
                {
                    foreach (var t in origin.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.Contains("Left Controller") || t.name.Contains("Right Controller") ||
                            t.name.Contains("Left Hand") || t.name.Contains("Right Hand"))
                            t.gameObject.SetActive(false);
                    }

                    foreach (var lp in origin.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (lp == null) continue;
                        if (lp is UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider)
                            lp.enabled = false;
                    }
                }
            }

            if (IsMobile) SetupMobileEventSystem();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (!IsMobile && !IsXRHeadset && kb != null && kb.f9Key.wasPressedThisFrame && m_SimulatorObj != null)
            {
                useXRSimulatorInEditor = !useXRSimulatorInEditor;
                m_SimulatorObj.SetActive(useXRSimulatorInEditor);
                Debug.Log("[VRRacing] XR Interaction Simulator = " + useXRSimulatorInEditor);
            }
        }

        void SetupMobileEventSystem()
        {
            var es = FindAnyObjectByType<EventSystem>();
            if (es == null) es = new GameObject("EventSystem").AddComponent<EventSystem>();
            foreach (var m in es.GetComponents<BaseInputModule>())
                if (!(m is UnityEngine.InputSystem.UI.InputSystemUIInputModule)) m.enabled = false;
            if (es.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() == null)
                es.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.targetFrameRate = 60;
        }
    }
}
