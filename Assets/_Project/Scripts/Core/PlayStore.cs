using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>
    /// 69 (Design Session #1, K6 + K7; geliştirici: "A olacak tasarımı onaylıyorum", teknik yol A: "Tamamdır devam edelim"):
    /// Google Play'in uygulama içi güncelleme (In-App Updates) ve puan isteme (In-App Review) kütüphanelerine ince köprü.
    /// Google'ın Unity eklentisi (EDM + play.common + play.core) yerine kütüphaneler <c>mainTemplate.gradle</c>'a eklendi
    /// (<c>com.google.android.play:app-update:2.1.0</c>, <c>com.google.android.play:review:2.0.2</c>) ve JNI ile çağrılır.
    /// <list type="bullet">
    /// <item>Java tarafının geri çağrıları Android'in ana iş parçacığında gelir: yalnız sıraya yazılır, Unity tarafında
    /// <see cref="Runner"/>'ın Update'inde uygulanır (<see cref="Changed"/> Unity iş parçacığında).</item>
    /// <item>Hiçbir hata oyunu durdurmaz: Play yoksa / eski cihaz / internet yoksa durum <see cref="UpdateState.Failed"/> ya da
    /// <see cref="UpdateState.None"/> olur, kart çıkmaz.</item>
    /// <item>Editörde Play yok: <see cref="EditorFakeVersion"/> &gt; 0 ise sahte "güncelleme var" (test), yoksa "güncelleme yok".</item>
    /// </list>
    /// </summary>
    public static class PlayStore
    {
        public enum UpdateState { Unknown, Checking, None, Available, Starting, Downloading, Downloaded, Failed }

        // Play sabitleri (AppUpdateType, UpdateAvailability, InstallStatus, Activity sonuçları)
        public const int Flexible = 0, Immediate = 1;
        private const int AvailUpdate = 2, AvailInProgress = 3;
        private const int StatusPending = 1, StatusDownloading = 2, StatusInstalling = 3, StatusInstalled = 4, StatusFailed = 5,
            StatusCanceled = 6, StatusDownloaded = 11;
        private const int ResultOk = -1, ResultCanceled = 0;

        public static UpdateState State { get; private set; } = UpdateState.Unknown;
        /// <summary>Play'deki sürüm kodu (yoksa 0).</summary>
        public static int AvailableVersionCode { get; private set; }
        public static bool FlexibleAllowed { get; private set; }
        public static bool ImmediateAllowed { get; private set; }
        /// <summary>Güncelleme kaç gündür bekliyor (Play bilmiyorsa -1).</summary>
        public static int StalenessDays { get; private set; } = -1;
        public static string LastError { get; private set; } = "";
        /// <summary>Son akışın sonucu: "ok", "canceled", "failed" (test, kayıt).</summary>
        public static string LastFlowResult { get; private set; } = "";
        /// <summary>Puan isteme: son denemenin sonucu ("shown", "failed: …"; Play pencereyi göstermese de "shown" döner).</summary>
        public static string LastReviewResult { get; private set; } = "";
        public static int ReviewRequests { get; private set; }

        /// <summary>Durum değişti (Unity iş parçacığında).</summary>
        public static event Action Changed;

        /// <summary>İndirme sürerken durum bu aralıkla yeniden okunur (sn, gerçek zaman).</summary>
        public const float PollSeconds = 3f;

#if UNITY_EDITOR
        /// <summary>Test: &gt; 0 ise editörde "Play'de bu sürüm var" (esnek ve anında izinli). İndirme 2 sn sürer.</summary>
        public static int EditorFakeVersion;
        /// <summary>Test: editörde Play'in kendi onay penceresinde ne seçilsin (true: kabul).</summary>
        public static bool EditorFakeAccept = true;
        /// <summary>Test: tamamla (yeniden başlat) çağrıldı.</summary>
        public static int EditorCompleteCalls;
        private static float _fakeDownloadAt = -1f;
#endif

        private static readonly Queue<Action> Pending = new Queue<Action>();
#pragma warning disable 0414   // editörde yalnız sıfırlanır (Play yalnız cihazda)
        private static AndroidJavaObject _manager, _info;
        private static float _nextPoll = -1f;
#pragma warning restore 0414
        private static int _versionCode = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            State = UpdateState.Unknown;
            AvailableVersionCode = 0;
            FlexibleAllowed = ImmediateAllowed = false;
            StalenessDays = -1;
            LastError = LastFlowResult = LastReviewResult = "";
            ReviewRequests = 0;
            Changed = null;
            lock (Pending) Pending.Clear();
            _manager = null;
            _info = null;
            _versionCode = -1;
            _nextPoll = -1f;
#if UNITY_EDITOR
            EditorFakeVersion = 0;
            EditorFakeAccept = true;
            EditorCompleteCalls = 0;
            _fakeDownloadAt = -1f;
#endif
        }

        /// <summary>Kurulu sürümün kodu (Android: paket bilgisi; editör: Player Settings).</summary>
        public static int VersionCode
        {
            get
            {
                if (_versionCode >= 0) return _versionCode;
#if UNITY_EDITOR
                _versionCode = UnityEditor.PlayerSettings.Android.bundleVersionCode;
#elif UNITY_ANDROID
                try
                {
                    using (var activity = Activity())
                    using (var pm = activity.Call<AndroidJavaObject>("getPackageManager"))
                    using (var pi = pm.Call<AndroidJavaObject>("getPackageInfo", Application.identifier, 0))
                        _versionCode = pi.Get<int>("versionCode");
                }
                catch (Exception e)
                {
                    LastError = "version: " + e.Message;
                    _versionCode = 0;
                }
#else
                _versionCode = 0;
#endif
                return _versionCode;
            }
        }

        /// <summary>Play'de yeni sürüm var ve (esnek ya da anında) başlatılabilir.</summary>
        public static bool UpdateAvailable => State == UpdateState.Available && AvailableVersionCode > VersionCode;

        // ------------------------------------------------------------------ güncelleme

        /// <summary>Play'e sorar (açılışta ve oyuna dönünce). Sonuç <see cref="Changed"/> ile.</summary>
        public static void CheckUpdate()
        {
            if (State == UpdateState.Checking || State == UpdateState.Starting) return;
            if (State == UpdateState.Downloading || State == UpdateState.Downloaded) { Poll(); return; }
            Set(UpdateState.Checking);
            EnsureRunner();
#if UNITY_EDITOR
            if (EditorFakeVersion > 0)
                Post(() => ApplyInfo(AvailUpdate, 0, EditorFakeVersion, true, true, 3));
            else
                Post(() => ApplyInfo(1, 0, 0, false, false, -1));
#elif UNITY_ANDROID
            RequestInfo();
#else
            Set(UpdateState.None);
#endif
        }

        /// <summary>Esnek güncellemeyi başlatır: Play'in onay penceresi, sonra arka planda indirme.</summary>
        public static void StartFlexible() => StartFlow(Flexible);

        /// <summary>Anında güncelleme (zorunlu güncelleme kartı): Play'in tam ekran güncelleme akışı.</summary>
        public static void StartImmediate() => StartFlow(Immediate);

        private static void StartFlow(int type)
        {
            if (State != UpdateState.Available) return;
            Set(UpdateState.Starting);
            EnsureRunner();
#if UNITY_EDITOR
            bool accept = EditorFakeAccept;
            Post(() =>
            {
                LastFlowResult = accept ? "ok" : "canceled";
                if (!accept) { Set(UpdateState.Available); return; }
                if (type == Flexible)
                {
                    _fakeDownloadAt = Time.realtimeSinceStartup + 2f;
                    Set(UpdateState.Downloading);
                }
                else Set(UpdateState.Downloaded);
            });
#elif UNITY_ANDROID
            try
            {
                if (_info == null) { Set(UpdateState.Available); return; }
                var info = _info;
                _info = null;   // AppUpdateInfo bir akış için bir kez kullanılır; sonra yeniden sorulur
                using (var optsClass = new AndroidJavaClass("com.google.android.play.core.appupdate.AppUpdateOptions"))
                using (var opts = optsClass.CallStatic<AndroidJavaObject>("defaultOptions", type))
                using (var activity = Activity())
                {
                    var task = Manager().Call<AndroidJavaObject>("startUpdateFlow", info, activity, opts);
                    task.Call<AndroidJavaObject>("addOnCompleteListener", new TaskListener(t =>
                    {
                        int code = ResultCanceled;
                        string err = null;
                        if (t.Call<bool>("isSuccessful"))
                        {
                            using (var r = t.Call<AndroidJavaObject>("getResult"))
                                code = r != null ? r.Call<int>("intValue") : ResultCanceled;
                        }
                        else err = ErrorOf(t);
                        Post(() => OnFlowResult(type, code, err));
                    }));
                }
            }
            catch (Exception e)
            {
                Fail("start: " + e.Message);
            }
#else
            Set(UpdateState.None);
#endif
        }

        private static void OnFlowResult(int type, int code, string err)
        {
            if (err != null) { Fail("flow: " + err); return; }
            LastFlowResult = code == ResultOk ? "ok" : code == ResultCanceled ? "canceled" : "failed";
            Log("flow " + (type == Flexible ? "flexible" : "immediate") + " -> " + LastFlowResult);
            if (code == ResultOk && type == Flexible)
            {
                Set(UpdateState.Downloading);
                _nextPoll = Time.realtimeSinceStartup + PollSeconds;
            }
            else
            {
                Set(UpdateState.Unknown);   // yeniden sor (AppUpdateInfo tükendi)
                CheckUpdate();
            }
        }

        /// <summary>İnen güncellemeyi kurar; Play oyunu kapatıp yeni sürümle açar.</summary>
        public static void CompleteUpdate()
        {
            if (State != UpdateState.Downloaded) return;
            Log("complete update");
#if UNITY_EDITOR
            EditorCompleteCalls++;
#elif UNITY_ANDROID
            try { using (var t = Manager().Call<AndroidJavaObject>("completeUpdate")) { } }
            catch (Exception e) { Fail("complete: " + e.Message); }
#endif
        }

        /// <summary>Mağaza sayfasını açar (anında güncelleme izinli değilse yedek yol).</summary>
        public static void OpenStorePage()
        {
            string id = Application.identifier;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                using (var uri = uriClass.CallStatic<AndroidJavaObject>("parse", "market://details?id=" + id))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.VIEW", uri))
                using (var activity = Activity())
                {
                    intent.Call<AndroidJavaObject>("setPackage", "com.android.vending");
                    activity.Call("startActivity", intent);
                    return;
                }
            }
            catch (Exception e) { LastError = "store: " + e.Message; }
#endif
#if UNITY_IOS
            // 73 (T6): iOS'ta Play'e gidilmez; App Store kimliği hesap açılınca girilecek
            if (string.IsNullOrEmpty(AppStoreId)) { LastError = "store: App Store id missing"; Log(LastError); return; }
            Application.OpenURL("https://apps.apple.com/app/id" + AppStoreId);
#else
            Application.OpenURL("https://play.google.com/store/apps/details?id=" + id);
#endif
        }

        /// <summary>73 (T6): App Store'daki uygulama kimliği (yalnız rakamlar; App Store Connect'te uygulama açılınca girilecek).</summary>
        public const string AppStoreId = "";

        private static void Poll()
        {
#if UNITY_EDITOR
            // editör: Runner süreyi izler
#elif UNITY_ANDROID
            _nextPoll = Time.realtimeSinceStartup + PollSeconds;
            RequestInfo();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static void RequestInfo()
        {
            try
            {
                var task = Manager().Call<AndroidJavaObject>("getAppUpdateInfo");
                task.Call<AndroidJavaObject>("addOnCompleteListener", new TaskListener(t =>
                {
                    if (!t.Call<bool>("isSuccessful"))
                    {
                        string err = ErrorOf(t);
                        Post(() => Fail("info: " + err));
                        return;
                    }
                    var info = t.Call<AndroidJavaObject>("getResult");
                    int avail = info.Call<int>("updateAvailability");
                    int status = info.Call<int>("installStatus");
                    int code = info.Call<int>("availableVersionCode");
                    bool flex = info.Call<bool>("isUpdateTypeAllowed", Flexible);
                    bool imm = info.Call<bool>("isUpdateTypeAllowed", Immediate);
                    int stale = -1;
                    using (var s = info.Call<AndroidJavaObject>("clientVersionStalenessDays"))
                        if (s != null) stale = s.Call<int>("intValue");
                    Post(() =>
                    {
                        _info = info;
                        ApplyInfo(avail, status, code, flex, imm, stale);
                    });
                }));
            }
            catch (Exception e)
            {
                Fail("info: " + e.Message);
            }
        }
#endif

        private static void ApplyInfo(int avail, int status, int code, bool flex, bool imm, int stale)
        {
            AvailableVersionCode = code;
            FlexibleAllowed = flex;
            ImmediateAllowed = imm;
            StalenessDays = stale;
            LastError = "";
            UpdateState s;
            if (status == StatusDownloaded) s = UpdateState.Downloaded;
            else if (status == StatusDownloading || status == StatusPending || status == StatusInstalling) s = UpdateState.Downloading;
            else if (avail == AvailUpdate && (flex || imm)) s = UpdateState.Available;
            else if (avail == AvailInProgress && imm) s = UpdateState.Available;   // yarıda kalmış anında güncelleme: sürdürülebilir
            else s = UpdateState.None;
            if (s == UpdateState.Downloading) _nextPoll = Time.realtimeSinceStartup + PollSeconds;
            Log("update info: availability " + avail + ", status " + status + ", available code " + code + " (installed " + VersionCode
                + "), flexible " + flex + ", immediate " + imm + ", staleness " + stale + " -> " + s);
            Set(s);
        }

        // ------------------------------------------------------------------ puan isteme (K6)

        /// <summary>
        /// Play'in puan penceresini ister. Play kotası yüzünden pencere çıkmayabilir; sonuçtan bunu anlamak mümkün değil
        /// (Play bilerek söylemez). Oyun akışı sonucu beklemez.
        /// </summary>
        public static void RequestReview()
        {
            ReviewRequests++;
            EnsureRunner();
#if UNITY_EDITOR
            Post(() => { LastReviewResult = "shown (editor)"; Log("review: editor (no Play)"); });
#elif UNITY_ANDROID
            try
            {
                var activity = Activity();
                AndroidJavaObject mgr;
                using (var f = new AndroidJavaClass("com.google.android.play.core.review.ReviewManagerFactory"))
                    mgr = f.CallStatic<AndroidJavaObject>("create", activity);
                var req = mgr.Call<AndroidJavaObject>("requestReviewFlow");
                req.Call<AndroidJavaObject>("addOnCompleteListener", new TaskListener(t =>
                {
                    if (!t.Call<bool>("isSuccessful"))
                    {
                        string err = ErrorOf(t);
                        Post(() => { LastReviewResult = "failed: " + err; Log("review request failed: " + err); });
                        return;
                    }
                    var info = t.Call<AndroidJavaObject>("getResult");
                    var launch = mgr.Call<AndroidJavaObject>("launchReviewFlow", activity, info);
                    launch.Call<AndroidJavaObject>("addOnCompleteListener", new TaskListener(t2 =>
                    {
                        bool ok = t2.Call<bool>("isSuccessful");
                        Post(() => { LastReviewResult = ok ? "shown" : "failed: launch"; Log("review flow done: " + LastReviewResult); });
                    }));
                }));
            }
            catch (Exception e)
            {
                LastReviewResult = "failed: " + e.Message;
                Log("review failed: " + e.Message);
            }
#elif UNITY_IOS
            // 73 (T4): Apple'ın kendi değerlendirme penceresi (Apple yılda en çok 3 kez gösterir, gösterip göstermeyeceğine kendi karar verir)
            bool ok = UnityEngine.iOS.Device.RequestStoreReview();
            LastReviewResult = ok ? "requested (ios)" : "unavailable (ios)";
            Log("review: " + LastReviewResult);
#else
            LastReviewResult = "unsupported";
#endif
        }

        // ------------------------------------------------------------------ iç

        private static void Set(UpdateState s)
        {
            bool changed = State != s;
            State = s;
            if (changed) Changed?.Invoke();
        }

        private static void Fail(string err)
        {
            LastError = err;
            Log("failed: " + err);
            Set(UpdateState.Failed);
        }

        private static void Post(Action a)
        {
            lock (Pending) Pending.Enqueue(a);
        }

        private static void Log(string msg) => Debug.Log("[PLAY] " + msg);

        private static Runner _runner;

        private static void EnsureRunner()
        {
            if (_runner != null) return;
            var go = new GameObject("[PlayStore]") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        /// <summary>Sıradaki geri çağrıları Unity iş parçacığında uygular; indirme sürerken durumu yoklar; oyuna dönünce yeniden sorar.</summary>
        private class Runner : MonoBehaviour
        {
            private void Update()
            {
                while (true)
                {
                    Action a;
                    lock (Pending)
                    {
                        if (Pending.Count == 0) break;
                        a = Pending.Dequeue();
                    }
                    try { a(); }
                    catch (Exception e) { Debug.LogWarning("[PLAY] callback: " + e.Message); }
                }
#if UNITY_EDITOR
                if (State == UpdateState.Downloading && _fakeDownloadAt > 0f && Time.realtimeSinceStartup >= _fakeDownloadAt)
                {
                    _fakeDownloadAt = -1f;
                    Log("update downloaded (editor)");
                    Set(UpdateState.Downloaded);
                }
#else
                if (State == UpdateState.Downloading && _nextPoll > 0f && Time.realtimeSinceStartup >= _nextPoll) Poll();
#endif
            }

            private void OnApplicationPause(bool paused)
            {
                // oyuna dönünce: indirme bitmiş olabilir ya da yeni sürüm çıkmış olabilir
                if (!paused && State != UpdateState.Unknown && State != UpdateState.Checking && State != UpdateState.Starting) CheckUpdate();
            }

            private void OnDestroy()
            {
                if (_runner == this) _runner = null;
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject Activity()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        private static AndroidJavaObject Manager()
        {
            if (_manager != null) return _manager;
            using (var f = new AndroidJavaClass("com.google.android.play.core.appupdate.AppUpdateManagerFactory"))
            using (var activity = Activity())
                _manager = f.CallStatic<AndroidJavaObject>("create", activity);
            return _manager;
        }

        private static string ErrorOf(AndroidJavaObject task)
        {
            try
            {
                using (var e = task.Call<AndroidJavaObject>("getException"))
                    return e != null ? e.Call<string>("toString") : "unknown";
            }
            catch (Exception ex) { return ex.Message; }
        }

        /// <summary>com.google.android.gms.tasks.OnCompleteListener (Android ana iş parçacığında çağrılır).</summary>
        private class TaskListener : AndroidJavaProxy
        {
            private readonly Action<AndroidJavaObject> _done;

            public TaskListener(Action<AndroidJavaObject> done) : base("com.google.android.gms.tasks.OnCompleteListener")
            {
                _done = done;
            }

            // Java: void onComplete(Task task)
            public void onComplete(AndroidJavaObject task)
            {
                try { _done(task); }
                catch (Exception e)
                {
                    string msg = e.Message;
                    Post(() => Fail("callback: " + msg));
                }
            }
        }
#endif
    }
}
