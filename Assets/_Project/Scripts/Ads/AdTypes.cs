using System;

namespace DiceSiege.Ads
{
    /// <summary>
    /// 46: reklam yerleri. Her yer AdMob'da ayrı birim (ayrı rapor). <see cref="LevelEnd"/> geçiş reklamı, diğerleri ödüllü.
    /// </summary>
    public enum AdPlacement { Continue, DoubleLoot, DraftReroll, DailyChest, Flux, LevelEnd, Assist }

    /// <summary>Gösterimin sonucu: ödül kazanıldı / ödülsüz kapandı / gösterilemedi.</summary>
    public enum AdResult { Rewarded, Closed, Failed }

    /// <summary>
    /// Bir reklam yerinin durumu (arayüz için). Off: servis başlamadı (onay akışı bitmedi ya da reklamsız build);
    /// Offline: internet yok ve hazır reklam yok (46: düğme soluk, "İnternet gerekli"); Loading: yükleniyor; Ready: gösterilebilir.
    /// </summary>
    public enum AdState { Off, Offline, Loading, Ready }

    /// <summary>
    /// 46 (K3): reklam isteklerinin gizlilik ayarı. Personalized: kişiselleştirilmiş reklam izni (AB'de UMP, diğer yerlerde kendi
    /// rıza ekranımız; reşit değilse hep false). UnderAge: 18 altı → AdMob'da genç (Teen) muamelesi; Child: 13 altı → çocuk
    /// (Child) muamelesi (geliştiricinin kararı, Adım 4).
    /// </summary>
    public struct AdPrivacy
    {
        public bool Personalized;
        public bool UnderAge;
        public bool Child;

        public AdPrivacy(bool personalized, bool underAge, bool child = false)
        {
            Child = child;
            UnderAge = underAge || child;
            Personalized = personalized && !UnderAge;
        }

        public override string ToString() => (Personalized ? "personalized" : "non-personalized") + (Child ? ", child" : UnderAge ? ", under-age" : "");
    }

    /// <summary>
    /// 46: reklam birimi kimlikleri. Varsayılan Google'ın test birimleri (geliştirici ve test build'leri, editör);
    /// gerçek birimler yalnız <c>DS_ADS_LIVE</c> tanımlı build'de (mağaza build'i; StoreRequirements kontrol listesi).
    /// Kimlikler gizli değil (AdMob'un herkese açık kimlikleri).
    /// </summary>
    public static class AdUnits
    {
        public const string AndroidAppId = "";

        // Google'ın Android test birimleri (developers.google.com/admob/unity/test-ads, 13.10.2026)
        public const string TestRewarded = "";
        public const string TestInterstitial = "";

        // 73 (T3): Google'ın iOS test birimleri (aynı sayfa, 18.11.2026)
        public const string IosTestRewarded = "";
        public const string IosTestInterstitial = "";

#if DS_ADS_LIVE
        public static readonly bool Live = true;
#else
        public static readonly bool Live = false;
#endif

        public static bool IsRewarded(AdPlacement p) => p != AdPlacement.LevelEnd;

        public static string Id(AdPlacement p)
        {
#if UNITY_IOS
            return IosId(p);
#else
            if (!Live) return IsRewarded(p) ? TestRewarded : TestInterstitial;
            switch (p)
            {
                case AdPlacement.Continue: return "";
                case AdPlacement.DoubleLoot: return "";
                case AdPlacement.DraftReroll: return "";
                case AdPlacement.DailyChest: return "";
                case AdPlacement.Flux: return "";
                case AdPlacement.LevelEnd: return "";
                case AdPlacement.Assist: return "";   // 64-C destek; 65: kendi birimi ("Assist", 24.10.2026)
                default: throw new ArgumentOutOfRangeException(nameof(p), p, null);
            }
#endif
        }

        /// <summary>
        /// 73 (T3, K7): iOS birimleri. Canlı kimlikler AdMob'da iOS uygulaması açılınca girilecek (Adım 6); boşken test birimi
        /// döner ve uyarı yazar. Mağaza build'inden önce boş kalmamalı (kontrol listesi).
        /// </summary>
        private static string IosId(AdPlacement p)
        {
            string test = IsRewarded(p) ? IosTestRewarded : IosTestInterstitial;
            if (!Live) return test;
            string id;
            switch (p)
            {
                case AdPlacement.Continue: id = ""; break;
                case AdPlacement.DoubleLoot: id = ""; break;
                case AdPlacement.DraftReroll: id = ""; break;
                case AdPlacement.DailyChest: id = ""; break;
                case AdPlacement.Flux: id = ""; break;
                case AdPlacement.LevelEnd: id = ""; break;
                case AdPlacement.Assist: id = ""; break;
                default: throw new ArgumentOutOfRangeException(nameof(p), p, null);
            }
            if (string.IsNullOrEmpty(id))
            {
                UnityEngine.Debug.LogWarning("[ADS] iOS live unit missing for " + p + " -> test unit");
                return test;
            }
            return id;
        }
    }

    /// <summary>
    /// Reklam ağının arkasındaki tek sınıf (46 K1: aracı değişirse yalnız bu değişir). Çağrılar ana iş parçacığından;
    /// geri çağrılar ana iş parçacığına <see cref="AdService"/> taşır.
    /// </summary>
    public interface IAdProvider
    {
        /// <summary>Ağı başlatır (onay akışından sonra bir kez).</summary>
        void Initialize(AdPrivacy privacy, Action done);
        /// <summary>Sonraki isteklerin gizlilik ayarı (oyuncu tercihini değiştirince).</summary>
        void SetPrivacy(AdPrivacy privacy);
        /// <summary>Yerin reklamını yükler; done(başarılı, hata metni).</summary>
        void Load(AdPlacement p, string unitId, Action<bool, string> done);
        /// <summary>Yüklü reklam gösterilebilir mi.</summary>
        bool CanShow(AdPlacement p);
        /// <summary>Gösterir; olaylar: ödül, kapandı, gösterilemedi.</summary>
        void Show(AdPlacement p, Action onReward, Action onClosed, Action<string> onFailed);
        /// <summary>Yüklü reklamı bırakır (süresi doldu / gizlilik değişti).</summary>
        void Discard(AdPlacement p);
    }
}
