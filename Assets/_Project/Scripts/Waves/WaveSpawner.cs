using System;
using System.Collections.Generic;
using DiceSiege.Data;
using DiceSiege.Enemies;
using UnityEngine;

namespace DiceSiege.Waves
{
    public enum WavePhase { Countdown, Spawning, Clearing, Intermission, Finished }

    /// <summary>
    /// Dalga akışı: geri sayım → gruplar halinde çıkarma → temizlenmeyi bekleme → (ara: draft) → hazırlık → ...
    /// HoldAfterClear açıksa (07, DraftController) dalga temizlenince Intermission'da beklenir;
    /// BeginPrep çağrılınca hazırlık geri sayımı başlar.
    /// 12 (Design Session #10): dalgalar aktif arenanın tariflerinden kurulur (bölüm × dalga; büyük dalga ve final).
    /// Bütçe tarifin kadrosuna rastgele harcanır; elitler dalganın son grubuyla çıkar. Son dalga temizlenince zafer.
    /// 3b: Heroic kuralları için bütçe çarpanı ve hazırlık süresi; HUD için dalganın toplam düşman sayısı.
    /// 24: dalgalar aktif seviyenin (LevelConfig) tariflerinden, akış gezegenin (LevelFlow); bütçe seviyenin zorluk değeriyle
    /// çarpılır. Boss dalgası seviyenin son dalgası (Final gibi).
    /// 36 (doğuş ritmi): dalga zamana yayılır (küçük gruplar dalga süresine dağıtılır, formasyonlar, sahada üst sınır, saha
    /// boşalınca erken grup, son grup kalabalık, elit ortada). Eski gruplar spreadWaves kapalıyken.
    /// 49 (sonsuz mod): <see cref="SetEndless"/> ile dalgalar seviyenin tariflerinden değil <see cref="EndlessWaves"/>'ten gelir:
    /// dalga sayısı sınırsız, son dalga yok (zafer yok), dalga başında can ve hız çarpanı EnemyManager'a yazılır.
    /// </summary>
    public class WaveSpawner : MonoBehaviour
    {
        [SerializeField] private EnemyManager enemies;

        // 24: seviye ve akış LevelDirector'dan (SetLevel)
        private LevelConfig level;
        private LevelFlow flow = new LevelFlow();
        // 49: sonsuz modun dalga kaynağı (SetEndless); null: seviyenin tarifleri
        private EndlessWaves _endless;

        private readonly Queue<EnemyConfig> _queue = new Queue<EnemyConfig>(128);
        private readonly List<EnemyConfig> _elites = new List<EnemyConfig>(4);
        private float _groupTimer;
        // 27 (geliştiricinin testi): grup kapıdan tek seferde değil, düşman düşman çıkar
        [Tooltip("27: grubun düşmanları arasındaki süre (sn, rastgele aralık); grup ölçeğiyle (büyük dalga) kısalır. " +
                 "Grup aralığı grubun başından sayılır; sıradaki grup bu grup bitince başlar.")]
        [SerializeField] private Vector2 groupStagger = new Vector2(0.2f, 0.4f);
        private int _groupLeft, _groupSpawned;
        private float _staggerTimer, _groupScale = 1f;
        private WaveRecipe _recipe;
        private int _section, _inSection;

        [Header("Doğuş ritmi (36)")]
        [Tooltip("36 (geliştiricinin gözlemi: \"ilk birkaç saniyede hepsi çıkıyor ve dahası gelmiyor\"): dalga zamana yayılır: küçük gruplar " +
                 "dalga süresine dağıtılır, sahada üst sınır, saha boşalınca erken grup, son grup kalabalık. Kapalı: eski gruplar (LevelFlow).")]
        [SerializeField] private bool spreadWaves = true;
        [Tooltip("36 (geliştirici: \"düşman sayısını arttıralım\" → \"İkisi birden\"): bütün dalgaların bütçe çarpanı (seviyenin zorluğu ve " +
                 "kuralların çarpanıyla çarpılır). 1: tariflerdeki gibi.")]
        [SerializeField] private float budgetScale = 1f;
        [Tooltip("Düşman başına ortalama süre (sn): dalga süresi = düşman sayısı × bu × gezegenin temposu (LevelFlow grup aralığı / 2.5), " +
                 "aşağıdaki sınırlarla.")]
        [SerializeField] private float secondsPerEnemy = 1.8f;
        [Tooltip("Dalga süresinin en azı (sn).")]
        [SerializeField] private float minWaveDuration = 5f;
        [Tooltip("Dalga süresinin en çoğu (sn): x normal, y büyük, z final, w boss eskortu.")]
        [SerializeField] private Vector4 maxWaveDuration = new Vector4(22f, 32f, 40f, 40f);
        [Tooltip("Grup büyüklüğü (en az, en çok).")]
        [SerializeField] private Vector2Int spreadGroupSize = new Vector2Int(2, 4);
        [Tooltip("Grup zamanlarının rastgele kayması (grup aralığının oranı, ±).")]
        [SerializeField] private float groupTimeJitter = 0.25f;
        [Tooltip("Son grup (kalabalık an): dalganın bu oranı, en az crowdMin düşman; dalga crowdFrom düşmandan azsa yok.")]
        [SerializeField] private float crowdFraction = 0.2f;
        [SerializeField] private int crowdMin = 4;
        [SerializeField] private int crowdFrom = 8;
        [Tooltip("Sahada üst sınır (x kampanyanın başında, y sonunda): bu kadar düşman varken sıradaki grup bekler (boss sayılmaz).")]
        [SerializeField] private Vector2 fieldCap = new Vector2(8f, 14f);
        [Tooltip("Saha bu kadar süre boş kalınca sıradaki grup hemen gelir (sn).")]
        [SerializeField] private float emptyCallDelay = 1.2f;
        [Tooltip("Formasyon ağırlıkları: x geniş sıra, y iki kanat, z dağınık, w sıkı kama. Son grup (kalabalık) sıra ya da kama.")]
        [SerializeField] private Vector4 formationWeights = new Vector4(3f, 2f, 2f, 1f);
        [Tooltip("Formasyon içinde düşmanlar arası süre (sn): sıra ve kama (dağınık ve kanat: groupStagger).")]
        [SerializeField] private Vector2 lineStagger = new Vector2(0.06f, 0.12f);
        [SerializeField] private Vector2 wedgeStagger = new Vector2(0.12f, 0.2f);

        private struct SpawnGroup { public float time; public int count; public bool crowd; }
        private readonly List<SpawnGroup> _groups = new List<SpawnGroup>(24);
        private readonly List<float> _eliteTimes = new List<float>(4);
        private readonly List<float> _lanes = new List<float>(16);
        private int _nextGroup, _laneIndex;
        /// <summary>
        /// 76 (geliştirici: "overdrive patlayınca … hemen ara ekrana geçiyor … tamamen bitsin sonrasında ara ekrana geçsin"):
        /// true döndükçe son düşman ölse de dalga temizlenmiş sayılmaz (Overdrive zarı havada ya da yörünge saldırısı sürüyor).
        /// Bitince kısa pay (son vuruşun gösterisi), en çok <see cref="MaxClearHold"/> sn (takılmaya karşı).
        /// </summary>
        public static Func<bool> ClearHold;
        private const float MaxClearHold = 8f, ClearTail = 0.6f;
        private float _clearWait, _clearTail = -1f;
        private float _clock, _waveDuration, _emptyTimer;
        private Vector2 _stagger = new Vector2(0.2f, 0.4f);
        private static readonly string[] FormationNames = { "Line", "Wings", "Loose", "Wedge" };

        /// <summary>36: kampanyadaki ilerleme (0 ilk seviye … 1 son); sahadaki üst sınır buna göre (LevelDirector yazar).</summary>
        public float Progress { get; set; }
        /// <summary>36: sahadaki üst sınır (boss sayılmaz).</summary>
        public int CurrentCap => Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(fieldCap.x, fieldCap.y, Mathf.Clamp01(Progress))));
        /// <summary>36 (test): bu dalganın planlanan doğuş süresi ve saati (üst sınırda durur, saha boşalınca ileri atlar).</summary>
        public float WaveDuration => _waveDuration;
        public float WaveClock => _clock;
        /// <summary>36 (test): son grubun formasyonu ve koşu boyunca formasyon sayıları (sıra, kanat, dağınık, kama).</summary>
        public string LastFormation { get; private set; } = "";
        public readonly int[] FormationCounts = new int[4];
        /// <summary>36: gezegenin temposu (LevelFlow grup aralığının ortası / 2.5; 27'de Crystal / Storm yavaş, Frost / Volcanic hızlı).</summary>
        private float Tempo => flow != null ? Mathf.Clamp((flow.groupIntervalMin + flow.groupIntervalMax) * 0.5f / 2.5f, 0.6f, 1.6f) : 1f;

        /// <summary>Kurulu seviye (24); yoksa null.</summary>
        public LevelConfig Level => level;
        /// <summary>Kurulu akış (24: gezegenin).</summary>
        public LevelFlow Flow => flow;
        /// <summary>49: sonsuz mod (dalgalar EndlessWaves'ten, son dalga yok).</summary>
        public bool IsEndless => _endless != null;
        /// <summary>49: sonsuz modun dalga kaynağı; seviyede null.</summary>
        public EndlessWaves Endless => _endless;
        public WavePhase Phase { get; private set; } = WavePhase.Countdown;
        /// <summary>Bir dalga sahada mı (çıkıyor ya da temizlenmesi bekleniyor). Dalga arası, draft ve bitişte false.</summary>
        public bool InWave => Phase == WavePhase.Spawning || Phase == WavePhase.Clearing;
        /// <summary>1..TotalWaves. Koşu başında 0.</summary>
        public int CurrentWave { get; private set; }
        public int TotalWaves => _endless != null ? 0 : level != null ? level.WaveCount : 0;
        /// <summary>49: draft'ın doluluk eğrisinde sayılan dalga sayısı (seviyede toplam dalga, sonsuzda EndlessConfig.fillWaves).</summary>
        public int FillWaves => _endless != null ? _endless.FillWaves : TotalWaves;
        /// <summary>Şu anki (ya da son) dalganın tarifi; koşu başında null.</summary>
        public WaveRecipe CurrentRecipe => _recipe;
        public WaveKind CurrentKind => _recipe != null ? _recipe.kind : WaveKind.Normal;
        /// <summary>Bölüm (1'den); koşu başında 0.</summary>
        public int CurrentSection => _section;
        public int SectionCount => _endless != null ? 0 : level != null ? level.SectionCount : 0;
        /// <summary>Bölümdeki sıra (1'den).</summary>
        public int WaveInSection => _inSection;
        public int WavesInSection => _endless != null ? _endless.WavesPerSection : level != null ? level.WavesInSection(_section) : 0;
        /// <summary>Seviyenin son dalgası mı (tür Final / Boss ya da sonuncu). 49: sonsuzda hiçbir dalga son değil.</summary>
        public bool IsFinal => CurrentWave > 0 && _endless == null && (CurrentKind == WaveKind.Final || CurrentKind == WaveKind.Boss || CurrentWave >= TotalWaves);
        /// <summary>Şu anki dalga boss dalgası mı (24).</summary>
        public bool IsBoss => CurrentWave > 0 && CurrentKind == WaveKind.Boss;
        /// <summary>Şu anki dalga bölümün sonu mu (büyük dalga, final ya da bölümün sonuncusu).</summary>
        public bool IsSectionEnd => CurrentWave > 0 && (CurrentKind != WaveKind.Normal || _inSection >= WavesInSection);
        /// <summary>Geri sayımda kalan süre (sn).</summary>
        public float Countdown { get; private set; }
        /// <summary>Bu dalgada henüz çıkmamış düşman sayısı (elitler dahil).</summary>
        public int PendingCount => _queue.Count + _elites.Count;
        /// <summary>Bu dalganın toplam düşman sayısı (elitler dahil; 3b: HUD ilerleme çubuğu). Koşu başında 0.</summary>
        public int CurrentWaveTotal { get; private set; }
        /// <summary>Bütçe çarpanı (3b: Heroic). Varsayılan 1.</summary>
        public float BudgetMultiplier { get; private set; } = 1f;
        /// <summary>Seviyenin zorluk değeri (24: bütçe çarpanı; kuralların çarpanıyla çarpılır).</summary>
        public float Difficulty => level != null ? Mathf.Max(0.1f, level.difficulty) : 1f;
        /// <summary>Hazırlık süresi (sn); eksi: arenanınki (3b: Heroic).</summary>
        public float PrepOverride { get; private set; } = -1f;
        /// <summary>
        /// Dalga arası hazırlık süresi (sn). 32: gezegenin süresi 3 sn; kuralın süresi (eski Heroic IV, 5 sn) yalnız kısaltabilir.
        /// </summary>
        public float PrepDuration
        {
            get
            {
                float baseline = flow != null ? flow.prepDuration : 3f;
                return PrepOverride >= 0f ? Mathf.Min(PrepOverride, baseline) : baseline;
            }
        }
        /// <summary>False iken akış durur (ör. kale düştü).</summary>
        public bool Running { get; set; } = true;
        /// <summary>True iken temizlenen dalgadan sonra hazırlığa geçmeden Intermission'da beklenir (07: draft).</summary>
        public bool HoldAfterClear { get; set; }

        public event Action<int> WaveStarted;
        public event Action<int> WaveCleared;
        /// <summary>(bölüm) Bölümün son dalgası temizlendi (WaveCleared'dan sonra).</summary>
        public event Action<int> SectionCleared;
        public event Action AllWavesCleared;
        /// <summary>
        /// İki dalga arasındaki hazırlık erken bitirildi ("Start now"); kalan süre (sn). 14: altın bonusu; 32: bonus kalktı
        /// (dalga temizleme bonusuna taşındı), olay ölçüm için duruyor.
        /// </summary>
        public event Action<float> CountdownSkipped;

        private void Start() => ResetRun();

        private void OnEnable() { if (enemies != null) enemies.SplitSpawned += OnSplit; }
        private void OnDisable() { if (enemies != null) enemies.SplitSpawned -= OnSplit; }

        /// <summary>25: bölünen düşmanın parçaları dalganın sayısına eklenir (HUD ilerleme çubuğu).</summary>
        private void OnSplit(EnemyConfig parent, Enemy child)
        {
            if (CurrentWave > 0) CurrentWaveTotal++;
        }

        /// <summary>Seviyeyi ve akışı değiştirir, koşuyu baştan kurar (24: LevelDirector).</summary>
        public void SetLevel(LevelConfig l, LevelFlow f)
        {
            if (l == null) return;
            level = l;
            flow = f ?? new LevelFlow();
            _endless = null;   // 49
            ResetRun();
        }

        /// <summary>
        /// 49: sonsuz modu kurar: <paramref name="l"/> arenanın yer tutucu seviyesi (kimlik, ad; tarifsiz), dalgalar
        /// <paramref name="source"/>'tan, akış gezegeninki. Koşuyu baştan kurar.
        /// </summary>
        public void SetEndless(LevelConfig l, LevelFlow f, EndlessWaves source)
        {
            if (l == null || source == null) return;
            level = l;
            flow = f ?? new LevelFlow();
            _endless = source;
            ResetRun();
        }

        /// <summary>49: dalganın tarifi (seviyeden ya da sonsuzdan).</summary>
        private bool TryGetRecipe(int wave, out int section, out int indexInSection, out WaveRecipe recipe)
        {
            if (_endless != null) return _endless.TryGetWave(wave, out section, out indexInSection, out recipe);
            if (level != null) return level.TryGetWave(wave, out section, out indexInSection, out recipe);
            section = indexInSection = 0;
            recipe = null;
            return false;
        }

        /// <summary>Her elit bu kadar kez çıkar (14: kademe kuralı "Elites ×2").</summary>
        public int EliteMultiplier { get; private set; } = 1;

        /// <summary>15 (#5): son dalganın (Final Assault) ek bütçe çarpanı ("Last Stand" 2). Varsayılan 1.</summary>
        public float FinalBudgetMultiplier { get; private set; } = 1f;

        /// <summary>Koşunun dalga çarpanları (LevelDirector, RunModifiers). SetLevel'dan önce çağrılır.</summary>
        public void SetModifiers(float budget, float prepTime, int eliteMultiplier = 1, float finalBudget = 1f)
        {
            BudgetMultiplier = Mathf.Max(0.1f, budget);
            PrepOverride = prepTime;
            EliteMultiplier = Mathf.Max(1, eliteMultiplier);
            FinalBudgetMultiplier = Mathf.Max(0.1f, finalBudget);
        }

        /// <summary>Sıradaki dalganın tarifi (geri sayım yazısı: "HUGE WAVE in 8"). Yoksa null.</summary>
        public WaveRecipe NextRecipe =>
            TryGetRecipe(CurrentWave + 1, out _, out _, out var r) ? r : null;

        public void ResetRun()
        {
            _queue.Clear();
            _elites.Clear();
            _recipe = null;
            _section = 0;
            _inSection = 0;
            CurrentWave = 0;
            CurrentWaveTotal = 0;
            _groupLeft = 0;
            _groups.Clear();   // 36
            _eliteTimes.Clear();
            _nextGroup = 0;
            _clock = _waveDuration = _emptyTimer = 0f;
            if (enemies != null) enemies.SetPace(1f);   // 27
            Phase = WavePhase.Countdown;
            Countdown = flow != null ? flow.firstWaveDelay : 3f;
            Running = true;
        }

        /// <summary>Hazırlık süresini atlar (test tuşu, "Start now").</summary>
        public void SkipCountdown()
        {
            if (Phase != WavePhase.Countdown) return;
            float left = Countdown;
            Countdown = 0f;
            if (CurrentWave > 0 && left > 0f) CountdownSkipped?.Invoke(left);   // koşu başındaki kısa geri sayım sayılmaz
        }

        /// <summary>Aradan (Intermission) hazırlık geri sayımına geçer (draft bitti).</summary>
        public void BeginPrep()
        {
            if (Phase != WavePhase.Intermission) return;
            Phase = WavePhase.Countdown;
            Countdown = PrepDuration;
        }

        private void Update()
        {
            if (!Running || level == null) return;
            float dt = Time.deltaTime;
            switch (Phase)
            {
                case WavePhase.Countdown:
                    Countdown -= dt;
                    if (Countdown <= 0f) StartNextWave();
                    break;
                case WavePhase.Spawning:
                    if (spreadWaves) TickSpread(dt);   // 36
                    else TickSpawning(dt);
                    break;
                case WavePhase.Clearing:
                    if (enemies.ActiveCount > 0) { _clearWait = 0f; _clearTail = -1f; break; }
                    if (ClearHold != null && _clearWait < MaxClearHold && ClearHold()) { _clearWait += dt; _clearTail = ClearTail; break; }
                    if (_clearTail > 0f) { _clearTail -= dt; break; }
                    _clearWait = 0f;
                    _clearTail = -1f;
                    OnWaveCleared();
                    break;
            }
        }

        private void StartNextWave()
        {
            if (!TryGetRecipe(CurrentWave + 1, out _section, out _inSection, out _recipe))
            {
                Phase = WavePhase.Finished;   // tarif yok: seviye boş ya da bitti
                return;
            }
            CurrentWave++;
            if (enemies != null) enemies.SetPace(_recipe.speedScale > 0f ? _recipe.speedScale : 1f);   // 27: seviye içi hız rampası
            // 49: sonsuzda can ve hız dalga dalga artar (bu dalgada doğanlar)
            if (_endless != null && enemies != null) enemies.SetModifiers(_endless.SpeedAt(CurrentWave), _endless.HpAt(CurrentWave));
            BuildQueue(_recipe, _endless != null ? _recipe.enemies : level.RosterFor(CurrentWave));
            CurrentWaveTotal = _queue.Count + _elites.Count;
            // 24: boss dalgasında boss (elit listesi) dalganın başında çıkar, eskort bütçesi arkasından gelir
            if (_recipe.kind == WaveKind.Boss)
            {
                foreach (var e in _elites) if (e != null) enemies.Spawn(e);
                _elites.Clear();
            }
            Countdown = 0f;
            _groupTimer = 0f;
            _groupLeft = 0;
            if (spreadWaves) PlanSpread();   // 36
            Phase = WavePhase.Spawning;
            WaveStarted?.Invoke(CurrentWave);
        }

        // ------------------------------------------------------------------ 36: doğuş ritmi

        /// <summary>
        /// 36: dalganın planı. Süre = (düşman + elit) × secondsPerEnemy, [minWaveDuration, türün en çoğu] × tempo. Düşmanlar 2–4'lük
        /// gruplara bölünür, gruplar süreye eşit aralıkla (± kayma) dağılır; dalga yeterince büyükse son grup kalabalık (dalganın
        /// sonunda). Elitlerin ilki dalganın ortasında, kalanlar sonda (boss dalgasında boss zaten başta çıktı).
        /// </summary>
        private void PlanSpread()
        {
            _groups.Clear();
            _eliteTimes.Clear();
            _nextGroup = 0;
            _clock = 0f;
            _emptyTimer = 0f;
            _groupLeft = 0;
            int n = _queue.Count;
            int kind = _recipe.kind == WaveKind.Huge ? 1 : _recipe.kind == WaveKind.Final ? 2 : _recipe.kind == WaveKind.Boss ? 3 : 0;
            float maxD = kind == 0 ? maxWaveDuration.x : kind == 1 ? maxWaveDuration.y : kind == 2 ? maxWaveDuration.z : maxWaveDuration.w;
            _waveDuration = Mathf.Clamp((n + _elites.Count) * secondsPerEnemy, minWaveDuration, Mathf.Max(minWaveDuration, maxD)) * Tempo;

            int crowd = n >= crowdFrom ? Mathf.Min(n, Mathf.Max(crowdMin, Mathf.RoundToInt(n * crowdFraction))) : 0;
            int rest = n - crowd;
            var sizes = new List<int>(16);
            int gMin = Mathf.Max(1, spreadGroupSize.x), gMax = Mathf.Max(gMin, spreadGroupSize.y);
            for (int guard = 0; rest > 0 && guard < 256; guard++)
            {
                int g = Mathf.Min(rest, UnityEngine.Random.Range(gMin, gMax + 1));
                sizes.Add(g);
                rest -= g;
            }
            int total = sizes.Count + (crowd > 0 ? 1 : 0);
            float step = total > 1 ? _waveDuration / (total - 1) : 0f;
            for (int k = 0; k < sizes.Count; k++)
            {
                float t = step * k;
                if (k > 0 && k < total - 1) t += UnityEngine.Random.Range(-groupTimeJitter, groupTimeJitter) * step;
                _groups.Add(new SpawnGroup { time = Mathf.Max(0f, t), count = sizes[k] });
            }
            if (crowd > 0) _groups.Add(new SpawnGroup { time = _waveDuration, count = crowd, crowd = true });
            for (int i = 0; i < _elites.Count; i++) _eliteTimes.Add(i == 0 && n > 0 ? _waveDuration * 0.5f : _waveDuration);
        }

        /// <summary>
        /// 36: saat yalnız sahada üst sınırın altındayken ilerler; saha emptyCallDelay boyunca boşsa sıradaki gruba atlar. Grup, saati
        /// geldiğinde ve saha sınırın altındayken başlar, sonra (yalnız maxAlive'a bakarak) tamamlanır. Elitler zamanında (sınırsız).
        /// </summary>
        private void TickSpread(float dt)
        {
            int alive = 0;
            var act = enemies.Active;
            for (int i = 0; i < act.Count; i++) if (act[i] != null && act[i].IsAlive && act[i].Config.boss == null) alive++;
            bool capped = alive >= CurrentCap;
            if (!capped) _clock += dt;

            if (alive == 0 && _groupLeft <= 0)
            {
                _emptyTimer += dt;
                if (_emptyTimer >= emptyCallDelay)
                {
                    _emptyTimer = 0f;
                    float next = float.MaxValue;
                    if (_nextGroup < _groups.Count) next = _groups[_nextGroup].time;
                    for (int i = 0; i < _eliteTimes.Count; i++) next = Mathf.Min(next, _eliteTimes[i]);
                    if (next < float.MaxValue && next > _clock) _clock = next;
                }
            }
            else _emptyTimer = 0f;

            for (int i = _elites.Count - 1; i >= 0; i--)
            {
                if (i >= _eliteTimes.Count || _clock < _eliteTimes[i]) continue;
                if (_elites[i] != null) enemies.Spawn(_elites[i]);
                _elites.RemoveAt(i);
                _eliteTimes.RemoveAt(i);
            }

            if (_groupLeft <= 0 && _queue.Count > 0 && !capped)
            {
                if (_nextGroup >= _groups.Count) _groups.Add(new SpawnGroup { time = _clock, count = _queue.Count });   // yuvarlama artığı
                if (_clock >= _groups[_nextGroup].time)
                {
                    var g = _groups[_nextGroup++];
                    _groupLeft = Mathf.Min(g.count, _queue.Count);
                    BuildFormation(_groupLeft, g.crowd);
                    _staggerTimer = 0f;
                }
            }

            if (_groupLeft > 0)
            {
                _staggerTimer -= dt;
                if (_staggerTimer <= 0f && _queue.Count > 0 && enemies.ActiveCount < flow.maxAlive)
                {
                    enemies.Spawn(_queue.Dequeue(), _laneIndex < _lanes.Count ? _lanes[_laneIndex] : float.NaN);
                    _laneIndex++;
                    _groupLeft--;
                    _staggerTimer = UnityEngine.Random.Range(_stagger.x, _stagger.y);
                }
                if (_queue.Count == 0) _groupLeft = 0;
            }

            if (_queue.Count == 0 && _groupLeft <= 0 && _elites.Count == 0) Phase = WavePhase.Clearing;
        }

        /// <summary>
        /// 36: grubun hizaları (kapıda x). Sıra: bütün genişliğe eşit; kanat: iki yanda kümeler; dağınık: rastgele; kama: bir noktanın
        /// çevresinde sıkı (bilerek toplu vuruş anı). Kalabalık son grup sıra ya da kama.
        /// </summary>
        private void BuildFormation(int m, bool crowd)
        {
            _lanes.Clear();
            _laneIndex = 0;
            float w = Mathf.Max(0.5f, enemies.SpawnSpan);
            int f;
            if (crowd) f = UnityEngine.Random.value < 0.5f ? 0 : 3;
            else
            {
                var fw = formationWeights;
                float sum = Mathf.Max(1e-4f, fw.x + fw.y + fw.z + fw.w);
                float r = UnityEngine.Random.value * sum;
                f = r < fw.x ? 0 : r < fw.x + fw.y ? 1 : r < fw.x + fw.y + fw.z ? 2 : 3;
            }
            switch (f)
            {
                case 0:
                    for (int i = 0; i < m; i++) _lanes.Add(-w + (i + 0.5f) * 2f * w / m + UnityEngine.Random.Range(-0.25f, 0.25f));
                    for (int i = _lanes.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); float t = _lanes[i]; _lanes[i] = _lanes[j]; _lanes[j] = t; }
                    _stagger = lineStagger;
                    break;
                case 1:
                    float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                    for (int i = 0; i < m; i++) { _lanes.Add(side * w * 0.65f + UnityEngine.Random.Range(-0.6f, 0.6f)); side = -side; }
                    _stagger = groupStagger;
                    break;
                case 2:
                    for (int i = 0; i < m; i++) _lanes.Add(UnityEngine.Random.Range(-w, w));
                    _stagger = groupStagger;
                    break;
                default:
                    float c = w > 1f ? UnityEngine.Random.Range(-(w - 1f), w - 1f) : 0f;
                    for (int i = 0; i < m; i++)
                    {
                        int ring = (i + 1) / 2;
                        float sgn = i % 2 == 1 ? -1f : 1f;
                        _lanes.Add(c + (i == 0 ? 0f : sgn * ring * 0.6f) + UnityEngine.Random.Range(-0.12f, 0.12f));
                    }
                    _stagger = wedgeStagger;
                    break;
            }
            for (int i = 0; i < _lanes.Count; i++) _lanes[i] = Mathf.Clamp(_lanes[i], -w, w);
            LastFormation = FormationNames[f];
            FormationCounts[f]++;
        }

        private void TickSpawning(float dt)
        {
            _groupTimer -= dt;
            if (_groupLeft <= 0)
            {
                if (_groupTimer > 0f) return;
                // yeni grup: boyu ve sıradaki grubun zamanı grubun başında belirlenir
                _groupScale = _recipe != null ? Mathf.Max(0.1f, _recipe.groupScale) : 1f;
                _groupLeft = Mathf.Max(1, Mathf.RoundToInt(UnityEngine.Random.Range(flow.groupSizeMin, flow.groupSizeMax + 1) * _groupScale));
                _groupSpawned = 0;
                _staggerTimer = 0f;
                _groupTimer = UnityEngine.Random.Range(flow.groupIntervalMin, flow.groupIntervalMax) / _groupScale;
            }

            _staggerTimer -= dt;
            if (_staggerTimer > 0f) return;
            if (_queue.Count > 0 && enemies.ActiveCount < flow.maxAlive)
            {
                enemies.Spawn(_queue.Dequeue());
                _groupLeft--;
                _groupSpawned++;
                _staggerTimer = UnityEngine.Random.Range(groupStagger.x, groupStagger.y) / _groupScale;
            }
            else if (_queue.Count > 0)
            {
                // tavan dolu: grup biter; hiç çıkamadıysa kısa aralıkla tekrar denenir
                _groupLeft = 0;
                if (_groupSpawned == 0) _groupTimer = 0.5f;
                return;
            }

            if (_queue.Count == 0)
            {
                // elitler son grupla (tavana takılmaz: bir iki birim)
                _groupLeft = 0;
                foreach (var e in _elites) if (e != null) enemies.Spawn(e);
                _elites.Clear();
                Phase = WavePhase.Clearing;
            }
        }

        private void OnWaveCleared()
        {
            bool final = IsFinal;
            bool sectionEnd = IsSectionEnd;
            // önce yeni aşama, sonra olay: dinleyiciler güncel aşamayı görür
            if (final) Phase = WavePhase.Finished;
            else if (HoldAfterClear) Phase = WavePhase.Intermission;
            else
            {
                Phase = WavePhase.Countdown;
                Countdown = PrepDuration;
            }
            WaveCleared?.Invoke(CurrentWave);
            if (sectionEnd) SectionCleared?.Invoke(_section);
            if (final) AllWavesCleared?.Invoke();
        }

        /// <summary>
        /// Bütçeyi ağırlıklı kadroya harcar (ağırlık adet üzerinden). Bütçe en ucuz uygun birime yetmeyince durur.
        /// Elitler ayrı listede, dalganın son grubuyla çıkar.
        /// </summary>
        private void BuildQueue(WaveRecipe recipe, WaveEnemyEntry[] list)
        {
            _queue.Clear();
            _elites.Clear();
            if (recipe.elites != null)
                foreach (var e in recipe.elites)
                    for (int k = 0; e != null && k < EliteMultiplier; k++) _elites.Add(e);   // 14: kademe
            if (list == null || list.Length == 0) return;

            // 15 (#5): Last Stand; 24: seviyenin zorluk değeri
            float remaining = recipe.budget * Difficulty * BudgetMultiplier * Mathf.Max(0.1f, budgetScale) * (IsFinal ? FinalBudgetMultiplier : 1f);   // 36: budgetScale
            while (true)
            {
                float total = 0f;
                foreach (var en in list)
                    if (Eligible(en, remaining)) total += en.weight;
                if (total <= 0f) break;

                // son uygun aday yedek: kayan nokta hatasında da mutlaka biri seçilir
                EnemyConfig chosen = null;
                float pick = UnityEngine.Random.value * total;
                foreach (var en in list)
                {
                    if (!Eligible(en, remaining)) continue;
                    chosen = en.enemy;
                    pick -= en.weight;
                    if (pick <= 0f) break;
                }
                _queue.Enqueue(chosen);
                remaining -= Cost(chosen);
            }
        }

        // 75 (Ö1): maliyet gezegenin ayarından (EnemyManager.CostOf); yoksa config'teki budgetCost
        private int Cost(EnemyConfig e) => enemies != null ? enemies.CostOf(e) : (e != null ? e.budgetCost : 0);

        private bool Eligible(WaveEnemyEntry en, float remaining)
        {
            if (en.enemy == null || en.weight <= 0f) return false;
            int c = Cost(en.enemy);
            return c > 0 && c <= remaining;
        }
    }
}
