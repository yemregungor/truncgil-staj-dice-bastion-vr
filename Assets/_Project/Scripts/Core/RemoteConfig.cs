using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace DiceSiege.Core
{
    /// <summary>
    /// 55 (K3, geliştirici: "Kendi GitHub dosyamız (Önerilen)"): oyunu güncellemeden denge ayarı. Açılışta GitHub Pages'teki sabit
    /// bir JSON dosyası indirilir (<see cref="Url"/>); kimlik göndermez (yalnız her internet isteğinin bağlantı bilgisi; User-Agent
    /// yalnız oyunun adı ve sürümü), rıza gerekmez (aydınlatmada yazılı), herkes aynı değeri alır.
    /// <list type="bullet">
    /// <item>Dosya yoksa / indirilemezse / bozuksa oyun kendi değerleriyle oynar (varsayılanlar bugünkü denge: çarpanlar 1,
    /// geçiş reklamı 180 sn ve 2 seviye, reklamla Flux 10 ve günde 3). Son geçerli dosya cihazda saklanır (PlayerPrefs) ve sonraki
    /// açılışta internet olmasa da kullanılır.</item>
    /// <item>Değerler sınırlanır (çarpanlar 0.5–2, geçiş reklamı 60–900 sn ve 1–10 seviye, reklamla Flux 0–100, günlük hak 0–10):
    /// dosyadaki bir hata oyunu bozamaz.</item>
    /// <item>Gezegen çarpanları seviye kurulurken okunur (<c>LevelDirector</c>): koşu ortasında değişmez; sonsuz mod etkilenmez.</item>
    /// <item>Ganimet ×2 dosyada yok: düğme ve özet metinleri "×2" yazıyor.</item>
    /// <item>Editörde varsayılan kapalı (mevcut testler etkilenmesin): <see cref="EditorEnabled"/> ya da <see cref="ApplyJson"/>.</item>
    /// </list>
    /// </summary>
    public static class RemoteConfig
    {
        /// <summary>Ayar dosyasının adresi (gizlilik sayfasıyla aynı site).</summary>
        public const string Url = "https://yemre-games.github.io/dice-bastion/config.json";

        public const float MinMultiplier = 0.5f, MaxMultiplier = 2f;
        private const int TimeoutSeconds = 10;
        private const string Prefix = "ds_rc_";

        [Serializable]
        public class PlanetTuning
        {
            public string id;
            public float enemyHp = 1f;
            public float enemySpeed = 1f;
            public float enemyCount = 1f;
        }

        [Serializable]
        private class Data
        {
            public int version;
            public PlanetTuning[] planets = new PlanetTuning[0];
            public float interstitialSeconds = -1f;
            public int interstitialLevels = -1;
            public int adFlux = -1;
            public int adFluxPerDay = -1;
            public int notifications = -1;   // 60: 0 kapalı, 1 açık, -1 oyunun değeri
            public int minVersionCode = 0;   // 69 (K7): zorunlu güncelleme; 0 / yok = kapalı
            // 75 (1.11): yeni eğitimin build'siz ayarları (-1 / yok = oyunun değeri)
            public float ftueOdPrefill = -1f;   // kalabalık dalgasında Overdrive çubuğunun başlangıcı (0,3–1)
            public int ftueCrowdPulses = -1;    // kalabalık dalgasındaki küme sayısı (2–6)
            public int l1UpgradeCard = -1;      // Level 1 özetindeki yükseltme kartı: 0 kapalı, 1 açık
            public int defeatCard = -1;         // 75 (3.4): yenilgi özetindeki yükseltme kartı: 0 kapalı, 1 açık
            public int nextGoal = -1;           // 75 (4.1): "SIRADAKİ" bloğu (özet + menü) ve menüde yarının ödülü: 0 kapalı, 1 açık
        }

        /// <summary>Kullanılan dosyanın sürümü (0: dosya yok, oyunun kendi değerleri).</summary>
        public static int Version { get; private set; }
        /// <summary>Değerlerin kaynağı: default / cache / network / test.</summary>
        public static string Source { get; private set; } = "default";
        /// <summary>Son hata (yoksa boş).</summary>
        public static string LastError { get; private set; } = "";
        public static bool Fetching { get; private set; }
        /// <summary>Test: indirme denemesi sayısı.</summary>
        public static int FetchCount { get; private set; }

        /// <summary>Yeni değerler geldi.</summary>
        public static event Action Changed;

        private static Data _data;
        private static readonly Dictionary<string, PlanetTuning> Planets = new Dictionary<string, PlanetTuning>();

#if UNITY_EDITOR
        /// <summary>Test: editörde de indir / önbelleği kullan (oturum boyunca).</summary>
        public static bool EditorEnabled
        {
            get => UnityEditor.SessionState.GetBool("ds_rc_editor", false);
            set => UnityEditor.SessionState.SetBool("ds_rc_editor", value);
        }
#endif

        private static string Key(string k)
        {
            string p = Prefix;
#if UNITY_EDITOR
            if (SaveSystem.ActiveFile != SaveSystem.DefaultFile) p = "test_" + p;
#endif
            return p + k;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            Clear();
            FetchCount = 0;
            Fetching = false;
            Changed = null;
#if UNITY_EDITOR
            if (!EditorEnabled) return;
#endif
            string cached = PlayerPrefs.GetString(Key("json"), "");
            if (!string.IsNullOrEmpty(cached)) ApplyJson(cached, "cache");
            Fetch();
        }

        /// <summary>Oyunun kendi değerlerine döner (test).</summary>
        public static void Clear()
        {
            _data = null;
            Planets.Clear();
            Version = 0;
            Source = "default";
            LastError = "";
        }

        /// <summary>Dosyayı indirir; geçerliyse uygular ve saklar. Hata oyunu etkilemez.</summary>
        public static void Fetch()
        {
            if (Fetching) return;
            FetchCount++;
            UnityWebRequest req = null;
            try
            {
                req = UnityWebRequest.Get(Url);
                req.timeout = TimeoutSeconds;
                try { req.SetRequestHeader("User-Agent", "DiceBastion/" + Application.version); }
                catch (Exception) { /* bazı platformlar izin vermez; zararsız */ }
                Fetching = true;
                var op = req.SendWebRequest();
                op.completed += _ => OnDone(req);
            }
            catch (Exception e)
            {
                Fetching = false;
                LastError = "request: " + e.Message;
                req?.Dispose();
                Log("fetch failed: " + LastError);
            }
        }

        private static void OnDone(UnityWebRequest req)
        {
            Fetching = false;
            try
            {
                if (req.result != UnityWebRequest.Result.Success)
                {
                    LastError = req.responseCode + " " + req.error;
                    Log("fetch failed: " + LastError + " (using " + Source + (Version > 0 ? " v" + Version : "") + ")");
                    return;
                }
                string text = req.downloadHandler != null ? req.downloadHandler.text : "";
                if (ApplyJson(text, "network"))
                {
                    PlayerPrefs.SetString(Key("json"), text);
                    PlayerPrefs.SetString(Key("at"), DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"));
                    PlayerPrefs.Save();
                }
            }
            catch (Exception e)
            {
                LastError = "done: " + e.Message;
                Log("fetch failed: " + LastError);
            }
            finally
            {
                req.Dispose();
            }
        }

        /// <summary>JSON'u okur ve geçerliyse (sürüm &gt; 0) uygular. Test de çağırır (kaynak "test").</summary>
        public static bool ApplyJson(string json, string source = "test")
        {
            if (string.IsNullOrEmpty(json)) { LastError = "empty"; return false; }
            var d = new Data();
            try { JsonUtility.FromJsonOverwrite(json, d); }
            catch (Exception e)
            {
                LastError = "parse: " + e.Message;
                Log("ignored (" + source + "): " + LastError);
                return false;
            }
            if (d.version <= 0)
            {
                LastError = "no version";
                Log("ignored (" + source + "): " + LastError);
                return false;
            }
            _data = d;
            Planets.Clear();
            if (d.planets != null)
                foreach (var p in d.planets)
                    if (p != null && !string.IsNullOrEmpty(p.id)) Planets[p.id] = p;
            Version = d.version;
            Source = source;
            LastError = "";
            Log("v" + Version + " from " + source + ": " + Describe());
            Changed?.Invoke();
            return true;
        }

        // ------------------------------------------------------------------ değerler (yoksa oyunun kendi değeri)

        /// <summary>Gezegenin düşman canı çarpanı (1: değişiklik yok).</summary>
        public static float EnemyHp(string planetId) => Mult(planetId, 0);
        /// <summary>Gezegenin düşman hızı çarpanı.</summary>
        public static float EnemySpeed(string planetId) => Mult(planetId, 1);
        /// <summary>Gezegenin düşman sayısı (dalga bütçesi) çarpanı.</summary>
        public static float EnemyCount(string planetId) => Mult(planetId, 2);

        private static float Mult(string planetId, int which)
        {
            if (string.IsNullOrEmpty(planetId) || !Planets.TryGetValue(planetId, out var t) || t == null) return 1f;
            float v = which == 0 ? t.enemyHp : which == 1 ? t.enemySpeed : t.enemyCount;
            if (float.IsNaN(v) || float.IsInfinity(v) || v <= 0f) return 1f;
            return Mathf.Clamp(v, MinMultiplier, MaxMultiplier);
        }

        /// <summary>Geçiş reklamları arası en az süre (sn).</summary>
        public static float InterstitialSeconds(float fallback) =>
            _data != null && _data.interstitialSeconds > 0f && !float.IsNaN(_data.interstitialSeconds) ? Mathf.Clamp(_data.interstitialSeconds, 60f, 900f) : fallback;

        /// <summary>Geçiş reklamları arası en az seviye.</summary>
        public static int InterstitialLevels(int fallback) =>
            _data != null && _data.interstitialLevels > 0 ? Mathf.Clamp(_data.interstitialLevels, 1, 10) : fallback;

        /// <summary>Market'te reklamla Flux miktarı.</summary>
        public static int AdFlux(int fallback) => _data != null && _data.adFlux >= 0 ? Mathf.Clamp(_data.adFlux, 0, 100) : fallback;

        /// <summary>Market'te reklamla Flux günlük hakkı.</summary>
        public static int AdFluxPerDay(int fallback) => _data != null && _data.adFluxPerDay >= 0 ? Mathf.Clamp(_data.adFluxPerDay, 0, 10) : fallback;

        /// <summary>60: yerel bildirimler (uzaktan kapatma anahtarı; yoksa oyunun değeri).</summary>
        public static bool Notifications(bool fallback) => _data != null && _data.notifications >= 0 ? _data.notifications > 0 : fallback;

        /// <summary>
        /// 69 (K7): zorunlu güncelleme anahtarı ("minVersionCode"; yoksa / 0 kapalı). Yalnız bu açılışta internetten gelen dosyadan
        /// (önbellekten değil): internet yoksa oyun kilitlenmez. Kartı <c>UpdateScreen</c> ancak Play yeni sürümü gerçekten verirse açar.
        /// </summary>
        /// <summary>75 (1.11): eğitimin kalabalık dalgasında çubuğun başlangıç dolumu.</summary>
        public static float FtueOdPrefill(float fallback) =>
            _data != null && _data.ftueOdPrefill >= 0f && !float.IsNaN(_data.ftueOdPrefill) ? Mathf.Clamp(_data.ftueOdPrefill, 0.3f, 1f) : fallback;

        /// <summary>75 (1.11): eğitimin kalabalık dalgasındaki küme sayısı.</summary>
        public static int FtueCrowdPulses(int fallback) => _data != null && _data.ftueCrowdPulses > 0 ? Mathf.Clamp(_data.ftueCrowdPulses, 2, 6) : fallback;

        /// <summary>75 (1.11): Level 1 özetindeki yükseltme kartı açık mı.</summary>
        public static bool L1UpgradeCard(bool fallback) => _data != null && _data.l1UpgradeCard >= 0 ? _data.l1UpgradeCard > 0 : fallback;

        /// <summary>75 (3.4): yenilgi özetinde yükseltme kartı (uzak ayar `defeatCard`; yoksa varsayılan).</summary>
        public static bool DefeatCard(bool fallback) => _data != null && _data.defeatCard >= 0 ? _data.defeatCard > 0 : fallback;

        /// <summary>75 (4.1): "SIRADAKİ" bloğu ve yarının ödülü (uzak ayar `nextGoal`; yoksa varsayılan).</summary>
        public static bool ShowNextGoal(bool fallback) => _data != null && _data.nextGoal >= 0 ? _data.nextGoal > 0 : fallback;

        public static int MinVersionCode => _data != null && (Source == "network" || Source == "test") ? Mathf.Max(0, _data.minVersionCode) : 0;

        public static string Describe()
        {
            if (_data == null) return "defaults";
            var sb = new System.Text.StringBuilder();
            foreach (var kv in Planets)
                sb.Append(kv.Key).Append(" hp ").Append(EnemyHp(kv.Key).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(" speed ").Append(EnemySpeed(kv.Key).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(" count ").Append(EnemyCount(kv.Key).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append("; ");
            sb.Append("interstitial ").Append(InterstitialSeconds(-1f).ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append(" s / ")
              .Append(InterstitialLevels(-1)).Append(" levels; ad flux ").Append(AdFlux(-1)).Append(" x").Append(AdFluxPerDay(-1))
              .Append("; notifications ").Append(_data.notifications < 0 ? "default" : _data.notifications > 0 ? "on" : "off")
              .Append("; min version ").Append(_data.minVersionCode > 0 ? _data.minVersionCode.ToString() : "off")
              .Append("; ftue prefill ").Append(FtueOdPrefill(-1f).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))
              .Append(" pulses ").Append(FtueCrowdPulses(-1)).Append(" card ").Append(_data.l1UpgradeCard < 0 ? "default" : _data.l1UpgradeCard > 0 ? "on" : "off");
            return sb.ToString();
        }

        private static void Log(string msg) => Debug.Log("[CONFIG] " + msg);
    }
}
