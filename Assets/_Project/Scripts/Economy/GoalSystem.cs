using System;
using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Economy
{
    /// <summary>
    /// 59 (Design Session #59, K2): Günlük Meydan Okuma ve başarımlar. İkisi de kristal / Flux vermez (Flux ve kristal zaten
    /// birikiyor, 57); ödülleri seri ve rozet (75 / 2.2: kozmetik ödülleri STYLE'la birlikte kalktı).
    /// <para><b>Meydan Okuma:</b> her gün herkese aynı kural: oyuncunun son geçtiği 16 seviyeden biri (gün numarasıyla tohumlu; dünkünün aynısı değil) +
    /// zorluk basamağı (Hard %50, Very hard %35, Extreme %15; 75 / 2.1: eskiden Hazard basamakları, kampanyadaki Hazard silindi). Sınırsız deneme; gün başına bir kez sayılır: seri (art arda
    /// günler), en uzun seri, toplam. Home Moon'un boss'u geçilince açılır. Koşu RunController.PlayChallenge (ilerlemeye dokunmaz).</para>
    /// <para><b>Başarımlar:</b> ilerleme kayıttan türetilir (yalnız "tamamlandı" yazılır); tamamlanınca bir kez özette satır ve
    /// varsa ödül kozmetiği. Kimlikler Google Play Games'e taşınacak biçimde sabit.</para>
    /// Kayıt: <see cref="ProgressData.goals"/>. Ekranlar: Günlük penceresi (Meydan Okuma), Hangar → GOALS.
    /// </summary>
    public class GoalSystem : MonoBehaviour
    {
        /// <summary>Bir başarım (tanım).</summary>
        public class Goal
        {
            public string Id, Title, Text;
            public int Target;
            public Func<ProgressData, int> Progress;
        }

        [SerializeField] private RunController run;
        [SerializeField] private DailySystem daily;
        [SerializeField] private StyleSystem style;
        [SerializeField] private bool challengeEnabled = true;
        [SerializeField] private bool goalsEnabled = true;
        [Tooltip("Günün seviyesi oyuncunun son geçtiği bu kadar seviyeden seçilir.")]
        [Min(1)] [SerializeField] private int recentLevels = 16;
        [Tooltip("Very hard basamağının olasılığı (%).")]
        [UnityEngine.Serialization.FormerlySerializedAs("hazardTwoChance")]
        [Range(0, 100)] [SerializeField] private int veryHardChance = 35;
        [Tooltip("Extreme basamağının olasılığı (%).")]
        [UnityEngine.Serialization.FormerlySerializedAs("hazardThreeChance")]
        [Range(0, 100)] [SerializeField] private int extremeChance = 15;
        [SerializeField] private bool logGoals = true;

        private readonly List<Goal> _goals = new List<Goal>(24);

        /// <summary>Meydan Okuma ya da başarım değişti.</summary>
        public event Action Changed;

        public bool ChallengeEnabled => challengeEnabled;
        public bool GoalsEnabled => goalsEnabled;
        public IReadOnlyList<Goal> Goals => _goals;
        private ProgressData D => run != null ? run.Progress : null;

        /// <summary>Son koşunun sonucu (özet): Meydan Okuma sayıldı mı, seri, toplam; yeni başarımlar ve kozmetikler.</summary>
        public bool LastChallengeCounted { get; private set; }
        public List<string> LastNewGoals { get; } = new List<string>(4);

        private void Awake() => Define();

        private void OnEnable()
        {
            if (run != null) run.LevelEnded += OnLevelEnded;
            if (style != null) style.Changed += OnStyleChanged;
        }

        private void OnDisable()
        {
            if (run != null) run.LevelEnded -= OnLevelEnded;
            if (style != null) style.Changed -= OnStyleChanged;
        }

        private void Start() => Evaluate(false, null);

        // ------------------------------------------------------------------ Meydan Okuma

        public int Today => daily != null ? daily.Today : (int)(DateTime.Now.Date - new DateTime(2020, 1, 1)).TotalDays;

        /// <summary>Meydan Okuma açık mı (Home Moon'un boss'u geçilmiş).</summary>
        public bool ChallengeUnlocked
        {
            get
            {
                var c = run != null ? run.Campaign : null;
                var pl = c != null && c.planets != null && c.planets.Length > 0 ? c.planets[0] : null;
                return challengeEnabled && pl != null && pl.BossLevel != null && D != null && Progression.IsCleared(D, pl.BossLevel);
            }
        }

        public bool ChallengeDoneToday => D != null && D.goals.challengeDay == Today;
        public int Streak => D == null ? 0 : (D.goals.challengeDay >= Today - 1 ? D.goals.challengeStreak : 0);
        public int BestStreak => D != null ? D.goals.challengeBest : 0;
        public int ChallengeTotal => D != null ? D.goals.challengeTotal : 0;

        /// <summary>Günün seviyesi ve basamağı (oyuncunun geçtiği seviyelerden; yoksa false).</summary>
        public bool TodayChallenge(out LevelRef level, out int tier) => ChallengeFor(Today, out level, out tier);

        public bool ChallengeFor(int day, out LevelRef level, out int tier)
        {
            level = LevelRef.None;
            tier = 1;
            var c = run != null ? run.Campaign : null;
            var d = D;
            if (c == null || c.planets == null || d == null) return false;
            var cleared = new List<LevelRef>(40);
            for (int p = 0; p < c.planets.Length; p++)
            {
                var pl = c.planets[p];
                if (pl == null) continue;
                for (int l = 0; l < pl.LevelCount; l++)
                {
                    var r = new LevelRef(p, l);
                    if (Progression.IsCleared(d, c.Level(r))) cleared.Add(r);
                }
            }
            if (cleared.Count == 0) return false;
            // son geçilen en çok 16 seviye (oyuncunun bugünkü gücüne yakın); dünkünün aynısı gelmez
            int first = Mathf.Max(0, cleared.Count - recentLevels);
            int n = cleared.Count - first;
            uint h = Hash((uint)day);
            int idx = (int)(h % (uint)n);
            if (n > 1 && idx == (int)(Hash((uint)(day - 1)) % (uint)n)) idx = (idx + 1) % n;
            level = cleared[first + idx];
            int roll = (int)(Hash(h ^ 0x9E3779B9u) % 100u);
            int maxTier = run.MaxTier;
            tier = roll < extremeChance ? 3 : roll < extremeChance + veryHardChance ? 2 : 1;
            tier = Mathf.Clamp(tier, 1, Mathf.Max(1, maxTier));
            return true;
        }

        /// <summary>Günün Meydan Okuması'nı başlatır.</summary>
        public bool PlayToday()
        {
            if (!ChallengeUnlocked || !TodayChallenge(out var r, out int tier)) return false;
            if (logGoals) Debug.Log("[GOALS] challenge day " + Today + ": LEVEL " + run.Campaign.Number(r) + " tier " + tier);
            return run.PlayChallenge(r, tier);
        }

        private static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16;
            return x;
        }

        // ------------------------------------------------------------------ olaylar

        private void OnLevelEnded(RunResult r)
        {
            LastChallengeCounted = false;
            LastNewGoals.Clear();
            var d = D;
            if (d == null) return;
            if (r.Challenge && r.Victory && d.goals.challengeDay != Today)
            {
                var g = d.goals;
                g.challengeStreak = g.challengeDay == Today - 1 ? g.challengeStreak + 1 : 1;
                g.challengeBest = Mathf.Max(g.challengeBest, g.challengeStreak);
                g.challengeTotal++;
                g.challengeDay = Today;
                LastChallengeCounted = true;
                if (logGoals) Debug.Log("[GOALS] challenge done: streak " + g.challengeStreak + ", total " + g.challengeTotal);
            }
            Evaluate(false, LastNewGoals);
            run.SaveNow();
            Changed?.Invoke();
        }

        private bool _evaluating;
        private void OnStyleChanged()
        {
            if (_evaluating) return;
            if (Evaluate(true, null) > 0) Changed?.Invoke();
        }

        // ------------------------------------------------------------------ başarımlar

        public int ProgressOf(Goal g) => D != null && g.Progress != null ? Mathf.Max(0, g.Progress(D)) : 0;
        public bool IsDone(Goal g) => D != null && D.goals.Claimed(g.Id);

        /// <summary>Tamamlanan başarımları yazar, ödüllerini verir. Yeni tamamlanan sayısı.</summary>
        public int Evaluate(bool save, List<string> newTitles)
        {
            var d = D;
            if (!goalsEnabled || d == null) return 0;
            _evaluating = true;
            int n = 0;
            try
            {
                foreach (var g in _goals)
                {
                    if (d.goals.Claimed(g.Id) || ProgressOf(g) < g.Target) continue;
                    d.goals.SetClaimed(g.Id);
                    n++;
                    if (newTitles != null) newTitles.Add(g.Title);
                    if (logGoals) Debug.Log("[GOALS] achievement " + g.Id);
                    Analytics.Event("unlock_achievement", "achievement_id", g.Id);
                }
            }
            finally { _evaluating = false; }
            if (n > 0 && save) run.SaveNow();
            return n;
        }

        public Goal Find(string id)
        {
            foreach (var g in _goals) if (g.Id == id) return g;
            return null;
        }

        private void Add(string id, string title, string text, int target, Func<ProgressData, int> progress) =>
            _goals.Add(new Goal { Id = id, Title = title, Text = text, Target = target, Progress = progress });

        private void Define()
        {
            _goals.Clear();
            Add("first_win", "First Victory", "Win a level", 1, d => d.totals.wins);
            Add("boss_home", "Moon Breaker", "Defeat Home Moon's boss", 1, d => BossesCleared(d, 1));
            Add("bosses_all", "Conqueror", "Defeat all 5 planet bosses", 5, d => BossesCleared(d, 5));
            Add("stars_60", "Star Collector", "Earn 60 stars", 60, Stars);
            Add("stars_120", "Star Master", "Earn all 120 stars", 120, Stars);
            // 75 (2.1): Hazard başarımları (hazard_first, mastered_1, mastered_all) silindi; kayıttaki durumları kalır
            Add("kills_1000", "Exterminator", "Defeat 1,000 enemies", 1000, d => d.totals.kills);
            Add("kills_10000", "Annihilator", "Defeat 10,000 enemies", 10000, d => d.totals.kills);
            Add("endless_20", "Endurance", "Reach wave 20 in Endless", 20, BestWave);
            Add("endless_40", "Unbreakable", "Reach wave 40 in Endless", 40, BestWave);
            Add("mastery_first", "Adept", "Master a face", 1, d => FaceMastery(d, 1));
            Add("mastery_max", "Virtuoso", "Fully master a face", 1, d => FaceMastery(d, 3));
            Add("challenge_7", "Daily Fighter", "Complete 7 Daily Challenges", 7, d => d.goals.challengeTotal);
            Add("streak_7", "On a Roll", "Complete Daily Challenges 7 days in a row", 7, d => d.goals.challengeBest);
            // 75 (2.2): "style_5" (Collector, 5 stile sahip ol) STYLE'la birlikte kalktı; kayıttaki durumu kalır
            Add("faces_8", "Arsenal", "Own 8 permanent faces", 8, d => d.ownedFaces.Count);
        }

        private int BossesCleared(ProgressData d, int max)
        {
            var c = run != null ? run.Campaign : null;
            if (c == null || c.planets == null) return 0;
            int n = 0;
            foreach (var pl in c.planets)
                if (pl != null && pl.BossLevel != null && Progression.IsCleared(d, pl.BossLevel)) n++;
            return Mathf.Min(n, max);
        }

        private static int Stars(ProgressData d)
        {
            int n = 0;
            foreach (var l in d.levels) if (l != null) n += Mathf.Clamp(l.bestStars, 0, 3);
            return n;
        }

        private static int BestWave(ProgressData d)
        {
            int n = 0;
            foreach (var e in d.endless) if (e != null) n = Mathf.Max(n, e.bestWave);
            return n;
        }

        private static int FaceMastery(ProgressData d, int tier)
        {
            foreach (var f in d.style.faces) if (f != null && f.mastery >= tier) return 1;
            return 0;
        }
    }
}
