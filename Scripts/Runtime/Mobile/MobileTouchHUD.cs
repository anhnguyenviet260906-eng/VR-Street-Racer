using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace VRRacing
{
    /// <summary>
    /// Tự tạo giao diện cảm ứng đầy đủ khi chạy trên điện thoại (GameModeManager.IsMobile):
    ///  - Ngoài xe: Joystick đi bộ + vùng vuốt xoay camera + nút Mở cửa / Vào xe.
    ///  - Trong xe: Trái / Phải, Ga / Phanh, Nitro, Còi, Ra xe, Lật xe, HUD tốc độ & vòng đua.
    /// </summary>
    public class MobileTouchHUD : MonoBehaviour
    {
        public VehicleEntryExit playerCarEntry;
        public RaceManager raceManager;
        public LapManager lapManager;
        public TMP_FontAsset fontAsset;

        GameObject m_OnFootRoot;
        GameObject m_DrivingRoot;
        GameObject m_LeaderboardPanel;
        TMP_Text m_HudText;
        TMP_Text m_BannerText;
        TMP_Text m_LeaderboardText;
        Button m_EnterCarBtn;
        Button m_DoorBtn;

        bool m_SteerLeft;
        bool m_SteerRight;
        bool m_GasHeld;
        bool m_BrakeHeld;

        void Start()
        {
            if (!GameModeManager.IsMobile)
            {
                gameObject.SetActive(false);
                return;
            }

            if (playerCarEntry == null) playerCarEntry = FindAnyObjectByType<VehicleEntryExit>();
            if (raceManager == null) raceManager = FindAnyObjectByType<RaceManager>();
            if (lapManager == null) lapManager = FindAnyObjectByType<LapManager>();

            BuildCanvas();
        }

        void Update()
        {
            if (!GameModeManager.IsMobile) return;

            bool driving = VehicleEntryExit.ActiveVehicle != null;
            if (m_OnFootRoot != null) m_OnFootRoot.SetActive(!driving);
            if (m_DrivingRoot != null) m_DrivingRoot.SetActive(driving);

            if (driving)
            {
                float s = (m_SteerRight ? 1f : 0f) - (m_SteerLeft ? 1f : 0f);
                MobileInputBridge.Steer = s;
                MobileInputBridge.Gas = m_GasHeld ? 1f : 0f;
                MobileInputBridge.Brake = m_BrakeHeld ? 1f : 0f;
            }
            else
            {
                MobileInputBridge.Steer = 0f;
                MobileInputBridge.Gas = 0f;
                MobileInputBridge.Brake = 0f;
                bool near = playerCarEntry != null && playerCarEntry.IsPlayerNear();
                if (m_EnterCarBtn != null) m_EnterCarBtn.gameObject.SetActive(near);
                if (m_DoorBtn != null) m_DoorBtn.gameObject.SetActive(near);
            }

            UpdateHudText(driving);

            bool finished = raceManager != null && raceManager.State == RaceState.Finished;
            if (m_LeaderboardPanel != null)
            {
                m_LeaderboardPanel.SetActive(finished);
                if (finished && m_LeaderboardText != null)
                    m_LeaderboardText.text = RaceMinimapWidget.FormatLeaderboardText(lapManager, raceManager);
            }
        }

        void UpdateHudText(bool driving)
        {
            if (m_BannerText != null && raceManager != null)
                m_BannerText.text = raceManager.StatusBanner;

            if (m_HudText == null) return;
            if (!driving)
            {
                m_HudText.text = "GÓC NHÌN THỨ 3 (ĐI BỘ)\nLại gần xe để mở cửa & vào lái (góc nhìn thứ 1)";
                return;
            }

            var car = VehicleEntryExit.ActiveVehicle.carController;
            int spd = car != null ? Mathf.RoundToInt(car.currentSpeedKmh) : 0;
            int boost = car != null ? Mathf.RoundToInt(car.boostCharge) : 0;
            string lapStr = "";
            if (lapManager != null)
            {
                var p = lapManager.GetPlayerProgress();
                if (p != null)
                    lapStr = $" | HẠNG #{lapManager.GetRank(p)}/{lapManager.TotalRacers} | VÒNG {Mathf.Min(p.currentLap, lapManager.totalLaps)}/{lapManager.totalLaps}";
            }
            m_HudText.text = $"{spd} km/h{lapStr} | NITRO {boost}%";
        }

        void BuildCanvas()
        {
            var canvasGo = new GameObject("MobileCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Vùng vuốt xoay góc nhìn (nền sau cùng, phía trên-phải màn hình)
            var lookPad = CreatePanel("TouchLookPad", canvasGo.transform,
                new Vector2(0.35f, 0.25f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0f));
            var lookDrag = lookPad.AddComponent<TouchLookArea>();

            // HUD trạng thái trên cùng
            var topBar = CreatePanel("TopBar", canvasGo.transform,
                new Vector2(0.22f, 0.88f), new Vector2(0.78f, 0.98f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
            m_HudText = CreateText("HudInfo", topBar.transform, "0 km/h", 30, TextAlignmentOptions.Center);

            var bannerGo = CreatePanel("Banner", canvasGo.transform,
                new Vector2(0.15f, 0.72f), new Vector2(0.85f, 0.85f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
            m_BannerText = CreateText("BannerTxt", bannerGo.transform, "", 38, TextAlignmentOptions.Center);
            m_BannerText.color = new Color(1f, 0.88f, 0.25f, 1f);

            // --- ON FOOT UI ---
            m_OnFootRoot = new GameObject("OnFootUI");
            m_OnFootRoot.transform.SetParent(canvasGo.transform, false);
            StretchFull(m_OnFootRoot.AddComponent<RectTransform>());

            // Virtual Joystick trái
            var joyBg = CreatePanel("JoystickBg", m_OnFootRoot.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(160f, 160f), new Vector2(220f, 220f),
                new Color(1f, 1f, 1f, 0.16f));
            var joyKnob = CreatePanel("Knob", joyBg.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(86f, 86f),
                new Color(1f, 1f, 1f, 0.65f));
            var joy = joyBg.AddComponent<VirtualJoystick>();
            joy.knob = joyKnob.GetComponent<RectTransform>();

            m_DoorBtn = CreateActionButton("BtnDoor", m_OnFootRoot.transform,
                new Vector2(1f, 0f), new Vector2(-360f, 140f), new Vector2(240f, 95f),
                "MỞ / ĐÓNG CỬA", new Color(0.16f, 0.52f, 0.92f, 0.9f),
                () => { if (playerCarEntry != null && playerCarEntry.driverDoor != null) playerCarEntry.driverDoor.Toggle(); });

            m_EnterCarBtn = CreateActionButton("BtnEnter", m_OnFootRoot.transform,
                new Vector2(1f, 0f), new Vector2(-130f, 140f), new Vector2(220f, 95f),
                "VÀO XE LÁI", new Color(0.15f, 0.72f, 0.34f, 0.92f),
                () => { if (playerCarEntry != null) playerCarEntry.TryEnter(); });

            // --- DRIVING UI ---
            m_DrivingRoot = new GameObject("DrivingUI");
            m_DrivingRoot.transform.SetParent(canvasGo.transform, false);
            StretchFull(m_DrivingRoot.AddComponent<RectTransform>());

            CreateHoldButton("BtnLeft", m_DrivingRoot.transform, new Vector2(0f, 0f), new Vector2(140f, 140f), new Vector2(180f, 150f),
                "◄ TRÁI", new Color(0.12f, 0.14f, 0.18f, 0.82f), v => m_SteerLeft = v);
            CreateHoldButton("BtnRight", m_DrivingRoot.transform, new Vector2(0f, 0f), new Vector2(345f, 140f), new Vector2(180f, 150f),
                "PHẢI ►", new Color(0.12f, 0.14f, 0.18f, 0.82f), v => m_SteerRight = v);

            CreateHoldButton("BtnBrake", m_DrivingRoot.transform, new Vector2(1f, 0f), new Vector2(-335f, 140f), new Vector2(180f, 150f),
                "PHANH / LÙI", new Color(0.82f, 0.18f, 0.18f, 0.88f), v => m_BrakeHeld = v);
            CreateHoldButton("BtnGas", m_DrivingRoot.transform, new Vector2(1f, 0f), new Vector2(-135f, 165f), new Vector2(190f, 200f),
                "GA ▲", new Color(0.14f, 0.74f, 0.36f, 0.9f), v => m_GasHeld = v);

            CreateActionButton("BtnBoost", m_DrivingRoot.transform, new Vector2(1f, 0f), new Vector2(-135f, 345f), new Vector2(170f, 84f),
                "NITRO", new Color(0.95f, 0.62f, 0.08f, 0.92f), MobileInputBridge.TriggerBoost);
            CreateActionButton("BtnHorn", m_DrivingRoot.transform, new Vector2(1f, 0f), new Vector2(-335f, 345f), new Vector2(140f, 84f),
                "CÒI", new Color(0.28f, 0.34f, 0.45f, 0.85f), MobileInputBridge.TriggerHorn);

            CreateActionButton("BtnExit", m_DrivingRoot.transform, new Vector2(1f, 1f), new Vector2(-120f, -65f), new Vector2(190f, 70f),
                "RA XE", new Color(0.75f, 0.22f, 0.22f, 0.88f), MobileInputBridge.TriggerExit);
            CreateActionButton("BtnReset", m_DrivingRoot.transform, new Vector2(0f, 1f), new Vector2(120f, -65f), new Vector2(190f, 70f),
                "LẬT XE", new Color(0.25f, 0.3f, 0.38f, 0.85f), MobileInputBridge.TriggerReset);

            RaceMinimapWidget.Create(m_DrivingRoot.transform, lapManager,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -112f), new Vector2(160f, 160f));

            // Bảng tổng kết cuối trận cho Mobile + nút Đua lại
            m_LeaderboardPanel = CreatePanel("MobileLeaderboard", canvasGo.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 460f),
                new Color(0.04f, 0.06f, 0.11f, 0.92f));
            var lbTitle = CreatePanel("TitleBg", m_LeaderboardPanel.transform,
                new Vector2(0f, 0.84f), new Vector2(1f, 0.98f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
            var lbTitleTxt = CreateText("Title", lbTitle.transform, "KẾT QUẢ CUỘC ĐUA", 32, TextAlignmentOptions.Center);
            lbTitleTxt.color = new Color(1f, 0.86f, 0.25f, 1f);

            var lbBody = CreatePanel("StandingsBg", m_LeaderboardPanel.transform,
                new Vector2(0.08f, 0.22f), new Vector2(0.92f, 0.82f), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
            m_LeaderboardText = CreateText("Standings", lbBody.transform, "", 24, TextAlignmentOptions.TopLeft);

            CreateActionButton("BtnRestart", m_LeaderboardPanel.transform, new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(260f, 72f),
                "ĐUA LẠI", new Color(0.14f, 0.72f, 0.36f, 0.96f), () => { if (raceManager != null) raceManager.RestartRace(); });
            m_LeaderboardPanel.SetActive(false);
        }

        GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            var img = go.AddComponent<Image>();
            img.color = bg;
            return go;
        }

        TMP_Text CreateText(string name, Transform parent, string content, float size, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            StretchFull(rt);
            var txt = go.AddComponent<TextMeshProUGUI>();
            if (fontAsset != null) txt.font = fontAsset;
            txt.text = content;
            txt.fontSize = size;
            txt.alignment = align;
            txt.color = Color.white;
            txt.raycastTarget = false;
            return txt;
        }

        Button CreateActionButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, Color bg, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreatePanel(name, parent, anchor, anchor, pos, size, bg);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateText("Label", go.transform, label, 26, TextAlignmentOptions.Center);
            return btn;
        }

        void CreateHoldButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, Color bg, System.Action<bool> onState)
        {
            var go = CreatePanel(name, parent, anchor, anchor, pos, size, bg);
            var hold = go.AddComponent<HoldButton>();
            hold.onChanged = onState;
            CreateText("Label", go.transform, label, 28, TextAlignmentOptions.Center);
        }

        static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }

    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action<bool> onChanged;
        public void OnPointerDown(PointerEventData eventData) => onChanged?.Invoke(true);
        public void OnPointerUp(PointerEventData eventData) => onChanged?.Invoke(false);
        public void OnPointerExit(PointerEventData eventData) => onChanged?.Invoke(false);
    }

    public class TouchLookArea : MonoBehaviour, IDragHandler
    {
        public void OnDrag(PointerEventData eventData)
        {
            MobileInputBridge.LookDelta += eventData.delta;
        }
    }

    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform knob;
        public float maxRadius = 75f;
        RectTransform m_Bg;

        void Awake() => m_Bg = GetComponent<RectTransform>();

        public void OnPointerDown(PointerEventData eventData) => UpdateStick(eventData);
        public void OnDrag(PointerEventData eventData) => UpdateStick(eventData);

        public void OnPointerUp(PointerEventData eventData)
        {
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            MobileInputBridge.WalkMove = Vector2.zero;
        }

        void UpdateStick(PointerEventData eventData)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Bg, eventData.position, eventData.pressEventCamera, out var local))
                return;
            Vector2 clamped = Vector2.ClampMagnitude(local, maxRadius);
            if (knob != null) knob.anchoredPosition = clamped;
            MobileInputBridge.WalkMove = clamped / maxRadius;
        }
    }
}
