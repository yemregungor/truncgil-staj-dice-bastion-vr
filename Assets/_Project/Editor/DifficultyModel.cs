using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DiceSiege.Combat;
using DiceSiege.Data;
using DiceSiege.Data.Bosses;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEditor;
using UnityEngine;

namespace DiceSiege.EditorTools
{
    // =====================================================================================================================
    // 51 (Design Session #51, Plan 2 Adım 1): zorluk modeli ("akış modeli"). Yalnız editör, build'e girmez.
    //
    // Seviyeyi saniye saniye oynatır: düşmanlar oyunun dalga planıyla (WaveSpawner'ın BuildQueue + PlanSpread + TickSpread'inin
    // kopyası) doğar ve yürür; bir oyuncu profili zarları atar; yetişilemeyen düşman barikata varır ve kaleye vurur.
    // Oyunun bütün sayıları varlıklardan ve sahneden okunur (seviyeler, gezegenler, düşmanlar, boss'lar, kurallar, WaveSpawner,
    // Castle, EnemyManager, DieThrower, Market düğümleri, düşmanların darbe anı); kopyalanmaz. Oyuncu tarafı profilden
    // (Docs/Balance/difficulty_profiles.json; botlara göre ayarlandı, LOG 51).
    //
    // Zorluk sayısı ("gereken güç", Z): bu seviyede kalenin yalnız yarısını kaybetmek için ortalama oyuncunun atış hızının kaçı
    // gerekir. Z = 1: ortalama oyuncu kalenin tam yarısını kaybeder. Z = 0.7: %30 daha yavaş atan biri de yarısını kaybeder (kolay).
    // Z = 1.3: %30 daha hızlı atmak gerekir (zor). Hasar değil hız ölçeklenir: çarpma eşikleri profilin gerçek hasarıyla sayılır.
    // Kale hasarı kayıptan sonra da sayılır (ölçü sürekli kalsın).
    //
    // 75 (3.5, 24.11.2026): 2.0 için yalnız kod eşitlendi (gezegenin dalga maliyeti, EnemyManager.CostOf). Profiller (1.x, LOG 51)
    // 2.0'a KALİBRE DEĞİL: Overdrive (yörünge saldırısı), Çift / Üçlü ve 12 yüz modelde yok; gezegen katsayısıyla oturtma denemesinde
    // Home Moon ve Volcanic botların hasarına inmedi (hızlı düşmanlar sızıyor). 2.0'da denge kararı bot kampanyasıyla
    // (BalanceCampaign) verilir; model yeniden kurulana kadar sayıları yalnız göreli okunmalı (LOG 75 "3.5").
    // =====================================================================================================================

    // ------------------------------------------------------------------ profil dosyası

    [Serializable]
    public class DmKV
    {
        public string key;
        public float value;
        public DmKV() { }
        public DmKV(string k, float v) { key = k; value = v; }
    }

    [Serializable]
    public class DmProfile
    {
        public string name = "avg";
        public string label = "Ortalama";
        [Tooltip("Zar ele döndükten sonra atışa kadar (sn; karar + sürükleme).")] public float aim = 0.9f;
        [Tooltip("Atıştan çarpmaya (sn).")] public float flight = 0.8f;
        [Tooltip("Atıştan yüzün belli olmasına (sn).")] public float resolve = 1.6f;
        public float pGround = 0.85f, pFast = 0.6f, pFlying = 0.5f;
        [Tooltip("Zarın yolundaki başka düşmana da değme olasılığı.")] public float pPass = 0.35f;
        [Tooltip("Zarın hedeften sonra kapıya doğru yuvarlandığı yol (m).")] public float roll = 6f;
        [Tooltip("Dolu bir yüzün ortalama alan hasarı (seviyenin başında).")] public float face0 = 18f;
        public float faceGrowth = 1f, faceRadius = 2f, steady = 0.35f, fill0 = 0.35f, fill1 = 0.9f;
        public float priorityRanged = 0.5f, bossNear = 6f;
        [Tooltip("Hasar çarpanı seviyenin başında ve seviye içindeki artışı (dükkân, draft, yüz seviyeleri).")]
        public float dmg0 = 1f, dmgRamp = 0.4f;
        [Tooltip("Dükkân tamiri: dalga arasında Core bu oranın altındaysa tamir alır (botun RepairBelow'u); seviye başına en çok repairs kez (altınla sınırlı, ortalama).")]
        public float repairBelow = 0.55f, repairs = 3f;
        [Tooltip("Seviyeye girerken toplam Market seviyesi (dizin = seviye no − 1).")]
        public float[] market = new float[0];

        public float MarketAt(int levelNumber)
        {
            if (market == null || market.Length == 0) return 0f;
            return market[Mathf.Clamp(levelNumber - 1, 0, market.Length - 1)];
        }

        public DmProfile Clone() => (DmProfile)MemberwiseClone();
    }

    [Serializable]
    public class DmProfileSet
    {
        public string note;
        public string source;
        [Tooltip("Modelin kalibrasyondaki hatası: seviye başına kale hasarının (azami canın oranı, kayba kadar) bota göre ortalama mutlak farkı.")]
        public float errorMargin;
        public List<DmKV> planetPower = new List<DmKV>();   // gezegen başına hasar çarpanı
        public List<DmKV> groupHit = new List<DmKV>();
        public List<DmKV> metaWeights = new List<DmKV>();
        public List<DmProfile> profiles = new List<DmProfile>();

        public const string DefaultPath = "Docs/Balance/difficulty_profiles.json";

        public static float Get(List<DmKV> list, string key, float fallback)
        {
            if (list != null)
                foreach (var kv in list)
                    if (kv != null && kv.key == key) return kv.value;
            return fallback;
        }

        public DmProfile Profile(string name) => profiles.FirstOrDefault(p => p.name == name) ?? profiles.FirstOrDefault();

        public static DmProfileSet Load(string path = DefaultPath)
        {
            string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, path);
            if (!File.Exists(full)) return null;
            return JsonUtility.FromJson<DmProfileSet>(File.ReadAllText(full));
        }
    }

    // ------------------------------------------------------------------ "ne olur" değişiklikleri (yalnız modelde)

    [Serializable]
    public class DmEdit
    {
        [Serializable]
        public class WaveDelta
        {
            public int wave;            // 1'den
            public EnemyConfig enemy;
            public int count;           // + ekle, − çıkar (planda varsa)
        }

        [Serializable]
        public class EnemyScale
        {
            public EnemyConfig enemy;
            public float hp = 1f, speed = 1f;
        }

        public List<WaveDelta> deltas = new List<WaveDelta>();
        public List<EnemyScale> scales = new List<EnemyScale>();
        public float difficulty = 1f;   // seviyenin zorluk değeri (bütçe) çarpanı
        public float hp = 1f;           // bütün düşmanların canı
        public float speed = 1f;        // bütün düşmanların hızı

        public bool IsEmpty => deltas.Count == 0 && scales.Count == 0 && Mathf.Approximately(difficulty, 1f) &&
                               Mathf.Approximately(hp, 1f) && Mathf.Approximately(speed, 1f);

        public float HpOf(EnemyConfig e)
        {
            float m = hp;
            foreach (var s in scales) if (s.enemy == e) m *= s.hp;
            return m;
        }

        public float SpeedOf(EnemyConfig e)
        {
            float m = speed;
            foreach (var s in scales) if (s.enemy == e) m *= s.speed;
            return m;
        }

        public DmEdit Clone()
        {
            var c = new DmEdit { difficulty = difficulty, hp = hp, speed = speed };
            foreach (var d in deltas) c.deltas.Add(new WaveDelta { wave = d.wave, enemy = d.enemy, count = d.count });
            foreach (var s in scales) c.scales.Add(new EnemyScale { enemy = s.enemy, hp = s.hp, speed = s.speed });
            return c;
        }
    }

    // ------------------------------------------------------------------ rastgelelik (planın oyunla birebir testi için ikisi)

    public interface IDmRng
    {
        float Value();
        int Range(int minInclusive, int maxExclusive);
        float Range(float min, float max);
    }

    public sealed class DmSysRng : IDmRng
    {
        private readonly System.Random _r;
        public DmSysRng(int seed) { _r = new System.Random(seed); }
        public float Value() => (float)_r.NextDouble();
        public int Range(int a, int b) => b <= a ? a : _r.Next(a, b);
        public float Range(float a, float b) => a + (b - a) * (float)_r.NextDouble();
    }

    /// <summary>UnityEngine.Random (oyunun kendi üreteci; yalnız dalga planının oyunla birebir testinde).</summary>
    public sealed class DmUnityRng : IDmRng
    {
        public float Value() => UnityEngine.Random.value;
        public int Range(int a, int b) => UnityEngine.Random.Range(a, b);
        public float Range(float a, float b) => UnityEngine.Random.Range(a, b);
    }

    // ------------------------------------------------------------------ oyunun verisi

    public sealed class DmGame
    {
        public CampaignConfig Campaign;
        public TierConfig Tiers;
        public ImpactConfig Impact;
        public ThrowConfig Throw;
        public readonly List<LevelConfig> Levels = new List<LevelConfig>();
        public readonly List<PlanetConfig> PlanetOfLevel = new List<PlanetConfig>();
        public readonly List<MetaNodeConfig> MetaNodes = new List<MetaNodeConfig>();
        public readonly Dictionary<EnemyConfig, float> AttackImpact = new Dictionary<EnemyConfig, float>();

        // sahne
        public float DoorZ = 21f, FrontZ = 2.4f, CastleMaxHp = 100f, CastleHalfWidth = 5f, SpawnHalfWidth = 4f, SpawnEdgeMargin = 0.5f;
        public int BaseDice = 2;
        public float RepairAmount = 30f;   // EconomyConfig.repairAmount (dükkân tamiri)
        // WaveSpawner
        public float BudgetScale = 1.2f, SecondsPerEnemy = 1.5f, MinWaveDuration = 5f, GroupTimeJitter = 0.25f, CrowdFraction = 0.2f,
            EmptyCallDelay = 1.2f;
        public Vector4 MaxWaveDuration = new Vector4(22, 32, 40, 40), FormationWeights = new Vector4(3, 2, 2, 1);
        public int CrowdMin = 4, CrowdFrom = 8;
        public Vector2Int SpreadGroupSize = new Vector2Int(2, 4);
        public Vector2 FieldCap = new Vector2(12, 20), GroupStagger = new Vector2(0.2f, 0.4f), LineStagger = new Vector2(0.06f, 0.12f),
            WedgeStagger = new Vector2(0.12f, 0.2f);

        public int Total => Levels.Count;
        public LevelConfig Level(int number) => number >= 1 && number <= Levels.Count ? Levels[number - 1] : null;
        public PlanetConfig Planet(int number) => number >= 1 && number <= Levels.Count ? PlanetOfLevel[number - 1] : null;
        public int NumberOf(LevelConfig l) => Levels.IndexOf(l) + 1;

        /// <summary>Oyunun verisini okur. Main sahnesi açık olmalı (WaveSpawner, Castle, EnemyManager, DieThrower, MetaSystem).</summary>
        public static DmGame Load(out string error)
        {
            error = null;
            var g = new DmGame();
            g.Campaign = FindAsset<CampaignConfig>();
            g.Tiers = FindAsset<TierConfig>();
            g.Impact = FindAsset<ImpactConfig>();
            g.Throw = FindAsset<ThrowConfig>();
            if (g.Campaign == null || g.Impact == null || g.Throw == null) { error = "Campaign / ImpactConfig / ThrowConfig bulunamadı."; return null; }
            foreach (var p in g.Campaign.planets)
            {
                if (p == null || p.levels == null) continue;
                foreach (var l in p.levels)
                {
                    if (l == null) continue;
                    g.Levels.Add(l);
                    g.PlanetOfLevel.Add(p);
                }
            }

            var spawner = UnityEngine.Object.FindFirstObjectByType<WaveSpawner>(FindObjectsInactive.Include);
            var castle = UnityEngine.Object.FindFirstObjectByType<Castle>(FindObjectsInactive.Include);
            var em = UnityEngine.Object.FindFirstObjectByType<EnemyManager>(FindObjectsInactive.Include);
            var thrower = UnityEngine.Object.FindFirstObjectByType<DieThrower>(FindObjectsInactive.Include);
            var meta = UnityEngine.Object.FindFirstObjectByType<MetaSystem>(FindObjectsInactive.Include);
            if (spawner == null || castle == null || em == null || thrower == null) { error = "Main sahnesi açık değil (WaveSpawner / Castle / EnemyManager / DieThrower)."; return null; }

            var so = new SerializedObject(spawner);
            g.BudgetScale = F(so, "budgetScale", g.BudgetScale);
            g.SecondsPerEnemy = F(so, "secondsPerEnemy", g.SecondsPerEnemy);
            g.MinWaveDuration = F(so, "minWaveDuration", g.MinWaveDuration);
            g.GroupTimeJitter = F(so, "groupTimeJitter", g.GroupTimeJitter);
            g.CrowdFraction = F(so, "crowdFraction", g.CrowdFraction);
            g.EmptyCallDelay = F(so, "emptyCallDelay", g.EmptyCallDelay);
            g.CrowdMin = I(so, "crowdMin", g.CrowdMin);
            g.CrowdFrom = I(so, "crowdFrom", g.CrowdFrom);
            var p4 = so.FindProperty("maxWaveDuration"); if (p4 != null) g.MaxWaveDuration = p4.vector4Value;
            p4 = so.FindProperty("formationWeights"); if (p4 != null) g.FormationWeights = p4.vector4Value;
            var pi = so.FindProperty("spreadGroupSize"); if (pi != null) g.SpreadGroupSize = pi.vector2IntValue;
            var p2 = so.FindProperty("fieldCap"); if (p2 != null) g.FieldCap = p2.vector2Value;
            p2 = so.FindProperty("groupStagger"); if (p2 != null) g.GroupStagger = p2.vector2Value;
            p2 = so.FindProperty("lineStagger"); if (p2 != null) g.LineStagger = p2.vector2Value;
            p2 = so.FindProperty("wedgeStagger"); if (p2 != null) g.WedgeStagger = p2.vector2Value;

            var sc = new SerializedObject(castle);
            g.CastleMaxHp = F(sc, "maxHp", g.CastleMaxHp);
            g.FrontZ = castle.FrontZ;

            var se = new SerializedObject(em);
            g.CastleHalfWidth = F(se, "castleHalfWidth", g.CastleHalfWidth);
            g.SpawnHalfWidth = F(se, "spawnHalfWidth", g.SpawnHalfWidth);
            g.SpawnEdgeMargin = F(se, "spawnEdgeMargin", g.SpawnEdgeMargin);
            var sp = se.FindProperty("spawnPoint");
            if (sp != null && sp.objectReferenceValue is Transform st) g.DoorZ = st.position.z;

            g.BaseDice = thrower.BaseCount;
            foreach (var guid in AssetDatabase.FindAssets("t:EconomyConfig"))
            {
                var eco = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                var rp = eco != null ? new SerializedObject(eco).FindProperty("repairAmount") : null;
                if (rp != null) { g.RepairAmount = rp.floatValue; break; }
            }

            if (meta != null)
            {
                var sm = new SerializedObject(meta).FindProperty("nodes");
                if (sm != null)
                    for (int i = 0; i < sm.arraySize; i++)
                        if (sm.GetArrayElementAtIndex(i).objectReferenceValue is MetaNodeConfig n) g.MetaNodes.Add(n);
            }

            // 43: yakın dövüşçünün ilk vuruşu varıştan attackImpact × aralık sonra (EnemyVat, prefab'ta)
            foreach (var guid in AssetDatabase.FindAssets("t:EnemyConfig"))
            {
                var e = AssetDatabase.LoadAssetAtPath<EnemyConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (e == null || e.prefab == null) continue;
                var vat = e.prefab.GetComponentInChildren<EnemyVat>(true);
                if (vat != null) g.AttackImpact[e] = vat.AttackImpact;
            }
            return g;
        }

        private static T FindAsset<T>() where T : UnityEngine.Object
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.Contains("/Retired/")) continue;
                var a = AssetDatabase.LoadAssetAtPath<T>(p);
                if (a != null) return a;
            }
            return null;
        }

        private static float F(SerializedObject so, string name, float fallback)
        {
            var p = so.FindProperty(name);
            return p != null ? p.floatValue : fallback;
        }

        private static int I(SerializedObject so, string name, int fallback)
        {
            var p = so.FindProperty(name);
            return p != null ? p.intValue : fallback;
        }

        // --- oyunun kendi hesapları

        public RunModifiers Modifiers(int number)
        {
            var l = Level(number);
            var p = Planet(number);
            return RunModifiers.ForLevel(l.rules, p != null ? p.challengeRules : null, Tiers, 0);
        }

        public float Progress(int number) => Total > 1 ? Mathf.Clamp01((number - 1) / (float)(Total - 1)) : 0f;

        /// <summary>Elde kaç zar var: taban + bu seviyeden önceki gezegenlerin boss ödülleri (Progression.BonusDice).</summary>
        public int DiceAt(int number)
        {
            int dice = BaseDice;
            var planet = Planet(number);
            foreach (var p in Campaign.planets)
            {
                if (p == planet) break;
                dice += Mathf.Max(0, p.bossDiceReward);
            }
            return dice;
        }

        public float BaseHp(EnemyConfig e, PlanetConfig p)
        {
            if (p != null && p.enemyHp != null)
                foreach (var o in p.enemyHp)
                    if (o != null && o.enemy == e && o.hp > 0f) return o.hp;
            return e.maxHp;
        }

        /// <summary>75 (3.5): dalga bütçesindeki maliyet (gezegenin ayarı, yoksa config; EnemyManager.CostOf'un kopyası).</summary>
        public static int CostOf(EnemyConfig e, PlanetConfig p)
        {
            if (e == null) return 0;
            if (p != null && p.enemyHp != null)
                foreach (var o in p.enemyHp)
                    if (o != null && o.enemy == e && o.budgetCost > 0) return o.budgetCost;
            return e.budgetCost;
        }

        public float AttackImpactOf(EnemyConfig e) => AttackImpact.TryGetValue(e, out float v) ? v : 0.37f;

        public float LaneHalfWidth(int number)
        {
            var l = Level(number);
            var p = Planet(number);
            float w = l.enemyLaneHalfWidth > 0f ? l.enemyLaneHalfWidth : p != null ? p.enemyLaneHalfWidth : 0f;
            return w > 0f ? w : CastleHalfWidth;
        }

        public static string GroupOf(EnemyConfig e)
        {
            if (e.isBoss) return "boss";
            if (e.isFlying) return "flying";
            if (e.splitInto != null && e.splitCount > 0) return "split";
            if (e.shieldAuraAmount > 0f) return "guard";
            if (e.windShieldRadius > 0f) return "wind";
            if (e.frontShieldReduction > 0f) return "shield";
            if (e.movement == EnemyMovement.Zigzag || e.moveSpeed >= 1.5f) return "fast";
            return "ground";
        }
    }

    // ------------------------------------------------------------------ dalga planı (WaveSpawner 36'nın kopyası)

    public sealed class DmWavePlan
    {
        public struct Group { public float time; public int count; public bool crowd; }

        public readonly List<EnemyConfig> Queue = new List<EnemyConfig>();
        public readonly List<EnemyConfig> Elites = new List<EnemyConfig>();
        public readonly List<EnemyConfig> BossNow = new List<EnemyConfig>();
        public readonly List<Group> Groups = new List<Group>();
        public readonly List<float> EliteTimes = new List<float>();
        public float Duration;

        /// <summary>
        /// BuildQueue + PlanSpread, oyunla aynı sırada aynı rastgele çağrılarla (DmUnityRng ile aynı tohumdan birebir aynı plan).
        /// </summary>
        public static DmWavePlan Build(DmGame g, int number, WaveRecipe recipe, WaveEnemyEntry[] roster, bool isFinal, IDmRng rng,
            RunModifiers m, float difficultyScale = 1f)
        {
            var w = new DmWavePlan();
            var level = g.Level(number);
            var planet = g.Planet(number);
            int eliteMult = Mathf.Max(1, m.EliteCount);
            if (recipe.elites != null)
                foreach (var e in recipe.elites)
                    for (int k = 0; e != null && k < eliteMult; k++) w.Elites.Add(e);
            if (roster != null && roster.Length > 0)
            {
                float remaining = recipe.budget * Mathf.Max(0.1f, level.difficulty * difficultyScale) * Mathf.Max(0.1f, m.WaveBudget) *
                                  Mathf.Max(0.1f, g.BudgetScale) * (isFinal ? Mathf.Max(0.1f, m.FinalBudget) : 1f);
                while (true)
                {
                    float total = 0f;
                    foreach (var en in roster) if (Eligible(en, remaining, planet)) total += en.weight;
                    if (total <= 0f) break;
                    EnemyConfig chosen = null;
                    float pick = rng.Value() * total;
                    foreach (var en in roster)
                    {
                        if (!Eligible(en, remaining, planet)) continue;
                        chosen = en.enemy;
                        pick -= en.weight;
                        if (pick <= 0f) break;
                    }
                    w.Queue.Add(chosen);
                    remaining -= DmGame.CostOf(chosen, planet);   // 75 (3.5): gezegenin maliyeti
                }
            }
            if (recipe.kind == WaveKind.Boss)
            {
                w.BossNow.AddRange(w.Elites);
                w.Elites.Clear();
            }
            w.Spread(g, planet, recipe, rng);
            return w;
        }

        /// <summary>PlanSpread (36). Kuyruk değişince ("ne olur") yeniden çağrılır.</summary>
        public void Spread(DmGame g, PlanetConfig planet, WaveRecipe recipe, IDmRng rng)
        {
            Groups.Clear();
            EliteTimes.Clear();
            int n = Queue.Count;
            int kind = recipe.kind == WaveKind.Huge ? 1 : recipe.kind == WaveKind.Final ? 2 : recipe.kind == WaveKind.Boss ? 3 : 0;
            float maxD = kind == 0 ? g.MaxWaveDuration.x : kind == 1 ? g.MaxWaveDuration.y : kind == 2 ? g.MaxWaveDuration.z : g.MaxWaveDuration.w;
            var flow = planet != null ? planet.flow : null;
            float tempo = flow != null ? Mathf.Clamp((flow.groupIntervalMin + flow.groupIntervalMax) * 0.5f / 2.5f, 0.6f, 1.6f) : 1f;
            Duration = Mathf.Clamp((n + Elites.Count) * g.SecondsPerEnemy, g.MinWaveDuration, Mathf.Max(g.MinWaveDuration, maxD)) * tempo;
            int crowd = n >= g.CrowdFrom ? Mathf.Min(n, Mathf.Max(g.CrowdMin, Mathf.RoundToInt(n * g.CrowdFraction))) : 0;
            int rest = n - crowd;
            var sizes = new List<int>(16);
            int gMin = Mathf.Max(1, g.SpreadGroupSize.x), gMax = Mathf.Max(gMin, g.SpreadGroupSize.y);
            for (int guard = 0; rest > 0 && guard < 256; guard++)
            {
                int s = Mathf.Min(rest, rng.Range(gMin, gMax + 1));
                sizes.Add(s);
                rest -= s;
            }
            int total = sizes.Count + (crowd > 0 ? 1 : 0);
            float step = total > 1 ? Duration / (total - 1) : 0f;
            for (int k = 0; k < sizes.Count; k++)
            {
                float t = step * k;
                if (k > 0 && k < total - 1) t += rng.Range(-g.GroupTimeJitter, g.GroupTimeJitter) * step;
                Groups.Add(new Group { time = Mathf.Max(0f, t), count = sizes[k] });
            }
            if (crowd > 0) Groups.Add(new Group { time = Duration, count = crowd, crowd = true });
            for (int i = 0; i < Elites.Count; i++) EliteTimes.Add(i == 0 && n > 0 ? Duration * 0.5f : Duration);
        }

        private static bool Eligible(WaveEnemyEntry en, float remaining, PlanetConfig planet)
        {
            if (en.enemy == null || en.weight <= 0f) return false;
            int c = DmGame.CostOf(en.enemy, planet);
            return c > 0 && c <= remaining;
        }

        /// <summary>Seviyenin dalgaları: (bölüm, sıra, tarif, kadro, son mu).</summary>
        public static List<(int section, int index, WaveRecipe recipe, WaveEnemyEntry[] roster, bool final)> WavesOf(LevelConfig level)
        {
            var list = new List<(int section, int index, WaveRecipe recipe, WaveEnemyEntry[] roster, bool final)>();
            int total = level.WaveCount;
            int wave = 0;
            for (int s = 0; s < level.sections.Length; s++)
            {
                var sec = level.sections[s];
                if (sec == null || sec.waves == null) continue;
                for (int i = 0; i < sec.waves.Length; i++)
                {
                    var r = sec.waves[i];
                    wave++;
                    var roster = r.enemies != null && r.enemies.Length > 0 ? r.enemies : sec.roster;
                    bool fin = r.kind == WaveKind.Final || r.kind == WaveKind.Boss || wave >= total;
                    list.Add((s + 1, i + 1, r, roster, fin));
                }
            }
            return list;
        }
    }

    // ------------------------------------------------------------------ simülasyon

    public sealed class DmRun
    {
        public float Castle, CastleMax, CoreEnd, Time, SiegeSec, AliveSum, FaceDmg, ImpactDmg, LostAt = -1f;
        public float CastleLive;   // kayba kadarki kale hasarı (oyunda koşu orada biter; botla karşılaştırma)
        public int Kills, Throws, Hits, MaxAlive, Leaked, Spawned, Repairs;
        public bool Lost => LostAt >= 0f;
        public readonly Dictionary<string, float> By = new Dictionary<string, float>();
        public readonly List<float> WaveCastle = new List<float>();
        public readonly List<int> WaveSpawned = new List<int>();
        // boss
        public bool HasBoss;
        public float BossHpLeft;   // 0..1 (öldüyse 0)
        public int BossStrikes, BossActions, StealHits;
    }

    public static class DmSim
    {
        private sealed class Foe
        {
            public EnemyConfig Cfg;
            public float Hp, MaxHp, X, Tx, Dist, Path, Speed, BaseSpeed, Shield, Timer, AuraT, Invuln;
            public int State, Shot, Strikes, FloorI, Id;
            public bool Alive = true, Shell;
            public float Z(DmGame g) => g.FrontZ + Mathf.Max(Cfg.radius, Cfg.attackRange) + Dist;
        }

        private sealed class Hold
        {
            public string Kind;
            public float Until, Need, Got, Frac;
            public Foe Boss;
        }

        private struct Pending
        {
            public float T;
            public bool Impact;
            public Foe Target;
            public int Die, Throw;   // zarın kaçıncı atışı (eşzamanlı rastgelelik için)
        }

        /// <summary>
        /// Eşzamanlı rastgelelik (ortak rastgele sayılar): atışın isabeti, yüzü, hedef önceliği ve yoldaki düşmana değmesi
        /// (tohum, zar, zarın kaçıncı atışı, düşman) ile belirlenir, tek bir akıştan sırayla çekilmez. Güç ya da düşman biraz
        /// değişince aynı atışlar aynı sonucu verir; Z ve "ne olur" farkları tohum gürültüsüne boğulmaz.
        /// </summary>
        private static float U(int seed, int a, int b, int c)
        {
            unchecked
            {
                ulong x = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL ^ (ulong)(uint)(a + 1) * 0xBF58476D1CE4E5B9UL ^
                          (ulong)(uint)(b + 1) * 0x94D049BB133111EBUL ^ (ulong)(uint)(c + 7) * 0xD6E8FEB86659FD93UL;
                x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL;
                x ^= x >> 27; x *= 0x94D049BB133111EBUL;
                x ^= x >> 31;
                return (x >> 40) * (1f / 16777216f);
            }
        }

        /// <summary>Toplam Market seviyesini düğümlere dağıtır (botun ağırlık × 200 / fiyat sırası). Zar başına düğümler zarlara eşit.</summary>
        public static Dictionary<MetaEffect, float> MarketAlloc(DmGame g, DmProfileSet set, float totalLevels, int dice)
        {
            var lv = new Dictionary<(MetaNodeConfig, int), int>();
            int left = Mathf.RoundToInt(totalLevels);
            while (left > 0)
            {
                float best = -1f;
                (MetaNodeConfig, int) pick = (null, 0);
                foreach (var n in g.MetaNodes)
                {
                    if (n == null) continue;
                    float w = DmProfileSet.Get(set.metaWeights, n.id, 0f);
                    if (w <= 0f) continue;
                    int per = n.perDie ? dice : 1;
                    for (int d = 0; d < per; d++)
                    {
                        lv.TryGetValue((n, d), out int cur);
                        if (n.prices == null || cur >= n.prices.Length) continue;
                        float v = w * 200f / Mathf.Max(1, n.prices[cur]);
                        if (v > best) { best = v; pick = (n, d); }
                    }
                }
                if (pick.Item1 == null) break;
                lv.TryGetValue(pick, out int c);
                lv[pick] = c + 1;
                left--;
            }
            var eff = new Dictionary<MetaEffect, float>();
            foreach (var n in g.MetaNodes)
            {
                if (n == null) continue;
                float levels = 0f;
                if (n.perDie)
                {
                    for (int d = 0; d < dice; d++) { lv.TryGetValue((n, d), out int c); levels += c; }
                    levels /= Mathf.Max(1, dice);
                }
                else
                {
                    lv.TryGetValue((n, 0), out int c1);
                    levels = c1;
                }
                eff.TryGetValue(n.effect, out float cur);
                eff[n.effect] = cur + levels * n.valuePerLevel;
            }
            return eff;
        }

        private static float Eff(Dictionary<MetaEffect, float> e, MetaEffect k) => e.TryGetValue(k, out float v) ? v : 0f;

        private static int Mix(int seed, int a, int b) => unchecked((seed * 73856093) ^ ((a + 1) * 19349663) ^ ((b + 1) * 83492791)) & 0x7fffffff;

        /// <summary>
        /// Seviyeyi bir kez oynatır. power: atış hızı çarpanı (zorluk sayısı için; 1 = profilin kendisi).
        /// edit: "ne olur" değişiklikleri (null = oyundaki hali).
        /// </summary>
        public static DmRun Simulate(DmGame g, DmProfileSet set, DmProfile prof, int number, int seed, float power = 1f, DmEdit edit = null,
            float dt = 0.1f)
        {
            // rastgelelik akışları ayrı: dövüş (rng) seviye boyu; dalga planı ve doğuş (dalga başına) tohumdan türetilir. "Ne olur"
            // karşılaştırmasında değişmeyen dalgalar birebir aynı kalır, fark gürültüsü azalır.
            var rng = new DmSysRng(seed);
            IDmRng srng = rng;
            var level = g.Level(number);
            var planet = g.Planet(number);
            var flow = planet.flow;
            var m = g.Modifiers(number);
            int dice = g.DiceAt(number);
            var mk = MarketAlloc(g, set, prof.MarketAt(number), dice);
            float impact = (g.Impact.damage + Eff(mk, MetaEffect.DieImpact) + Eff(mk, MetaEffect.ImpactDamage)) * Mathf.Max(0f, m.ImpactDamage);
            float ret = g.Throw.returnDelay * Mathf.Clamp((1f - Eff(mk, MetaEffect.DieReturn) - Eff(mk, MetaEffect.ReturnTime)) * m.ReturnTime, 0.1f, 3f);
            float castleMax = g.CastleMaxHp + Eff(mk, MetaEffect.CastleHp);
            float hp = castleMax * Mathf.Clamp(m.CastleStartHp, 0.05f, 1f);
            float shield = Eff(mk, MetaEffect.StartShield);
            float repair = Eff(mk, MetaEffect.WaveRepair);
            float kbBase = g.Impact.knockbackDistance * (planet.knockbackScale > 0f ? planet.knockbackScale : 1f);
            float speedM = m.EnemySpeed * planet.EnemySpeedScale * level.EnemySpeedScale;
            float hpM = m.EnemyHp * level.EnemyHpScale;
            float progress = g.Progress(number);
            int cap = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(g.FieldCap.x, g.FieldCap.y, progress)));
            int maxAlive = flow.maxAlive;
            float lane = g.LaneHalfWidth(number);
            float span = Mathf.Min(g.SpawnHalfWidth, Mathf.Max(0f, lane - g.SpawnEdgeMargin));
            float planetPow = DmProfileSet.Get(set.planetPower, planet.id, 1f);   // gezegen katsayısı: hasar çarpanı (baca, buz, yerçekimi, rüzgâr)
            power = Mathf.Max(0.05f, power);
            float aim = prof.aim / power, resolve = prof.resolve / power, retP = ret / power;
            if (edit == null) edit = new DmEdit();

            var foes = new List<Foe>(128);
            var diceReady = new float[dice];
            var throwsOf = new int[dice];
            var holds = new Dictionary<int, Hold>();
            var pending = new List<Pending>(16);
            var run = new DmRun { CastleMax = castleMax };
            double tAcc = 0;   // zaman çift duyarlıkla birikir (0.1'lerin float birikimi atışları bir adım öne kaydırıyordu)
            float t = 0f;
            const float Eps = 1e-4f;

            void CastleHit(float amount, string src)
            {
                run.Castle += amount;
                if (run.LostAt < 0f) run.CastleLive += amount;
                run.By.TryGetValue(src, out float cur);
                run.By[src] = cur + amount;
                float a = Mathf.Min(shield, amount);
                shield -= a;
                hp -= amount - a;
                if (hp <= 0f && run.LostAt < 0f) run.LostAt = t;
            }

            Foe Spawn(EnemyConfig cfg, float? x = null)
            {
                float h = g.BaseHp(cfg, planet) * hpM * edit.HpOf(cfg);
                float xx = x ?? srng.Range(-span, span);
                float stop = g.FrontZ + Mathf.Max(cfg.radius, cfg.attackRange);
                float path = g.DoorZ - stop;
                var f = new Foe
                {
                    Cfg = cfg, Hp = h, MaxHp = h, X = xx, Tx = Mathf.Clamp(xx, -lane + 0.5f, lane - 0.5f), Dist = path, Path = path,
                    Speed = cfg.moveSpeed * speedM * edit.SpeedOf(cfg), Shield = cfg.spawnShield
                };
                f.BaseSpeed = f.Speed;
                f.Id = foes.Count;
                foes.Add(f);
                run.Spawned++;
                if (cfg.isBoss && cfg.boss != null && cfg.boss.startAction != null) DoBossAction(f, cfg.boss.startAction);
                return f;
            }

            void DoBossAction(Foe f, BossAction act)
            {
                if (act == null) return;
                run.BossActions++;
                var so = new SerializedObject(act);
                string type = act.GetType().Name;
                if (type.Contains("Shed"))
                {
                    var sub = so.FindProperty("enemy")?.objectReferenceValue as EnemyConfig;
                    int count = so.FindProperty("count")?.intValue ?? 0;
                    float r = so.FindProperty("radius")?.floatValue ?? 1.8f;
                    for (int i = 0; sub != null && i < count; i++)
                    {
                        var c = Spawn(sub, f.X + srng.Range(-r, r));
                        c.Dist = Mathf.Min(c.Path, f.Dist + srng.Range(-0.5f, 0.5f));
                    }
                    return;
                }
                if (type.Contains("Shell"))
                {
                    f.Shield = Mathf.Max(f.Shield, so.FindProperty("shellHp")?.floatValue ?? 100f);
                    f.Shell = true;
                    f.Speed = f.BaseSpeed * (so.FindProperty("speedWhileShelled")?.floatValue ?? 1f);
                    return;
                }
                int free = -1;
                for (int d = 0; d < dice; d++)
                    if (!holds.ContainsKey(d) && (free < 0 || diceReady[d] < diceReady[free])) free = d;
                if (free < 0) return;
                float from = Mathf.Max(t, diceReady[free]);
                if (type.Contains("Freeze"))
                    holds[free] = new Hold { Kind = "freeze", Until = from + (so.FindProperty("freezeTime")?.floatValue ?? 4f), Boss = f };
                else if (type.Contains("Swallow"))
                    holds[free] = new Hold { Kind = "swallow", Until = from + (so.FindProperty("swallowTime")?.floatValue ?? 6f), Boss = f,
                        Need = so.FindProperty("spitDamage")?.floatValue ?? 120f };
                else if (type.Contains("Steal"))
                    holds[free] = new Hold { Kind = "steal", Boss = f, Frac = so.FindProperty("castleDamage")?.floatValue ?? 0.1f,
                        Until = from + (so.FindProperty("holdTime")?.floatValue ?? 6f) + (so.FindProperty("throwTime")?.floatValue ?? 0.7f) };
            }

            void Release(int d, bool wonBack)
            {
                if (!holds.TryGetValue(d, out var h)) return;
                holds.Remove(d);
                if (h.Kind == "steal" && !wonBack)
                {
                    CastleHit(castleMax * h.Frac, h.Boss.Cfg.name);
                    run.StealHits++;
                }
                diceReady[d] = t;
            }

            bool Damage(Foe f, float amount, bool isImpact)
            {
                if (!f.Alive || amount <= 0f || f.Invuln > 0f) return false;
                if (f.Cfg.isBoss && holds.Count > 0)
                    foreach (var kv in holds.ToList())
                    {
                        if (kv.Value.Boss != f) continue;
                        if (kv.Value.Kind == "steal" && isImpact) Release(kv.Key, true);
                        else if (kv.Value.Kind == "swallow")
                        {
                            kv.Value.Got += amount;
                            if (kv.Value.Got >= kv.Value.Need) Release(kv.Key, false);
                        }
                    }
                if (f.Shell && f.Shield > 0f && !isImpact) return false;
                if (f.Shield > 0f)
                {
                    float a = Mathf.Min(f.Shield, amount);
                    f.Shield -= a;
                    amount -= a;
                    if (f.Shell && f.Shield <= 0f) { f.Shell = false; f.Speed = f.BaseSpeed; }
                    if (amount <= 0f) return false;
                }
                var bc = f.Cfg.isBoss ? f.Cfg.boss : null;
                if (bc != null && f.FloorI < bc.PhaseCount)
                {
                    float floor = f.MaxHp * Mathf.Clamp01(bc.thresholds[f.FloorI]);
                    if (f.Hp - amount < floor)
                    {
                        amount = f.Hp - floor;
                        f.Hp = floor;
                        var act = bc.ActionFor(f.FloorI);
                        f.FloorI++;
                        f.Invuln = bc.staggerTime;
                        f.Dist = Mathf.Min(f.Path, f.Dist + bc.pushback);
                        if (f.State == 1) f.State = 0;
                        if (amount > 0f) { if (isImpact) run.ImpactDmg += amount; else run.FaceDmg += amount; }
                        DoBossAction(f, act);
                        return false;
                    }
                }
                f.Hp -= amount;
                if (isImpact) run.ImpactDmg += amount; else run.FaceDmg += amount;
                if (f.Hp > 0f) return false;
                f.Alive = false;
                run.Kills++;
                var cfg = f.Cfg;
                if (cfg.deathBlastRange > 0f && f.Dist <= cfg.deathBlastRange) CastleHit(cfg.deathBlastDamage, cfg.name);
                if (cfg.splitInto != null)
                    for (int k = 0; k < cfg.splitCount; k++)
                    {
                        var c = Spawn(cfg.splitInto, f.X + srng.Range(-0.7f, 0.7f));
                        c.Dist = Mathf.Min(c.Path, f.Dist + 0.3f);
                    }
                return true;
            }

            float PHit(EnemyConfig cfg)
            {
                float p = cfg.isFlying ? prof.pFlying : (cfg.movement == EnemyMovement.Zigzag || cfg.moveSpeed >= 1.5f) ? prof.pFast : prof.pGround;
                return Mathf.Clamp(p * DmProfileSet.Get(set.groupHit, DmGame.GroupOf(cfg), 1f), 0.02f, 1f);
            }

            Foe ChooseTarget(List<Foe> alive, float u)
            {
                Foe best = null;
                if (u < prof.priorityRanged)
                    foreach (var f in alive)
                        if (f.State == 1 && f.Cfg.attackRange > 0f && (best == null || f.Dist < best.Dist)) best = f;
                if (best != null) return best;
                Foe boss = null;
                foreach (var f in alive) if (f.Cfg.isBoss) { boss = f; break; }
                bool skipBoss = false;
                if (boss != null)
                {
                    bool near = false;
                    foreach (var f in alive) if (!f.Cfg.isBoss && (f.State == 1 || f.Dist < prof.bossNear)) { near = true; break; }
                    if (!near) return boss;
                    skipBoss = alive.Any(f => !f.Cfg.isBoss);
                }
                float bk = float.MaxValue;
                foreach (var f in alive)
                {
                    if (skipBoss && f.Cfg.isBoss) continue;
                    float k = f.State == 0 ? f.Dist : -1f;
                    if (k < bk) { bk = k; best = f; }
                }
                return best;
            }

            var waves = DmWavePlan.WavesOf(level);
            int W = waves.Count;
            var alive = new List<Foe>(128);
            int repairsUsed = 0;
            int repairCap = Mathf.FloorToInt(prof.repairs) + (rng.Value() < prof.repairs - Mathf.Floor(prof.repairs) ? 1 : 0);
            for (int wi = 0; wi < W; wi++)
            {
                var wv = waves[wi];
                var prng = new DmSysRng(Mix(seed, wi, 1));
                srng = new DmSysRng(Mix(seed, wi, 2));
                var plan = DmWavePlan.Build(g, number, wv.recipe, wv.roster, wv.final, prng, m, edit.difficulty);
                var erng = new DmSysRng(Mix(seed, wi, 3));
                bool changed = false;
                foreach (var d in edit.deltas)
                {
                    if (d.wave != wi + 1 || d.enemy == null || d.count == 0) continue;
                    // eklenen düşman sıranın rastgele bir yerine (oyunda bütçeden çıkan sıra rastgele); ötekilerin sırası değişmez
                    if (d.count > 0) for (int k = 0; k < d.count; k++) plan.Queue.Insert(erng.Range(0, plan.Queue.Count + 1), d.enemy);
                    else for (int k = 0; k < -d.count; k++) { int i = plan.Queue.LastIndexOf(d.enemy); if (i >= 0) plan.Queue.RemoveAt(i); }
                    changed = true;
                }
                if (changed) plan.Spread(g, planet, wv.recipe, erng);
                run.WaveSpawned.Add(plan.Queue.Count + plan.Elites.Count + plan.BossNow.Count);
                float pace = wv.recipe.speedScale > 0f ? wv.recipe.speedScale : 1f;
                float castleBefore = run.Castle;
                tAcc += wi == 0 ? flow.firstWaveDelay : (m.PrepTime >= 0f ? m.PrepTime : flow.prepDuration);
                t = (float)tAcc;
                for (int d = 0; d < dice; d++) diceReady[d] = Mathf.Min(diceReady[d], t);
                float frac = W > 1 ? wi / (float)(W - 1) : 0f;
                float fill = prof.fill0 + (prof.fill1 - prof.fill0) * frac;
                float dmgMult = prof.dmg0 * (1f + prof.dmgRamp * frac) * planetPow;
                float facePow = prof.face0 * (1f + prof.faceGrowth * frac) * dmgMult;
                float hitDmg = impact * dmgMult;
                float pFace = Mathf.Clamp01(prof.steady * (fill > 0f ? 1f : 0f) + (1f - prof.steady) * fill);
                foreach (var b in plan.BossNow) Spawn(b, 0f);

                float clock = 0f, emptyT = 0f, staggerT = 0f;
                int gidx = 0, groupLeft = 0;
                Vector2 stagger = g.GroupStagger;
                var lanes = new List<float>(16);
                bool spawning = true;
                for (int guard = 0; guard < 200000; guard++)
                {
                    alive.Clear();
                    foreach (var f in foes) if (f.Alive) alive.Add(f);
                    int aliveNb = 0;
                    foreach (var f in alive) if (!f.Cfg.isBoss) aliveNb++;
                    // --- doğuş (TickSpread)
                    if (spawning)
                    {
                        bool capped = aliveNb >= cap;
                        if (!capped) clock += dt;
                        if (aliveNb == 0 && groupLeft <= 0)
                        {
                            emptyT += dt;
                            if (emptyT >= g.EmptyCallDelay)
                            {
                                emptyT = 0f;
                                float nxt = gidx < plan.Groups.Count ? plan.Groups[gidx].time : float.MaxValue;
                                foreach (float et in plan.EliteTimes) nxt = Mathf.Min(nxt, et);
                                if (nxt < float.MaxValue && nxt > clock) clock = nxt;
                            }
                        }
                        else emptyT = 0f;
                        for (int i = plan.Elites.Count - 1; i >= 0; i--)
                            if (i < plan.EliteTimes.Count && clock >= plan.EliteTimes[i])
                            {
                                Spawn(plan.Elites[i]);
                                plan.Elites.RemoveAt(i);
                                plan.EliteTimes.RemoveAt(i);
                            }
                        if (groupLeft <= 0 && plan.Queue.Count > 0 && !capped)
                        {
                            if (gidx >= plan.Groups.Count) plan.Groups.Add(new DmWavePlan.Group { time = clock, count = plan.Queue.Count });
                            if (clock >= plan.Groups[gidx].time)
                            {
                                var gr = plan.Groups[gidx++];
                                groupLeft = Mathf.Min(gr.count, plan.Queue.Count);
                                BuildFormation(g, srng, groupLeft, gr.crowd, span, lanes, ref stagger);
                                staggerT = 0f;
                            }
                        }
                        if (groupLeft > 0)
                        {
                            staggerT -= dt;
                            if (staggerT <= 0f && plan.Queue.Count > 0 && alive.Count < maxAlive)
                            {
                                float? x = null;
                                if (lanes.Count > 0) { x = lanes[0]; lanes.RemoveAt(0); }
                                var e = plan.Queue[0];
                                plan.Queue.RemoveAt(0);
                                Spawn(e, x);
                                groupLeft--;
                                staggerT = srng.Range(stagger.x, stagger.y);
                            }
                            if (plan.Queue.Count == 0) groupLeft = 0;
                        }
                        if (plan.Queue.Count == 0 && groupLeft <= 0 && plan.Elites.Count == 0) spawning = false;
                    }
                    alive.Clear();
                    foreach (var f in foes) if (f.Alive) alive.Add(f);
                    run.MaxAlive = Mathf.Max(run.MaxAlive, alive.Count);
                    run.AliveSum += alive.Count * dt;
                    if (!spawning && alive.Count == 0) break;
                    // --- düşmanlar
                    foreach (var f in alive)
                    {
                        var cfg = f.Cfg;
                        if (f.Invuln > 0f) { f.Invuln -= dt; continue; }
                        if (cfg.shieldAuraAmount > 0f)
                        {
                            f.AuraT += dt;
                            if (f.AuraT >= cfg.shieldAuraInterval)
                            {
                                f.AuraT -= cfg.shieldAuraInterval;
                                foreach (var o in alive)
                                    if (o != f && o.Cfg.shieldAuraAmount <= 0f && Mathf.Abs(o.X - f.X) < cfg.shieldAuraRadius &&
                                        Mathf.Abs(o.Z(g) - f.Z(g)) < cfg.shieldAuraRadius)
                                        o.Shield = Mathf.Max(o.Shield, cfg.shieldAuraAmount);
                            }
                        }
                        if (f.State == 0)
                        {
                            f.Dist -= f.Speed * pace * dt;
                            if (f.Path > 0f) f.X += (f.Tx - f.X) * Mathf.Min(1f, f.Speed * pace * dt / Mathf.Max(0.1f, f.Dist + 1f));
                            if (f.Dist <= 0f)
                            {
                                f.Dist = 0f;
                                f.State = 1;
                                run.Leaked++;
                                if (cfg.isBoss || cfg.attackRange > 0f) { f.Timer = 0f; f.Shot = 0; }
                                else f.Timer = (1f - Mathf.Clamp01(g.AttackImpactOf(cfg))) * cfg.siegeInterval;   // 43
                            }
                        }
                        else
                        {
                            run.SiegeSec += dt;
                            f.Timer += dt;
                            if (cfg.isBoss && cfg.boss != null)
                            {
                                var b = cfg.boss;
                                if (f.Timer >= b.strikeWindup)
                                {
                                    f.Timer = 0f;
                                    f.Strikes++;
                                    bool last = f.Strikes >= Mathf.Max(1, b.strikes);
                                    CastleHit(last ? hp + shield + 1f : castleMax * b.strikeFraction, cfg.name);
                                    f.State = 0;
                                    f.Dist = Mathf.Max(0f, b.strikeKnockZ - (g.FrontZ + cfg.radius));
                                }
                            }
                            else if (cfg.attackRange > 0f)
                            {
                                int shots = Mathf.Max(1, cfg.shotsPerSiege);
                                float at = cfg.shotPhase + f.Shot * (cfg.siegeInterval / shots);
                                if (f.Timer >= at)
                                {
                                    CastleHit(cfg.siegeDamage / shots, cfg.name);
                                    f.Shot++;
                                    if (f.Shot >= shots) { f.Shot = 0; f.Timer -= cfg.siegeInterval; }
                                }
                            }
                            else if (f.Timer >= cfg.siegeInterval)
                            {
                                f.Timer -= cfg.siegeInterval;
                                CastleHit(cfg.siegeDamage, cfg.name);
                            }
                        }
                    }
                    // --- zarlar
                    if (holds.Count > 0)
                        foreach (var kv in holds.ToList())
                            if (t + Eps >= kv.Value.Until || !kv.Value.Boss.Alive) Release(kv.Key, !kv.Value.Boss.Alive);
                    alive.Clear();
                    foreach (var f in foes) if (f.Alive) alive.Add(f);
                    for (int d = 0; d < dice; d++)
                    {
                        if (holds.ContainsKey(d)) continue;
                        if (alive.Count > 0 && t + Eps >= diceReady[d] + aim)
                        {
                            int k = throwsOf[d]++;
                            var tgt = ChooseTarget(alive, U(seed, d, k, 1));
                            if (tgt == null) continue;
                            // atışın tam anı (adıma yuvarlanmaz; yoksa atış döngüsü 0.1 sn'lik basamaklarla ölçülür ve Z %3'lük
                            // basamaklarla değişir). Zar boştaysa (hedef bu adımda çıktı) şimdi.
                            float tt = diceReady[d] + aim;
                            if (tt < t - dt) tt = t;
                            run.Throws++;
                            pending.Add(new Pending { T = tt + prof.flight, Impact = true, Target = tgt, Die = d, Throw = k });
                            pending.Add(new Pending { T = tt + resolve, Impact = false, Target = tgt, Die = d, Throw = k });
                            diceReady[d] = tt + resolve + retP;
                        }
                    }
                    if (pending.Count > 0)
                    {
                        pending.Sort((a, b) => a.T.CompareTo(b.T));
                        while (pending.Count > 0 && pending[0].T <= t + Eps)
                        {
                            var ev = pending[0];
                            pending.RemoveAt(0);
                            var tgt = ev.Target;
                            if (ev.Impact)
                            {
                                var hitList = new List<Foe>(4);
                                if (tgt.Alive && U(seed, ev.Die, ev.Throw, 2) < PHit(tgt.Cfg)) hitList.Add(tgt);
                                foreach (var o in foes)
                                {
                                    if (!o.Alive || o == tgt) continue;
                                    float dd = o.Dist - tgt.Dist;
                                    if (Mathf.Abs(o.X - tgt.X) < 0.6f + o.Cfg.radius && dd >= -1f && dd <= prof.roll &&
                                        U(seed, ev.Die, ev.Throw, 1000 + o.Id) < prof.pPass * PHit(o.Cfg))
                                        hitList.Add(o);
                                }
                                foreach (var o in hitList)
                                {
                                    run.Hits++;
                                    if (!Damage(o, hitDmg, true) && o.Alive)
                                    {
                                        float kb = kbBase * (1f - o.Cfg.knockbackResistance);
                                        if (kb > 0f && !o.Cfg.isBoss)
                                        {
                                            o.Dist = Mathf.Min(o.Path, o.Dist + kb);
                                            if (o.State == 1) o.State = 0;
                                        }
                                    }
                                }
                            }
                            else if (U(seed, ev.Die, ev.Throw, 3) < pFace)
                            {
                                float cx = tgt.X, cz = tgt.Z(g), r2 = prof.faceRadius * prof.faceRadius;
                                foreach (var o in foes.ToList())
                                    if (o.Alive && (o.X - cx) * (o.X - cx) + (o.Z(g) - cz) * (o.Z(g) - cz) <= r2) Damage(o, facePow, false);
                            }
                        }
                    }
                    tAcc += dt;
                    t = (float)tAcc;
                }
                hp = Mathf.Min(castleMax, hp + repair);
                // dükkân tamiri: dalga arasında, kaybetmediyse
                if (wi < W - 1 && run.LostAt < 0f)
                    while (repairsUsed < repairCap && hp < castleMax * prof.repairBelow)
                    {
                        hp = Mathf.Min(castleMax, hp + g.RepairAmount);
                        repairsUsed++;
                        run.Repairs++;
                    }
                run.WaveCastle.Add(run.Castle - castleBefore);
            }
            run.Time = t;
            var boss = foes.FirstOrDefault(f => f.Cfg.isBoss);
            if (boss != null)
            {
                run.HasBoss = true;
                run.BossHpLeft = boss.Alive ? Mathf.Max(0f, boss.Hp) / boss.MaxHp : 0f;
                run.BossStrikes = boss.Strikes;
            }
            run.CoreEnd = Mathf.Max(0f, hp) / castleMax;
            return run;
        }

        private static void BuildFormation(DmGame g, IDmRng rng, int m, bool crowd, float span, List<float> lanes, ref Vector2 stagger)
        {
            lanes.Clear();
            var fw = g.FormationWeights;
            int form;
            if (crowd) form = rng.Value() < 0.5f ? 0 : 3;
            else
            {
                float s = fw.x + fw.y + fw.z + fw.w;
                float r = rng.Value() * s;
                form = r < fw.x ? 0 : r < fw.x + fw.y ? 1 : r < fw.x + fw.y + fw.z ? 2 : 3;
            }
            switch (form)
            {
                case 0:
                    for (int i = 0; i < m; i++) lanes.Add(-span + (i + 0.5f) * 2f * span / m + rng.Range(-0.25f, 0.25f));
                    for (int i = lanes.Count - 1; i > 0; i--) { int j = rng.Range(0, i + 1); float tt = lanes[i]; lanes[i] = lanes[j]; lanes[j] = tt; }
                    stagger = g.LineStagger;
                    break;
                case 1:
                {
                    float side = rng.Value() < 0.5f ? -1f : 1f;
                    for (int i = 0; i < m; i++) { lanes.Add(side * span * 0.65f + rng.Range(-0.6f, 0.6f)); side = -side; }
                    stagger = g.GroupStagger;
                    break;
                }
                case 2:
                    for (int i = 0; i < m; i++) lanes.Add(rng.Range(-span, span));
                    stagger = g.GroupStagger;
                    break;
                default:
                {
                    float c = span > 1f ? rng.Range(-(span - 1f), span - 1f) : 0f;
                    for (int i = 0; i < m; i++)
                    {
                        int ring = (i + 1) / 2;
                        float sgn = i % 2 == 1 ? -1f : 1f;
                        lanes.Add(c + (i == 0 ? 0f : sgn * ring * 0.6f) + rng.Range(-0.12f, 0.12f));
                    }
                    stagger = g.WedgeStagger;
                    break;
                }
            }
            for (int i = 0; i < lanes.Count; i++) lanes[i] = Mathf.Clamp(lanes[i], -span, span);
        }
    }

    // ------------------------------------------------------------------ seviyenin sonucu (tohumların ortalaması) ve zorluk sayısı

    public sealed class DmLevelResult
    {
        public int Number;
        public string Profile;
        public int Seeds;
        public float Core, LossRate, CastleFrac, CastleLive, Repairs, Time, Siege, MaxAlive, AvgAlive, Kills, Throws, Spawned, FaceShare;
        public float Z = float.NaN;   // gereken güç (kalenin yarısı)
        public bool ZBelow, ZAbove;   // aralığın dışında (Z < alt sınır ya da > üst sınır)
        public readonly Dictionary<string, float> By = new Dictionary<string, float>();
        public float[] WaveCastle = new float[0];
        public float[] WaveSpawned = new float[0];
        // boss
        public bool HasBoss;
        public float BossHpLeft, BossStrikes, BossKillRate, StealHits;

        public string TopSources(int n = 3)
        {
            float tot = By.Values.Sum();
            if (tot <= 0f) return "";
            return string.Join(", ", By.OrderByDescending(kv => kv.Value).Take(n)
                .Select(kv => kv.Key + " " + (kv.Value / tot * 100f).ToString("0", CultureInfo.InvariantCulture) + "%"));
        }
    }

    public static class DmEval
    {
        public const float ZTarget = 0.5f;   // kalenin yarısı
        public const float ZMin = 0.25f, ZMax = 3f;

        public static DmLevelResult Run(DmGame g, DmProfileSet set, DmProfile prof, int number, int seeds, float power = 1f, DmEdit edit = null)
        {
            var r = new DmLevelResult { Number = number, Profile = prof.name, Seeds = seeds };
            var runs = new List<DmRun>(seeds);
            for (int s = 1; s <= seeds; s++) runs.Add(DmSim.Simulate(g, set, prof, number, s, power, edit));
            float n = runs.Count;
            r.Core = runs.Sum(x => x.CoreEnd) / n;
            r.LossRate = runs.Count(x => x.Lost) / n;
            r.CastleFrac = runs.Sum(x => x.Castle / x.CastleMax) / n;
            r.CastleLive = runs.Sum(x => x.CastleLive / x.CastleMax) / n;
            r.Repairs = runs.Sum(x => (float)x.Repairs) / n;
            r.Time = runs.Sum(x => x.Time) / n;
            r.Siege = runs.Sum(x => x.SiegeSec) / n;
            r.MaxAlive = runs.Sum(x => (float)x.MaxAlive) / n;
            r.AvgAlive = runs.Sum(x => x.AliveSum / Mathf.Max(1f, x.Time)) / n;
            r.Kills = runs.Sum(x => (float)x.Kills) / n;
            r.Throws = runs.Sum(x => (float)x.Throws) / n;
            r.Spawned = runs.Sum(x => (float)x.Spawned) / n;
            float face = runs.Sum(x => x.FaceDmg), imp = runs.Sum(x => x.ImpactDmg);
            r.FaceShare = face + imp > 0f ? face / (face + imp) : 0f;
            foreach (var x in runs)
                foreach (var kv in x.By)
                {
                    r.By.TryGetValue(kv.Key, out float cur);
                    r.By[kv.Key] = cur + kv.Value / n;
                }
            int W = runs.Max(x => x.WaveCastle.Count);
            r.WaveCastle = new float[W];
            r.WaveSpawned = new float[W];
            foreach (var x in runs)
                for (int i = 0; i < x.WaveCastle.Count; i++)
                {
                    r.WaveCastle[i] += x.WaveCastle[i] / x.CastleMax / n;
                    r.WaveSpawned[i] += x.WaveSpawned[i] / n;
                }
            r.HasBoss = runs.Any(x => x.HasBoss);
            if (r.HasBoss)
            {
                r.BossHpLeft = runs.Sum(x => x.BossHpLeft) / n;
                r.BossStrikes = runs.Sum(x => (float)x.BossStrikes) / n;
                r.BossKillRate = runs.Count(x => x.HasBoss && x.BossHpLeft <= 0f) / n;
                r.StealHits = runs.Sum(x => (float)x.StealHits) / n;
            }
            return r;
        }

        /// <summary>
        /// Zorluk sayısı: kalenin yarısını kaybetmek için gereken atış hızı çarpanı (ortalama kale hasarı = azami canın %50'si;
        /// kayıptan sonra da sayılır, böylece ölçü sürekli). Aynı tohumlarla, geometrik ikiye bölme.
        /// </summary>
        public static float RequiredPower(DmGame g, DmProfileSet set, DmProfile prof, int number, int seeds, DmEdit edit, out bool below, out bool above)
        {
            below = above = false;
            float Dmg(float p)
            {
                float sum = 0f;
                for (int s = 1; s <= seeds; s++)
                {
                    var r = DmSim.Simulate(g, set, prof, number, s, p, edit);
                    sum += r.Castle / r.CastleMax;
                }
                return sum / seeds;
            }
            float lo = ZMin, hi = ZMax;
            if (Dmg(lo) <= ZTarget) { below = true; return lo; }
            if (Dmg(hi) > ZTarget) { above = true; return hi; }
            for (int i = 0; i < 9; i++)
            {
                float mid = Mathf.Sqrt(lo * hi);
                if (Dmg(mid) <= ZTarget) hi = mid; else lo = mid;
            }
            return Mathf.Sqrt(lo * hi);
        }

        /// <summary>Ortalama kale hasarı (azami canın oranı, kayıptan sonra da sayılır) verilen güçte.</summary>
        public static float DmgAt(DmGame g, DmProfileSet set, DmProfile prof, int number, int seeds, float power, DmEdit edit)
        {
            float sum = 0f;
            for (int s = 1; s <= seeds; s++)
            {
                var r = DmSim.Simulate(g, set, prof, number, s, power, edit);
                sum += r.Castle / r.CastleMax;
            }
            return sum / seeds;
        }

        /// <summary>"Ne olur" için taban: Z (ikiye bölme), Z'deki hasar ve hasarın güce göre eğimi (çok tohumla).</summary>
        public sealed class ZBase
        {
            public float Z, D, Slope;
            public int SeedsZ, SeedsD;
            public bool Below, Above;
        }

        public static ZBase Base(DmGame g, DmProfileSet set, DmProfile prof, int number, int seedsZ, int seedsD, DmEdit edit = null)
        {
            var b = new ZBase { SeedsZ = seedsZ, SeedsD = seedsD };
            b.Z = RequiredPower(g, set, prof, number, seedsZ, edit, out b.Below, out b.Above);
            b.D = DmgAt(g, set, prof, number, seedsD, b.Z, edit);
            const float k = 1.08f;
            float up = DmgAt(g, set, prof, number, seedsD, b.Z * k, edit), dn = DmgAt(g, set, prof, number, seedsD, b.Z / k, edit);
            b.Slope = (up - dn) / (2f * Mathf.Log(k));
            return b;
        }

        /// <summary>
        /// Değişiklikli Z, tabana göre: aynı güçte (taban Z) aynı tohumlarla hasar farkı, eğimle Z farkına çevrilir (eşli karşılaştırma;
        /// ikiye bölmeden çok daha az gürültülü). Fark büyükse (|ln| > 0.2) ya da eğim kullanışsızsa tam ikiye bölme.
        /// </summary>
        public static float ZEdit(DmGame g, DmProfileSet set, DmProfile prof, int number, ZBase b, DmEdit edit)
        {
            float de = DmgAt(g, set, prof, number, b.SeedsD, b.Z, edit);
            if (b.Slope < -1e-3f && !b.Below && !b.Above)
            {
                float dl = (de - b.D) / -b.Slope;
                if (Mathf.Abs(dl) <= 0.2f) return b.Z * Mathf.Exp(dl);
            }
            return RequiredPower(g, set, prof, number, b.SeedsZ, edit, out _, out _);
        }

        public static DmLevelResult Full(DmGame g, DmProfileSet set, DmProfile prof, int number, int seeds, DmEdit edit = null, bool withZ = true)
        {
            var r = Run(g, set, prof, number, seeds, 1f, edit);
            if (withZ)
            {
                r.Z = RequiredPower(g, set, prof, number, seeds, edit, out bool b, out bool a);
                r.ZBelow = b;
                r.ZAbove = a;
            }
            return r;
        }

        public static string F(float v, string fmt = "0.00") => float.IsNaN(v) ? "—" : v.ToString(fmt, CultureInfo.InvariantCulture);

        public static string CsvHeader =>
            "level,planet,kind,feature,profile,seeds,Z,core,lossRate,castleFrac,castleLive,repairs,time,siegeSec,maxAlive,avgAlive,spawned,kills,throws,faceShare,bossHpLeft,bossStrikes,bossKillRate,stealHits,top,waveCastle";

        public static string CsvRow(DmGame g, DmLevelResult r)
        {
            var l = g.Level(r.Number);
            var p = g.Planet(r.Number);
            var c = CultureInfo.InvariantCulture;
            return string.Join(",", new[]
            {
                r.Number.ToString(c), p.id, l.kind.ToString(), "\"" + l.featureName + "\"", r.Profile, r.Seeds.ToString(c),
                (r.ZBelow ? "<" : r.ZAbove ? ">" : "") + F(r.Z, "0.000"), F(r.Core, "0.000"), F(r.LossRate, "0.00"), F(r.CastleFrac, "0.000"),
                F(r.CastleLive, "0.000"), F(r.Repairs, "0.0"),
                F(r.Time, "0"), F(r.Siege, "0.0"), F(r.MaxAlive, "0.0"), F(r.AvgAlive, "0.00"), F(r.Spawned, "0.0"), F(r.Kills, "0.0"),
                F(r.Throws, "0.0"), F(r.FaceShare, "0.00"),
                r.HasBoss ? F(r.BossHpLeft, "0.00") : "", r.HasBoss ? F(r.BossStrikes, "0.00") : "", r.HasBoss ? F(r.BossKillRate, "0.00") : "",
                r.HasBoss ? F(r.StealHits, "0.00") : "",
                "\"" + r.TopSources(4) + "\"", string.Join("/", r.WaveCastle.Select(x => (x * 100f).ToString("0", c)))
            });
        }
    }
}
