using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceSiege.Ads
{
    /// <summary>
    /// 46 (Adım 3): oyunun reklam servisi. Reklam ağı <see cref="IAdProvider"/>'ın arkasında (oyunda AdMob, editörde sahte reklam).
    /// <list type="bullet">
    /// <item>Onay akışı bitmeden hiçbir şey yapmaz: <see cref="Begin"/> (46 K3, Adım 4) çağrılınca ağ başlar.</item>
    /// <item>Yerler istendikçe (<see cref="Warm"/>) önceden yüklenir; yükleme düşerse artan aralıkla (5 → 120 sn) yeniden dener,
    /// internet yokken beklemez, internet gelince hemen yükler (46: çevrimdışı oyun açık, ödüllü düğme "İnternet gerekli").</item>
    /// <item>Yüklenen reklam 55 dk sonra bırakılıp yeniden yüklenir (AdMob'da ~1 sa geçerli).</item>
    /// <item>Gösterim sırasında oyunun sesi durur; ödüllü reklam kapandıktan sonra ödül en çok 0.5 sn beklenir.</item>
    /// <item>53 (performans; geliştirici: "Menü + sakin anlar + tek tek"): yükleme yalnız oyun sakinken başlar (<see cref="Busy"/>
    /// false: menü, özet, draft, dükkan, duraklatma, Devam Et; dalga sürerken yok), aynı anda tek yükleme, sıra
    /// <see cref="LoadOrder"/> (<see cref="Request"/> edilen öne geçer). Süresi dolan reklam da sakin anda yenilenir.
    /// İnternet durumu saniyede bir okunur (önce her karede birkaç kez).</item>
    /// </list>
    /// Sahneye konmaz: ilk sahneden önce kendini kurar (DontDestroyOnLoad).
    /// </summary>
    public sealed class AdService : MonoBehaviour
    {
        public static AdService Instance { get; private set; }
        /// <summary>[ADS] günlükleri.</summary>
        public static bool LogAds = true;
        /// <summary>Test: internet yokmuş gibi (editörde sahte reklamla).</summary>
        public static bool SimulateOffline;
        /// <summary>46 (Adım 5): bu oturumda reklam yok (bot koşuları, <c>PrivacyScreen.SkipForAutomation</c>): düğmeler görünmez.</summary>
        public static bool Disabled;
        /// <summary>53: oyun meşgul mü (dalga sürüyor); meşgulken yeni reklam yüklemesi başlamaz. RunController bağlar.</summary>
        public static Func<bool> Busy;

        private const float ExpireSeconds = 55f * 60f;
        private const float RewardGraceSeconds = 0.5f;
        private static readonly AdPlacement[] All = (AdPlacement[])Enum.GetValues(typeof(AdPlacement));
        /// <summary>53: yükleme sırası (önce koşu içindekiler; Request edilen öne geçer).</summary>
        public static readonly AdPlacement[] LoadOrder =
        {
            AdPlacement.Continue, AdPlacement.DoubleLoot, AdPlacement.DraftReroll, AdPlacement.LevelEnd, AdPlacement.DailyChest, AdPlacement.Flux,
            AdPlacement.Assist   // 64-C
        };
        private const float OnlineCheckSeconds = 1f;
        /// <summary>53: bundan uzun süren yükleme sırayı tutmaz (cevap gelmezse öbür yerler beklemesin).</summary>
        private const float StallSeconds = 60f;

        private sealed class Slot
        {
            public bool Wanted, Loading, Loaded;
            public float LoadedAt, NextTry, LoadStart;
            public int Fails;
        }

        /// <summary>Herhangi bir yerin durumu değişti (arayüz yeniler).</summary>
        public event Action Changed;

        public bool Started { get; private set; }
        public bool Starting { get; private set; }
        public AdPrivacy Privacy { get; private set; }
        public bool Showing { get; private set; }
        /// <summary>
        /// Son gösterilen reklamın kapandığı an (gerçek zaman, sn; hiç yoksa -1) ve yeri (46 K2: geçiş reklamı kuralları).
        /// Adım 6: gösterilemeyen (Failed) reklam sayılmaz.
        /// </summary>
        public float LastAdEnd { get; private set; } = -1f;
        public AdPlacement LastAdPlacement { get; private set; }
        public int ShownThisSession { get; private set; }

        /// <summary>İnternet var mı. 53: saniyede bir okunur (önce her karede birkaç kez okunuyordu; telefonda sistem çağrısı).</summary>
        public bool Online
        {
            get
            {
                if (SimulateOffline) return false;
                float now = Time.realtimeSinceStartup;
                if (now - _onlineAt >= OnlineCheckSeconds || now < _onlineAt)
                {
                    _onlineAt = now;
                    _onlineCache = Application.internetReachability != NetworkReachability.NotReachable;
                }
                return _onlineCache;
            }
        }
        private bool _onlineCache;
        private float _onlineAt = -100f;
        private AdPlacement? _urgent;
        /// <summary>Test: bir yükleme sürüyor mu.</summary>
        public bool AnyLoading
        {
            get
            {
                float now = Time.realtimeSinceStartup;
                foreach (var s in _slots.Values) if (s.Loading && now - s.LoadStart < StallSeconds) return true;
                return false;
            }
        }
        /// <summary>Test: son yüklemenin başladığı an ve o an oyun meşgul müydü.</summary>
        public float LastLoadStart { get; private set; } = -1f;
        public bool LastLoadStartedBusy { get; private set; }
        public int LoadsStarted { get; private set; }
        public int LoadsStartedBusy { get; private set; }

        private static readonly object QueueLock = new object();
        private static readonly List<Action> Queue = new List<Action>();
        private readonly List<Action> _drain = new List<Action>();
        private readonly Dictionary<AdPlacement, Slot> _slots = new Dictionary<AdPlacement, Slot>();
        private readonly AdState[] _lastStates = new AdState[All.Length];
        private IAdProvider _provider;
        private bool _wasOnline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            Disabled = true;   // VR: reklam yok (mobil reklam ağı kaldırıldı); oyun reklamsız modda çalışır
            InterstitialPolicy.BeginSession();   // 46 (Adım 6): her açılış yeni oturum
            if (Instance) return;
            var go = new GameObject("AdService");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<AdService>();
        }

        private void Awake()
        {
            foreach (var p in All) _slots[p] = new Slot();
            _provider = new NoAdProvider();   // VR: reklam ağı yok
            _wasOnline = Online;
            for (int i = 0; i < All.Length; i++) _lastStates[i] = AdState.Off;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private DateTime _pausedAtUtc;

        /// <summary>46 (Adım 6): arka planda uzun kalıp dönen oyuncu yeni oturumda (geçiş reklamı için saat ve sayaç sıfırdan).</summary>
        private void OnApplicationPause(bool paused)
        {
            if (Application.isEditor) return;   // editörde Play duraklatması oturum sayılmaz (RunController gibi)
            if (paused) { _pausedAtUtc = DateTime.UtcNow; return; }
            if (_pausedAtUtc == default(DateTime)) return;
            double away = (DateTime.UtcNow - _pausedAtUtc).TotalSeconds;
            _pausedAtUtc = default(DateTime);
            if (away < InterstitialPolicy.NewSessionAfterSeconds) return;
            InterstitialPolicy.BeginSession();
            Log("new session " + InterstitialPolicy.Session + " (away " + (away / 60.0).ToString("0") + " min)");
        }

        /// <summary>54 (test): eylemi gerçek zamanla <paramref name="seconds"/> sn sonra ana iş parçacığında çalıştırır.</summary>
        public static void PostAfter(float seconds, Action a)
        {
            if (a == null) return;
            if (Instance == null || seconds <= 0f) { Post(a); return; }
            Instance.StartCoroutine(Instance.After(seconds, a));
        }

        private System.Collections.IEnumerator After(float seconds, Action a)
        {
            yield return new WaitForSecondsRealtime(seconds);
            a();
        }

        /// <summary>Başka iş parçacığından gelen geri çağrıyı ana iş parçacığına taşır.</summary>
        public static void Post(Action a)
        {
            if (a == null) return;
            lock (QueueLock) Queue.Add(a);
        }

        public static void Log(string msg)
        {
            if (LogAds) Debug.Log("[ADS] " + msg);
        }

        /// <summary>
        /// 46 (K3): onay akışı bitti; ağı bu gizlilik ayarıyla başlatır. İkinci çağrı yalnız ayarı günceller.
        /// 54: yüklemeler hemen başlar; ağın "hazır" cevabı beklenmez (mediation yok; Google: ilk istek SDK'yı kendisi başlatır,
        /// engelli ağda cevap 30 sn'ye kadar gecikebiliyor).
        /// </summary>
        public void Begin(AdPrivacy privacy)
        {
            if (Started || Starting) { SetPrivacy(privacy); return; }
            Privacy = privacy;
            Started = true;
            Log("begin (" + privacy + ", " + (AdUnits.Live ? "live units" : "test units") + ")");
            _provider.Initialize(privacy, () => Log("initialized"));
            foreach (var s in _slots.Values) s.NextTry = 0f;
            RaiseIfChanged(true);
        }

        /// <summary>Oyuncu tercihini değiştirdi: sonraki istekler yeni ayarla; yüklü reklamlar bırakılıp yeniden yüklenir.</summary>
        public void SetPrivacy(AdPrivacy privacy)
        {
            // 54: ayar aynıysa yüklü reklamlar bırakılmaz (izin sorgusunun cevabı her açılışta gelir)
            if (Started && privacy.Personalized == Privacy.Personalized && privacy.UnderAge == Privacy.UnderAge && privacy.Child == Privacy.Child) return;
            Privacy = privacy;
            _provider.SetPrivacy(privacy);
            if (!Started) return;
            foreach (var kv in _slots)
            {
                if (!kv.Value.Loaded) continue;
                _provider.Discard(kv.Key);
                kv.Value.Loaded = false;
                kv.Value.NextTry = 0f;
            }
            Log("privacy " + privacy);
            RaiseIfChanged(true);
        }

        /// <summary>Bu yerler yakında gösterilebilir: yüklensin ve gösterimden sonra yeniden yüklensin.</summary>
        public void Warm(params AdPlacement[] placements)
        {
            foreach (var p in placements)
            {
                var s = _slots[p];
                if (s.Wanted) continue;
                s.Wanted = true;
                s.NextTry = 0f;
            }
        }

        /// <summary>
        /// 53: yer şimdi gerekiyor (Devam Et teklifi açıldı, Market / Daily açıldı): istenir, bekleme süresi sıfırlanır, sıradaki
        /// yükleme bu olur (oyun sakinse hemen).
        /// </summary>
        public void Request(AdPlacement p)
        {
            var s = _slots[p];
            s.Wanted = true;
            if (s.Loaded || s.Loading) return;
            s.NextTry = 0f;
            s.Fails = 0;
            _urgent = p;
        }

        public AdState State(AdPlacement p)
        {
            if (!Started) return AdState.Off;
            if (_slots[p].Loaded) return AdState.Ready;
            return Online ? AdState.Loading : AdState.Offline;
        }

        /// <summary>Gösterilebilir mi (durum + ağın kendi kontrolü).</summary>
        public bool IsReady(AdPlacement p) => !Showing && State(p) == AdState.Ready && _provider.CanShow(p);

        /// <summary>
        /// Reklamı gösterir; done(Rewarded / Closed / Failed). Hazır değilse hemen Failed. Ödülü oyun kendisi verir
        /// (yalnız Rewarded'da).
        /// </summary>
        public void Show(AdPlacement p, Action<AdResult> done)
        {
            if (!IsReady(p)) { Log("show " + p + ": not ready (" + State(p) + ")"); done?.Invoke(AdResult.Failed); return; }
            var slot = _slots[p];
            Showing = true;
            bool rewarded = false, finished = false, closedEarly = false;
            bool audioWasPaused = AudioListener.pause;
            AudioListener.pause = true;
            Log("show " + p);
            RaiseIfChanged(true);

            void Finish(AdResult r)
            {
                if (finished) return;
                finished = true;
                AudioListener.pause = audioWasPaused;
                Showing = false;
                slot.Loaded = false;
                slot.NextTry = 0f;
                _provider.Discard(p);
                if (r != AdResult.Failed)
                {
                    LastAdEnd = Time.realtimeSinceStartup;
                    LastAdPlacement = p;
                    ShownThisSession++;
                }
                Log("show " + p + " → " + r);
                if (r == AdResult.Rewarded) Core.Analytics.Event("ad_reward", "placement", p.ToString().ToLowerInvariant());   // 55 (K4)
                RaiseIfChanged(true);
                done?.Invoke(r);
            }

            _provider.Show(p,
                onReward: () =>
                {
                    rewarded = true;
                    if (closedEarly) Finish(AdResult.Rewarded);
                },
                onClosed: () =>
                {
                    if (rewarded || !AdUnits.IsRewarded(p)) { Finish(rewarded ? AdResult.Rewarded : AdResult.Closed); return; }
                    closedEarly = true;
                    StartCoroutine(Grace());
                },
                onFailed: err => { Log("show " + p + " failed: " + err); Finish(AdResult.Failed); });

            System.Collections.IEnumerator Grace()
            {
                yield return new WaitForSecondsRealtime(RewardGraceSeconds);
                Finish(rewarded ? AdResult.Rewarded : AdResult.Closed);
            }
        }

        private void Update()
        {
            lock (QueueLock)
            {
                if (Queue.Count > 0) { _drain.AddRange(Queue); Queue.Clear(); }
            }
            if (_drain.Count > 0)
            {
                foreach (var a in _drain)
                {
                    try { a(); }
                    catch (Exception e) { Debug.LogException(e); }
                }
                _drain.Clear();
            }

            bool online = Online;
            if (online && !_wasOnline) foreach (var s in _slots.Values) { s.NextTry = 0f; s.Fails = 0; }
            _wasOnline = online;

            // 53: yükleme yalnız oyun sakinken, aynı anda tek (dalga sırasında reklam yüklemesi takılma yapıyordu)
            if (Started && !Showing && online && !AnyLoading && (Busy == null || !Busy()))
            {
                float now = Time.realtimeSinceStartup;
                foreach (var kv in _slots)
                {
                    var s = kv.Value;
                    if (s.Loaded && now - s.LoadedAt > ExpireSeconds)
                    {
                        Log(kv.Key + ": expired, reloading");
                        _provider.Discard(kv.Key);
                        s.Loaded = false;
                        s.NextTry = 0f;
                    }
                }
                if (_urgent.HasValue)
                {
                    var p = _urgent.Value;
                    var s = _slots[p];
                    if (!s.Wanted || s.Loaded || s.Loading) _urgent = null;
                    else if (now >= s.NextTry) { _urgent = null; Load(p, s); }
                }
                if (!AnyLoading)
                    foreach (var p in LoadOrder)
                    {
                        var s = _slots[p];
                        if (!s.Wanted || s.Loaded || s.Loading || now < s.NextTry) continue;
                        Load(p, s);
                        break;
                    }
            }
            RaiseIfChanged(false);
        }

        private void Load(AdPlacement p, Slot s)
        {
            s.Loading = true;
            s.LoadStart = Time.realtimeSinceStartup;
            LoadsStarted++;
            LastLoadStart = Time.realtimeSinceStartup;
            LastLoadStartedBusy = Busy != null && Busy();
            if (LastLoadStartedBusy) LoadsStartedBusy++;
            _provider.Load(p, AdUnits.Id(p), (ok, err) =>
            {
                s.Loading = false;
                if (ok)
                {
                    s.Loaded = true;
                    s.Fails = 0;
                    s.LoadedAt = Time.realtimeSinceStartup;
                    Log(p + ": loaded");
                }
                else
                {
                    s.Fails++;
                    float wait = Mathf.Min(120f, 5f * Mathf.Pow(2f, s.Fails - 1));
                    s.NextTry = Time.realtimeSinceStartup + wait;
                    Log(p + ": load failed (" + err + "), retry in " + wait.ToString("0") + " s");
                }
                RaiseIfChanged(true);
            });
        }

        private void RaiseIfChanged(bool force)
        {
            bool changed = force;
            for (int i = 0; i < All.Length; i++)
            {
                var st = State(All[i]);
                if (st != _lastStates[i]) { _lastStates[i] = st; changed = true; }
            }
            if (changed) Changed?.Invoke();
        }
    }
}
