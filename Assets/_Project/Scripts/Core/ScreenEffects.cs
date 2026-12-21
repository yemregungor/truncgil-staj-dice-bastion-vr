using System;
using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>
    /// 71 (1.2 madde 1, Design Session: VFX / juice): "EKRAN EFEKTİ" ayarı. Açıkken kamera sarsıntısı ve kenar parlaması
    /// (ScreenFx) çalışır; kapalıyken ikisi de çalışmaz (erişilebilirlik: Xbox AG 117 kamera sarsıntısını kapatma seçeneği
    /// önerir). Varsayılan açık. Cihazda PlayerPrefs'te.
    /// </summary>
    public static class ScreenEffects
    {
        public const string PrefKey = "ds_screen_fx";

        private static bool _loaded, _on = true;

        /// <summary>Ayar değişti (Ayarlar ekranı).</summary>
        public static event Action Changed;

        public static bool Enabled
        {
            get
            {
                if (!_loaded) { _on = PlayerPrefs.GetInt(PrefKey, 1) == 1; _loaded = true; }
                return _on;
            }
            set
            {
                _loaded = true;
                if (_on == value) return;
                _on = value;
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
    }
}
