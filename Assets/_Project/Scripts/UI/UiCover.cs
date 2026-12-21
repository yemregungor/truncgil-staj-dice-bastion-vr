using System.Collections.Generic;
using UnityEngine;

namespace DiceSiege.UI
{
    /// <summary>
    /// 37 (yayın hazırlığı): tam ekran bir pencere (draft, Supply Drop, özet, duraklatma, menü ekranları) açık mı. Sahip listesi:
    /// birden çok pencere üst üste açılabilir; biri açıkken örtülü kalır. HUD, hasar sayıları, can çubukları, eldeki zar yuvaları ve
    /// hazırlık paneli buna bakıp gizlenir. 07–21'de DebugUI'ın içindeydi (ScreenSuppressed / Suppress); debug katmanları
    /// yayından kaldırılınca oyunun kullandığı bu parça buraya ayrıldı.
    /// </summary>
    public static class UiCover
    {
        private static readonly HashSet<object> Owners = new HashSet<object>();

        /// <summary>Tam ekran bir pencere açık mı.</summary>
        public static bool Covered
        {
            get
            {
                Owners.RemoveWhere(o => o == null || (o is Object u && u == null));   // yok edilmiş ekranlar
                return Owners.Count > 0;
            }
        }

        /// <summary>Pencere açıldı (on) / kapandı.</summary>
        public static void Set(object owner, bool on)
        {
            if (owner == null) return;
            if (on) Owners.Add(owner);
            else Owners.Remove(owner);
        }

        // Domain reload kapalıyken de her oynatma temiz başlasın.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Owners.Clear();
    }
}
