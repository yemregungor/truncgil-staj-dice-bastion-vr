using System;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using Unity.Advertisement.IosSupport;
#endif

namespace DiceSiege.Ads
{
    /// <summary>
    /// 73 (iOS, K5): Apple'ın uygulama takip izni (App Tracking Transparency). Yalnız iOS'ta ve yalnız kişiselleştirilmiş
    /// reklama rıza veren 18+ oyuncuya sorulur: AB dışında bizim rıza ekranındaki reklam sorusuna EVET, AB / İngiltere /
    /// İsviçre'de Google'ın formunda amaç 1'e onay. Reddedene, 18 altına ve rızası olmayana hiç gösterilmez (Apple: kullanıcı
    /// reddettiyse takip edilmez). Cevap "izin ver" değilse reklamlar kişiselleştirilmemiş olur (<see cref="TrackingAllowed"/>,
    /// <see cref="PrivacyPrefs.Current"/>). Android'de hiçbir şey yapmaz (<see cref="Status.NotApplicable"/>).
    /// Geliştirici: "Tamamdır başlayabilirsin." (18.11.2026). Paket: com.unity.ads.ios-support 1.3.0.
    /// </summary>
    public static class AttGate
    {
        public enum Status { NotApplicable, NotDetermined, Restricted, Denied, Authorized }

#if UNITY_EDITOR
        /// <summary>Yalnız editör testi (<see cref="DiceSiege.Core.AppPlatform.EditorSimulateIos"/> ile): sistemin durumu.</summary>
        public static Status EditorStatus = Status.NotDetermined;

        /// <summary>Yalnız editör testi: izin penceresinde verilecek cevap.</summary>
        public static bool EditorAnswer = true;
#endif

        public static int Requests { get; private set; }
        public static string LastResult { get; private set; } = "";

        private static bool _pending;
        private static volatile int _nativeResult = -1;
        private static bool _regulated;
        private static Action<Status> _done;
        private static Runner _runner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Requests = 0;
            LastResult = "";
            _pending = false;
            _nativeResult = -1;
            _done = null;
        }

        /// <summary>Sistemdeki izin durumu (iOS dışında <see cref="Status.NotApplicable"/>).</summary>
        public static Status Current
        {
            get
            {
                if (!DiceSiege.Core.AppPlatform.IsIOS) return Status.NotApplicable;
#if UNITY_EDITOR
                return EditorStatus;
#elif UNITY_IOS
                try { return Map((int)ATTrackingStatusBinding.GetAuthorizationTrackingStatus()); }
                catch (Exception e)
                {
                    Debug.LogWarning("[ATT] status failed: " + e.Message);
                    return Status.Denied;
                }
#else
                return Status.NotApplicable;
#endif
            }
        }

        /// <summary>Takibe izin var mı: iOS dışında hep evet (karar rıza ekranında); iOS'ta yalnız "izin ver".</summary>
        public static bool TrackingAllowed
        {
            get
            {
                var s = Current;
                return s == Status.NotApplicable || s == Status.Authorized;
            }
        }

        /// <summary>İzin penceresi şimdi gösterilmeli mi (iOS, karar verilmemiş, 18+, kişiselleştirilmiş reklama rıza var).</summary>
        public static bool ShouldAsk(bool regulated)
        {
            if (_pending || Current != Status.NotDetermined) return false;
            if (PrivacyPrefs.UnderAge) return false;
            return regulated ? EeaAdsConsent() : PrivacyPrefs.Consent == 1;
        }

        /// <summary>
        /// Gerekiyorsa Apple'ın izin penceresini açar; cevap gelince reklam ayarını günceller. Gerekmiyorsa hemen döner.
        /// <paramref name="done"/> her durumda bir kez çağrılır (Unity iş parçacığında).
        /// </summary>
        public static void MaybeRequest(bool regulated, string reason, Action<Status> done = null)
        {
            if (!ShouldAsk(regulated))
            {
                done?.Invoke(Current);
                return;
            }
            _pending = true;
            _regulated = regulated;
            _done = done;
            _nativeResult = -1;
            Requests++;
            AdService.Log("att: request (" + reason + ")");
            EnsureRunner();
#if UNITY_EDITOR
            _nativeResult = EditorAnswer ? (int)Status.Authorized : (int)Status.Denied;   // Runner bir sonraki karede bitirir
#elif UNITY_IOS
            try
            {
                // Apple'ın cevabı başka bir iş parçacığında gelebilir: yalnız sayı yazılır, iş Runner'da (Unity iş parçacığında)
                ATTrackingStatusBinding.RequestAuthorizationTracking(st => _nativeResult = (int)Map(st));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ATT] request failed: " + e.Message);
                _nativeResult = (int)Status.Denied;
            }
#else
            _nativeResult = (int)Status.NotApplicable;
#endif
        }

        private static void Finish(Status s)
        {
            _pending = false;
            LastResult = s.ToString();
            AdService.Log("att: " + LastResult + " -> ads " + (s == Status.Authorized ? "personalized (if consent)" : "non-personalized"));
            var ads = AdService.Instance;
            if (ads != null && (ads.Started || ads.Starting)) ads.SetPrivacy(PrivacyPrefs.Current(_regulated));
            var d = _done;
            _done = null;
            try { d?.Invoke(s); }
            catch (Exception e) { Debug.LogWarning("[ATT] callback: " + e.Message); }
        }

        /// <summary>AB: Google'ın formunda amaç 1'e (cihazda bilgi saklama / erişme) onay (IAB TCF; iOS'ta NSUserDefaults = PlayerPrefs).</summary>
        private static bool EeaAdsConsent()
        {
            if (!ConsentGate.CanRequestAds) return false;
            string p = PlayerPrefs.GetString("IABTCF_PurposeConsents", "");
            return p.Length > 0 && p[0] == '1';
        }

        private static Status Map(int native)
        {
            switch (native)
            {
                case 0: return Status.NotDetermined;
                case 1: return Status.Restricted;
                case 2: return Status.Denied;
                case 3: return Status.Authorized;
                default: return Status.Denied;
            }
        }

        private static void EnsureRunner()
        {
            if (_runner != null) return;
            var go = new GameObject("[AttGate]") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        private class Runner : MonoBehaviour
        {
            private void Update()
            {
                if (!_pending) return;
                int r = _nativeResult;
                if (r < 0) return;
                var s = (Status)r;
#if UNITY_EDITOR
                EditorStatus = s;
#endif
                Finish(s);
            }
        }
    }
}
