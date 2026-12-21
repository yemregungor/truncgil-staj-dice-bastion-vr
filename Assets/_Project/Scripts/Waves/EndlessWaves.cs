using System.Collections.Generic;
using System.Globalization;
using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Waves
{
    /// <summary>
    /// 49 (Design Session #49): sonsuz modun dalga üreticisi. Arena = gezegen (K1). Dalga n'nin tarifi o anda kurulur:
    /// <list type="bullet">
    /// <item>Kadro: gezegenin normal seviyeleri sırayla (kampanyadaki tanıtım sırası); her <c>wavesPerRosterStep</c> dalgada bir
    /// sonraki seviyenin son bölümünün kadrosu (boss'lar hariç; K3: boss yok).</item>
    /// <item>Bütçe: taban + dalga × artış; her bölümün son dalgası büyük dalga (bütçe ve grup çarpanı, elitler).</item>
    /// <item>Elitler: büyük dalgada, o ana kadar tanıtılmış elitlerden sırayla; sayısı her 10 dalgada bir artar.</item>
    /// <item>Can ve hız: dalga başında EnemyManager'a yazılır (WaveSpawner): can bileşik artar, hız tavana kadar; yürüyüş temposu
    /// ilk dalgalarda seviyelerdeki gibi düşük başlar (<see cref="EndlessConfig.PaceAt"/>).</item>
    /// </list>
    /// Son dalga yok (zafer yok); koşu yenilgiyle ya da menüye dönüşle biter. Tarifler bir kez kurulur, koşu boyunca aynı kalır.
    /// </summary>
    public class EndlessWaves
    {
        public PlanetConfig Planet { get; }
        public EndlessConfig Config { get; }

        private readonly List<LevelConfig> _levels = new List<LevelConfig>(8);
        private readonly List<WaveRecipe> _cache = new List<WaveRecipe>(64);
        private readonly float _startHp, _startSpeed, _speedCap;

        public EndlessWaves(PlanetConfig planet, EndlessConfig config)
        {
            Planet = planet;
            Config = config;
            float minHp = float.MaxValue, maxSpeed = 0f;
            if (planet != null && planet.levels != null)
                foreach (var lv in planet.levels)
                {
                    if (lv == null || lv.IsBoss || lv.sections == null || lv.sections.Length == 0) continue;
                    _levels.Add(lv);
                    minHp = Mathf.Min(minHp, lv.EnemyHpScale);
                    maxSpeed = Mathf.Max(maxSpeed, lv.EnemySpeedScale);
                }
            if (_levels.Count == 0) { minHp = 1f; maxSpeed = 1f; }
            float planetSpeed = planet != null ? planet.EnemySpeedScale : 1f;
            _startHp = minHp * (config != null ? config.startHpScale : 1f);
            _startSpeed = planetSpeed * (_levels.Count > 0 ? _levels[0].EnemySpeedScale : 1f);
            _speedCap = planetSpeed * (maxSpeed + (config != null ? config.speedCapOverMax : 0.1f));
        }

        public int WavesPerSection => Config != null ? Mathf.Max(2, Config.wavesPerSection) : 5;
        public int FillWaves => Config != null ? Mathf.Max(1, Config.fillWaves) : 12;

        /// <summary>Dalganın can çarpanı (EnemyManager.HpMultiplier).</summary>
        public float HpAt(int wave) => _startHp * Mathf.Pow(Config != null ? Mathf.Max(1f, Config.hpGrowth) : 1.04f, Mathf.Max(0, wave - 1));

        /// <summary>Dalganın hız çarpanı (EnemyManager.SpeedMultiplier; gezegenin hızı dahil).</summary>
        public float SpeedAt(int wave) =>
            Mathf.Min(_speedCap, _startSpeed + (Config != null ? Config.speedPerWave : 0.01f) * Mathf.Max(0, wave - 1));

        /// <summary>Dalganın tarifi. Dalga 1'den; geçersizse false.</summary>
        public bool TryGetWave(int wave, out int section, out int indexInSection, out WaveRecipe recipe)
        {
            section = 0;
            indexInSection = 0;
            recipe = null;
            if (wave < 1 || _levels.Count == 0 || Config == null) return false;
            int per = WavesPerSection;
            section = (wave - 1) / per + 1;
            indexInSection = (wave - 1) % per + 1;
            while (_cache.Count < wave) _cache.Add(Build(_cache.Count + 1));
            recipe = _cache[wave - 1];
            return recipe != null;
        }

        /// <summary>Dalga n'de kadroyu veren seviyenin sırası (gezegenin normal seviyeleri içinde, 0'dan).</summary>
        public int RosterLevelAt(int wave) =>
            Mathf.Clamp((Mathf.Max(1, wave) - 1) / Mathf.Max(1, Config != null ? Config.wavesPerRosterStep : 3), 0, Mathf.Max(0, _levels.Count - 1));

        private WaveRecipe Build(int wave)
        {
            bool huge = Config.IsHuge(wave);
            int li = RosterLevelAt(wave);
            var r = new WaveRecipe
            {
                kind = huge ? WaveKind.Huge : WaveKind.Normal,
                budget = Config.BudgetAt(wave) * (huge ? Config.hugeBudgetScale : 1f),
                enemies = Roster(_levels[li]),
                groupScale = huge ? Config.hugeGroupScale : 1f,
                speedScale = Config.PaceAt(wave)   // seviyelerdeki tempo rampası (27) gibi
            };
            int eliteCount = Config.ElitesAt(wave);
            var pool = ElitePool(li);
            if (eliteCount > 0 && pool.Count > 0)
            {
                var el = new EnemyConfig[eliteCount];
                int start = Mathf.Max(0, wave / WavesPerSection - 2);   // ilk iki büyük dalga ilk elitle; sonra sıra değişir (bot ölçümü: 10. dalgada Elite Shield Tank duvardı)
                for (int k = 0; k < eliteCount; k++) el[k] = pool[(start + k) % pool.Count];
                r.elites = el;
            }
            else r.elites = System.Array.Empty<EnemyConfig>();
            return r;
        }

        /// <summary>Seviyenin son bölümünün kadrosu (boss'lar ve ağırlıksızlar hariç); yoksa ilk dolu bölümünki.</summary>
        private static WaveEnemyEntry[] Roster(LevelConfig lv)
        {
            var list = new List<WaveEnemyEntry>(8);
            for (int s = lv.sections.Length - 1; s >= 0 && list.Count == 0; s--)
            {
                var sec = lv.sections[s];
                if (sec == null || sec.roster == null) continue;
                foreach (var e in sec.roster)
                    if (e.enemy != null && e.weight > 0f && !IsBoss(e.enemy)) list.Add(e);
            }
            return list.ToArray();
        }

        /// <summary>0..li seviyelerinin dalgalarındaki elitler, ilk görünüş sırasıyla (boss'lar hariç).</summary>
        private List<EnemyConfig> ElitePool(int li)
        {
            var pool = new List<EnemyConfig>(4);
            for (int i = 0; i <= li && i < _levels.Count; i++)
                foreach (var sec in _levels[i].sections)
                {
                    if (sec == null || sec.waves == null) continue;
                    foreach (var w in sec.waves)
                    {
                        if (w == null || w.elites == null) continue;
                        foreach (var e in w.elites)
                            if (e != null && !IsBoss(e) && !pool.Contains(e)) pool.Add(e);
                    }
                }
            return pool;
        }

        private static bool IsBoss(EnemyConfig e) => e.isBoss || e.boss != null;

        /// <summary>Test / günlük: "w12 Normal budget 140 x1.6 hp x1.54 speed x1.11 [Infantry 6, Raider 2…] elites []".</summary>
        public string Describe(int wave)
        {
            if (!TryGetWave(wave, out _, out _, out var r)) return "w" + wave + " -";
            var sb = new System.Text.StringBuilder();
            sb.Append(string.Format(CultureInfo.InvariantCulture, "w{0} {1} budget {2:0} hp x{3:0.00} speed x{4:0.00} pace {5:0.00} L{6} [",
                wave, r.kind, r.budget, HpAt(wave), SpeedAt(wave), r.speedScale, _levels[RosterLevelAt(wave)].name));
            for (int i = 0; i < r.enemies.Length; i++)
                sb.Append(i > 0 ? ", " : "").Append(r.enemies[i].enemy.name).Append(' ').Append(r.enemies[i].weight.ToString("0.#", CultureInfo.InvariantCulture));
            sb.Append("] elites [");
            for (int i = 0; i < r.elites.Length; i++) sb.Append(i > 0 ? ", " : "").Append(r.elites[i].name);
            sb.Append(']');
            return sb.ToString();
        }
    }
}
