using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>
    /// 38 (31 Adım 5'in ölçümü: çıkış tepesi 0 dBFS'e değiyordu, birkaç ses üst üste binince kırpılıyordu): ana çıkışta tepe
    /// sınırlayıcı. AudioListener'ın nesnesinde durur (OnAudioFilterRead orada bütün karışımı işler). Eşiği aşan örnekte
    /// kazanç anında eşiğe iner (çıkış eşiği hiç aşmaz), sonra salınım süresiyle yavaşça 1'e döner; eşiğin altındaki seslere
    /// dokunmaz. Ses iş parçacığında çalışır; sayaçlar yalnız test / ölçüm için.
    /// </summary>
    [RequireComponent(typeof(AudioListener))]
    public class MasterLimiter : MonoBehaviour
    {
        [Tooltip("Eşik (dBFS). Çıkış bunu aşmaz.")]
        [SerializeField, Range(-12f, 0f)] private float thresholdDb = -1f;
        [Tooltip("Kazancın 1'e dönme süresi (ms).")]
        [SerializeField, Range(10f, 1000f)] private float releaseMs = 150f;

        private float _threshold = 0.89f, _release = 0.0003f, _gain = 1f;

        /// <summary>Ölçüm (38): giriş / çıkış tepesi, 1.0'ı aşan giriş örneği, sınırlanan örnek, toplam örnek.</summary>
        public static float PeakIn, PeakOut;
        public static long ClippedIn, Limited, Samples;

        public static void ResetStats()
        {
            PeakIn = PeakOut = 0f;
            ClippedIn = Limited = Samples = 0;
        }

        private void Awake() => Recompute();
        private void OnValidate() => Recompute();

        private void Recompute()
        {
            _threshold = Mathf.Pow(10f, thresholdDb / 20f);
            int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            _release = 1f - Mathf.Exp(-1f / (Mathf.Max(1f, releaseMs) * 0.001f * rate));
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float thr = _threshold, rel = _release, g = _gain;
            float pin = PeakIn, pout = PeakOut;
            long clipped = 0, limited = 0;
            for (int i = 0; i < data.Length; i += channels)
            {
                float m = 0f;
                for (int c = 0; c < channels; c++)
                {
                    float a = data[i + c] < 0f ? -data[i + c] : data[i + c];
                    if (a > m) m = a;
                }
                if (m > pin) pin = m;
                if (m > 1f) clipped++;
                float want = m > thr ? thr / m : 1f;
                g = want < g ? want : g + (1f - g) * rel;
                if (g > want) g = want;
                if (g < 0.999f) limited++;
                for (int c = 0; c < channels; c++) data[i + c] *= g;
                float o = m * g;
                if (o > pout) pout = o;
            }
            _gain = g;
            PeakIn = pin; PeakOut = pout;
            ClippedIn += clipped; Limited += limited; Samples += data.Length / Mathf.Max(1, channels);
        }
    }
}
