#if UNITY_EDITOR
using DiceSiege.UI;
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>
    /// Geçici IMGUI debug yazılarının ortak anahtarı (07). Tam ekran bir arayüz (draft, arena listesi, özet, duraklatma)
    /// açıkken IMGUI yazıları UI Toolkit'in üstüne çizilmesin, dokunuşları yakalamasın diye kapatılır.
    /// 3b: birden çok ekran üst üste açılabildiği için sahip listesi: ekranlardan biri açıkken kapalı kalır.
    /// <para>21: debug yazıları varsayılan olarak gizli (<see cref="Hidden"/>); Tab ya da üç parmakla dokunuş
    /// (<see cref="DebugUIToggle"/>) açıp kapatır.</para>
    /// <para>37: yalnız editörde (yayında debug katmanı yok; sahnedeki debug nesneleri EditorOnly). Tam ekran pencere listesi oyunun
    /// kendi parçası olarak <see cref="UiCover"/>'a taşındı; burada yalnız ona bakılır.</para>
    /// </summary>
    public static class DebugUI
    {
        /// <summary>
        /// HUD üst şeridinin güvenli alanın altındaki yüksekliği (ekran pikseli; 3b). Üstteki IMGUI yazıları (FPS, fizik,
        /// atış sonucu, atış tablosu) bu kadar aşağı kayar, HUD'la çakışmaz. HUD gizliyken 0.
        /// </summary>
        public static float TopInset { get; set; }

        /// <summary>21: debug yazıları kullanıcı tarafından gizlendi (varsayılan). Tab / üç parmak değiştirir.</summary>
        public static bool Hidden { get; set; } = true;

        /// <summary>
        /// Yalnız tam ekran arayüz açık mı (sahip listesi). Oyun geri bildirimi olan şeyler (HUD, hasar sayıları,
        /// hazırlık paneli) bunu kullanır: <see cref="Hidden"/> onları etkilemez.
        /// </summary>
        public static bool ScreenSuppressed => UiCover.Covered;

        /// <summary>Debug yazıları çizilmesin: kullanıcı gizledi ya da tam ekran arayüz açık.</summary>
        public static bool Suppressed => Hidden || ScreenSuppressed;

        // Domain reload kapalıyken de her oynatma temiz başlasın.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Hidden = true;
            TopInset = 0f;
        }
    }
}
#endif
