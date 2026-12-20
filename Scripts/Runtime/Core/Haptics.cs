using UnityEngine;
using UnityEngine.XR;

namespace VRRacing
{
    /// <summary>Rung tay cầm VR (OpenXR / legacy XR InputDevices). An toàn khi không có thiết bị.</summary>
    public static class Haptics
    {
        public static void Pulse(XRNode node, float amplitude, float duration)
        {
            var device = InputDevices.GetDeviceAtXRNode(node);
            if (!device.isValid) return;
            if (device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), duration);
        }

        public static void Both(float amplitude, float duration)
        {
            Pulse(XRNode.LeftHand, amplitude, duration);
            Pulse(XRNode.RightHand, amplitude, duration);
        }

        /// <summary>Rung điện thoại (chỉ Android/iOS).</summary>
        public static void PhoneVibrate()
        {
#if UNITY_ANDROID || UNITY_IOS
            if (GameModeManager.IsMobile) Handheld.Vibrate();
#endif
        }
    }
}
