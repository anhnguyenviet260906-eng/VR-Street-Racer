using UnityEngine;

namespace VRRacing
{
    /// <summary>Cầu nối dữ liệu điều khiển cảm ứng từ MobileTouchHUD tới VehicleInput & MobileFirstPersonLook.</summary>
    public static class MobileInputBridge
    {
        public static float Steer;
        public static float Gas;
        public static float Brake;
        public static Vector2 WalkMove;
        public static Vector2 LookDelta;

        static bool s_BoostPressed;
        static bool s_HornPressed;
        static bool s_ResetPressed;
        static bool s_ExitPressed;

        public static void TriggerBoost() => s_BoostPressed = true;
        public static void TriggerHorn() => s_HornPressed = true;
        public static void TriggerReset() => s_ResetPressed = true;
        public static void TriggerExit() => s_ExitPressed = true;

        public static bool ConsumeBoost() => Consume(ref s_BoostPressed);
        public static bool ConsumeHorn() => Consume(ref s_HornPressed);
        public static bool ConsumeReset() => Consume(ref s_ResetPressed);
        public static bool ConsumeExit() => Consume(ref s_ExitPressed);

        static bool Consume(ref bool flag)
        {
            if (!flag) return false;
            flag = false;
            return true;
        }
    }
}
