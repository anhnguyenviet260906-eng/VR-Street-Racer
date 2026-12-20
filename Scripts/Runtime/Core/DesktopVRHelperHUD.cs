using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace VRRacing
{
    /// <summary>
    /// HUD trên màn hình PC: hiển thị hướng dẫn góc trên-trái, biểu ngữ đếm ngược giữa màn hình,
    /// và bảng Thứ Hạng lớn (#x / 8) góc trên-phải trong suốt cuộc đua.
    /// </summary>
    public class DesktopVRHelperHUD : MonoBehaviour
    {
        public VehicleEntryExit playerCarEntry;
        public RaceManager raceManager;
        public LapManager lapManager;
        public TMP_FontAsset fontAsset;

        TMP_Text m_InfoText;
        TMP_Text m_BannerText;
        TMP_Text m_RankBadgeText;
        TMP_Text m_LeaderboardText;
        GameObject m_RankPanel;
        GameObject m_MinimapObj;
        GameObject m_LeaderboardPanel;

        void Start()
        {
            if (GameModeManager.IsMobile || UnityEngine.XR.XRSettings.isDeviceActive)
            {
                gameObject.SetActive(false);
                return;
            }

            if (playerCarEntry == null) playerCarEntry = FindAnyObjectByType<VehicleEntryExit>();
            if (raceManager == null) raceManager = FindAnyObjectByType<RaceManager>();
            if (lapManager == null) lapManager = FindAnyObjectByType<LapManager>();

            BuildOverlay();
        }

        void Update()
        {
            if (m_BannerText != null && raceManager != null)
                m_BannerText.text = raceManager.StatusBanner;

            if (m_RankBadgeText != null && lapManager != null)
            {
                var p = lapManager.GetPlayerProgress();
                if (p != null)
                {
                    int rank = lapManager.GetRank(p);
                    int total = lapManager.TotalRacers;
                    int lap = Mathf.Min(p.currentLap, lapManager.totalLaps);
                    string rankColor = rank == 1 ? "#FFD54F" : (rank <= 3 ? "#6BFF8B" : "#FFFFFF");
                    m_RankBadgeText.text =
                        $"<size=20>VỊ TRÍ</size>\n<color={rankColor}><b>#{rank}</b></color><size=28> / {total}</size>\n<size=20>VÒNG {lap}/{lapManager.totalLaps}</size>";
                }
            }

            if (m_InfoText == null) return;

            bool inside = VehicleEntryExit.ActiveVehicle != null;
            bool raceActiveOrDone = inside || (raceManager != null && raceManager.State != RaceState.WaitingForPlayer);
            if (m_RankPanel != null)
                m_RankPanel.SetActive(raceActiveOrDone);
            if (m_MinimapObj != null)
                m_MinimapObj.SetActive(raceActiveOrDone);

            bool finished = raceManager != null && raceManager.State == RaceState.Finished;
            if (m_LeaderboardPanel != null)
            {
                m_LeaderboardPanel.SetActive(finished);
                if (finished && m_LeaderboardText != null)
                    m_LeaderboardText.text = RaceMinimapWidget.FormatLeaderboardText(lapManager, raceManager);
            }
            if (finished && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                raceManager.RestartRace();

            if (!inside)
            {
                bool near = playerCarEntry != null && playerCarEntry.IsPlayerNear();
                string doorState = (playerCarEntry != null && playerCarEntry.driverDoor != null && playerCarEntry.driverDoor.IsOpen) ? "Mở" : "Đóng";
                m_InfoText.text =
                    $"<b>VR STREET RACER — GÓC NHÌN THỨ 3</b>\n" +
                    $"Trạng thái: Đi bộ {(near ? "— <color=#6BFF8B>Đang gần xe (sẵn sàng lên xe!)</color>" : "")} | Cửa lái: {doorState}\n" +
                    $"• <b>WASD / Mũi tên</b>: Đi bộ (<b>Shift</b>: chạy) | <b>Kéo chuột phải</b> hoặc <b>Q/E</b>: Xoay camera\n" +
                    $"• <b>O</b> (hoặc click cửa): Mở/đóng cửa | <b>F</b> (hoặc click ghế): Vào xe đua (Góc nhìn thứ 1)";
            }
            else
            {
                var car = VehicleEntryExit.ActiveVehicle.carController;
                int spd = car != null ? Mathf.RoundToInt(car.currentSpeedKmh) : 0;
                int boost = car != null ? Mathf.RoundToInt(car.boostCharge) : 0;
                string timeStr = raceManager != null ? RaceManager.FormatTime(raceManager.RaceElapsedTime) : "00:00.0";
                m_InfoText.text =
                    $"<b>ĐANG ĐUA LAPS (GÓC NHÌN THỨ 1)</b> — <b>{spd} km/h</b> | Thời gian: {timeStr} | Nitro: {boost}%\n" +
                    $"• Mục tiêu: Đua <b>3 vòng</b> qua các Checkpoint & vượt qua {Mathf.Max(0, (lapManager != null ? lapManager.TotalRacers - 1 : 7))} đối thủ (cán vạch xanh để Boost)\n" +
                    $"• <b>W/S</b> hoặc <b>Lên/Xuống</b>: Ga/Phanh | <b>A/D</b> hoặc <b>Trái/Phải</b>: Lái | <b>Space</b>: Phanh tay | <b>B</b>: Nitro | <b>F</b>: Xuống xe";
            }
        }

        void BuildOverlay()
        {
            var cGo = new GameObject("DesktopHelperCanvas");
            cGo.transform.SetParent(transform, false);
            var canvas = cGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            cGo.AddComponent<GraphicRaycaster>();

            // Bảng hướng dẫn góc trên-trái
            var panel = new GameObject("Panel");
            panel.transform.SetParent(cGo.transform, false);
            var prt = panel.AddComponent<RectTransform>();
            prt.anchorMin = new Vector2(0f, 1f);
            prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = new Vector2(16f, -16f);
            prt.sizeDelta = new Vector2(920f, 124f);
            panel.AddComponent<Image>().color = new Color(0.05f, 0.07f, 0.1f, 0.72f);

            var tGo = new GameObject("Text");
            tGo.transform.SetParent(panel.transform, false);
            var trt = tGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(14f, 8f);
            trt.offsetMax = new Vector2(-14f, -8f);
            m_InfoText = tGo.AddComponent<TextMeshProUGUI>();
            if (fontAsset != null) m_InfoText.font = fontAsset;
            m_InfoText.fontSize = 19;
            m_InfoText.color = Color.white;
            m_InfoText.raycastTarget = false;

            // Huy hiệu Thứ hạng lớn góc trên-phải (#1 / 8)
            m_RankPanel = new GameObject("RankBadge");
            m_RankPanel.transform.SetParent(cGo.transform, false);
            var rrt = m_RankPanel.AddComponent<RectTransform>();
            rrt.anchorMin = new Vector2(1f, 1f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(1f, 1f);
            rrt.anchoredPosition = new Vector2(-20f, -16f);
            rrt.sizeDelta = new Vector2(210f, 130f);
            m_RankPanel.AddComponent<Image>().color = new Color(0.05f, 0.08f, 0.14f, 0.82f);

            var rtGo = new GameObject("RankText");
            rtGo.transform.SetParent(m_RankPanel.transform, false);
            var rtrt = rtGo.AddComponent<RectTransform>();
            rtrt.anchorMin = Vector2.zero;
            rtrt.anchorMax = Vector2.one;
            rtrt.offsetMin = new Vector2(8f, 6f);
            rtrt.offsetMax = new Vector2(-8f, -6f);
            m_RankBadgeText = rtGo.AddComponent<TextMeshProUGUI>();
            if (fontAsset != null) m_RankBadgeText.font = fontAsset;
            m_RankBadgeText.fontSize = 48;
            m_RankBadgeText.alignment = TextAlignmentOptions.Center;
            m_RankBadgeText.color = Color.white;
            m_RankBadgeText.raycastTarget = false;

            // Biểu ngữ giữa màn hình (Đếm ngược / Vòng cuối / Hoàn thành)
            var bGo = new GameObject("Banner");
            bGo.transform.SetParent(cGo.transform, false);
            var brt = bGo.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.15f, 0.78f);
            brt.anchorMax = new Vector2(0.85f, 0.88f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            m_BannerText = bGo.AddComponent<TextMeshProUGUI>();
            if (fontAsset != null) m_BannerText.font = fontAsset;
            m_BannerText.fontSize = 36;
            m_BannerText.alignment = TextAlignmentOptions.Center;
            m_BannerText.color = new Color(1f, 0.88f, 0.25f, 1f);
            m_BannerText.raycastTarget = false;

            // Minimap đường đua 8 xe bên dưới bảng Thứ hạng
            var mm = RaceMinimapWidget.Create(cGo.transform, lapManager,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -158f), new Vector2(210f, 210f));
            m_MinimapObj = mm.gameObject;

            // Bảng tổng kết cuối trận + nút Đua lại
            m_LeaderboardPanel = new GameObject("LeaderboardPanel");
            m_LeaderboardPanel.transform.SetParent(cGo.transform, false);
            var lrt = m_LeaderboardPanel.AddComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0.5f);
            lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.sizeDelta = new Vector2(560f, 450f);
            m_LeaderboardPanel.AddComponent<Image>().color = new Color(0.04f, 0.06f, 0.11f, 0.90f);

            var titleGo = new GameObject("Title");
            titleGo.transform.SetParent(m_LeaderboardPanel.transform, false);
            var titRt = titleGo.AddComponent<RectTransform>();
            titRt.anchorMin = new Vector2(0f, 0.84f);
            titRt.anchorMax = new Vector2(1f, 0.98f);
            titRt.offsetMin = Vector2.zero;
            titRt.offsetMax = Vector2.zero;
            var titleTxt = titleGo.AddComponent<TextMeshProUGUI>();
            if (fontAsset != null) titleTxt.font = fontAsset;
            titleTxt.text = "BẢNG XẾP HẠNG CHUNG CUỘC";
            titleTxt.fontSize = 30;
            titleTxt.alignment = TextAlignmentOptions.Center;
            titleTxt.color = new Color(1f, 0.86f, 0.25f, 1f);

            var listGo = new GameObject("Standings");
            listGo.transform.SetParent(m_LeaderboardPanel.transform, false);
            var listRt = listGo.AddComponent<RectTransform>();
            listRt.anchorMin = new Vector2(0.08f, 0.20f);
            listRt.anchorMax = new Vector2(0.92f, 0.82f);
            listRt.offsetMin = Vector2.zero;
            listRt.offsetMax = Vector2.zero;
            m_LeaderboardText = listGo.AddComponent<TextMeshProUGUI>();
            if (fontAsset != null) m_LeaderboardText.font = fontAsset;
            m_LeaderboardText.fontSize = 23;
            m_LeaderboardText.alignment = TextAlignmentOptions.TopLeft;
            m_LeaderboardText.color = Color.white;

            var btnGo = new GameObject("RestartButton");
            btnGo.transform.SetParent(m_LeaderboardPanel.transform, false);
            var brtBtn = btnGo.AddComponent<RectTransform>();
            brtBtn.anchorMin = new Vector2(0.28f, 0.04f);
            brtBtn.anchorMax = new Vector2(0.72f, 0.16f);
            brtBtn.offsetMin = Vector2.zero;
            brtBtn.offsetMax = Vector2.zero;
            btnGo.AddComponent<Image>().color = new Color(0.14f, 0.72f, 0.36f, 0.95f);
            var btn = btnGo.AddComponent<Button>();
            btn.onClick.AddListener(() => { if (raceManager != null) raceManager.RestartRace(); });

            var btnLblGo = new GameObject("Label");
            btnLblGo.transform.SetParent(btnGo.transform, false);
            var blrt = btnLblGo.AddComponent<RectTransform>();
            blrt.anchorMin = Vector2.zero; blrt.anchorMax = Vector2.one;
            blrt.offsetMin = Vector2.zero; blrt.offsetMax = Vector2.zero;
            var btnTxt = btnLblGo.AddComponent<TextMeshProUGUI>();
            if (fontAsset != null) btnTxt.font = fontAsset;
            btnTxt.text = "ĐUA LẠI (R)";
            btnTxt.fontSize = 26;
            btnTxt.alignment = TextAlignmentOptions.Center;
            btnTxt.color = Color.white;

            m_LeaderboardPanel.SetActive(false);
        }
    }
}
