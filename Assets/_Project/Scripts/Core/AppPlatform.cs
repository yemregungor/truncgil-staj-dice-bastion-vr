namespace DiceSiege.Core
{
    /// <summary>
    /// 73 (iOS hazırlığı): platforma göre açık / kapalı özelliklerin tek anahtarı. Android'de hepsi açık (davranış değişmez);
    /// iOS 1. sürümde Meta (K6), bildirimler (T2) ve titreşim (T5) yok. Geliştirici: "android ve iosu karıştırmaman gerekiyo";
    /// bildirim ve titreşim: "çok uzun sürmeden bunları da ekleyip güncelleme atacağız" (iOS güncellemesinde burası açılır).
    /// Editörde <see cref="EditorSimulateIos"/> ile iOS davranışı Play modunda denenebilir (mağaza build'ine girmez).
    /// </summary>
    public static class AppPlatform
    {
#if UNITY_IOS
        private static readonly bool CompiledIos = true;
#else
        private static readonly bool CompiledIos = false;
#endif

#if UNITY_EDITOR
        /// <summary>Yalnız editör testi: iOS davranışını taklit eder.</summary>
        public static bool EditorSimulateIos;

        public static bool IsIOS => CompiledIos || EditorSimulateIos;
#else
        public static bool IsIOS => CompiledIos;
#endif

        /// <summary>Meta SDK ve Meta rıza sorusu (K6: iOS 1. sürümde yok).</summary>
        public static bool MetaSupported => !IsIOS;

        /// <summary>Günlük bildirimler (T2: iOS 1. sürümde yok; Android paketi kullanılıyor).</summary>
        public static bool NotificationsSupported => !IsIOS;

        /// <summary>Titreşim (T5: iOS 1. sürümde yok; Android VibrationEffect kullanılıyor).</summary>
        public static bool HapticsSupported => !IsIOS;
    }
}
