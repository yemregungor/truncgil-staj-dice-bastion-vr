using System;
using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Economy
{
    /// <summary>
    /// 28 (Design Session #28, K10): günlük döngü. Gün = cihazın yerel tarihi (01.01.2020'den beri gün); kayıtta görülen en ileri
    /// gün tutulur, saat geri alınırsa yeni ödül o güne kadar açılmaz (asıl hile koruması sonra).
    /// <para><b>Giriş takvimi:</b> günde bir kez sıradaki gün alınır; kaçırılan gün sıfırlamaz; 7'den sonra başa döner.</para>
    /// <para><b>Görevler:</b> her gün şablon havuzundan 3 farklı (gün numarasıyla tohumlu); ilerleme RunController.LevelEnded ve
    /// Market alımıyla; ödül dokunarak alınır; üçü bitince Flux bonusu.</para>
    /// <para><b>Günlük Sandık:</b> günde bir (reklam Adım 7'de; o gelene kadar düğme): kristal + Flux + tadım yüzü (henüz açılmamış
    /// bir yüz; o günün sıradaki ilk koşusunda en çok Blank'i olan zarın bir Blank'ine Sv1 gelir, DieThrower.SetTasterFace).</para>
    /// Kayıt: ProgressData.daily. Ekran: DailyScreen; ana ekranda DAILY düğmesi ve rozet (<see cref="Claimable"/>).
    /// <para>61 (Design Session #61): görevlerin şartı (<see cref="DailyTaskGate"/>: Market dolunca Market görevi çıkmaz) ve 5 yeni
    /// görev (Tehlike, boss, yüz tetikleme, kalıcı yüz, kristal); günde 1 ücretsiz değiştirme (<see cref="Reroll"/>); haftalık sandık
    /// (alınan her görev +1; 3 / 6 / 9 basamak; hafta pazartesi başlar; alınmamış basamak hafta değişince kendiliğinden verilir);
    /// denenecek yüz kalmadıysa sandıkta tadım yerine kristal.</para>
    /// </summary>
    public class DailySystem : MonoBehaviour
    {
        [SerializeField] private DailyConfig config;
        [SerializeField] private RunController run;
        [SerializeField] private MetaSystem meta;
        [SerializeField] private HangarSystem hangar;
        [SerializeField] private DieThrower thrower;
        [Tooltip("61: \"Yüzleri tetikle\" görevi için (yankı ve Blank sayılmaz).")]
        [SerializeField] private FaceResolver resolver;
        [SerializeField] private bool logDaily = true;

        private static readonly DateTime Epoch = new DateTime(2020, 1, 1);

        /// <summary>Test: saate eklenen gün (editör testleri; oyunda 0).</summary>
        public static int DebugDayOffset;

        /// <summary>Takvim, görev, sandık ya da gün değişti.</summary>
        public event Action Changed;

        public DailyConfig Config => config;

        private DailyProgress D
        {
            get
            {
                if (run == null || run.Progress == null) return null;
                if (run.Progress.daily == null) run.Progress.daily = new DailyProgress();
                return run.Progress.daily;
            }
        }

        /// <summary>Saatin günü.</summary>
        public static int ClockDay => (int)Math.Floor((DateTime.Now.Date - Epoch).TotalDays) + DebugDayOffset;

        /// <summary>Bugün (saat geri alındıysa görülen en ileri gün).</summary>
        public int Today => Math.Max(ClockDay, D != null ? D.lastSeenDay : 0);

        /// <summary>Yeni güne kalan süre.</summary>
        public static TimeSpan UntilNextDay => DateTime.Now.Date.AddDays(1) - DateTime.Now;

        private void OnEnable()
        {
            if (run != null)
            {
                run.LevelEnded += OnLevelEnded;
                run.RunStarting += OnRunStarting;
            }
            if (meta != null) meta.Bought += OnBought;
            if (resolver != null) resolver.FaceTriggered += OnFaceTriggered;
        }

        private void OnDisable()
        {
            if (run != null)
            {
                run.LevelEnded -= OnLevelEnded;
                run.RunStarting -= OnRunStarting;
            }
            if (meta != null) meta.Bought -= OnBought;
            if (resolver != null) resolver.FaceTriggered -= OnFaceTriggered;
        }

        private void Start() => Refresh();

        private void OnApplicationFocus(bool focus)
        {
            if (focus) Refresh();
        }

        /// <summary>Gün ilerlediyse görevleri yeniler (ana ekran, Daily ekranı, odak). Bir şey değiştiyse true.</summary>
        public bool Refresh()
        {
            // ilerleme okunmadan dokunma: OnApplicationFocus, RunController.Awake'ten önce gelebilir (Adım 4 testi)
            if (run == null || !run.IsLoaded) return false;
            var d = D;
            if (d == null || config == null) return false;
            bool changed = false;
            int clock = ClockDay;
            if (clock > d.lastSeenDay)
            {
                d.lastSeenDay = clock;
                changed = true;
            }
            if (d.tasksDay != d.lastSeenDay)
            {
                RollTasks(d, d.lastSeenDay);
                changed = true;
            }
            if (RollWeek(d)) changed = true;   // 61
            if (DropIneligible(d)) changed = true;   // 75 (2.0)
            if (!changed) return false;
            run.SaveNow();
            Changed?.Invoke();
            return true;
        }

        /// <summary>75 (2.0): bugünkü listede artık çıkamayan ya da varlıktan silinmiş görev (Hazard görevi) varsa yerine uygun,
        /// listede olmayan bir görev gelir (öteki görevlerin ilerlemesi kalır). Değiştiyse true.</summary>
        private bool DropIneligible(DailyProgress d)
        {
            if (d.tasks == null || config == null || config.tasks == null) return false;
            bool changed = false;
            for (int i = 0; i < d.tasks.Count; i++)
            {
                var st = d.tasks[i];
                if (st == null || st.claimed) continue;
                var tpl = config.Task(st.id);
                if (tpl != null && Eligible(tpl)) continue;   // 75 (2.1): şablonu silinmiş görev de değişir
                DailyTaskTemplate pick = null;
                foreach (var t in config.tasks)
                {
                    if (t == null || string.IsNullOrEmpty(t.id) || config.Task(t.id) != t || !Eligible(t)) continue;
                    bool used = false;
                    foreach (var o in d.tasks) if (o != null && o.id == t.id) { used = true; break; }
                    if (!used) { pick = t; break; }
                }
                if (pick == null) continue;
                if (logDaily) Debug.Log("[DAILY] task " + st.id + " no longer available -> " + pick.id);
                d.tasks[i] = new DailyTaskState { id = pick.id };
                changed = true;
            }
            return changed;
        }

        private void RollTasks(DailyProgress d, int day)
        {
            d.tasksDay = day;
            d.tasks.Clear();
            d.bonusClaimed = false;
            var pool = new List<DailyTaskTemplate>(16);
            if (config.tasks != null)
                foreach (var t in config.tasks)
                    if (t != null && !string.IsNullOrEmpty(t.id) && config.Task(t.id) == t && Eligible(t)) pool.Add(t);   // 61: şartlar
            var rng = new System.Random(day * 7919 + 17);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var x = pool[i];
                pool[i] = pool[j];
                pool[j] = x;
            }
            int n = Mathf.Min(Mathf.Max(1, config.tasksPerDay), pool.Count);
            for (int i = 0; i < n; i++) d.tasks.Add(new DailyTaskState { id = pool[i].id });
            if (logDaily) Debug.Log("[DAILY] day " + day + " tasks: " + string.Join(", ", d.tasks.ConvertAll(t => t.id).ToArray()));
        }

        // ------------------------------------------------------------------ takvim

        private int CalendarLength => config != null && config.calendar != null ? config.calendar.Length : 0;

        public bool CanClaimCalendar => D != null && CalendarLength > 0 && Today > D.calendarDay;

        /// <summary>Takvimde bugünün karesi (alınabilirse sıradaki, alındıysa bugün alınan).</summary>
        public int CalendarToday
        {
            get
            {
                if (D == null || CalendarLength == 0) return 0;
                int c = D.calendarClaims;
                return CanClaimCalendar ? c % CalendarLength : Mathf.Max(0, c - 1) % CalendarLength;
            }
        }

        /// <summary>Gösterilen döngüde alınmış kare sayısı (7. gün alındığı gün 7 görünür, ertesi gün döngü başa döner).</summary>
        public int CalendarClaimedInCycle
        {
            get
            {
                if (D == null || CalendarLength == 0) return 0;
                int c = D.calendarClaims;
                return CanClaimCalendar ? c % CalendarLength : (c > 0 ? (c - 1) % CalendarLength + 1 : 0);
            }
        }

        public DailyReward CalendarReward(int i) => i >= 0 && i < CalendarLength ? config.calendar[i] : null;

        public bool ClaimCalendar()
        {
            if (!CanClaimCalendar) return false;
            int i = CalendarToday;
            var r = config.calendar[i] ?? new DailyReward();
            var d = D;
            d.calendarClaims++;
            d.calendarDay = Today;
            Grant(r.crystals, r.flux, "calendar day " + (i + 1));
            Analytics.Event("daily_claim", "kind", "calendar", "day", i + 1);   // 55
            return true;
        }

        // ------------------------------------------------------------------ görevler

        public IReadOnlyList<DailyTaskState> Tasks => D != null ? D.tasks : (IReadOnlyList<DailyTaskState>)Array.Empty<DailyTaskState>();

        public DailyTaskTemplate Template(DailyTaskState t) => t != null && config != null ? config.Task(t.id) : null;

        public bool IsComplete(DailyTaskState t)
        {
            var tpl = Template(t);
            return tpl != null && t.progress >= tpl.target;
        }

        public bool ClaimTask(int i)
        {
            var d = D;
            if (d == null || i < 0 || i >= d.tasks.Count) return false;
            var t = d.tasks[i];
            var tpl = Template(t);
            if (tpl == null || t.claimed || t.progress < tpl.target) return false;
            t.claimed = true;
            AddWeek(d, 1);   // 61: haftalık sandık (Grant kaydeder)
            Grant(tpl.crystals, 0, "task " + tpl.id);
            Analytics.Event("daily_claim", "kind", "task", "task", tpl.id);   // 55
            return true;
        }

        public bool AllTasksComplete
        {
            get
            {
                var d = D;
                if (d == null || d.tasks.Count == 0) return false;
                foreach (var t in d.tasks) if (!IsComplete(t)) return false;
                return true;
            }
        }

        public bool CanClaimBonus => D != null && config != null && config.allTasksFlux > 0 && !D.bonusClaimed && AllTasksComplete;

        public bool ClaimBonus()
        {
            if (!CanClaimBonus) return false;
            D.bonusClaimed = true;
            Grant(0, config.allTasksFlux, "all tasks");
            Analytics.Event("daily_claim", "kind", "all_tasks");   // 55
            return true;
        }

        private void OnLevelEnded(RunResult r)
        {
            if (r.Endless) { _runFaces = 0; return; }   // 49 (K4): sonsuz yalnız rekor, günlük görevlere sayılmaz
            Refresh();
            bool changed = false;
            foreach (var t in Tasks)
            {
                var tpl = Template(t);
                if (tpl == null || t.claimed || t.progress >= tpl.target) continue;
                int add = 0;
                switch (tpl.kind)
                {
                    case DailyTaskKind.PlayLevels: add = 1; break;
                    case DailyTaskKind.WinLevels: add = r.Victory ? 1 : 0; break;
                    case DailyTaskKind.KillEnemies: add = r.Kills; break;
                    case DailyTaskKind.EarnStars: add = r.Victory ? r.Stars : 0; break;
                    case DailyTaskKind.ThreeStarWin: add = r.Victory && r.Stars >= 3 ? 1 : 0; break;
                    case DailyTaskKind.ClearWaves: add = r.Victory ? r.TotalWaves : Mathf.Max(0, r.Wave - 1); break;
                    // 61
                    case DailyTaskKind.BossWins: add = r.Victory && r.Level != null && r.Level.IsBoss ? 1 : 0; break;
                    case DailyTaskKind.TriggerFaces: add = _runFaces; break;
                    case DailyTaskKind.PermanentFaceWins: add = r.Victory && HasEquippedFace ? 1 : 0; break;
                    case DailyTaskKind.EarnCrystals: add = Mathf.Max(0, r.Crystals.Total); break;
                }
                if (Add(t, tpl, add)) changed = true;
            }
            _runFaces = 0;
            if (changed) Commit();
        }

        private void OnBought(MetaNodeConfig node, int die)
        {
            Refresh();
            bool changed = false;
            foreach (var t in Tasks)
            {
                var tpl = Template(t);
                if (tpl != null && tpl.kind == DailyTaskKind.BuyUpgrades && !t.claimed && Add(t, tpl, 1)) changed = true;
            }
            if (changed) Commit();
        }

        private bool Add(DailyTaskState t, DailyTaskTemplate tpl, int add)
        {
            if (add <= 0) return false;
            int before = t.progress;
            t.progress = Mathf.Min(tpl.target, t.progress + add);
            if (logDaily && before < tpl.target && t.progress >= tpl.target) Debug.Log("[DAILY] task done: " + tpl.Text);
            return t.progress != before;
        }

        private void Commit()
        {
            run.SaveNow();
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ Günlük Sandık

        public bool CanOpenChest => D != null && config != null && D.chestDay != Today;

        public bool OpenChest()
        {
            if (!CanOpenChest) return false;
            var d = D;
            d.chestDay = Today;
            var face = config.chestTaster ? PickTaster(Today) : null;
            d.taster = face != null ? face.id : "";
            d.tasterDay = Today;
            d.tasterUsed = false;
            var r = config.chest ?? new DailyReward();
            int extra = config.chestTaster && face == null ? config.tasterFallbackCrystals : 0;   // 61: denenecek yüz kalmadı
            Grant(r.crystals + extra, r.flux, "daily chest" + (face != null ? ", taster " + face.displayName : extra > 0 ? ", no taster +" + extra : ""));
            Analytics.Event("daily_claim", "kind", "chest");   // 55
            return true;
        }

        /// <summary>Bugünün tadım yüzü (sandık bugün açıldıysa; kullanıldıysa da); yoksa null.</summary>
        public FaceConfig TasterToday => D != null && D.tasterDay == Today ? Find(D.taster) : null;

        /// <summary>Sıradaki koşuya gelecek tadım yüzü (bugün açıldı, henüz kullanılmadı).</summary>
        public FaceConfig PendingTaster => D != null && D.tasterDay == Today && !D.tasterUsed ? Find(D.taster) : null;

        public bool TasterUsed => D != null && D.tasterUsed;

        private FaceConfig PickTaster(int day)
        {
            if (hangar == null) return null;
            var all = hangar.Catalog;
            var pick = new List<FaceConfig>(all.Count);
            foreach (var f in all) if (!hangar.IsUnlocked(f)) pick.Add(f);
            if (pick.Count == 0) foreach (var f in all) if (!hangar.IsOwned(f)) pick.Add(f);
            if (pick.Count == 0) return null;   // 61: hepsi açık ve alınmış → tadım yok, sandıkta kristal (eskiden sahip olunan bir yüz)
            return pick[new System.Random(day * 31 + 7).Next(pick.Count)];
        }

        private FaceConfig Find(string id)
        {
            if (hangar == null || string.IsNullOrEmpty(id)) return null;
            foreach (var f in hangar.Catalog) if (f.id == id) return f;
            return null;
        }

        private void OnRunStarting()
        {
            _runFaces = 0;   // 61
            Refresh();
            var f = PendingTaster;
            if (thrower != null) thrower.SetTasterFace(f);
            if (f == null) return;
            D.tasterUsed = true;
            if (logDaily) Debug.Log("[DAILY] taster " + f.displayName + " on this run");
            Commit();
        }

        // ------------------------------------------------------------------ Market'te reklamla Flux (46, Adım 5)

        private int AdFluxPerDay => run != null && run.Economy != null ? Mathf.Max(0, RemoteConfig.AdFluxPerDay(run.Economy.adFluxPerDay)) : 0;   // 55: uzaktan ayar

        /// <summary>Bir reklamın Flux'u (EconomyConfig.adFlux).</summary>
        public int FluxAdAmount => run != null && run.Economy != null ? Mathf.Max(0, RemoteConfig.AdFlux(run.Economy.adFlux)) : 0;   // 55: uzaktan ayar

        /// <summary>Günlük hak (EconomyConfig.adFluxPerDay).</summary>
        public int FluxAdsPerDay => AdFluxPerDay;

        /// <summary>Bugün kalan reklamla Flux hakkı.</summary>
        public int FluxAdsLeft => D == null ? 0 : Math.Max(0, AdFluxPerDay - (D.fluxAdDay == Today ? D.fluxAds : 0));

        /// <summary>Reklam izlendi (ödül geldi): Flux'u verir, günün sayacını artırır, kaydeder. Hak yoksa false.</summary>
        public bool GrantFluxAd()
        {
            if (D == null || FluxAdsLeft <= 0 || FluxAdAmount <= 0) return false;
            var d = D;
            if (d.fluxAdDay != Today) { d.fluxAdDay = Today; d.fluxAds = 0; }
            d.fluxAds++;
            Grant(0, FluxAdAmount, "ad flux " + d.fluxAds + "/" + AdFluxPerDay);
            return true;
        }

        // ------------------------------------------------------------------ ortak

        /// <summary>Alınabilecek ödül sayısı (ana ekrandaki rozet).</summary>
        public int Claimable
        {
            get
            {
                if (D == null || config == null) return 0;
                int n = (CanClaimCalendar ? 1 : 0) + (CanClaimBonus ? 1 : 0) + (CanOpenChest ? 1 : 0);
                foreach (var t in Tasks) if (!t.claimed && IsComplete(t)) n++;
                for (int i = 0; i < WeeklyStepCount; i++) if (CanClaimWeekly(i)) n++;   // 61
                return n;
            }
        }

        // ------------------------------------------------------------------ 61: görev şartları

        /// <summary>Görev bugün çıkabilir mi (şartı).</summary>
        public bool Eligible(DailyTaskTemplate t)
        {
            if (t == null) return false;
            if (t.kind == DailyTaskKind.Retired) return false;   // 75 (2.1): Hazard görevi silindi
            switch (t.gate)
            {
                case DailyTaskGate.BossCleared: return HomeBossCleared;
                case DailyTaskGate.PermanentFace: return run != null && run.Progress != null && run.Progress.ownedFaces != null && run.Progress.ownedFaces.Count > 0;
                case DailyTaskGate.Market: return MarketHasStock;
                default: return true;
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

        /// <summary>Market'te açık katmanda alınacak bir şey var (kristal aranmaz).</summary>
        public bool MarketHasStock
        {
            get
            {
                if (meta == null) return true;
                int dice = meta.DiceCount;
                foreach (var node in meta.Nodes)
                {
                    if (node == null) continue;
                    if (node.perDie)
                    {
                        for (int die = 0; die < dice; die++)
                        {
                            var b = meta.Check(node, die);
                            if (b == MetaBlock.None || b == MetaBlock.NotEnoughCrystals) return true;
                        }
                    }
                    else
                    {
                        var b = meta.Check(node);
                        if (b == MetaBlock.None || b == MetaBlock.NotEnoughCrystals) return true;
                    }
                }
                return false;
            }
        }

        private bool HasEquippedFace
        {
            get
            {
                if (hangar == null) return false;
                int dice = hangar.DiceCount;
                for (int die = 0; die < dice; die++) if (hangar.Equipped(die) != null) return true;
                return false;
            }
        }

        private int _runFaces;

        private void OnFaceTriggered(FaceResult r)
        {
            if (r.IsEcho || r.Face == null || r.Face is BlankFace || string.IsNullOrEmpty(r.Face.id)) return;
            _runFaces++;
        }

        // ------------------------------------------------------------------ 61: görev değiştirme (K3)

        /// <summary>Bugün kalan ücretsiz değiştirme hakkı.</summary>
        public int RerollsLeft => D == null || config == null ? 0 : Math.Max(0, config.rerollsPerDay - (D.rerollDay == Today ? D.rerolls : 0));

        /// <summary>Görev değiştirilebilir mi: hak var, görev bitmemiş ve alınmamış, yerine gelecek başka görev var.</summary>
        public bool CanReroll(int i)
        {
            var d = D;
            if (d == null || RerollsLeft <= 0 || i < 0 || i >= d.tasks.Count) return false;
            var t = d.tasks[i];
            if (t.claimed || IsComplete(t)) return false;
            return RerollCandidates(d).Count > 0;
        }

        private List<DailyTaskTemplate> RerollCandidates(DailyProgress d)
        {
            var list = new List<DailyTaskTemplate>(16);
            if (config.tasks == null) return list;
            foreach (var t in config.tasks)
            {
                if (t == null || string.IsNullOrEmpty(t.id) || config.Task(t.id) != t || !Eligible(t)) continue;
                bool used = false;
                foreach (var s in d.tasks) if (s.id == t.id) { used = true; break; }
                if (!used) list.Add(t);
            }
            return list;
        }

        /// <summary>Görevi bugünkülerden farklı, şartı sağlanan bir görevle değiştirir (ilerleme 0). Hak yoksa false.</summary>
        public bool Reroll(int i)
        {
            if (!CanReroll(i)) return false;
            var d = D;
            var pool = RerollCandidates(d);
            if (d.rerollDay != Today) { d.rerollDay = Today; d.rerolls = 0; }
            var pick = pool[new System.Random(Today * 7919 + 101 + d.rerolls * 31 + i).Next(pool.Count)];
            string old = d.tasks[i].id;
            d.tasks[i] = new DailyTaskState { id = pick.id };
            d.rerolls++;
            if (logDaily) Debug.Log("[DAILY] reroll " + old + " -> " + pick.id + " (left " + RerollsLeft + ")");
            Analytics.Event("daily_reroll", "old", old, "new", pick.id);
            Commit();
            return true;
        }

        // ------------------------------------------------------------------ 61: haftalık sandık (K1)

        /// <summary>Günün haftası (pazartesi başlar; gün 0 = 01.01.2020 çarşamba).</summary>
        public static int WeekOf(int day) => (int)Math.Floor((day + 2) / 7.0);

        public int WeeklyStepCount => config != null && config.weeklySteps != null ? config.weeklySteps.Length : 0;
        public int WeeklyStep(int i) => i >= 0 && i < WeeklyStepCount ? config.weeklySteps[i] : 0;
        public DailyReward WeeklyReward(int i) => config != null && config.weeklyRewards != null && i >= 0 && i < config.weeklyRewards.Length ? config.weeklyRewards[i] : null;
        public int WeekTasks => D != null && D.weekIndex == WeekOf(Today) ? D.weekTasks : 0;
        public bool WeeklyClaimed(int i) => D != null && D.weekIndex == WeekOf(Today) && (D.weekClaimed & (1 << i)) != 0;
        public bool CanClaimWeekly(int i) => D != null && i < WeeklyStepCount && D.weekIndex == WeekOf(Today) && WeekTasks >= WeeklyStep(i) && !WeeklyClaimed(i);

        /// <summary>Yeni güne kalan değil, yeni haftaya kalan gün (bugün dahil değil).</summary>
        public int DaysToNextWeek => (WeekOf(Today) + 1) * 7 - 2 - Today;

        /// <summary>Hafta değişince geçen haftanın alınmamış basamakları kendiliğinden verildi (ekranda bir kez gösterilir).</summary>
        public string LastWeekGrant { get; set; } = "";

        private bool RollWeek(DailyProgress d)
        {
            int w = WeekOf(d.lastSeenDay);
            if (d.weekIndex == w) return false;
            if (d.weekIndex >= 0 && d.weekIndex < w)
            {
                int c = 0, f = 0;
                for (int i = 0; i < WeeklyStepCount; i++)
                {
                    if (d.weekTasks < WeeklyStep(i) || (d.weekClaimed & (1 << i)) != 0) continue;
                    var r = WeeklyReward(i);
                    if (r != null) { c += r.crystals; f += r.flux; }
                    Analytics.Event("daily_claim", "kind", "weekly", "step", WeeklyStep(i), "auto", 1);
                }
                if (c > 0 || f > 0)
                {
                    run.Grant(c, f, "daily: weekly chest (last week, auto)");
                    LastWeekGrant = c > 0 && f > 0 ? Loc.F("Last week's chest: +{0} crystals, +{1} Flux", c, f)
                                  : c > 0 ? Loc.F("Last week's chest: +{0} crystals", c) : Loc.F("Last week's chest: +{0} Flux", f);
                }
            }
            if (logDaily) Debug.Log("[DAILY] week " + w + " (was " + d.weekIndex + ", tasks " + d.weekTasks + ")");
            d.weekIndex = w;
            d.weekTasks = 0;
            d.weekClaimed = 0;
            return true;
        }

        private void AddWeek(DailyProgress d, int n)
        {
            if (d.weekIndex != WeekOf(Today)) RollWeek(d);
            d.weekTasks = Mathf.Min(config.WeeklyGoal, d.weekTasks + n);
        }

        /// <summary>Haftalık basamağı alır (alınabilir ilk basamak: i = -1).</summary>
        public bool ClaimWeekly(int i = -1)
        {
            if (i < 0) for (int k = 0; k < WeeklyStepCount; k++) if (CanClaimWeekly(k)) { i = k; break; }
            if (i < 0 || !CanClaimWeekly(i)) return false;
            D.weekClaimed |= 1 << i;
            var r = WeeklyReward(i) ?? new DailyReward();
            Grant(r.crystals, r.flux, "weekly chest step " + WeeklyStep(i));
            Analytics.Event("daily_claim", "kind", "weekly", "step", WeeklyStep(i));
            return true;
        }

        /// <summary>Sandıkta denenecek yüz var mı (yoksa tadım yerine kristal).</summary>
        public bool HasTasterCandidate => config != null && config.chestTaster && PickTaster(Today) != null;

        private void Grant(int crystals, int flux, string source)
        {
            run.Grant(crystals, flux, "daily: " + source);
            Changed?.Invoke();
        }
    }
}
