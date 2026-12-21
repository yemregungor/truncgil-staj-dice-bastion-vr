using System;
using UnityEngine;

namespace DiceSiege.Ads
{
    /// <summary>
    /// 46 (K3, Adım 4): yaş ve rıza kaydı. İlerleme kaydında değil, cihazda (PlayerPrefs; ayarlar gibi, 33 K12): ilerleme dosyasına
    /// dokunulmaz. Yalnız doğum yılı tutulur (gün / ay yok); yaş en küçük olası değerle hesaplanır (korumacı).
    /// Rıza kaydı: seçim, metin sürümü, tarih (KVKK: ispat yükü bizde). Metinler değişirse sürüm artar, ekran yeniden çıkar.
    /// Editörde test kaydı kullanılırken (<c>SaveSystem.UseTestFile</c>) anahtarlar "test_" önekiyle ayrılır.
    /// </summary>
    public static class PrivacyPrefs
    {
        /// <summary>Aydınlatma metninin sürümü (2. ekran).</summary>
        public const int NoticeVersion = 1;
        /// <summary>Rıza metninin sürümü (3. ekran).</summary>
        public const int ConsentVersion = 1;
        /// <summary>55 (K2): "Oyunu iyileştirme verileri" (analiz + çökme raporu) rıza metninin sürümü (4. ekran).</summary>
        public const int AnalyticsVersion = 1;

        // 71 (1.2, 2 ekranlı akış): yukarıdakiler GEÇERLİ SAYILAN EN ESKİ sürüm (bunun altındaki cevap yeniden sorulur);
        // aşağıdakiler YENİ cevaba yazılan metin sürümü (rıza kaydı hangi metne cevap verildiğini gösterir). Metinlerin özü
        // değişmedi (yalnız sunum: kısa aydınlatma + tam metin bağlantısı; rıza kartları + ortak alt metin), bu yüzden
        // önceki cevaplar geçerli kalır, eski oyunculara yeniden sorulmaz.
        /// <summary>71: kısa aydınlatma + tam metin (başlangıç ekranı).</summary>
        public const int NoticeTextVersion = 2;
        /// <summary>71: rıza kartı + ortak alt metin.</summary>
        public const int ConsentTextVersion = 2;
        public const int AnalyticsTextVersion = 2;
        /// <summary>73 (1.3, Meta SDK): "Reklam ölçümü (Meta)" rıza metninin sürümü. Yeni soru: eski oyunculara da bir kez sorulur.</summary>
        public const int MetaVersion = 1;
        public const int MetaTextVersion = 1;
        /// <summary>73: aydınlatma metnine Meta paragrafı eklendi (tam metin; kısa aydınlatma değişmedi, yeniden gösterilmez).</summary>
        public const int NoticeTextVersionMeta = 3;

        private const string Prefix = "ds_privacy_";

        private static string Key(string k)
        {
            string p = Prefix;
#if UNITY_EDITOR
            if (Core.SaveSystem.ActiveFile != Core.SaveSystem.DefaultFile) p = "test_" + p;
#endif
            return p + k;
        }

        /// <summary>Doğum yılı (0: sorulmadı). Bir kez yazılır.</summary>
        public static int BirthYear
        {
            get => PlayerPrefs.GetInt(Key("birth_year"), 0);
            set { PlayerPrefs.SetInt(Key("birth_year"), value); PlayerPrefs.Save(); }
        }

        public static bool HasAge => BirthYear > 0;

        /// <summary>En küçük olası yaş (yalnız yıl bilindiği için bu yıl doğum günü gelmemiş sayılır).</summary>
        public static int MinAge => HasAge ? Mathf.Max(0, DateTime.Now.Year - BirthYear - 1) : 0;

        /// <summary>18 altı (ya da yaş bilinmiyor): kişiselleştirme yok, genç muamelesi.</summary>
        public static bool UnderAge => !HasAge || MinAge < 18;

        /// <summary>13 altı: çocuk muamelesi (46 K3, geliştiricinin kararı).</summary>
        public static bool Child => HasAge && MinAge < 13;

        /// <summary>Okunan aydınlatma metninin sürümü.</summary>
        public static int NoticeRead
        {
            get => PlayerPrefs.GetInt(Key("notice_ver"), 0);
            set { PlayerPrefs.SetInt(Key("notice_ver"), value); PlayerPrefs.Save(); }
        }

        public static bool NeedsNotice => NoticeRead < NoticeVersion;

        /// <summary>Kişiselleştirilmiş reklam rızası: -1 sorulmadı, 0 reddetti, 1 kabul etti.</summary>
        public static int Consent => PlayerPrefs.GetInt(Key("consent"), -1);
        public static int ConsentVersionAnswered => PlayerPrefs.GetInt(Key("consent_ver"), 0);
        /// <summary>Rızanın verildiği / reddedildiği an (ISO 8601, UTC).</summary>
        public static string ConsentAt => PlayerPrefs.GetString(Key("consent_at"), "");

        /// <summary>Güncel rıza metnine cevap var mı.</summary>
        public static bool HasConsentAnswer => Consent >= 0 && ConsentVersionAnswered >= ConsentVersion;

        public static void SetConsent(bool yes)
        {
            PlayerPrefs.SetInt(Key("consent"), yes ? 1 : 0);
            PlayerPrefs.SetInt(Key("consent_ver"), ConsentTextVersion);
            PlayerPrefs.SetString(Key("consent_at"), DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            PlayerPrefs.Save();
        }

        /// <summary>55 (K2): analiz + çökme raporu rızası: -1 sorulmadı, 0 reddetti, 1 kabul etti (varsayılan kapalı, opt-in).</summary>
        public static int Analytics => PlayerPrefs.GetInt(Key("analytics"), -1);
        public static int AnalyticsVersionAnswered => PlayerPrefs.GetInt(Key("analytics_ver"), 0);
        /// <summary>Analiz rızasının verildiği / reddedildiği an (ISO 8601, UTC).</summary>
        public static string AnalyticsAt => PlayerPrefs.GetString(Key("analytics_at"), "");

        /// <summary>Güncel analiz rıza metnine cevap var mı.</summary>
        public static bool HasAnalyticsAnswer => Analytics >= 0 && AnalyticsVersionAnswered >= AnalyticsVersion;

        /// <summary>18+ ve analiz rızası sorulmadı (ya da metin değişti): sorulacak.</summary>
        public static bool NeedsAnalyticsAnswer => !UnderAge && !HasAnalyticsAnswer;

        /// <summary>Analiz ve çökme raporu açık mı: yalnız 18+ ve güncel metne açık rıza (18 altında hiçbir zaman).</summary>
        public static bool AnalyticsAllowed => !UnderAge && Analytics == 1 && HasAnalyticsAnswer;

        public static void SetAnalytics(bool yes)
        {
            PlayerPrefs.SetInt(Key("analytics"), yes ? 1 : 0);
            PlayerPrefs.SetInt(Key("analytics_ver"), AnalyticsTextVersion);
            PlayerPrefs.SetString(Key("analytics_at"), DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            PlayerPrefs.Save();
        }

        /// <summary>73 (1.3): Meta (Facebook / Instagram) reklam ölçümü rızası: -1 sorulmadı, 0 reddetti, 1 kabul etti (varsayılan kapalı).
        /// Yalnız 18+ ve AB / İngiltere / İsviçre dışı (son başarılı UMP sorgusu AB dışı dedi) sorulur ve geçerli olur.</summary>
        public static int Meta => PlayerPrefs.GetInt(Key("meta"), -1);
        public static int MetaVersionAnswered => PlayerPrefs.GetInt(Key("meta_ver"), 0);
        public static string MetaAt => PlayerPrefs.GetString(Key("meta_at"), "");

        public static bool HasMetaAnswer => Meta >= 0 && MetaVersionAnswered >= MetaVersion;

        /// <summary>73: Meta sorusu bu oyuncu için geçerli: 18+ ve son başarılı izin sorgusu AB dışı dedi (bölge bilinmiyorsa sorulmaz).
        /// 73 (iOS, K6): iOS 1. sürümde Meta yok → soru hiç sorulmaz, SDK başlamaz (Android aynen).</summary>
        public static bool MetaEligible(bool regulatedNow) => DiceSiege.Core.AppPlatform.MetaSupported && !UnderAge && !regulatedNow && UmpRegion == 0;

        /// <summary>73: Meta SDK başlatılabilir mi: uygun bölge + güncel metne açık rıza. Başka hiçbir durumda başlatılmaz.</summary>
        public static bool MetaAllowed(bool regulatedNow) => MetaEligible(regulatedNow) && Meta == 1 && HasMetaAnswer;

        public static void SetMeta(bool yes)
        {
            PlayerPrefs.SetInt(Key("meta"), yes ? 1 : 0);
            PlayerPrefs.SetInt(Key("meta_ver"), MetaTextVersion);
            PlayerPrefs.SetString(Key("meta_at"), DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"));
            PlayerPrefs.Save();
        }

        /// <summary>
        /// 54: son başarılı izin sorgusunun (UMP) bölgesi: -1 bilinmiyor, 0 AB dışı, 1 AB / İngiltere / İsviçre. Sorgu hata verip
        /// reklam önceki oturumun izniyle başlarsa ayar bununla seçilir.
        /// </summary>
        public static int UmpRegion
        {
            get => PlayerPrefs.GetInt(Key("ump_region"), -1);
            set
            {
                if (UmpRegion == value) return;
                PlayerPrefs.SetInt(Key("ump_region"), value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Kayda göre reklam isteklerinin ayarı (AB'de UMP'nin TCF dizesi ayrıca geçerli).</summary>
        public static AdPrivacy Current(bool regulatedRegion)
        {
            // 73 (iOS, K5): iOS'ta ayrıca Apple'ın takip izni gerekir (Android'de AttGate.TrackingAllowed hep true)
            bool personalized = !UnderAge && (regulatedRegion || Consent == 1) && AttGate.TrackingAllowed;
            return new AdPrivacy(personalized, UnderAge, Child);
        }

        /// <summary>Test: bütün anahtarları siler (yalnız test önekiyle çağrılır).</summary>
        public static void ResetForTest()
        {
            foreach (var k in new[] { "birth_year", "notice_ver", "consent", "consent_ver", "consent_at", "ump_region", "analytics", "analytics_ver", "analytics_at", "meta", "meta_ver", "meta_at" })
                PlayerPrefs.DeleteKey(Key(k));
            PlayerPrefs.Save();
        }

        public static string Describe() =>
            "birth " + BirthYear + " (min age " + MinAge + (Child ? ", child" : UnderAge ? ", under-age" : "") + "), notice v" + NoticeRead
            + ", consent " + Consent + " v" + ConsentVersionAnswered + " " + ConsentAt
            + ", analytics " + Analytics + " v" + AnalyticsVersionAnswered + " " + AnalyticsAt
            + ", meta " + Meta + " v" + MetaVersionAnswered + " " + MetaAt + ", region " + UmpRegion;
    }
}
