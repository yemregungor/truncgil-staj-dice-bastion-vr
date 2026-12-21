using System.Collections.Generic;
using DiceSiege.Ads;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Economy;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Daily penceresi (28, Design Session #28, K10). Ana ekranın üst çubuğundaki DAILY düğmesiyle açılır (<see cref="Open"/>).
    /// <para><b>Giriş takvimi:</b> 7 kare (gün, ödül); alınmışlar soluk, bugünkü kehribar ("CLAIM", dokununca alınır), 7. gün büyük.</para>
    /// <para><b>Görevler:</b> 3 satır (metin, ilerleme çubuğu, ödül, CLAIM / "1/3" / DONE) + "Complete all 3 tasks" Flux bonusu.</para>
    /// <para><b>Günlük Sandık:</b> OPEN (reklam Adım 7'de); açılınca ödül ve tadım yüzü ("Try VORTEX on your next level").</para>
    /// Üstte yeni güne kalan süre. Mantık DailySystem'de.
    /// <para>61: görev satırlarında değiştir düğmesi (günde 1 ücretsiz), görevlerin altında haftalık sandık satırı (n/9, 3 / 6 / 9
    /// basamak çizgileri, AL); geçen haftanın kendiliğinden verilen ödülü açılışta ipucu satırında.</para>
    /// </summary>
    public class DailyScreen : UiScreen
    {
        [SerializeField] private DailySystem daily;
        [SerializeField] private RunController run;
        [Tooltip("Ödül alma sesi. Boş bırakılabilir.")]
        [SerializeField] private Sfx sfx;
        [SerializeField] private float pulseSeconds = 0.14f;

        private class DayTile
        {
            public VisualElement Root;
            public Label Head, Foot;
            public VisualElement Rewards;
        }

        private class TaskRow
        {
            public VisualElement Root, Fill;
            public Label Text, Count, Reward;
            public VisualElement RewardIcon, RewardBox, Reward2Icon;
            public Label Reward2;   // 61: haftalık satırda ikinci ödül (Flux)
            public Button Button, Swap;   // 61: Swap = günde 1 ücretsiz değiştirme (görev satırları)
        }

        private VisualElement _calendar, _tasks, _chest, _chestIcon;
        /// <summary>
        /// 50: ilk ziyaret işaretinin hedefi (giriş takvimi). 53 (G): takvimin 7. günü: işaret sağda durur, soldaki "GİRİŞ TAKVİMİ"
        /// başlığının üstüne binmez (önce takvimin ortasına bağlıydı).
        /// </summary>
        public VisualElement TipAnchor => _days.Count > 0 ? _days[_days.Count - 1].Root : _calendar;
        private Label _reset, _chestTitle, _chestDesc, _hint;
        private Button _chestOpen, _close;
        private readonly List<DayTile> _days = new List<DayTile>(7);
        private readonly List<TaskRow> _rows = new List<TaskRow>(5);
        private readonly List<VisualElement> _ticks = new List<VisualElement>(2);   // 61: haftalık çubuğun basamak çizgileri
        private IVisualElementScheduledItem _tick;

        /// <summary>Bitmemiş görevin GO düğmesi: pencere kapanır, ana ekran ilgili sekmeye geçer (true: Market, false: Planets).</summary>
        public event System.Action<bool> Go;

        protected override string ViewName => "daily";
        protected override ShowMotion Motion => ShowMotion.Window;
        protected override VisualElement MotionCard => View?.Q(null, "menu__panel");

        protected override void Bind(VisualElement v)
        {
            _calendar = v.Q("daily-calendar");
            _tasks = v.Q("daily-tasks");
            _chest = v.Q("daily-chest");
            _chestIcon = v.Q("daily-chest-icon");
            _reset = v.Q<Label>("daily-reset");
            _chestTitle = v.Q<Label>("daily-chest-title");
            _chestDesc = v.Q<Label>("daily-chest-desc");
            _hint = v.Q<Label>("daily-hint");
            _chestOpen = v.Q<Button>("daily-chest-open");
            _close = v.Q<Button>("daily-close");
            _chestOpen.clicked += OnChest;
            _chestBtn = new AdButton(_chestOpen, AdPlacement.DailyChest) { IsOpen = () => IsShown };   // 46 (Adım 5); 54
            _close.clicked += Close;
            // 59: Günlük Meydan Okuma
            _chal = v.Q("daily-challenge");
            _chalDesc = v.Q<Label>("daily-challenge-desc");
            _chalPlay = v.Q<Button>("daily-challenge-play");
            if (_chalPlay != null) _chalPlay.clicked += OnChallenge;
            _days.Clear();
            _rows.Clear();
            _ticks.Clear();
        }

        protected override void Unbind()
        {
            if (_chestOpen != null) _chestOpen.clicked -= OnChest;
            if (_close != null) _close.clicked -= Close;
            if (_chalPlay != null) _chalPlay.clicked -= OnChallenge;
            _tick?.Pause();
            _tick = null;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (daily != null) daily.Changed += Refresh;
            if (run != null) run.StateChanged += OnStateChanged;
            if (AdService.Instance != null) AdService.Instance.Changed += OnAdsChanged;
            BackKey.Register(BackKey.DailyPriority, OnBack);   // 32: Android geri tuşu pencereyi kapatır
        }

        protected override void OnDisable()
        {
            if (daily != null) daily.Changed -= Refresh;
            if (run != null) run.StateChanged -= OnStateChanged;
            if (AdService.Instance != null) AdService.Instance.Changed -= OnAdsChanged;
            BackKey.Unregister(OnBack);
            base.OnDisable();
        }

        private bool OnBack()
        {
            if (!IsShown) return false;
            Close();
            return true;
        }

        private void OnStateChanged(RunState s)
        {
            if (s != RunState.Menu) Close();
        }

        /// <summary>Pencereyi açar (ana ekranın DAILY düğmesi).</summary>
        public void Open()
        {
            if (View == null || daily == null) return;
            daily.Refresh();
            if (run != null && run.AdsAvailable) AdService.Instance.Request(AdPlacement.DailyChest);   // 53: sandık reklamı sıradaki yükleme
            if (_days.Count == 0) Build();
            _hint.text = "";
            if (!string.IsNullOrEmpty(daily.LastWeekGrant)) { _hint.text = daily.LastWeekGrant; daily.LastWeekGrant = ""; }   // 61
            Refresh();
            _claimableAtOpen = daily.Claimable;   // 60: kapanınca bir şey alındı mı
            SetShown(true);
            if (_tick == null) _tick = View.schedule.Execute(UpdateReset).Every(1000);
            else _tick.Resume();
        }

        public void Close()
        {
            if (!IsShown) return;
            _tick?.Pause();
            SetShown(false);
            // 60 (K4): Günlük penceresi bir ödül alınıp kapanınca bildirim izni sorulabilir (NotifyScreen ana ekran sakinken açar)
            if (DiceSiege.Core.NotificationSystem.Main != null && daily != null)
                DiceSiege.Core.NotificationSystem.Main.OnDailyClosed(daily.Claimable < _claimableAtOpen);
        }

        private int _claimableAtOpen;

        /// <summary>
        /// 61 (açık işler 4): dil pencere açıkken değişince kodun yazdığı metinler (takvim, görevler, haftalık sandık, Günlük Sandık,
        /// Meydan Okuma, kalan süre) yeni dilde yeniden yazılır; eski dildeki tek seferlik ipucu silinir. Eskiden kapatıp açınca düzeliyordu.
        /// </summary>
        protected override void OnLanguageChanged()
        {
            if (!IsShown) return;
            if (_hint != null) _hint.text = "";
            Refresh();
        }

        // ------------------------------------------------------------------ kurulum

        private void Build()
        {
            _calendar.Clear();
            _tasks.Clear();
            _days.Clear();
            _rows.Clear();
            _ticks.Clear();
            int n = daily.Config != null && daily.Config.calendar != null ? daily.Config.calendar.Length : 0;
            for (int i = 0; i < n; i++)
            {
                var t = new DayTile { Root = new VisualElement() };
                t.Root.AddToClassList("dcal");
                t.Root.EnableInClassList("dcal--big", i == n - 1);
                t.Head = new Label(Loc.F("DAY {0}", i + 1)) { pickingMode = PickingMode.Ignore };
                t.Head.AddToClassList("dcal__head");
                t.Rewards = new VisualElement { pickingMode = PickingMode.Ignore };
                t.Rewards.AddToClassList("dcal__rewards");
                var r = daily.CalendarReward(i);
                if (r != null)
                {
                    if (r.crystals > 0) t.Rewards.Add(RewardLine("crystal", r.crystals));
                    if (r.flux > 0) t.Rewards.Add(RewardLine("flux", r.flux));
                }
                t.Foot = new Label { pickingMode = PickingMode.Ignore };
                t.Foot.AddToClassList("dcal__foot");
                t.Root.Add(t.Head);
                t.Root.Add(t.Rewards);
                t.Root.Add(t.Foot);
                t.Root.RegisterCallback<ClickEvent>(_ => OnDay());
                _calendar.Add(t.Root);
                _days.Add(t);
            }
            for (int i = 0; i < 5; i++) _rows.Add(MakeRow(i));   // 3 görev + bonus + 61: haftalık sandık
            var w = _rows[4];
            w.Root.AddToClassList("dtask--weekly");
            w.RewardBox.AddToClassList("dtask__reward--wide");   // sıradaki basamağın ödülü: kristal ve / veya Flux
            w.RewardIcon.RemoveFromClassList("icon--flux");   // ilk ödül kristal (MakeRow 3. satırdan sonrasına Flux koyuyor)
            w.RewardIcon.AddToClassList("icon--crystal");
            w.Reward2Icon = Icon("flux", "dtask__reward-icon", "dtask__reward-icon--second");
            w.Reward2 = new Label { pickingMode = PickingMode.Ignore };
            w.Reward2.AddToClassList("dtask__reward-text");
            w.RewardBox.Add(w.Reward2Icon);
            w.RewardBox.Add(w.Reward2);
            var bar = w.Fill.parent;
            for (int k = 0; k < 2; k++)
            {
                var tick = new VisualElement { pickingMode = PickingMode.Ignore };
                tick.AddToClassList("dtask__tick");
                bar.Add(tick);
                _ticks.Add(tick);
            }
        }

        private static VisualElement RewardLine(string icon, int amount)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("dcal__reward");
            row.Add(Icon(icon, "dcal__icon"));
            var l = new Label(amount.ToString()) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("dcal__amount");
            row.Add(l);
            return row;
        }

        private TaskRow MakeRow(int index)
        {
            var r = new TaskRow { Root = new VisualElement() };
            r.Root.AddToClassList("dtask");
            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("dtask__text");
            r.Text = new Label { pickingMode = PickingMode.Ignore };
            r.Text.AddToClassList("dtask__name");
            text.Add(r.Text);
            var barRow = new VisualElement { pickingMode = PickingMode.Ignore };
            barRow.AddToClassList("dtask__bar-row");
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("dtask__bar");
            r.Fill = new VisualElement { pickingMode = PickingMode.Ignore };
            r.Fill.AddToClassList("dtask__fill");
            bar.Add(r.Fill);
            barRow.Add(bar);
            r.Count = new Label { pickingMode = PickingMode.Ignore };
            r.Count.AddToClassList("dtask__count");
            barRow.Add(r.Count);
            text.Add(barRow);
            r.Root.Add(text);
            var reward = new VisualElement { pickingMode = PickingMode.Ignore };
            reward.AddToClassList("dtask__reward");
            r.RewardBox = reward;
            r.RewardIcon = Icon(index < 3 ? "crystal" : "flux", "dtask__reward-icon");
            reward.Add(r.RewardIcon);
            r.Reward = new Label { pickingMode = PickingMode.Ignore };
            r.Reward.AddToClassList("dtask__reward-text");
            reward.Add(r.Reward);
            r.Root.Add(reward);
            if (index < 3)   // 61 (K3): görevi değiştir
            {
                r.Swap = new Button { text = "", name = "daily-swap-" + index };
                r.Swap.AddToClassList("button");
                r.Swap.AddToClassList("dtask__swap");
                r.Swap.Add(Icon("swap", "dtask__swap-icon"));
                int si = index;
                r.Swap.clicked += () => OnSwap(si);
                r.Root.Add(r.Swap);
            }
            r.Button = new Button { text = "" };
            r.Button.AddToClassList("button");
            r.Button.AddToClassList("daily__button");
            int i = index;
            r.Button.clicked += () => OnTask(i);
            r.Root.Add(r.Button);
            _tasks.Add(r.Root);
            return r;
        }

        // ------------------------------------------------------------------ girdi

        private void OnDay()
        {
            if (daily == null || !daily.CanClaimCalendar) return;
            int i = daily.CalendarToday;
            if (daily.ClaimCalendar())
            {
                Feedback(i < _days.Count ? _days[i].Root : null, "dcal--pop");
                var r = daily.CalendarReward(i);
                _hint.text = Loc.F("Day {0}: {1}", i + 1, RewardText(r != null ? r.crystals : 0, r != null ? r.flux : 0));
            }
            Refresh();
        }

        // ------------------------------------------------------------------ 59: Günlük Meydan Okuma

        private VisualElement _chal;
        private Label _chalDesc;
        private Button _chalPlay;
        private GoalSystem _goals;
        private bool _goalsSearched;

        private GoalSystem Goals
        {
            get
            {
                if (!_goalsSearched) { _goals = FindFirstObjectByType<GoalSystem>(); _goalsSearched = true; }
                return _goals;
            }
        }

        /// <summary>Test: Meydan Okuma düğmesi.</summary>
        public Button ChallengeButton => _chalPlay;

        private void OnChallenge()
        {
            var g = Goals;
            if (g == null) return;
            if (!g.ChallengeUnlocked)
            {
                _hint.text = ChallengeLockText();
                if (sfx != null) sfx.Play(SfxId.Locked);
                return;
            }
            Close();
            g.PlayToday();
        }

        private string ChallengeLockText()
        {
            var c = run != null ? run.Campaign : null;
            var pl = c != null && c.planets != null && c.planets.Length > 0 ? c.planets[0] : null;
            return Loc.F("Defeat {0}'s boss to unlock", pl != null ? Loc.T(pl.displayName) : "?");
        }

        private void RefreshChallenge()
        {
            var g = Goals;
            if (_chal == null) return;
            bool on = g != null && g.ChallengeEnabled;
            _chal.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            bool open = g.ChallengeUnlocked;
            bool done = open && g.ChallengeDoneToday;
            _chal.EnableInClassList("daily__chest--opened", !open || done);
            if (!open) _chalDesc.text = ChallengeLockText();
            else if (g.TodayChallenge(out var r, out int tier) && run != null && run.Campaign != null)
            {
                var pl = run.Campaign.Planet(r.planet);
                // 65: parçalar bölünmesin ("TEHLİKE" / "II" ayrı satıra düşüyordu): parça içindeki boşluklar bölünmez boşluk
                string what = Loc.F("LEVEL {0}", run.Campaign.Number(r)).Replace(' ', '\u00A0') + (pl != null ? " · " + Loc.T(pl.displayName) : "") + " · " + Loc.Upper(TierConfig.LocalName(tier)).Replace(' ', '\u00A0');
                string streak = Loc.F("Streak {0} · Best {1}", g.Streak, g.BestStreak);
                _chalDesc.text = (done ? Loc.T("Done today.") + " " : "") + what + "\n" + streak;
            }
            else _chalDesc.text = "";
            _chalPlay.text = Loc.T(!open ? "LOCKED" : done ? "REPLAY" : "PLAY");
            _chalPlay.EnableInClassList("button--primary", open && !done);
            _chalPlay.EnableInClassList("button--off", !open);
        }

        private void OnTask(int i)
        {
            if (daily == null) return;
            if (i < 3)
            {
                var tasks = daily.Tasks;
                var st = i < tasks.Count ? tasks[i] : null;
                var t0 = daily.Template(st);
                if (st != null && t0 != null && !st.claimed && !daily.IsComplete(st))
                {
                    Close();
                    Go?.Invoke(t0.kind == DailyTaskKind.BuyUpgrades);
                    return;
                }
                if (i < tasks.Count && daily.ClaimTask(i))
                {
                    var tpl = daily.Template(tasks[i]);
                    Feedback(_rows[i].Root, "dtask--pop");
                    _hint.text = RewardText(tpl != null ? tpl.crystals : 0, 0);
                }
            }
            else if (i == 3)
            {
                if (daily.ClaimBonus())
                {
                    Feedback(_rows[3].Root, "dtask--pop");
                    _hint.text = Loc.F("All tasks done: {0}", RewardText(0, daily.Config.allTasksFlux));
                }
            }
            else   // 61: haftalık sandık
            {
                int step = -1;
                for (int k = 0; k < daily.WeeklyStepCount; k++) if (daily.CanClaimWeekly(k)) { step = k; break; }
                if (step >= 0 && daily.ClaimWeekly(step))
                {
                    var wr = daily.WeeklyReward(step);
                    _hint.text = Loc.F("Weekly chest: {0}", RewardText(wr != null ? wr.crystals : 0, wr != null ? wr.flux : 0));
                    // 75 (4.9): ortak açılış ekranı
                    var loot = new ChestLoot { Title = Loc.T("WEEKLY CHEST"), Crystals = wr != null ? wr.crystals : 0, Flux = wr != null ? wr.flux : 0 };
                    if (!ChestReveal.Show(_rows[4].Root, loot, Refresh)) Feedback(_rows[4].Root, "dtask--pop");
                }
            }
            Refresh();
        }

        /// <summary>61 (K3): görevi değiştirir (günde 1 ücretsiz).</summary>
        private void OnSwap(int i)
        {
            if (daily == null || !daily.CanReroll(i)) return;
            if (daily.Reroll(i))
            {
                Feedback(_rows[i].Root, "dtask--pop");
                var tpl = daily.Template(daily.Tasks[i]);
                _hint.text = tpl != null ? Loc.F("New task: {0}", tpl.Text) : "";
            }
            Refresh();
        }

        // test
        public Button SwapButton(int i) => i >= 0 && i < 3 && i < _rows.Count ? _rows[i].Swap : null;
        public Button WeeklyButton => _rows.Count > 4 ? _rows[4].Button : null;
        public Button TaskButton(int i) => i >= 0 && i < _rows.Count ? _rows[i].Button : null;
        public string HintText => _hint != null ? _hint.text : "";

        private AdButton _chestBtn;
        private bool _chestBusy;

        private void OnAdsChanged()
        {
            if (IsShown && !_chestBusy) Refresh();
        }

        /// <summary>46 (Adım 5; geliştirici: "Reklamla açılır"): sandık ödüllü reklamla açılır; reklamsız oturumda (botlar) doğrudan.</summary>
        private void OnChest()
        {
            if (daily == null || !daily.CanOpenChest || _chestBusy) return;
            if (run != null && run.AdsAvailable)
            {
                if (_chestBtn == null || !_chestBtn.CanPress) return;   // 54: hazır değilse düğme kısa bekler
                _chestBusy = true;
                _chestBtn.Show(r =>
                {
                    _chestBusy = false;
                    if (r == AdResult.Rewarded) OpenChestNow();
                    else Refresh();
                });
                return;
            }
            OpenChestNow();
        }

        private void OpenChestNow()
        {
            if (daily == null || !daily.OpenChest()) { Refresh(); return; }
            var r = daily.Config.chest;
            int extra = daily.TasterToday == null && daily.Config.chestTaster ? daily.Config.tasterFallbackCrystals : 0;   // 61
            _hint.text = Loc.F("Daily Chest: {0}", RewardText(r != null ? r.crystals + extra : extra, r != null ? r.flux : 0));
            // 75 (4.9): ortak açılış ekranı (içerik aynı: kristal, Flux, bugünün tadım yüzü)
            var loot = new ChestLoot { Title = Loc.T("DAILY CHEST"), Crystals = r != null ? r.crystals + extra : extra, Flux = r != null ? r.flux : 0, Taster = daily.TasterToday };
            if (!ChestReveal.Show(_chest != null ? _chest : _hint, loot, Refresh)) Feedback(_chest, "daily__chest--pop");
            Refresh();
        }

        private void Feedback(VisualElement e, string cls)
        {
            if (sfx != null) sfx.Play(SfxId.DailyClaim);   // 31
            Haptics.Play(HapticKind.Success);
            if (e == null) return;
            e.AddToClassList(cls);
            e.schedule.Execute(() => e.RemoveFromClassList(cls)).ExecuteLater((long)(pulseSeconds * 1000f));
        }

        private static string RewardText(int crystals, int flux)
        {
            if (crystals > 0 && flux > 0) return Loc.F("+{0} crystals, +{1} Flux", crystals, flux);
            return crystals > 0 ? Loc.F("+{0} crystals", crystals) : Loc.F("+{0} Flux", flux);
        }

        // ------------------------------------------------------------------ görünüm

        private void UpdateReset()
        {
            if (_reset == null || !IsShown) return;
            if (daily != null && daily.Refresh()) return;   // gün döndüyse Changed → Refresh
            UpdateResetText();
        }

        private void Refresh()
        {
            if (View == null || daily == null || _days.Count == 0) return;
            UpdateResetText();
            RefreshChallenge();   // 59

            // takvim
            int claimed = daily.CalendarClaimedInCycle, today = daily.CalendarToday;
            bool canDay = daily.CanClaimCalendar;
            for (int i = 0; i < _days.Count; i++)
            {
                var t = _days[i];
                bool done = i < claimed;
                bool now = i == today;
                t.Root.EnableInClassList("dcal--claimed", done);
                t.Root.EnableInClassList("dcal--today", now);
                t.Root.EnableInClassList("dcal--ready", now && canDay);
                t.Head.text = Loc.F("DAY {0}", i + 1);   // 53: kareler bir kez kuruluyor; oyun içinde dil değişince eski dilde kalıyordu
                t.Foot.text = now && canDay ? Loc.T("CLAIM") : done ? Loc.T("DONE") : "";
            }

            // görevler
            var tasks = daily.Tasks;
            for (int i = 0; i < 3; i++)
            {
                var r = _rows[i];
                var st = i < tasks.Count ? tasks[i] : null;
                var tpl = daily.Template(st);
                r.Root.style.display = tpl != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (tpl == null) continue;
                bool complete = st.progress >= tpl.target;
                r.Text.text = tpl.Text;
                r.Count.text = Mathf.Min(st.progress, tpl.target) + "/" + tpl.target;
                r.Fill.style.width = Length.Percent(100f * Mathf.Clamp01(st.progress / (float)tpl.target));
                r.Reward.text = "+" + tpl.crystals;
                SetButton(r, Loc.T(st.claimed ? "DONE" : complete ? "CLAIM" : "GO"), !st.claimed && complete, st.claimed, !st.claimed && !complete);
                r.Root.EnableInClassList("dtask--done", st.claimed);
                r.Root.EnableInClassList("dtask--ready", complete && !st.claimed);
            }
            var b = _rows[3];
            int doneCount = 0;
            foreach (var t in tasks) if (daily.IsComplete(t)) doneCount++;
            bool bonusDone = run != null && run.Progress.daily != null && run.Progress.daily.bonusClaimed;
            b.Text.text = Loc.F("Complete all {0} tasks", tasks.Count);
            b.Count.text = doneCount + "/" + tasks.Count;
            b.Fill.style.width = Length.Percent(tasks.Count > 0 ? 100f * doneCount / tasks.Count : 0f);
            b.Reward.text = "+" + (daily.Config != null ? daily.Config.allTasksFlux : 0);
            SetButton(b, Loc.T(bonusDone ? "DONE" : daily.CanClaimBonus ? "CLAIM" : "LOCKED"), daily.CanClaimBonus, bonusDone, false);
            b.Root.EnableInClassList("dtask--done", bonusDone);
            b.Root.EnableInClassList("dtask--ready", daily.CanClaimBonus);
            b.Root.AddToClassList("dtask--bonus");

            // 61: görev değiştirme düğmeleri (hak varsa bitmemiş görevlerde)
            for (int i = 0; i < 3; i++)
            {
                var sw = _rows[i].Swap;
                if (sw != null) sw.style.display = daily.CanReroll(i) ? DisplayStyle.Flex : DisplayStyle.None;
            }

            // 61: haftalık sandık
            var w = _rows[4];
            int goal = daily.Config != null ? daily.Config.WeeklyGoal : 0;
            w.Root.style.display = goal > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (goal > 0)
            {
                int wt = daily.WeekTasks;
                int next = -1, claimable = -1;
                for (int k = 0; k < daily.WeeklyStepCount; k++)
                {
                    if (claimable < 0 && daily.CanClaimWeekly(k)) claimable = k;
                    if (next < 0 && !daily.WeeklyClaimed(k)) next = k;
                }
                int show = claimable >= 0 ? claimable : next;
                bool allDone = next < 0;
                var wr = show >= 0 ? daily.WeeklyReward(show) : null;
                w.Text.text = Loc.T("Weekly chest");   // basamaklar çubuktaki çizgilerde, sıradaki ödül sağda
                int wc = wr != null ? wr.crystals : 0, wf = wr != null ? wr.flux : 0;
                w.RewardBox.style.visibility = allDone ? Visibility.Hidden : Visibility.Visible;
                w.RewardIcon.style.display = wc > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                w.Reward.style.display = wc > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                w.Reward.text = "+" + wc;
                w.Reward2Icon.style.display = wf > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                w.Reward2.style.display = wf > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                w.Reward2.text = "+" + wf;
                w.Count.text = wt + "/" + goal;
                w.Fill.style.width = Length.Percent(100f * Mathf.Clamp01(wt / (float)goal));
                for (int k = 0; k < _ticks.Count; k++)
                {
                    int st = daily.WeeklyStep(k);
                    _ticks[k].style.display = st > 0 && st < goal ? DisplayStyle.Flex : DisplayStyle.None;
                    _ticks[k].style.left = Length.Percent(100f * st / goal);
                }
                SetButton(w, Loc.T(allDone ? "DONE" : claimable >= 0 ? "CLAIM" : "LOCKED"), claimable >= 0, allDone, false);
                w.Root.EnableInClassList("dtask--done", allDone);
                w.Root.EnableInClassList("dtask--ready", claimable >= 0);
            }

            // sandık
            bool canChest = daily.CanOpenChest;
            var taster = daily.TasterToday;
            var cr = daily.Config != null ? daily.Config.chest : null;
            _chest.EnableInClassList("daily__chest--opened", !canChest);
            _chestTitle.text = Loc.T(canChest ? "DAILY CHEST" : "CHEST OPENED");
            if (canChest && !daily.HasTasterCandidate)   // 61: denenecek yüz kalmadı → tadım yerine kristal
                _chestDesc.text = cr != null ? RewardText(cr.crystals + daily.Config.tasterFallbackCrystals, cr.flux) : "";
            else if (canChest)
                _chestDesc.text = Loc.F("{0} and a face to try on your next level", cr != null ? RewardText(cr.crystals, cr.flux) : "");
            else if (taster != null)
                _chestDesc.text = daily.TasterUsed
                    ? Loc.F("{0} was on your first level today. Come back tomorrow.", Loc.T(taster.displayName))
                    : Loc.F("Try {0} on your next level!", Loc.TU(taster.displayName));
            else _chestDesc.text = Loc.T("Come back tomorrow.");
            // 46 (Adım 5): reklamlı oturumda REKLAM İZLE (hazır değilse soluk "İnternet gerekli"); reklamsızda AÇ
            if (_chestBtn != null)
            {
                if (!canChest) _chestBtn.SetPlain(Loc.T("DONE"));
                else if (run != null && run.AdsAvailable) { if (!_chestBusy) _chestBtn.SetReady(Loc.T("WATCH")); }   // 200 px düğme: ▶ İZLE
                else _chestBtn.SetPlain(Loc.T("OPEN"), true);
            }
            _chestOpen.EnableInClassList("button--primary", canChest);
            _chestOpen.EnableInClassList("button--off", !canChest);
        }

        private void UpdateResetText()
        {
            var t = DailySystem.UntilNextDay;
            _reset.text = t.Hours > 0 ? Loc.F("New day in {0}h {1}m", t.Hours, t.Minutes) : Loc.F("New day in {0}m", t.Minutes);
        }

        /// <param name="go">Bitmemiş görev: hayalet düğme "GO" (açık).</param>
        private static void SetButton(TaskRow r, string text, bool primary, bool done, bool go)
        {
            r.Button.text = text;
            r.Button.SetEnabled(primary || go);
            r.Button.EnableInClassList("button--primary", primary);
            r.Button.EnableInClassList("button--off", !primary && !go);
            r.Button.EnableInClassList("daily__button--done", done);
        }
    }
}
