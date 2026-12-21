using System;
using System.Text;
using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>
    /// 30 (Design Session #30, K11): analitik olaylarının tek kapısı (GDD 13.5). Editörde / geliştirme build'inde günlüğe yazar
    /// ("[ANALYTICS] ftue_step step=3 name=first_kill"). 55: <see cref="Sink"/> ve <see cref="PropertySink"/>'a
    /// <see cref="FirebaseGate"/> bağlanır; olay yalnız oyuncunun açık rızası varsa gider (gerisini kapı karar verir).
    /// Olay adları ve parametreler GDD'deki listeyle aynı biçimde (küçük harf, alt çizgi). Kişisel veri, yaş, konum gönderilmez.
    /// </summary>
    public static class Analytics
    {
        /// <summary>Olayın gideceği yer (null: yalnız günlük). 55: <see cref="FirebaseGate"/>.</summary>
        public static System.Action<string, string[], object[]> Sink { get; set; }

        /// <summary>55: kullanıcı özelliğinin gideceği yer (ad, değer). <see cref="FirebaseGate"/>.</summary>
        public static System.Action<string, string> PropertySink { get; set; }

        /// <summary>55: kullanıcı özellikleri (dil, en yüksek seviye, zar sayısı) için değer kaynakları; ilerleme sistemi bağlar.</summary>
        public static System.Func<int> MaxLevelSource { get; set; }
        public static System.Func<int> DiceCountSource { get; set; }

        /// <summary>Günlüğe yazılsın mı (editör ve geliştirme sürümünde açık).</summary>
        public static bool Log { get; set; } = Debug.isDebugBuild || Application.isEditor;

        /// <summary>Bir olay: ad ve sırayla anahtar / değer çiftleri.</summary>
        public static void Event(string name, params object[] keyValues)
        {
            if (string.IsNullOrEmpty(name)) return;
            int n = keyValues != null ? keyValues.Length / 2 : 0;
            var keys = new string[n];
            var values = new object[n];
            for (int i = 0; i < n; i++)
            {
                keys[i] = keyValues[i * 2] != null ? keyValues[i * 2].ToString() : "";
                values[i] = keyValues[i * 2 + 1];
            }
            Track(name, keys, values);   // 75 (1.11): ilk oturum özeti için sayaçlar
            if (Log)
            {
                var sb = new StringBuilder("[ANALYTICS] ").Append(name);
                for (int i = 0; i < n; i++) sb.Append(' ').Append(keys[i]).Append('=').Append(values[i]);
                Debug.Log(sb.ToString());
            }
            Sink?.Invoke(name, keys, values);
        }

        /// <summary>55: kullanıcı özelliği (raporlarda oyuncuları gruplamak için; kişisel bilgi değil).</summary>
        public static void UserProperty(string name, string value)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (Log) Debug.Log("[ANALYTICS] user_property " + name + "=" + value);
            PropertySink?.Invoke(name, value);
        }

        /// <summary>55: bütün kullanıcı özelliklerini yeniden yazar (toplama açılınca, dil değişince, seviye / zar değişince).</summary>
        public static void RefreshUserProperties()
        {
            UserProperty("language", Loc.Code);   // 71: yedi dil
            UserProperty("config_version", RemoteConfig.Version.ToString());   // 55 (K3): hangi denge dosyasıyla oynuyor
            if (MaxLevelSource != null) UserProperty("max_level", MaxLevelSource().ToString());
            if (DiceCountSource != null) UserProperty("dice_count", DiceCountSource().ToString());
            UserProperty("ab_bucket", AbBucket.ToString());   // 75 (1.11): ileride build'siz deneme grupları
        }

        /// <summary>
        /// İlk açılış hunisinin bir adımı (GDD 16.3: ftue_step düşüşleri). 55 (K4): Google'ın oyun olayları da: adım 1 (Level 1
        /// başı) <c>tutorial_begin</c>, adım 14 (Level 3 geçildi, 50'deki derslerin sonu) <c>tutorial_complete</c>.
        /// </summary>
        public static void FtueStep(int step, string stepName)
        {
            if (step == TutorialBeginStep) Event("tutorial_begin");
            // 75 (1.11): adımın zamanı (ilk açılıştan ve bu oturumun başından, ms); GA4 olay zamanını raporda göstermiyor
            Event("ftue_step", "step", step, "name", stepName, "ms_open", MsSinceFirstOpen, "ms_session", MsSinceSessionStart);
            if (step == TutorialCompleteStep) Event("tutorial_complete");
        }

        // ------------------------------------------------------------------ 75 (1.11): ölçüm altyapısı

        /// <summary>
        /// 75 (Aşama 1 · 1.11, araştırma: Unity OnApplicationQuit mobilde güvenilmez, odak kaybı çıkış sayılmalı; Firebase olayları
        /// cihazda tutup sonra yükler): ilk oturumun özeti <c>first_session_end</c> {sec, last_step, last_step_name, levels_played,
        /// levels_won}, oyunun ilk açılışında uygulama ilk kez arka plana gidince (ya da kapanınca) bir kez. Kayıtlar cihazda
        /// (PlayerPrefs; kişisel veri değil): ilk açılış zamanı, açılış sayısı, deneme grubu (0–99), gönderildi işareti.
        /// Olaylar her zamanki kapıdan geçer: rıza yoksa gitmez (<see cref="FirebaseGate"/>).
        /// </summary>
        public static long MsSinceFirstOpen
        {
            get
            {
                EnsureSession();
                long ms = (long)(DateTime.UtcNow - _firstOpen).TotalMilliseconds;
                return ms < 0 ? 0 : ms;
            }
        }

        /// <summary>75 (1.11): bu açılıştan beri (gerçek zaman, ms).</summary>
        public static long MsSinceSessionStart
        {
            get
            {
                EnsureSession();
                return (long)((Time.realtimeSinceStartupAsDouble - _sessionStart) * 1000.0);
            }
        }

        /// <summary>75 (1.11): kaçıncı açılış (1: ilk).</summary>
        public static int SessionIndex { get { EnsureSession(); return _sessionIndex; } }

        /// <summary>75 (1.11): cihaza kalıcı rastgele grup (0–99); uzak ayarla build'siz deneme için (kullanıcı özelliği ab_bucket).</summary>
        public static int AbBucket { get { EnsureSession(); return _abBucket; } }

        /// <summary>Test: ilk oturum özeti gönderildi mi, son adım, sayaçlar.</summary>
        public static bool FirstSessionEndSent => PlayerPrefs.GetInt(Pref("fse_sent"), 0) == 1;
        public static int LastStep => _lastStep;
        public static int LevelsPlayed => _levelsPlayed;
        public static int LevelsWon => _levelsWon;

        private static bool _session;
        private static DateTime _firstOpen;
        private static double _sessionStart;
        private static int _sessionIndex, _abBucket, _lastStep, _levelsPlayed, _levelsWon;
        private static string _lastStepName = "";

        private static string Pref(string k)
        {
            string p = "ds_an_";
#if UNITY_EDITOR
            if (SaveSystem.ActiveFile != SaveSystem.DefaultFile) p = "test_" + p;
#endif
            return p + k;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetStatics()
        {
            _session = false;
            _lastStep = _levelsPlayed = _levelsWon = 0;
            _lastStepName = "";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartTracker()
        {
            EnsureSession();
            var go = new GameObject("AnalyticsSession") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<SessionTracker>();
        }

        private static void EnsureSession()
        {
            if (_session) return;
            _session = true;
            _sessionStart = Time.realtimeSinceStartupAsDouble;
            string fo = PlayerPrefs.GetString(Pref("first_open"), "");
            if (!long.TryParse(fo, out long ticks) || ticks <= 0)
            {
                ticks = DateTime.UtcNow.Ticks;
                PlayerPrefs.SetString(Pref("first_open"), ticks.ToString());
            }
            _firstOpen = new DateTime(ticks, DateTimeKind.Utc);
            _sessionIndex = PlayerPrefs.GetInt(Pref("sessions"), 0) + 1;
            PlayerPrefs.SetInt(Pref("sessions"), _sessionIndex);
            _abBucket = PlayerPrefs.GetInt(Pref("ab"), -1);
            if (_abBucket < 0 || _abBucket > 99)
            {
                _abBucket = UnityEngine.Random.Range(0, 100);
                PlayerPrefs.SetInt(Pref("ab"), _abBucket);
            }
            PlayerPrefs.Save();
        }

        private static void Track(string name, string[] keys, object[] values)
        {
            if (name == "ftue_step")
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    if (keys[i] == "step" && values[i] is int st) _lastStep = st;
                    else if (keys[i] == "name" && values[i] != null) _lastStepName = values[i].ToString();
                }
            }
            else if (name == "level_start") _levelsPlayed++;
            else if (name == "level_end")
            {
                for (int i = 0; i < keys.Length; i++)
                    if (keys[i] == "success" && values[i] is int ok && ok == 1) _levelsWon++;
            }
        }

        /// <summary>75 (1.11): ilk açılışın ilk arka plana gidişinde / kapanışında bir kez.</summary>
        public static void SendFirstSessionEnd(string reason)
        {
            EnsureSession();
            if (_sessionIndex != 1 || FirstSessionEndSent) return;
            PlayerPrefs.SetInt(Pref("fse_sent"), 1);
            PlayerPrefs.Save();
            Event("first_session_end", "sec", (int)(MsSinceSessionStart / 1000), "last_step", _lastStep, "last_step_name", _lastStepName,
                  "levels_played", _levelsPlayed, "levels_won", _levelsWon, "reason", reason);
        }

        private class SessionTracker : MonoBehaviour
        {
            private void OnApplicationPause(bool paused)
            {
                if (paused) SendFirstSessionEnd("pause");
            }

            private void OnApplicationQuit() => SendFirstSessionEnd("quit");
        }

        /// <summary>72: tutorial_begin / tutorial_complete artık eğitimin başı (20) ve sonu (25); önce Level 1 başı (1) ve Level 3 (14).
        /// Level 3 yine ftue_step 14 olarak gider.</summary>
        public const int TutorialBeginStep = 20, TutorialCompleteStep = 25;
    }
}
