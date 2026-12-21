using System;
using DiceSiege.Combat;
using DiceSiege.Data;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Waves;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiceSiege.Run
{
    /// <summary>
    /// Aktif seviyeyi kurar (24, Design Session #24; 12–23'teki ArenaDirector'ın yerine). Seviye = kampanyadaki gezegen + sıra
    /// (LevelRef) + basamak (0 normal; 1–3 yalnız Meydan Okuma'da: Hard, Very hard, Extreme). Kurar: gezegenin çevresi (18), yerleşim (seviyenin ya da
    /// gezegenin), düşman şeridi, buff ayarı, kurallar (seviyenin kendi kuralları her versiyonda + Meydan Okuma'da gezegenin kuralları ve
    /// basamak çarpanları; RunModifiers.ForLevel) ve dalgalar (seviyenin tarifleri × zorluk değeri, gezegenin akışı).
    /// Koşuyu RunController başlatır; bu sınıf sadece kurar. Açılma kuralları Progression'da.
    /// 49 (sonsuz mod): <see cref="LoadEndless"/> gezegeni arena olarak kurar: gezegenin çevresi, yerleşimi, kuralı, akışı ve
    /// düşman canları; seviye kuralları ve basamak yok; dalgalar EndlessWaves'ten. Seviye yerine arenanın yer tutucu seviyesi
    /// (kimlik "endless_&lt;gezegen&gt;", tarifsiz; koşu boyunca Current).
    /// </summary>
    [DefaultExecutionOrder(-40)]   // spawner ve diğer sistemlerin Start'ından önce seviye kurulu olsun
    public class LevelDirector : MonoBehaviour
    {
        [Tooltip("Gezegenler ve seviyeleri (24).")]
        [SerializeField] private CampaignConfig campaign;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private BuffManager buffs;
        [Tooltip("Kural: draft kart sayısı.")]
        [SerializeField] private DraftController draft;
        [Tooltip("Kural: dükkan fiyatı.")]
        [SerializeField] private ShopController shop;
        [Tooltip("Meydan Okuma basamakları (bütün gezegenler için ortak).")]
        [SerializeField] private TierConfig tiers;
        [Header("Kural hedefleri (15, #5)")]
        [Tooltip("Altın kazancı (Lean Purse).")]
        [SerializeField] private RunWallet wallet;
        [Tooltip("Core'un koşu başındaki canı (Cracked Walls, Siege).")]
        [SerializeField] private Castle castle;
        [Tooltip("Ele dönüş süresi (Heavy Dice) ve Steady eşiği (Shaky Hands).")]
        [SerializeField] private DieThrower thrower;
        [Tooltip("Çarpma hasarı (Armored).")]
        [SerializeField] private DieImpactSystem impact;
        [Tooltip("Yerleşim prefab'ının kurulacağı konteyner ([Arena]).")]
        [SerializeField] private Transform arenaRoot;
        [Header("Çevre (18)")]
        [Tooltip("Çevre prefab'ının kurulacağı konteyner ([Environment]/Visuals).")]
        [SerializeField] private Transform visualsRoot;
        [Tooltip("Ana ışık (renk, şiddet, yön çevreden).")]
        [SerializeField] private Light sun;
        [Tooltip("Arka plan rengi çevreden.")]
        [SerializeField] private Camera viewCamera;
        [Header("Sonsuz mod (49)")]
        [Tooltip("49: sonsuz modun sayıları. Boşsa ya da kapalıysa sonsuz yok.")]
        [SerializeField] private EndlessConfig endless;

        private GameObject _layout;
        private GameObject _layoutPrefab;
        private GameObject _environment;
        private ArenaEnvironment _envConfig;
        private readonly System.Collections.Generic.Dictionary<int, LevelConfig> _endlessLevels = new System.Collections.Generic.Dictionary<int, LevelConfig>();

        public CampaignConfig Campaign => campaign;
        /// <summary>Kurulu seviyenin yeri (gezegen + sıra). 49: sonsuzda None.</summary>
        public LevelRef Ref { get; private set; } = LevelRef.None;
        /// <summary>Kurulu seviye; 49: sonsuzda arenanın yer tutucu seviyesi.</summary>
        public LevelConfig Current => IsEndless ? EndlessLevel(EndlessPlanet) : campaign != null ? campaign.Level(Ref) : null;
        public PlanetConfig Planet => campaign != null ? campaign.Planet(IsEndless ? EndlessPlanet : Ref.planet) : null;
        /// <summary>Global seviye numarası ("LEVEL 12"); kurulu değilse ya da sonsuzda 0.</summary>
        public int Number => campaign != null && !IsEndless ? campaign.Number(Ref) : 0;
        /// <summary>49: sonsuz mod kurulu.</summary>
        public bool IsEndless { get; private set; }
        /// <summary>49: sonsuzun arenası (gezegenin kampanyadaki sırası); sonsuz değilse −1.</summary>
        public int EndlessPlanet { get; private set; } = -1;
        /// <summary>49: sonsuz mod var ve açık (EndlessConfig.enabled).</summary>
        public bool EndlessAvailable => endless != null && endless.enabled;
        public EndlessConfig EndlessSettings => endless;
        /// <summary>Basamak: 0 normal; Meydan Okuma'da 1 Hard, 2 Very hard, 3 Extreme.</summary>
        public int Tier { get; private set; }
        public TierConfig Tiers => tiers;
        /// <summary>En yüksek basamak (TierConfig yoksa 1).</summary>
        public int MaxTier => tiers != null ? tiers.MaxTier : 1;
        /// <summary>Kurulu seviyenin kuralları.</summary>
        public RunModifiers Modifiers { get; private set; } = RunModifiers.Default;
        public GameObject Layout => _layout;
        public GameObject EnvironmentInstance => _environment;

        /// <summary>Yeni seviye kuruldu.</summary>
        public event Action<LevelConfig> LevelLoaded;

        private void Awake()
        {
            if (campaign == null || campaign.TotalLevels == 0) return;
            Apply(campaign.FromNumber(1), 0);
        }

        /// <summary>Seviyeyi basamağıyla kurar. Koşuyu başlatmaz (RunController.Play). Seviye yoksa false.</summary>
        public bool Load(LevelRef r, int tier)
        {
            if (campaign == null || campaign.Level(r) == null) return false;
            Apply(r, tier);
            return true;
        }

        /// <summary>
        /// 49: gezegeni sonsuz modun arenası olarak kurar. Koşuyu başlatmaz (RunController.PlayEndless). Sonsuz kapalıysa ya da
        /// gezegen yoksa false. Açılma (ulaşılan gezegen) RunController'da.
        /// </summary>
        public bool LoadEndless(int planet)
        {
            if (!EndlessAvailable || campaign == null) return false;
            var pl = campaign.Planet(planet);
            if (pl == null || pl.LevelCount == 0) return false;
            var source = new EndlessWaves(pl, endless);
            if (!source.TryGetWave(1, out _, out _, out _)) return false;
            IsEndless = true;
            EndlessPlanet = planet;
            Ref = LevelRef.None;
            Tier = 0;
            var level = EndlessLevel(planet);
            // 36: sahadaki üst sınır, gezegenin kampanyadaki yerine göre (ilk seviyesinin numarası)
            int total = campaign.TotalLevels;
            int first = campaign.Number(new LevelRef(planet, 0));
            float progress = total > 1 ? Mathf.Clamp01((first - 1) / (float)(total - 1)) : 0f;
            Setup(pl, level, pl.layoutPrefab, pl.enemyLaneHalfWidth, RunModifiers.Default, source.SpeedAt(1), source.HpAt(1), progress, source);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[LEVEL] ENDLESS · {0} (hp x{1:0.##}, speed x{2:0.##}, {3} waves per section){4}", pl.displayName, source.HpAt(1),
                source.SpeedAt(1), source.WavesPerSection, PlanetPhysics.IsDefault ? "" : " [" + PlanetPhysics.Describe() + "]"));
            LevelLoaded?.Invoke(level);
            return true;
        }

        /// <summary>49: arenanın yer tutucu seviyesi (kimlik "endless_&lt;gezegen&gt;", ad "Endless", tarifsiz). Bir kez kurulur.</summary>
        public LevelConfig EndlessLevel(int planet)
        {
            if (planet < 0 || campaign == null) return null;
            if (_endlessLevels.TryGetValue(planet, out var lv) && lv != null) return lv;
            var pl = campaign.Planet(planet);
            if (pl == null) return null;
            lv = ScriptableObject.CreateInstance<LevelConfig>();
            lv.name = "Endless_" + pl.id;
            lv.hideFlags = HideFlags.DontSave;
            lv.id = "endless_" + pl.id;
            lv.kind = LevelKind.Normal;
            lv.featureName = "Endless";
            lv.featureText = "The waves never end. How long can you hold?";
            lv.difficulty = 1f;
            lv.sections = System.Array.Empty<LevelSection>();
            lv.rules = System.Array.Empty<ArenaRule>();
            lv.unlockFaces = System.Array.Empty<DiceSiege.Data.Faces.FaceConfig>();
            lv.unlockItems = System.Array.Empty<DiceSiege.Data.Items.DieItemConfig>();
            lv.firstClearCrystals = 0;
            _endlessLevels[planet] = lv;
            return lv;
        }

        private void Apply(LevelRef r, int tier)
        {
            var planet = campaign.Planet(r.planet);
            var level = campaign.Level(r);
            if (planet == null || level == null) return;
            IsEndless = false;   // 49
            EndlessPlanet = -1;
            Ref = r;
            Tier = planet.HasChallengeRules ? Mathf.Clamp(tier, 0, MaxTier) : 0;

            var m = RunModifiers.ForLevel(level.rules, planet.challengeRules, tiers, Tier);
            int total = campaign.TotalLevels;   // 36: sahadaki üst sınır kampanyada ilerledikçe büyür
            float progress = total > 1 ? Mathf.Clamp01((Number - 1) / (float)(total - 1)) : 0f;
            // 27 (K8): gezegenin basamağı (hız, düşman canları) + seviyenin dişi (hız ve can çarpanı)
            // 55 (K3): uzaktan ayarın gezegen çarpanları (dosya yoksa 1; seviye kurulurken okunur, koşu ortasında değişmez)
            float rcHp = Core.RemoteConfig.EnemyHp(planet.id), rcSpeed = Core.RemoteConfig.EnemySpeed(planet.id), rcCount = Core.RemoteConfig.EnemyCount(planet.id);
            Setup(planet, level, level.layoutPrefab != null ? level.layoutPrefab : planet.layoutPrefab,
                level.enemyLaneHalfWidth > 0f ? level.enemyLaneHalfWidth : planet.enemyLaneHalfWidth, m,
                m.EnemySpeed * planet.EnemySpeedScale * level.EnemySpeedScale * rcSpeed, m.EnemyHp * level.EnemyHpScale * rcHp, progress, null, rcCount);
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[LEVEL] LEVEL {0} · {1} {2}/{3} · {4} ({5}, difficulty x{6:0.##}, {7} sections, {8} waves){9}",
                Number, planet.displayName, r.level + 1, planet.LevelCount, level.featureName, level.kind, level.difficulty,
                level.SectionCount, level.WaveCount,
                (Tier > 0 || !m.IsDefault ? " " + (Tier > 0 ? TierConfig.NameOf(Tier).ToUpperInvariant() + " " : "") + "(" + m + ")" : "")
                + (PlanetPhysics.IsDefault ? "" : " [" + PlanetPhysics.Describe() + "]")
                + (rcHp != 1f || rcSpeed != 1f || rcCount != 1f
                    ? string.Format(System.Globalization.CultureInfo.InvariantCulture, " [remote v{0}: hp x{1:0.##}, speed x{2:0.##}, count x{3:0.##}]",
                        Core.RemoteConfig.Version, rcHp, rcSpeed, rcCount)
                    : "")));
            LevelLoaded?.Invoke(level);
        }

        /// <summary>
        /// Seviyeyi ya da sonsuz arenayı sistemlere kurar (24; 49'da ortak): yerleşim, çevre, fizik, kurallar, düşman şeridi ve
        /// çarpanları, buff'lar, draft / dükkan / altın / Core / zar kuralları, dalgalar (seviyenin tarifleri ya da sonsuz kaynak).
        /// </summary>
        private void Setup(PlanetConfig planet, LevelConfig level, GameObject layoutPrefab, float laneHalfWidth, RunModifiers m,
            float enemySpeed, float enemyHp, float progress, EndlessWaves endlessSource, float budgetScale = 1f)
        {
            // yerleşim: seviyeninki, yoksa gezegeninki; aynıysa yeniden kurulmaz
            if (layoutPrefab != _layoutPrefab || (_layout == null && layoutPrefab != null))
            {
                if (_layout != null) Destroy(_layout);
                _layout = null;
                _layoutPrefab = layoutPrefab;
                if (layoutPrefab != null)
                {
                    _layout = Instantiate(layoutPrefab, arenaRoot != null ? arenaRoot : transform);
                    _layout.name = layoutPrefab.name;
                }
            }

            ApplyEnvironment(planet.environment);
            PlanetPhysics.Apply(planet);   // 25: gezegenin fiziği (Crystal Rock: düşük yerçekimi)

            Modifiers = m;
            if (enemies != null)
            {
                enemies.SetLaneHalfWidth(laneHalfWidth);
                enemies.SideBlocks = HasSideBlocks(_layout, enemies.LaneHalfWidth);   // 27: geniş kapı (bloklu düzende daha dar)
                enemies.SetModifiers(enemySpeed, enemyHp);
                enemies.SetHpOverrides(planet.enemyHp);                                      // 27: gezegenin can ayarı
            }
            if (buffs != null)
            {
                buffs.SetConfig(planet.buffs);
                buffs.Disabled = m.NoBuffs;
            }
            if (draft != null) draft.CardCountOverride = m.DraftCards;
            if (shop != null) shop.PriceMultiplier = m.ShopPrices;
            if (wallet != null) wallet.RuleMultiplier = m.GoldGain;
            if (castle != null) castle.StartHpFraction = m.CastleStartHp;
            if (thrower != null)
            {
                thrower.RuleReturnMultiplier = m.ReturnTime;
                thrower.SteadyRuleBonus = m.SteadyRange;
            }
            if (impact != null) impact.RuleMultiplier = m.ImpactDamage;
            if (waves != null)
            {
                waves.SetModifiers(m.WaveBudget * budgetScale, m.PrepTime, m.EliteCount, m.FinalBudget);   // 55: uzaktan ayarın sayı çarpanı
                waves.Progress = progress;
                if (endlessSource != null) waves.SetEndless(level, planet.flow, endlessSource);   // 49
                else waves.SetLevel(level, planet.flow);
            }
        }

        // 25: Physics.gravity proje ayarı: editörde Play bitince değişik kalmasın
        private void OnDestroy() => PlanetPhysics.Reset();

        /// <summary>Gezegenin çevresini kurar (18). Aynı çevre zaten kuruluysa dokunmaz.</summary>
        /// <summary>
        /// 27: düzende kapının altında (z &gt; 12) şeride giren yan blok var mı. Varsa düşmanlar daha dar doğar: kapıdan kale
        /// hattına düz yürüyen düşman bloğun içinden geçmesin.
        /// </summary>
        private static bool HasSideBlocks(GameObject layout, float laneHalfWidth)
        {
            if (layout == null) return false;
            Physics.SyncTransforms();
            foreach (var c in layout.GetComponentsInChildren<Collider>())
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                var b = c.bounds;
                if (b.max.z < 12f) continue;
                float inner = Mathf.Min(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x));
                if (b.min.x < 0f && b.max.x > 0f) inner = 0f;   // ortadaki engel
                if (inner < laneHalfWidth - 0.2f) return true;
            }
            return false;
        }

        private void ApplyEnvironment(ArenaEnvironment env)
        {
            if (env == null || env == _envConfig) return;
            _envConfig = env;
            if (env.prefab != null && visualsRoot != null)
            {
                GameObject keep = null;
                for (int i = visualsRoot.childCount - 1; i >= 0; i--)
                {
                    var child = visualsRoot.GetChild(i).gameObject;
                    if (keep == null && child.name == env.prefab.name) { keep = child; continue; }
                    child.SetActive(false);
                    Destroy(child);
                }
                if (keep == null)
                {
                    keep = Instantiate(env.prefab, visualsRoot);
                    keep.name = env.prefab.name;
                }
                _environment = keep;
            }
            if (sun != null)
            {
                sun.color = env.lightColor;
                sun.intensity = env.lightIntensity;
                sun.transform.rotation = Quaternion.Euler(env.lightEuler);
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = env.ambientColor;
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(env.ambientColor);
            RenderSettings.ambientProbe = probe;
            if (viewCamera != null) viewCamera.backgroundColor = env.cameraBackground;
        }
    }
}
