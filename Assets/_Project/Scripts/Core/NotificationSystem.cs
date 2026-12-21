using System;
using System.Collections;
using System.Collections.Generic;
using DiceSiege.Data;
using DiceSiege.Economy;
using DiceSiege.Run;
using UnityEngine;
#if DS_MOBILE_NOTIFICATIONS
using Unity.Notifications.Android;
#endif

namespace DiceSiege.Core
{
    /// <summary>
    /// 60 (Design Session #60): yerel bildirimler (Unity Mobile Notifications 2.4.3; sunucu yok, veri göndermez).
    /// <para><b>Ne zaman:</b> uygulama açılınca / öne gelince planlı ve görünen bildirimler silinir; arka plana geçince (oyuncu açtıysa
    /// ve Android izni varsa) en çok 3 bildirim planlanır: yarın, 3. ve 7. gün, yerel 19:00 (yaklaşık; tam zamanlı alarm izni yok).
    /// O gün oynayan bildirim almaz, günde en çok 1, 7. günden sonra durur (K2, K3).</para>
    /// <para><b>Metin:</b> 1. gün kristal açık katmanda bir yükseltmeye yetiyorsa Market, değilse (Günlük açıksa) Günlük; 3. / 7. gün
    /// sıradaki hedef (seviye, boss; kampanya bittiyse Tehlike / Sonsuz). "Süre doluyor" / seri baskısı yok (K1). Dil o anki oyun dili.</para>
    /// <para><b>İzin:</b> Android 13+ için önce kendi penceremiz (NotifyScreen), EVET'te Android'in penceresi; 1. an Günlük penceresi bir
    /// ödül alınıp kapanınca, 2. an Üs Ayı boss'undan sonra ana ekranda; en çok 2 kez (K4). Ayarlar'da AÇIK / KAPALI.</para>
    /// <para>Tercihler cihazda (PlayerPrefs), ilerleme kaydına girmez. Kapatma: <see cref="notificationsEnabled"/> (veri) ve uzaktan ayar
    /// (<see cref="RemoteConfig.Notifications"/>). Editörde bildirim çıkmaz: planlananlar günlüğe yazılır (test).</para>
    /// </summary>
    public class NotificationSystem : MonoBehaviour
    {
        [SerializeField] private RunController run;
        [SerializeField] private MetaSystem meta;
        [SerializeField] private FtueSystem ftue;
        [SerializeField] private GoalSystem goals;
        [Tooltip("Kapatma anahtarı: kapalıysa hiç bildirim planlanmaz, izin sorulmaz, Ayarlar'da satır gizlenir.")]
        [SerializeField] private bool notificationsEnabled = true;
        [Tooltip("Yerel saat (0–23).")]
        [SerializeField] private int hour = 19;
        [Tooltip("Son oynanan günden sonra kaçıncı günler (en çok 3; ilki Günlük / Market, gerisi geri dönüş).")]
        [SerializeField] private int[] days = { 1, 3, 7 };
        [SerializeField] private bool logNotifications = true;

        public const string ChannelId = "daily_rewards";
        public const string SmallIcon = "icon_small";   // durum çubuğu: oyun ikonundaki kalkanın beyaz şekli (Android yalnız şekli kullanır)
        public const string LargeIcon = "icon_large";   // bildirimin içinde: oyunun renkli ikonu
        private const int IdBase = 600;
        private const string PrefOn = "ds_notify_on";          // -1 / yok: izne göre; 0: oyuncu kapattı; 1: oyuncu açtı
        private const string PrefAsked = "ds_notify_asked";    // kendi penceremiz kaç kez gösterildi (en çok 2)
        private const string PrefMoments = "ds_notify_moments"; // 1: Günlük anı, 2: boss anı kullanıldı

        /// <summary>Editörde test kaydı kullanılırken anahtarlar "test_" önekiyle ayrılır (PrivacyPrefs gibi).</summary>
        private static string Key(string k)
        {
#if UNITY_EDITOR
            if (SaveSystem.ActiveFile != SaveSystem.DefaultFile) return "test_" + k;
#endif
            return k;
        }
        public const int MaxAsks = 2;

        /// <summary>İzin durumu (paketin PermissionStatus'u; editörde <see cref="EditorPermission"/>).</summary>
        public enum Permission { NotRequested, Allowed, Denied, DeniedDontAskAgain, Pending, Blocked }

        /// <summary>Bildirim türü (bildirime dokununca analiz olayına gider).</summary>
        public enum Kind { Daily, Market, Comeback }

        /// <summary>İzin penceresinin anı.</summary>
        public enum Moment { None, Daily, Boss }

        public struct Planned
        {
            public int Id;
            public Kind Kind;
            public DateTime Time;
            public string Title, Text;
            public override string ToString() => "#" + Id + " " + Kind + " " + Time.ToString("dd.MM HH:mm") + " \"" + Title + "\" / \"" + Text + "\"";
        }

        public static NotificationSystem Main { get; private set; }

        /// <summary>Test (editör): Android'in izin durumu.</summary>
        public static Permission EditorPermission = Permission.NotRequested;
        /// <summary>Test (editör): Android penceresinde oyuncunun cevabı.</summary>
        public static bool EditorAnswer = true;
        /// <summary>Test (editör): son planlananlar.</summary>
        public readonly List<Planned> LastScheduled = new List<Planned>(3);
        /// <summary>Test: kaç kez temizlendi.</summary>
        public int ClearCount { get; private set; }

        /// <summary>Tercih / izin değişti (Ayarlar yenilenir).</summary>
        public event Action Changed;

        private bool _dailyPending;
        private bool _requesting;
#if DS_MOBILE_NOTIFICATIONS
        private static int _handledIntent = -1;
#endif

        // ------------------------------------------------------------------ yaşam döngüsü

        private void OnEnable() => Main = this;

        private void OnDisable()
        {
            if (Main == this) Main = null;
        }

        private void Start()
        {
            if (!Active) return;
            RegisterChannel();
            HandleForeground();
        }

        // editörde play modunu duraklatmak da bu olayı çağırır: bildirim yalnız cihazda (test HandleBackground / Foreground çağırır)
        private void OnApplicationPause(bool paused)
        {
            if (Application.isEditor) return;
            if (paused) HandleBackground();
            else HandleForeground();
        }

        private void OnApplicationQuit()
        {
            if (!Application.isEditor) HandleBackground();
        }

        /// <summary>Uygulama öne geldi: bekleyen / görünen bildirimler silinir; bir bildirimle açıldıysa analiz olayı.</summary>
        public void HandleForeground()
        {
            ClearAll();
            CheckOpenedFromNotification();
            Changed?.Invoke();   // oyuncu telefonun ayarlarından izni değiştirmiş olabilir
        }

        /// <summary>Uygulama arka plana geçti: bildirimler planlanır (açık ve izinliyse).</summary>
        public void HandleBackground()
        {
            ClearAll();
            LastScheduled.Clear();
            if (!WillNotify || run == null || !run.IsLoaded) return;
            RegisterChannel();   // kanal adı o anki dilde
            foreach (var p in Plan(DateTime.Now))
            {
                Send(p);
                LastScheduled.Add(p);
            }
        }

        // ------------------------------------------------------------------ tercih ve izin

        /// <summary>Bildirimler bu sürümde açık mı (veri + uzaktan ayar). 73 (T2): iOS 1. sürümde kapalı → soru ve Ayarlar'daki
        /// düğme görünmez, bildirim planlanmaz (Android aynen).</summary>
        public bool Active => false;   // VR: telefon bildirimi yok (Mobile Notifications paketi kaldırıldı)

        /// <summary>Oyuncunun tercihi: -1 karar yok (izne göre), 0 kapalı, 1 açık.</summary>
        public static int Pref
        {
            get => PlayerPrefs.GetInt(Key(PrefOn), -1);
            set { PlayerPrefs.SetInt(Key(PrefOn), value); PlayerPrefs.Save(); }
        }

        public static int Asked => PlayerPrefs.GetInt(Key(PrefAsked), 0);

        private static int Moments => PlayerPrefs.GetInt(Key(PrefMoments), 0);

        /// <summary>Android'in izni (Android 12 ve altında paket "Allowed" döner).</summary>
        public Permission CurrentPermission
        {
            get
            {
#if DS_MOBILE_NOTIFICATIONS
                try
                {
                    switch (AndroidNotificationCenter.UserPermissionToPost)
                    {
                        case PermissionStatus.Allowed: return Permission.Allowed;
                        case PermissionStatus.Denied: return Permission.Denied;
                        case PermissionStatus.DeniedDontAskAgain: return Permission.DeniedDontAskAgain;
                        case PermissionStatus.RequestPending: return Permission.Pending;
                        case PermissionStatus.NotificationsBlockedForApp: return Permission.Blocked;
                        default: return Permission.NotRequested;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[NOTIFY] permission check failed: " + e.Message);
                    return Permission.Blocked;
                }
#else
                return EditorPermission;
#endif
            }
        }

        /// <summary>Bildirim gidecek mi (açık, oyuncu kapatmamış, izin var).</summary>
        public bool WillNotify => Active && Pref != 0 && CurrentPermission == Permission.Allowed;

        /// <summary>Android penceresi bir daha gösterilemez (kalıcı ret ya da uygulamanın bildirimleri kapalı): telefonun ayarı açılır.</summary>
        public bool NeedsSystemSettings
        {
            get
            {
                var s = CurrentPermission;
                return s == Permission.DeniedDontAskAgain || s == Permission.Blocked;
            }
        }

        /// <summary>Kendi izin penceremiz gösterilebilir mi (an dışındaki şartlar).</summary>
        public bool CanAsk
        {
            get
            {
                if (!Active || Pref == 0 || Asked >= MaxAsks || _requesting) return false;
                var s = CurrentPermission;
                return s == Permission.NotRequested || s == Permission.Denied;
            }
        }

        /// <summary>DailyScreen: pencere kapandı; bu açılışta bir ödül alındıysa Günlük anı bekler.</summary>
        public void OnDailyClosed(bool claimed)
        {
            if (claimed && (Moments & 1) == 0) _dailyPending = true;
        }

        /// <summary>Şu an sorulacak an (NotifyScreen ana ekran sakinken çağırır); yoksa None.</summary>
        public Moment PendingMoment
        {
            get
            {
                if (!CanAsk) return Moment.None;
                if (_dailyPending && (Moments & 1) == 0) return Moment.Daily;
                if ((Moments & 2) == 0 && HomeBossCleared) return Moment.Boss;
                return Moment.None;
            }
        }

        private bool HomeBossCleared
        {
            get
            {
                var c = run != null ? run.Campaign : null;
                var pl = c != null && c.planets != null && c.planets.Length > 0 ? c.planets[0] : null;
                return pl != null && pl.BossLevel != null && run.Progress != null && Progression.IsCleared(run.Progress, pl.BossLevel);
            }
        }

        /// <summary>Kendi penceremiz gösterildi (an kullanıldı, sayaç artar).</summary>
        public void MarkAsked(Moment m)
        {
            PlayerPrefs.SetInt(Key(PrefAsked), Asked + 1);
            PlayerPrefs.SetInt(Key(PrefMoments), Moments | (m == Moment.Daily ? 1 : m == Moment.Boss ? 2 : 0));
            PlayerPrefs.Save();
            if (m == Moment.Daily) _dailyPending = false;
            if (logNotifications) Debug.Log("[NOTIFY] prompt shown (" + m + "), asked " + Asked + "/" + MaxAsks);
        }

        /// <summary>Kendi penceremizde ŞİMDİ DEĞİL.</summary>
        public void Decline(Moment m)
        {
            Analytics.Event("notification_permission", "result", "not_now", "moment", MomentName(m));
            if (logNotifications) Debug.Log("[NOTIFY] not now (" + m + ")");
        }

        /// <summary>EVET ya da Ayarlar'da AÇIK: oyuncu açtı; izin yoksa Android'in penceresi (kalıcı retse telefonun bildirim ayarı).</summary>
        public void TurnOn(Moment m, Action<bool> done = null)
        {
            Pref = 1;
            var s = CurrentPermission;
            if (s == Permission.Allowed)
            {
                Finish(m, true, done);
                return;
            }
            if (s == Permission.DeniedDontAskAgain || s == Permission.Blocked)
            {
                OpenSystemSettings();
                Changed?.Invoke();
                done?.Invoke(false);
                return;
            }
            if (_requesting) return;
            StartCoroutine(Request(m, done));
        }

        /// <summary>Ayarlar'da KAPALI.</summary>
        public void TurnOff()
        {
            Pref = 0;
            ClearAll();
            Analytics.Event("notification_permission", "result", "off", "moment", "settings");
            if (logNotifications) Debug.Log("[NOTIFY] turned off by player");
            Changed?.Invoke();
        }

        private IEnumerator Request(Moment m, Action<bool> done)
        {
            _requesting = true;
#if DS_MOBILE_NOTIFICATIONS
            var req = new PermissionRequest();
            while (req.Status == PermissionStatus.RequestPending) yield return null;
            bool ok = req.Status == PermissionStatus.Allowed;
#else
            yield return null;
            EditorPermission = EditorAnswer ? Permission.Allowed : Permission.Denied;
            bool ok = EditorAnswer;
#endif
            _requesting = false;
            Finish(m, ok, done);
        }

        private void Finish(Moment m, bool allowed, Action<bool> done)
        {
            Analytics.Event("notification_permission", "result", allowed ? "allowed" : "denied", "moment", MomentName(m));
            if (logNotifications) Debug.Log("[NOTIFY] permission " + (allowed ? "allowed" : "denied") + " (" + m + ")");
            Changed?.Invoke();
            done?.Invoke(allowed);
        }

        private static string MomentName(Moment m) => m == Moment.Daily ? "daily" : m == Moment.Boss ? "boss" : "settings";

        /// <summary>Telefonun bu uygulama için bildirim ayarı.</summary>
        public void OpenSystemSettings()
        {
            if (logNotifications) Debug.Log("[NOTIFY] open system notification settings");
#if DS_MOBILE_NOTIFICATIONS
            try { AndroidNotificationCenter.OpenNotificationSettings(); }
            catch (Exception e) { Debug.LogWarning("[NOTIFY] open settings failed: " + e.Message); }
#endif
        }

        /// <summary>Test: cihaz tercihlerini sıfırlar.</summary>
        public static void ResetForTest()
        {
            PlayerPrefs.DeleteKey(Key(PrefOn));
            PlayerPrefs.DeleteKey(Key(PrefAsked));
            PlayerPrefs.DeleteKey(Key(PrefMoments));
            PlayerPrefs.Save();
            EditorPermission = Permission.NotRequested;
            EditorAnswer = true;
            if (Main != null) Main._dailyPending = false;
        }

        // ------------------------------------------------------------------ plan

        /// <summary>Şu an arka plana geçilse planlanacak bildirimler (test de çağırır).</summary>
        public List<Planned> Plan(DateTime now)
        {
            var list = new List<Planned>(3);
            if (days == null || run == null || run.Progress == null) return list;
            int h = Mathf.Clamp(hour, 0, 23);
            int n = Mathf.Min(3, days.Length);
            for (int i = 0; i < n; i++)
            {
                int d = Mathf.Max(1, days[i]);
                var p = new Planned { Id = IdBase + d, Time = now.Date.AddDays(d).AddHours(h) };
                if (i == 0 && MarketReady())
                {
                    p.Kind = Kind.Market;
                    p.Title = Loc.T("New upgrade available");
                    p.Text = Loc.T("You have enough crystals for an upgrade. Power up your dice!");
                }
                else if (i == 0 && DailyOpen)
                {
                    p.Kind = Kind.Daily;
                    p.Title = Loc.T("Daily rewards are ready");
                    p.Text = Loc.T(ChallengeOpen ? "Calendar reward, Daily Chest and Daily Challenge are waiting."
                                                 : "Calendar reward and Daily Chest are waiting.");
                }
                else
                {
                    p.Kind = Kind.Comeback;
                    p.Title = Loc.T(i < 2 ? "Your dice are ready" : "Back to the siege?");
                    p.Text = TargetText();
                }
                list.Add(p);
            }
            return list;
        }

        private bool DailyOpen => ftue == null || ftue.DailyUnlocked;

        private bool ChallengeOpen => goals != null && goals.ChallengeUnlocked;

        /// <summary>Kristal açık katmanda en az bir yükseltmeye yetiyor mu.</summary>
        public bool MarketReady()
        {
            if (meta == null) return false;
            int dice = meta.DiceCount;
            foreach (var node in meta.Nodes)
            {
                if (node == null) continue;
                if (node.perDie)
                {
                    for (int die = 0; die < dice; die++)
                        if (meta.Check(node, die) == MetaBlock.None) return true;
                }
                else if (meta.Check(node) == MetaBlock.None) return true;
            }
            return false;
        }

        /// <summary>Geri dönüş metni: sıradaki seviye ya da boss; kampanya bittiyse Sonsuz. 75 (4.3): sonuna sıradaki ödül.</summary>
        public string TargetText()
        {
            var c = run != null ? run.Campaign : null;
            var d = run != null ? run.Progress : null;
            var r = c != null ? Progression.NextLevel(c, d) : LevelRef.None;
            var level = r.IsValid ? c.Level(r) : null;
            if (level == null || Progression.IsCleared(d, level))
                return Loc.T("Your Endless record is waiting.");   // 75 (2.0)
            var pl = c.Planet(r.planet);
            string text = level.IsBoss && pl != null ? Loc.F("The boss still stands: {0}", Loc.T(pl.displayName))
                                                     : Loc.F("Level {0} is waiting for you.", c.Number(r));
            // 75 (4.3): sıradaki ödül (4.1'deki "SIRADAKİ" ile aynı; uzak ayar `nextGoal` kapatır)
            if (RemoteConfig.ShowNextGoal(true))
            {
                var g = NextGoal.For(c, d, ftue);
                if (g.Valid)
                {
                    text = text.TrimEnd();
                    if (text.Length > 0 && ".!?".IndexOf(text[text.Length - 1]) < 0) text += ".";   // "Boss hâlâ ayakta: Üs Ayı" noktasız
                    text += " " + Loc.F("Next reward: {0}", g.Reward.Replace("  +  ", " + "));
                }
            }
            return text;
        }

        // ------------------------------------------------------------------ Android

        private void RegisterChannel()
        {
#if DS_MOBILE_NOTIFICATIONS
            try
            {
                AndroidNotificationCenter.Initialize();
                var ch = new AndroidNotificationChannel(ChannelId, Loc.T("Daily rewards"), Loc.T("Daily rewards and your next goal, at most once a day."), Importance.Default);
                AndroidNotificationCenter.RegisterNotificationChannel(ch);
            }
            catch (Exception e) { Debug.LogWarning("[NOTIFY] channel failed: " + e.Message); }
#endif
        }

        private void Send(Planned p)
        {
            if (logNotifications) Debug.Log("[NOTIFY] schedule " + p);
#if DS_MOBILE_NOTIFICATIONS
            try
            {
                var n = new AndroidNotification(p.Title, p.Text, p.Time)
                {
                    SmallIcon = SmallIcon,
                    LargeIcon = LargeIcon,
                    IntentData = p.Kind.ToString().ToLowerInvariant(),
                    ShouldAutoCancel = true
                };
                AndroidNotificationCenter.SendNotificationWithExplicitID(n, ChannelId, p.Id);
            }
            catch (Exception e) { Debug.LogWarning("[NOTIFY] schedule failed: " + e.Message); }
#endif
        }

        private void ClearAll()
        {
            ClearCount++;
#if DS_MOBILE_NOTIFICATIONS
            try { AndroidNotificationCenter.CancelAllNotifications(); }
            catch (Exception e) { Debug.LogWarning("[NOTIFY] cancel failed: " + e.Message); }
#endif
        }

        private void CheckOpenedFromNotification()
        {
#if DS_MOBILE_NOTIFICATIONS
            try
            {
                var intent = AndroidNotificationCenter.GetLastNotificationIntent();
                if (intent == null || intent.Id == _handledIntent) return;
                _handledIntent = intent.Id;
                string kind = intent.Notification.IntentData;
                Analytics.Event("notification_open", "kind", string.IsNullOrEmpty(kind) ? "unknown" : kind, "id", intent.Id);
                if (logNotifications) Debug.Log("[NOTIFY] opened from notification #" + intent.Id + " (" + kind + ")");
            }
            catch (Exception e) { Debug.LogWarning("[NOTIFY] intent check failed: " + e.Message); }
#endif
        }
    }
}
