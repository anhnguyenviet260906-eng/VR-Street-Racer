using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VRRacing
{
    /// <summary>
    /// Đồng hồ tốc độ, vòng đua & thanh Boost gắn ngay trên taplo xe (World-Space Canvas trong VR).
    /// </summary>
    public class DashboardUI : MonoBehaviour
    {
        public CarController car;
        public LapManager lapManager;
        public TMP_Text speedText;
        public TMP_Text gearText;
        public TMP_Text lapText;
        public TMP_Text boostText;
        public Image boostBarFill;

        void Update()
        {
            if (car == null) return;

            if (speedText != null)
                speedText.text = $"{Mathf.RoundToInt(car.currentSpeedKmh):000}";

            if (gearText != null)
            {
                if (car.controlsLocked) gearText.text = "P";
                else if (car.brakeInput > 0.1f && car.currentSpeedKmh < 6f) gearText.text = "R";
                else gearText.text = "D";
            }

            if (boostText != null)
                boostText.text = car.boostRemaining > 0f ? "NITRO!" : $"BOOST {Mathf.RoundToInt(car.boostCharge)}%";

            if (boostBarFill != null)
                boostBarFill.fillAmount = car.boostCharge / Mathf.Max(1f, car.maxBoostCharge);

            if (lapText != null && lapManager != null)
            {
                var p = lapManager.GetPlayerProgress();
                if (p != null)
                    lapText.text = $"LAP {Mathf.Min(p.currentLap, lapManager.totalLaps)}/{lapManager.totalLaps} | #{lapManager.GetRank(p)}/{lapManager.TotalRacers}";
            }
        }
    }
}
