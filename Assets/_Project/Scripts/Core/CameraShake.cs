using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>
    /// Hafif kamera sarsıntısı (10): öldürme ve Heavy vuruşunda "güm" hissi. Zaman durmaz (hitstop yerine).
    /// Kamera ekran düzleminde (sağ / yukarı) titrer, hızla söner, sonra tam eski yerine döner.
    /// Gerçek zamanla çalışır. Üst üste istekte güçlü olan geçer. 71: Ayarlar'daki "EKRAN EFEKTİ" kapalıyken çalışmaz.
    /// </summary>
    public class CameraShake : MonoBehaviour
    {
        [Tooltip("Hiçbir istek bundan güçlü sarsamaz (m).")]
        [SerializeField] private float maxAmplitude = 0.25f;   // 71: 0.35 → 0.25 (geliştirici: "Ekran titremesi de abartı olmamalı")
        [Tooltip("Titreşim hızı.")]
        [SerializeField] private float frequency = 35f;
        [Tooltip("Kapalıyken istekler yok sayılır.")]
        [SerializeField] private bool on = true;

        private Vector3 _base;
        private float _amp, _dur, _t;
        private bool _active;

        private void Awake() => _base = transform.localPosition;

        /// <summary>Dinlenme konumu değişti (18: CameraWidthFit kadrajı alta sabitlerken kamerayı kaydırır).
        /// Sarsıntı sürüyorsa yeni konumun çevresinde devam eder, bitince oraya döner.</summary>
        public void SetBase(Vector3 localPosition)
        {
            _base = localPosition;
            if (!_active) transform.localPosition = _base;
        }

        /// <summary>amplitude (m) kadar, duration (sn) boyunca sarsar.</summary>
        public void Shake(float amplitude, float duration)
        {
            if (!on || amplitude <= 0f || duration <= 0f || !ScreenEffects.Enabled) return;   // 71: "EKRAN EFEKTİ" ayarı
            float current = _active ? _amp * (1f - _t / _dur) : 0f;
            if (amplitude < current) return;
            _amp = Mathf.Min(amplitude, maxAmplitude);
            _dur = duration;
            _t = 0f;
            _active = true;
        }

        private void LateUpdate()
        {
            if (!_active) return;
            _t += Time.unscaledDeltaTime;
            if (_t >= _dur)
            {
                transform.localPosition = _base;
                _active = false;
                return;
            }
            float k = 1f - _t / _dur;
            float a = _amp * k * k;
            float tt = Time.unscaledTime * frequency;
            float x = (Mathf.PerlinNoise(tt, 0.37f) - 0.5f) * 2f;
            float y = (Mathf.PerlinNoise(0.71f, tt) - 0.5f) * 2f;
            transform.localPosition = _base + (transform.right * x + transform.up * y) * a;
        }

        private void OnDisable()
        {
            if (!_active) return;
            transform.localPosition = _base;
            _active = false;
        }
    }
}
