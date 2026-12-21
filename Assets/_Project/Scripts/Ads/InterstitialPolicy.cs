using System;
using UnityEngine;

namespace DiceSiege.Ads
{
    /// <summary>
    /// 46 (K2, Adım 6): seviye sonu geçiş reklamının kuralları. Özet ekranı açılmadan önce sorulur (<see cref="TryShow"/>):
    /// <list type="bullet">
    /// <item>Bitişler: zafer, yenilgi, sonsuz sonu (geliştirici: "Zafer + yenilgi + sonsuz"). Menüye çıkışta yok.</item>
    /// <item>İlk oturumda yok; Level 1–3 geçilmeden yok (oyun söyler: <c>earlyGame</c>).</item>
    /// <item>Son reklamdan (her tür; ödüllüler de) ve oturum başından beri en az <see cref="MinSeconds"/> (geliştirici: "Her reklam
    /// sayacı sıfırlar", "İlk 3 dk + 2 seviye reklamsız").</item>
    /// <item>Son geçiş reklamından (ya da oturum başından) beri en az <see cref="MinLevels"/> seviye bitti.</item>
    /// <item>Reklam hazır değilse (yüklenmedi, internet yok) atlanır; oyuncu bir şey fark etmez.</item>
    /// </list>
    /// Oturum: uygulamanın her açılışı ve arka planda <see cref="NewSessionAfterSeconds"/>'tan uzun kaldıktan sonraki dönüş.
    /// Oturum sırası cihazda (PlayerPrefs), ilerleme dosyasına dokunulmaz; editörde test kaydı kullanılırken "test_" önekiyle.
    /// </summary>
    public static class InterstitialPolicy
    {
        /// <summary>Son reklamdan ve oturum başından beri en az (sn). Test için değiştirilebilir.</summary>
        public static float MinSeconds = 180f;
        /// <summary>Son geçiş reklamından ya da oturum başından beri en az biten seviye.</summary>
        public static int MinLevels = 2;
        /// <summary>Bu seviye (ve öncekiler) geçilmeden geçiş reklamı yok.</summary>
        public const int ProtectedLevels = 3;
        /// <summary>Arka planda bu kadar kalınca dönüş yeni oturum sayılır (sn).</summary>
        public const float NewSessionAfterSeconds = 30f * 60f;

        private const string Prefix = "ds_ads_";

        /// <summary>Bu cihazdaki oturum sırası (1: ilk oturum, reklam yok).</summary>
        public static int Session { get; private set; }
        /// <summary>Oturumun başladığı an (gerçek zaman, sn).</summary>
        public static float SessionStart { get; private set; }
        /// <summary>Son geçiş reklamından (ya da oturum başından) beri biten seviye.</summary>
        public static int LevelsSince { get; private set; }
        /// <summary>Bu oturumda gösterilen geçiş reklamı.</summary>
        public static int ShownThisSession { get; private set; }
        /// <summary>Test: son kararın sebebi (gösterildiyse "show").</summary>
        public static string LastDecision { get; private set; } = "";

        private static string Key(string k)
        {
            string p = Prefix;
#if UNITY_EDITOR
            if (Core.SaveSystem.ActiveFile != Core.SaveSystem.DefaultFile) p = "test_" + p;
#endif
            return p + k;
        }

        /// <summary>Yeni oturum: sırayı artırır (kayıt), saat ve seviye sayacı sıfırdan.</summary>
        public static void BeginSession()
        {
            Session = PlayerPrefs.GetInt(Key("sessions"), 0) + 1;
            PlayerPrefs.SetInt(Key("sessions"), Session);
            PlayerPrefs.Save();
            SessionStart = Time.realtimeSinceStartup;
            LevelsSince = 0;
            ShownThisSession = 0;
        }

        /// <summary>Bir seviye bitti (zafer, yenilgi ya da sonsuz sonu).</summary>
        public static void LevelFinished() => LevelsSince++;

        /// <summary>Kurallara göre şimdi gösterilemiyorsa sebebi; gösterilebilirse null.</summary>
        public static string Blocker(bool earlyGame)
        {
            var ads = AdService.Instance;
            if (ads == null || AdService.Disabled) return "ads off";
            if (!ads.Started) return "not started";
            if (Session <= 1) return "first session";
            if (earlyGame) return "levels 1-" + ProtectedLevels;
            float now = Time.realtimeSinceStartup;
            float minSeconds = Core.RemoteConfig.InterstitialSeconds(MinSeconds);   // 55 (K3): uzaktan ayar (yoksa kendi değeri)
            int minLevels = Core.RemoteConfig.InterstitialLevels(MinLevels);
            if (now - SessionStart < minSeconds) return "session start " + (now - SessionStart).ToString("0") + " s";
            if (ads.LastAdEnd >= 0f && now - ads.LastAdEnd < minSeconds) return "last ad " + (now - ads.LastAdEnd).ToString("0") + " s ago";
            if (LevelsSince < minLevels) return "levels " + LevelsSince + "/" + minLevels;
            if (!ads.IsReady(AdPlacement.LevelEnd)) return "not ready (" + ads.State(AdPlacement.LevelEnd) + ")";
            return null;
        }

        /// <summary>Önceden yüklemeye değer mi (oturum ve seviye şartları; saat ve sayaç seviye sonunda bakılır).</summary>
        public static bool WorthWarming(bool earlyGame) => AdService.Instance != null && !AdService.Disabled && Session > 1 && !earlyGame;

        /// <summary>
        /// Özet ekranı açılmadan önce: kurallar izin veriyor ve reklam hazırsa gösterir, kapanınca <paramref name="then"/> (true döner).
        /// Değilse false: özet hemen açılır.
        /// </summary>
        public static bool TryShow(bool earlyGame, Action then)
        {
            string why = Blocker(earlyGame);
            if (why != null)
            {
                LastDecision = why;
                if (AdService.Instance != null && !AdService.Disabled) AdService.Log("LevelEnd: skip (" + why + ")");
                return false;
            }
            LastDecision = "show";
            AdService.Instance.Show(AdPlacement.LevelEnd, r =>
            {
                if (r != AdResult.Failed)
                {
                    LevelsSince = 0;
                    ShownThisSession++;
                }
                then?.Invoke();
            });
            return true;
        }

        /// <summary>Test: oturum sırasını siler (yalnız test önekiyle çağrılır).</summary>
        public static void ResetForTest()
        {
            PlayerPrefs.DeleteKey(Key("sessions"));
            PlayerPrefs.Save();
        }
    }
}
