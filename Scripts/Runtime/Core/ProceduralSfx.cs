using System.Collections.Generic;
using UnityEngine;

namespace VRRacing
{
    /// <summary>
    /// Tạo âm thanh bằng code (không cần file audio): click cửa, va chạm, bíp đếm ngược, boost.
    /// </summary>
    public static class ProceduralSfx
    {
        static readonly Dictionary<string, AudioClip> s_Cache = new Dictionary<string, AudioClip>();
        const int k_Rate = 44100;

        public static AudioClip DoorOpen => Get("door_open", () => Make(0.35f, (t, r) =>
            Noise(r) * Env(t, 0.002f, 0.08f) * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * 140f) * Env(t, 0.001f, 0.12f) * 0.5f));

        public static AudioClip DoorClose => Get("door_close", () => Make(0.5f, (t, r) =>
            Mathf.Sin(t * 2f * Mathf.PI * 70f) * Env(t, 0.001f, 0.2f) * 0.9f + Noise(r) * Env(t, 0.001f, 0.05f) * 0.6f));

        public static AudioClip Crash => Get("crash", () => Make(0.9f, (t, r) =>
            Noise(r) * Env(t, 0.002f, 0.35f) * 0.8f + Mathf.Sin(t * 2f * Mathf.PI * 55f) * Env(t, 0.001f, 0.3f) * 0.7f));

        public static AudioClip Click => Get("click", () => Make(0.08f, (t, r) =>
            Mathf.Sin(t * 2f * Mathf.PI * 1800f) * Env(t, 0.0005f, 0.02f) * 0.6f));

        public static AudioClip BeepLow => Get("beep_low", () => Make(0.35f, (t, r) =>
            Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * 660f)) * Env(t, 0.005f, 0.3f) * 0.25f));

        public static AudioClip BeepHigh => Get("beep_high", () => Make(0.8f, (t, r) =>
            Mathf.Sign(Mathf.Sin(t * 2f * Mathf.PI * 1320f)) * Env(t, 0.005f, 0.7f) * 0.25f));

        public static AudioClip Boost => Get("boost", () => Make(1.0f, (t, r) =>
            Noise(r) * Env(t, 0.05f, 0.6f) * 0.5f + Mathf.Sin(t * 2f * Mathf.PI * (200f + 600f * t)) * Env(t, 0.02f, 0.6f) * 0.3f));

        public static AudioClip Cheer => Get("cheer", () => Make(2.0f, (t, r) =>
            Noise(r) * (0.25f + 0.15f * Mathf.Sin(t * 13f)) * Env(t, 0.3f, 1.2f)));

        public static AudioClip Silence => Get("silence", () => AudioClip.Create("silence", k_Rate, 1, k_Rate, false));

        public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f)
        {
            if (clip == null) return;
            var go = new GameObject("SFX_" + clip.name);
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.minDistance = 2f;
            src.maxDistance = 60f;
            src.Play();
            Object.Destroy(go, clip.length + 0.1f);
        }

        static AudioClip Get(string key, System.Func<AudioClip> factory)
        {
            if (!s_Cache.TryGetValue(key, out var c) || c == null)
            {
                c = factory();
                c.name = key;
                s_Cache[key] = c;
            }
            return c;
        }

        delegate float SampleFn(float t, System.Random rnd);

        static AudioClip Make(float seconds, SampleFn fn)
        {
            int n = Mathf.CeilToInt(seconds * k_Rate);
            var data = new float[n];
            var rnd = new System.Random(1234);
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(fn(i / (float)k_Rate, rnd), -1f, 1f);
            var clip = AudioClip.Create("sfx", n, 1, k_Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        static float Env(float t, float attack, float decay)
        {
            if (t < attack) return t / attack;
            return Mathf.Exp(-(t - attack) / Mathf.Max(0.0001f, decay));
        }
    }
}
