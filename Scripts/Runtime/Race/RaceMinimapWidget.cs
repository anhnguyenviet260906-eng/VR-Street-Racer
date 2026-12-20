using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace VRRacing
{
    /// <summary>
    /// Widget Minimap đường đua (tự vẽ quỹ đạo đường đua từ checkpoints/spline và chấm 8 xe trực tiếp)
    /// + hàm dùng chung dựng bảng xếp hạng cuối trận cho PC và Mobile.
    /// </summary>
    public class RaceMinimapWidget : MonoBehaviour
    {
        public LapManager lapManager;
        RectTransform m_TrackRect;
        Vector2 m_BoundsMin;
        Vector2 m_BoundsSize;
        readonly List<(RacerProgress racer, RectTransform dot)> m_Dots = new List<(RacerProgress, RectTransform)>();

        static readonly Color[] k_AiColors =
        {
            new Color(0.95f, 0.25f, 0.25f, 1f), // AI Red
            new Color(0.25f, 0.55f, 1.00f, 1f), // AI Blue
            new Color(1.00f, 0.80f, 0.18f, 1f), // AI Gold
            new Color(0.22f, 0.82f, 0.42f, 1f), // AI Green
            new Color(0.92f, 0.94f, 0.96f, 1f), // AI White
            new Color(1.00f, 0.52f, 0.14f, 1f), // AI Orange
            new Color(0.68f, 0.32f, 0.96f, 1f)  // AI Purple
        };

        public static RaceMinimapWidget Create(Transform canvasParent, LapManager lapMgr,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var root = new GameObject("MinimapPanel");
            root.transform.SetParent(canvasParent, false);
            var rt = root.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var bg = root.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.06f, 0.11f, 0.78f);
            bg.raycastTarget = false;

            var inner = new GameObject("TrackImage");
            inner.transform.SetParent(root.transform, false);
            var irt = inner.AddComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(10f, 10f);
            irt.offsetMax = new Vector2(-10f, -10f);
            var raw = inner.AddComponent<RawImage>();
            raw.raycastTarget = false;

            var widget = root.AddComponent<RaceMinimapWidget>();
            widget.lapManager = lapMgr;
            widget.m_TrackRect = irt;
            widget.BuildMapTexture(raw);
            widget.BuildRacerDots();
            return widget;
        }

        void BuildMapTexture(RawImage raw)
        {
            Vector3[] pts = null;
            if (lapManager != null && lapManager.minimapTrackPoints != null && lapManager.minimapTrackPoints.Length >= 4)
            {
                pts = lapManager.minimapTrackPoints;
            }
            else if (lapManager != null && lapManager.checkpoints != null && lapManager.checkpoints.Length >= 4)
            {
                pts = new Vector3[lapManager.checkpoints.Length];
                for (int i = 0; i < pts.Length; i++)
                    pts[i] = lapManager.checkpoints[i] != null ? lapManager.checkpoints[i].transform.position : Vector3.zero;
            }

            if (pts == null || pts.Length < 4) return;

            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var p in pts)
            {
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }

            float span = Mathf.Max(maxX - minX, maxZ - minZ, 10f) * 1.16f;
            float cx = (minX + maxX) * 0.5f;
            float cz = (minZ + maxZ) * 0.5f;
            m_BoundsMin = new Vector2(cx - span * 0.5f, cz - span * 0.5f);
            m_BoundsSize = new Vector2(span, span);

            const int res = 192;
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[res * res];

            // Vẽ viền đường đua & lòng đường
            DrawLoop(px, res, pts, 6, new Color32(18, 28, 46, 235));
            DrawLoop(px, res, pts, 3, new Color32(125, 195, 255, 225));

            // Đánh dấu vạch xuất phát tại pts[0]
            Vector2 sUv = WorldToNorm(pts[0]);
            StampDisc(px, res, Mathf.RoundToInt(sUv.x * (res - 1)), Mathf.RoundToInt(sUv.y * (res - 1)), 5, new Color32(255, 225, 85, 255));

            tex.SetPixels32(px);
            tex.Apply(false, false);
            raw.texture = tex;
        }

        void DrawLoop(Color32[] px, int res, Vector3[] pts, int radius, Color32 col)
        {
            int n = pts.Length;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = WorldToNorm(pts[i]) * (res - 1);
                Vector2 b = WorldToNorm(pts[(i + 1) % n]) * (res - 1);
                int steps = Mathf.Max(4, Mathf.CeilToInt(Vector2.Distance(a, b) * 1.5f));
                for (int s = 0; s <= steps; s++)
                {
                    Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                    StampDisc(px, res, Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), radius, col);
                }
            }
        }

        static void StampDisc(Color32[] px, int res, int cx, int cy, int r, Color32 col)
        {
            int r2 = r * r;
            for (int dy = -r; dy <= r; dy++)
            {
                int y = cy + dy;
                if (y < 0 || y >= res) continue;
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int x = cx + dx;
                    if (x < 0 || x >= res) continue;
                    px[y * res + x] = col;
                }
            }
        }

        void BuildRacerDots()
        {
            if (lapManager == null || m_TrackRect == null) return;
            m_Dots.Clear();

            int aiIdx = 0;
            RacerProgress playerRacer = null;
            RectTransform playerDot = null;

            foreach (var r in lapManager.racers)
            {
                if (r == null || r.car == null) continue;
                Color c = r.isPlayer
                    ? new Color(0.25f, 1.0f, 0.55f, 1f)
                    : k_AiColors[aiIdx++ % k_AiColors.Length];
                float sz = r.isPlayer ? 15f : 10f;

                var dGo = new GameObject(r.isPlayer ? "Dot_Player" : $"Dot_{r.racerName}");
                dGo.transform.SetParent(m_TrackRect, false);
                var drt = dGo.AddComponent<RectTransform>();
                drt.anchorMin = Vector2.zero;
                drt.anchorMax = Vector2.zero;
                drt.pivot = new Vector2(0.5f, 0.5f);
                drt.sizeDelta = new Vector2(sz, sz);

                var img = dGo.AddComponent<Image>();
                img.color = c;
                img.raycastTarget = false;

                if (r.isPlayer)
                {
                    playerRacer = r;
                    playerDot = drt;
                }
                else
                {
                    m_Dots.Add((r, drt));
                }
            }

            if (playerRacer != null && playerDot != null)
            {
                playerDot.SetAsLastSibling();
                m_Dots.Add((playerRacer, playerDot));
            }
        }

        void Update()
        {
            if (m_TrackRect == null || m_BoundsSize.x <= 0.1f) return;
            Vector2 rectSize = m_TrackRect.rect.size;
            foreach (var item in m_Dots)
            {
                if (item.racer == null || item.racer.car == null || item.dot == null) continue;
                Vector2 uv = WorldToNorm(item.racer.car.transform.position);
                item.dot.anchoredPosition = new Vector2(uv.x * rectSize.x, uv.y * rectSize.y);
            }
        }

        Vector2 WorldToNorm(Vector3 worldPos)
        {
            float nx = Mathf.Clamp01((worldPos.x - m_BoundsMin.x) / m_BoundsSize.x);
            float ny = Mathf.Clamp01((worldPos.z - m_BoundsMin.y) / m_BoundsSize.y);
            return new Vector2(nx, ny);
        }

        public static string FormatLeaderboardText(LapManager lapMgr, RaceManager raceMgr)
        {
            if (lapMgr == null) return "";
            var sorted = lapMgr.GetSortedStandings();
            var sb = new StringBuilder();
            for (int i = 0; i < sorted.Count; i++)
            {
                var r = sorted[i];
                string status = r.finished
                    ? "Đã về đích"
                    : $"Vòng {Mathf.Min(r.currentLap, lapMgr.totalLaps)}/{lapMgr.totalLaps}";
                if (r.isPlayer)
                {
                    string t = raceMgr != null ? $" ({RaceManager.FormatTime(raceMgr.RaceElapsedTime)})" : "";
                    sb.AppendLine($"<color=#FFD54F><b>#{i + 1}  {r.racerName}  —  {status}{t}</b></color>");
                }
                else
                {
                    sb.AppendLine($"#{i + 1}  {r.racerName}  —  {status}");
                }
            }
            return sb.ToString();
        }
    }
}
