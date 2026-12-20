using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing
{
    public enum RaceState { WaitingForPlayer, Countdown, Racing, Finished }

    /// <summary>Quản lý vòng đời cuộc đua: Chờ người chơi lên xe -> Đếm ngược 3-2-1 -> Đua -> Kết thúc.</summary>
    public class RaceManager : MonoBehaviour
    {
        public LapManager lapManager;
        public CarController playerCar;
        public AICarController[] aiCars;
        public Renderer[] startLightRenderers;
        public string[] aiNames = { "AI Red", "AI Blue", "AI Gold", "AI Green", "AI White", "AI Orange", "AI Purple" };

        public RaceState State { get; private set; } = RaceState.WaitingForPlayer;
        public string StatusBanner { get; private set; } = "Đi bộ lại gần xe, mở cửa (Grab/O) và ngồi vào ghế (Click/F) để bắt đầu!";
        public float RaceElapsedTime { get; private set; }
        public bool IsCountdownActive => State == RaceState.Countdown;

        float m_RaceStartTime;
        static readonly int k_EmissionColor = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock m_LightMpb;

        void Awake()
        {
            m_LightMpb = new MaterialPropertyBlock();
            if (lapManager == null) lapManager = FindAnyObjectByType<LapManager>();
            if (lapManager != null)
            {
                if (playerCar != null) lapManager.RegisterRacer(playerCar, "Bạn", true);
                if (aiCars != null)
                {
                    for (int i = 0; i < aiCars.Length; i++)
                    {
                        if (aiCars[i] == null) continue;
                        var c = aiCars[i].GetComponent<CarController>();
                        string n = (aiNames != null && i < aiNames.Length) ? aiNames[i] : $"AI {i + 1}";
                        lapManager.RegisterRacer(c, n, false);
                    }
                }
                lapManager.OnLapCompleted += HandleLap;
                lapManager.OnRacerFinished += HandleFinish;
            }
        }

        void Start()
        {
            LockAllCars(true);
            SetStartLights(0, false, false);
        }

        public void RestartRace()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void Update()
        {
            if (State == RaceState.Racing)
                RaceElapsedTime = Time.time - m_RaceStartTime;
        }

        public void StartRaceCountdown()
        {
            if (State != RaceState.WaitingForPlayer) return;
            StartCoroutine(CountdownRoutine());
        }

        IEnumerator CountdownRoutine()
        {
            State = RaceState.Countdown;
            LockAllCars(true);

            string[] steps = { "3", "2", "1" };
            for (int i = 0; i < steps.Length; i++)
            {
                StatusBanner = $"CHUẨN BỊ: {steps[i]}";
                SetStartLights(i + 1, true, false);
                PlayCenterSfx(ProceduralSfx.BeepLow, 0.7f);
                Haptics.Both(0.25f, 0.08f);
                yield return new WaitForSeconds(0.65f);
            }

            State = RaceState.Racing;
            m_RaceStartTime = Time.time;
            if (lapManager != null) lapManager.ResetAll();
            LockAllCars(false);

            SetStartLights(3, false, true);
            StatusBanner = "XUẤT PHÁT! (GO!)";
            PlayCenterSfx(ProceduralSfx.BeepHigh, 0.9f);
            Haptics.Both(0.6f, 0.18f);
            yield return new WaitForSeconds(2.0f);
            SetStartLights(0, false, false);
            if (State == RaceState.Racing) StatusBanner = string.Empty;
        }

        void SetStartLights(int litPairs, bool redPhase, bool greenGo)
        {
            if (startLightRenderers == null || startLightRenderers.Length == 0) return;
            if (m_LightMpb == null) m_LightMpb = new MaterialPropertyBlock();

            Color redGlow = new Color(4.5f, 0.18f, 0.08f, 1f);
            Color greenGlow = new Color(0.18f, 4.5f, 0.45f, 1f);
            Color offCol = new Color(0.05f, 0.02f, 0.02f, 1f);

            for (int i = 0; i < startLightRenderers.Length; i++)
            {
                var r = startLightRenderers[i];
                if (r == null) continue;
                int pairIdx = i / 2;
                Color c = offCol;
                if (greenGo) c = greenGlow;
                else if (redPhase && pairIdx < litPairs) c = redGlow;

                r.GetPropertyBlock(m_LightMpb);
                m_LightMpb.SetColor(k_EmissionColor, c);
                r.SetPropertyBlock(m_LightMpb);
            }
        }

        void HandleLap(RacerProgress r, int newLap)
        {
            if (!r.isPlayer) return;
            StatusBanner = newLap == lapManager.totalLaps ? "VÒNG CUỐI!" : $"VÒNG {newLap}/{lapManager.totalLaps}";
            StartCoroutine(ClearBannerAfter(2.5f));
        }

        void HandleFinish(RacerProgress r)
        {
            if (!r.isPlayer) return;
            State = RaceState.Finished;
            int rank = lapManager.GetRank(r);
            int total = lapManager != null ? lapManager.TotalRacers : 8;
            StatusBanner = $"HOÀN THÀNH! Hạng #{rank}/{total} - Thời gian: {FormatTime(RaceElapsedTime)}";
        }

        IEnumerator ClearBannerAfter(float sec)
        {
            yield return new WaitForSeconds(sec);
            if (State == RaceState.Racing) StatusBanner = string.Empty;
        }

        void LockAllCars(bool locked)
        {
            if (playerCar != null) playerCar.controlsLocked = locked;
            if (aiCars != null)
            {
                foreach (var ai in aiCars)
                {
                    if (ai == null) continue;
                    var cc = ai.GetComponent<CarController>();
                    if (cc != null) cc.controlsLocked = locked;
                }
            }
        }

        void PlayCenterSfx(AudioClip clip, float vol)
        {
            Vector3 pos = playerCar != null ? playerCar.transform.position : transform.position;
            ProceduralSfx.PlayAt(clip, pos, vol);
        }

        public static string FormatTime(float t)
        {
            int min = Mathf.FloorToInt(t / 60f);
            float sec = t % 60f;
            return $"{min:00}:{sec:00.0}";
        }
    }
}
