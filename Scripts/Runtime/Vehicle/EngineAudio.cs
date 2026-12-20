using UnityEngine;

namespace VRRacing
{
    /// <summary>
    /// Âm thanh động cơ + tiếng rít lốp tổng hợp bằng code (không cần file audio ngoài).
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class EngineAudio : MonoBehaviour
    {
        [Range(0f, 1f)] public float masterVolume = 0.45f;
        public float minPitch = 0.65f;
        public float maxPitch = 2.3f;

        CarController m_Car;
        AudioSource m_EngineSource;
        AudioSource m_SkidSource;

        void Awake()
        {
            m_Car = GetComponent<CarController>();

            m_EngineSource = gameObject.AddComponent<AudioSource>();
            m_EngineSource.clip = CreateEngineLoopClip();
            m_EngineSource.loop = true;
            m_EngineSource.spatialBlend = 0.85f;
            m_EngineSource.minDistance = 3f;
            m_EngineSource.maxDistance = 45f;
            m_EngineSource.volume = 0.2f * masterVolume;
            m_EngineSource.Play();

            m_SkidSource = gameObject.AddComponent<AudioSource>();
            m_SkidSource.clip = CreateSkidLoopClip();
            m_SkidSource.loop = true;
            m_SkidSource.spatialBlend = 0.9f;
            m_SkidSource.volume = 0f;
            m_SkidSource.Play();
        }

        void Update()
        {
            if (m_Car == null) return;

            if (!m_Car.engineRunning)
            {
                m_EngineSource.volume = Mathf.Lerp(m_EngineSource.volume, 0f, Time.deltaTime * 5f);
                m_SkidSource.volume = 0f;
                return;
            }

            float targetPitch = Mathf.Lerp(minPitch, maxPitch, m_Car.normalizedRpm);
            float targetVol = Mathf.Lerp(0.18f, 0.65f, m_Car.normalizedRpm) * masterVolume;
            m_EngineSource.pitch = Mathf.Lerp(m_EngineSource.pitch, targetPitch, Time.deltaTime * 10f);
            m_EngineSource.volume = Mathf.Lerp(m_EngineSource.volume, targetVol, Time.deltaTime * 8f);

            float skid = Mathf.Clamp01((m_Car.maxWheelSlip - 0.35f) * 1.4f);
            m_SkidSource.volume = Mathf.Lerp(m_SkidSource.volume, skid * 0.35f * masterVolume, Time.deltaTime * 12f);
        }

        static AudioClip CreateEngineLoopClip()
        {
            const int rate = 44100;
            const int len = rate / 2; // 0.5s vòng lặp mượt (50Hz base)
            var data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                float s =
                    Mathf.Sin(2f * Mathf.PI * 52f * t) * 0.48f +
                    Mathf.Sin(2f * Mathf.PI * 104f * t) * 0.30f +
                    Mathf.Sin(2f * Mathf.PI * 156f * t) * 0.16f +
                    Mathf.Sin(2f * Mathf.PI * 208f * t) * 0.08f;
                data[i] = Mathf.Clamp(s, -1f, 1f);
            }
            var clip = AudioClip.Create("EngineLoop", len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateSkidLoopClip()
        {
            const int rate = 44100;
            const int len = rate / 2;
            var data = new float[len];
            var rnd = new System.Random(777);
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                float n = (float)(rnd.NextDouble() * 2.0 - 1.0);
                prev = prev * 0.7f + n * 0.3f;
                float screech = Mathf.Sin(2f * Mathf.PI * 1150f * t) * 0.2f + prev * 0.6f;
                data[i] = Mathf.Clamp(screech, -1f, 1f);
            }
            var clip = AudioClip.Create("SkidLoop", len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
