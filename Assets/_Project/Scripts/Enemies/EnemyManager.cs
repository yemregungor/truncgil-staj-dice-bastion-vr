using System;
using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Enemies
{
    /// <summary>
    /// Tüm düşmanların havuzu, hareketi, kuşatması, savrulması. Efektler hedeflerini Active listesinden
    /// mesafeyle bulur (Design Session #2: fizik sorgusu yerine liste).
    /// Havuzdaki nesneler bir kez [Runtime]/Enemies altına parent'lanır, bir daha taşınmaz.
    /// 12: düşman şeridi arenaya göre daralabilir (SetLaneHalfWidth). 3b: Heroic kuralları için hız ve can çarpanı.
    /// 19: menzilli düşmanlar (EnemyConfig.attackRange) kuşatma hattının önünde durup barikata ateş eder.
    /// 25: soğuk direnci (donma süresi ve Glacier yavaşlatması azalır), ölünce bölünme (Shardback → Shard), yavaşlatan
    /// zemin alanları (SurfaceZone.enemySlow), ölüm patlaması (Magma Hound: barikata yakın ölürse barikat hasar alır),
    /// kristal kalkan (Crystal Rock: hasarı önce kalkan emer; Prism Warden'ın aurası yakındakilere kalkan verir), düşük
    /// yerçekiminde savrulma çarpanı (PlanetPhysics).
    /// 26 (boss): eşik (Enemy.HpFloor: hasar canı sıradaki eşiğin altına indiremez), dokunulmazlık, eşikte durma (HoldTimer),
    /// üç darbe (EnemyConfig.boss: barikatta kuşatma yerine darbe + geri savrulma), boss'un çağırdıkları (SpawnAt), KnockTo.
    /// Eşiklerin ve hareketlerin kendisi BossSystem'de.
    /// 36: kuşatma yuvaları (düşman doğduğu hizaya yakın yuvaya yürür; yolun ortasında toplanmaz), formasyon hizası (Spawn(cfg, laneX)).
    /// </summary>
    public class EnemyManager : MonoBehaviour
    {
        [Header("Referanslar")]
        [SerializeField] private Transform enemiesParent;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Castle castle;

        [Header("Havuz")]
        [SerializeField] private EnemyConfig[] prewarmTypes;
        [Tooltip("EnemyConfig.poolSize 0 ise kullanılır.")]
        [SerializeField] private int prewarmPerType = 20;

        [Header("Yerleşim")]
        [Tooltip("Kapıdan çıkış noktasının yana sapması (x, ±). 27: şeridin kenarından spawnEdgeMargin içeride kalacak şekilde sınırlanır.")]
        [SerializeField] private float spawnHalfWidth = 1.2f;
        [Tooltip("27 (geliştiricinin testi): doğuş, şeridin kenarından bu kadar içeride kalır (açık düzen).")]
        [SerializeField] private float spawnEdgeMargin = 0.5f;
        [Tooltip("27: düzende kapının altında yan bloklar varsa (SideBlocks) kenar payı: doğuştan kale hattına düz yürüyen düşman " +
                 "bloğa girmesin (yan bloklar x ≈ ±4 m'de).")]
        [SerializeField] private float blockedEdgeMargin = 1.5f;
        [Header("Kuşatma yuvaları (36)")]
        [Tooltip("36 (geliştiricinin gözlemi: \"ortaya her türlü yönelip yine bir topluluk oluşturuyolar\"): kale hattında yan yana yuvalar " +
                 "(aralık, m). Düşman doğduğu hizaya yakın, az dolu bir yuvaya yürür: yollar kesişmez, yolun ortasında toplanmaz, kalede " +
                 "yayılmış bir kuşatma hattı olur. 0: kapalı (eski: doğuştan bağımsız rastgele hedef).")]
        [SerializeField] private float slotSpacing = 1f;
        [Tooltip("36: yuva seçiminde dolu yuvanın bedeli (m / düşman): bu kadar metreden yakın boş yuva yoksa dolu yuvaya (arka sıraya) gider. " +
                 "Büyük: daha çok yayılır ama yollar çaprazlaşır; küçük: yollar düz kalır.")]
        [SerializeField] private float slotCrowdCost = 2.5f;
        [Tooltip("36: yuva doluysa düşman bir arkadaki sırada durur (m, z). En çok slotRows sıra.")]
        [SerializeField] private float slotRowSpacing = 0.9f;
        [SerializeField] private int slotRows = 2;
        [Tooltip("36: yuvanın içinde hedefin yana rastgele kayması (m).")]
        [SerializeField] private float slotJitter = 0.12f;
        [Tooltip("36: itme (27) hedefi yuvasından en çok bu kadar kaydırabilir (m).")]
        [SerializeField] private float slotDrift = 0.6f;

        private float[] _slotX = new float[0];
        private int[] _slotGround = new int[0], _slotAir = new int[0];
        private float _slotKey = -1f;

        [Header("Mesafe (27)")]
        [Tooltip("27 (geliştiricinin testi): yürüyen düşman komşusundan (yarıçaplar + bu) uzak durmaya çalışır; yana itilir. " +
                 "0: kapalı. Zar bir sıradan geçince hepsine birden değmesin.")]
        [SerializeField] private float separationGap = 0.5f;
        [Tooltip("Yana itilme hızı (m/sn), en çok.")]
        [SerializeField] private float separationSpeed = 1.5f;

        /// <summary>27: düzende kapının altında şeride giren yan bloklar var (LevelDirector yazar): doğuş daha dar.</summary>
        public bool SideBlocks { get; set; }
        [Tooltip("27: kapıdan her doğuşta oynayan ışınlanma efekti (boş: yok). Boss'un çağırdıkları ve bölünen parçalar hariç.")]
        [SerializeField] private FxCue spawnCue;
        [SerializeField] private Color spawnColor = new Color(0.72f, 0.42f, 1f);
        [Tooltip("Efektin yarıçapı (m); büyük düşmanda yarıçapıyla büyür.")]
        [SerializeField] private float spawnFxRadius = 0.7f;
        [Tooltip("Arenanın yarı genişliği (x, ±). Düşman yarıçapı ayrıca düşülür.")]
        [SerializeField] private float castleHalfWidth = 5f;
        [Tooltip("Zigzag'ın başta ve sonda söndüğü mesafe (m): doğuşta zıplamasın, hedefe tam varsın.")]
        [SerializeField] private float zigzagFade = 1.5f;

        /// <summary>25: yeni bölünmüş parçanın zarın çarpmasına kapalı kaldığı süre (sn).</summary>
        private const float SplitGrace = 0.4f;
        /// <summary>
        /// 40 (geliştiricinin telefon testi: "düşmanların vuruşları kaleye hasarları ya vermiyor ya da çok geç veriyor"): yana itme
        /// (27) hedefe yaklaştıkça söner (hedefe SepFadeNear'dan yakınken yok, SepFadeFar'dan uzakta tam) ve yürüme hızının en çok
        /// SepMaxOfWalk katı olur. Önceden itme yürümeden güçlü olabiliyordu: kuşatan komşusunun yanındaki / arkasındaki yuvaya
        /// yürüyen düşman (özellikle yavaşlar: Shield Tank 0.5 m/sn, itme en çok 1.5 m/sn) hedefinin 1 m yakınında sonsuza dek
        /// salınıp kuşatmaya geçmiyordu (ölçüm: L3, atışsız, 150 sn'de 5 düşmandan biri hiç vurmadı, 128 sn hedefinin dibinde yürüdü).
        /// </summary>
        private const float SepFadeNear = 0.4f, SepFadeFar = 2.5f, SepMaxOfWalk = 0.6f;

#if UNITY_EDITOR
        /// <summary>41 (yalnız editör testi): 40'tan önceki itme (kalibrasyon: geliştiricinin telefondaki oyunu bu koşuldaydı).</summary>
        public static bool LegacySeparationForTest;
#endif

        /// <summary>40: itmenin bu düşmana bu karedeki payı (m/sn): hedefe uzaklığa göre söner, yürüme hızıyla sınırlı.</summary>
        private static float SepFor(Enemy e, float distToTarget, float walkSpeed)
        {
#if UNITY_EDITOR
            if (LegacySeparationForTest) return e.SepX;
#endif
            float fade = Mathf.Clamp01((distToTarget - SepFadeNear) / (SepFadeFar - SepFadeNear));
            float cap = SepMaxOfWalk * Mathf.Max(0f, walkSpeed);
            return Mathf.Clamp(e.SepX * fade, -cap, cap);
        }

        private float _defaultHalfWidth = -1f;
        private FxSystem _fx;   // 19: menzilli atışların çizgisi ve vuruş efekti (sahnede tek; alan değil, sahne değişmesin)
        private readonly List<Enemy> _active = new List<Enemy>(64);
        private readonly Dictionary<EnemyConfig, Stack<Enemy>> _pools = new Dictionary<EnemyConfig, Stack<Enemy>>();

        public IReadOnlyList<Enemy> Active => _active;
        public int ActiveCount => _active.Count;
        /// <summary>True iken düşmanlar durur (örneğin kale düştü). 54: animasyonları da durur (<see cref="AnimPaused"/>).</summary>
        public bool Paused
        {
            get => _paused;
            set { _paused = value; AnimPaused = value; }
        }
        private bool _paused;

        /// <summary>
        /// 54 (geliştirici: "çekirdek düşünce düşmanlar arkada vurmaya devam ediyor"): düşman animasyonları dursun. Oyun bitince
        /// süre geri akıyor (yenilgi özeti); duraklatılmış düşmanın saldırı animasyonu ekranın arkasında dönüyordu.
        /// <see cref="EnemyVat"/> ve <see cref="EnemyAnimator"/> okur.
        /// </summary>
        public static bool AnimPaused { get; private set; }
        /// <summary>Yürüme hızı çarpanı (3b: Heroic "düşmanlar %20 hızlı"). Varsayılan 1.</summary>
        public float SpeedMultiplier { get; private set; } = 1f;
        /// <summary>Doğuştaki can çarpanı (3b: Heroic "düşman canı +%30"). Varsayılan 1; sonraki doğuşlardan itibaren.</summary>
        public float HpMultiplier { get; private set; } = 1f;
        /// <summary>41: kaleye kuşatma hasarı çarpanı (yakın ve menzilli; boss'un darbesi hariç). Varsayılan 1.</summary>
        public float SiegeDamageScale { get; set; } = 1f;

        /// <summary>Koşunun düşman çarpanları (ArenaDirector, RunModifiers).</summary>
        public void SetModifiers(float speed, float hp)
        {
            SpeedMultiplier = Mathf.Max(0.1f, speed);
            HpMultiplier = Mathf.Max(0.1f, hp);
            WalkAnimScale = SpeedMultiplier * PaceScale;
        }

        /// <summary>
        /// 27 düzeltme turu: seviye içi hız rampası (dalga tarifinin speedScale'i; WaveSpawner her dalganın başında yazar, koşu
        /// başında 1). Yürüme hızı SpeedMultiplier × PaceScale. Varsayılan 1.
        /// </summary>
        public float PaceScale { get; private set; } = 1f;

        public void SetPace(float pace)
        {
            PaceScale = Mathf.Max(0.1f, pace);
            WalkAnimScale = SpeedMultiplier * PaceScale;
        }

        /// <summary>
        /// 27: yürüme animasyonunun hız çarpanı (= SpeedMultiplier × PaceScale). Hız ×2'ye kadar çıkınca ayaklar kaymasın: EnemyVat ve
        /// EnemyAnimator yürüme oynatma hızını bununla çarpar.
        /// </summary>
        public static float WalkAnimScale { get; private set; } = 1f;

        private readonly Dictionary<EnemyConfig, float> _hpOverride = new Dictionary<EnemyConfig, float>();
        private readonly Dictionary<EnemyConfig, int> _costOverride = new Dictionary<EnemyConfig, int>();   // 75 (Ö1)
        private readonly Dictionary<EnemyConfig, float> _goldOverride = new Dictionary<EnemyConfig, float>();   // 75 (Ö1)

        /// <summary>
        /// 27 (K8): gezegenin düşman canları (EnemyConfig.maxHp yerine; LevelDirector seviye kurarken). Null / boş: config'teki.
        /// HpMultiplier (kurallar) bunun üstüne çarpılır.
        /// </summary>
        public void SetHpOverrides(EnemyHpOverride[] list)
        {
            _hpOverride.Clear();
            _costOverride.Clear();
            _goldOverride.Clear();
            if (list == null) return;
            foreach (var o in list)
            {
                if (o == null || o.enemy == null) continue;
                if (o.hp > 0f) _hpOverride[o.enemy] = o.hp;
                if (o.budgetCost > 0) _costOverride[o.enemy] = o.budgetCost;   // 75 (Ö1)
                if (o.gold > 0f) _goldOverride[o.enemy] = o.gold;
            }
        }

        /// <summary>75 (Ö1): dalga bütçesindeki maliyet (gezegenin ayarı, yoksa config'teki budgetCost).</summary>
        public int CostOf(EnemyConfig cfg) =>
            cfg == null ? 0 : _costOverride.TryGetValue(cfg, out int c) ? c : cfg.budgetCost;

        /// <summary>75 (Ö1): öldürme altını (gezegenin ayarı, yoksa config'teki goldReward; bonusGold ayrıca eklenir).</summary>
        public float GoldOf(EnemyConfig cfg) =>
            cfg == null ? 0f : _goldOverride.TryGetValue(cfg, out float g) ? g : cfg.goldReward;

        /// <summary>27: bu düşmanın bu seviyedeki taban canı (gezegenin ayarı, yoksa config).</summary>
        public float BaseHpOf(EnemyConfig cfg) =>
            cfg == null ? 0f : _hpOverride.TryGetValue(cfg, out float hp) ? hp : cfg.maxHp;

        public event Action<Enemy> Spawned;
        /// <summary>Hasar uygulandıktan sonra, ölümden önce. (düşman, uygulanan miktar)</summary>
        public event Action<Enemy, float> Damaged;
        /// <summary>26: Damaged ile aynı an, hasarın türüyle (The Gambler: zar çarpınca çalınan zar geri gelir).</summary>
        public event Action<Enemy, float, DamageType> DamagedBy;
        public event Action<Enemy> Killed;
        /// <summary>25: ölen düşmandan bir parça çıktı (ölenin tipi, parça). Spawned'dan sonra.</summary>
        public event Action<EnemyConfig, Enemy> SplitSpawned;
        /// <summary>25 (Crystal Rock): kalkan aurası bir düşmana kalkan verdi (veren, alan).</summary>
        public event Action<Enemy, Enemy> ShieldGiven;
        /// <summary>25: bir düşmanın kalkanı kırıldı (hasar kalkanı bitirdi).</summary>
        public event Action<Enemy> ShieldBroken;
        /// <summary>26: boss barikata darbe indirdi (boss, kaçıncı darbe).</summary>
        public event Action<Enemy, int> BossStruck;
        /// <summary>25: koşu boyunca kalkanların emdiği hasar ve verilen kalkan sayısı (test ve denge için).</summary>
        public float ShieldAbsorbed { get; private set; }
        /// <summary>26 (test): yalnız çarpmaya açık kabuğun (Prism Titan) geri çevirdiği zar dışı hasar.</summary>
        public float ShellBlocked { get; private set; }
        public int ShieldsGiven { get; private set; }

        private void OnEnable() => WindLane.Extra = WindShieldAt;

        private void OnDisable()
        {
            if (WindLane.Extra == (Func<Vector3, bool, Vector3>)WindShieldAt) WindLane.Extra = null;
            WindLane.ExtraCount = 0;
        }

        private void Awake()
        {
            if (_defaultHalfWidth < 0f) _defaultHalfWidth = castleHalfWidth;
            _fx = FindFirstObjectByType<FxSystem>();
            if (prewarmTypes == null) return;
            foreach (var cfg in prewarmTypes)
                if (cfg != null) Prewarm(cfg, cfg.poolSize > 0 ? cfg.poolSize : prewarmPerType);
        }

        // ------------------------------------------------------------------ havuz

        private void Prewarm(EnemyConfig cfg, int count)
        {
            var pool = PoolFor(cfg);
            for (int i = pool.Count; i < count; i++) pool.Push(Create(cfg));
        }

        private Stack<Enemy> PoolFor(EnemyConfig cfg)
        {
            if (!_pools.TryGetValue(cfg, out var pool))
            {
                pool = new Stack<Enemy>();
                _pools[cfg] = pool;
            }
            return pool;
        }

        private Enemy Create(EnemyConfig cfg)
        {
            var e = Instantiate(cfg.prefab, enemiesParent);
            e.name = cfg.prefab.name;
            e.gameObject.SetActive(false);
            return e;
        }

        // ------------------------------------------------------------------ yaşam döngüsü

        /// <summary>
        /// Kapıdan bir düşman çıkarır; kale hattında rastgele bir noktaya yürür. 27 (geliştiricinin testi): doğuş şeridin büyük
        /// kısmına yayıldı (eski ±1.2 m: grup yığın hâlinde yürüyor, tek zar hepsine vuruyordu); doğuşta ışınlanma efekti.
        /// </summary>
        public Enemy Spawn(EnemyConfig cfg) => Spawn(cfg, float.NaN);

        /// <summary>
        /// 36: verilen hizadan (laneX, dünya x; formasyon) çıkarır, hizaya yakın bir kuşatma yuvasına yürür. NaN: rastgele hiza.
        /// </summary>
        public Enemy Spawn(EnemyConfig cfg, float laneX)
        {
            Vector3 p = spawnPoint.position;
            float half = HalfWidthFor(cfg);
            float sw = Mathf.Min(spawnHalfWidth, Mathf.Max(0f, half - (SideBlocks ? blockedEdgeMargin : spawnEdgeMargin)));
            p.x += float.IsNaN(laneX) ? UnityEngine.Random.Range(-sw, sw) : Mathf.Clamp(laneX, -sw, sw);
            p.y = 0f;
            var target = TargetFor(cfg, p.x, out int slot);
            var e = Spawn(cfg, p, target);
            SetSlot(e, slot);
            if (spawnCue != null && _fx != null) _fx.Play(spawnCue, p, spawnFxRadius * Mathf.Max(1f, cfg.radius / 0.45f), spawnColor);
            return e;
        }

        /// <summary>36: kapıdan çıkışın genel yarı genişliği (formasyonlar için; düşmanın yarıçapına göre Spawn ayrıca daraltır).</summary>
        public float SpawnSpan =>
            Mathf.Min(spawnHalfWidth, Mathf.Max(0f, castleHalfWidth - 0.5f - (SideBlocks ? blockedEdgeMargin : spawnEdgeMargin)));

        /// <summary>
        /// 36: kale hattındaki hedef. Yuvalar açıksa hizaya (desiredX) yakın ve az dolu yuva (bedel: uzaklık + doluluk × slotCrowdCost);
        /// dolu yuvada arka sırada durur. Boss yuva almaz, düz yürür. Yuvalar kapalıysa eski davranış (rastgele).
        /// </summary>
        private Vector3 TargetFor(EnemyConfig cfg, float desiredX, out int slot)
        {
            float half = HalfWidthFor(cfg);
            float z = castle.FrontZ + Mathf.Max(cfg.radius, cfg.attackRange);
            slot = -1;
            if (slotSpacing <= 0f) return new Vector3(UnityEngine.Random.Range(-half, half), 0f, z);
            if (cfg.boss != null) return new Vector3(Mathf.Clamp(desiredX, -half, half), 0f, z);
            EnsureSlots();
            var occ = cfg.isFlying ? _slotAir : _slotGround;
            int best = -1;
            float bestCost = float.MaxValue;
            for (int k = 0; k < _slotX.Length; k++)
            {
                float c = Mathf.Abs(_slotX[k] - desiredX) + occ[k] * slotCrowdCost + UnityEngine.Random.value * 0.05f;
                if (c < bestCost) { bestCost = c; best = k; }
            }
            if (best < 0) return new Vector3(Mathf.Clamp(desiredX, -half, half), 0f, z);
            int row = Mathf.Min(occ[best], Mathf.Max(0, slotRows - 1));
            occ[best]++;
            slot = best;
            float x = Mathf.Clamp(_slotX[best] + UnityEngine.Random.Range(-slotJitter, slotJitter), -half, half);
            return new Vector3(x, 0f, Mathf.Min(z + row * slotRowSpacing, spawnPoint.position.z));
        }

        private static void SetSlot(Enemy e, int slot)
        {
            if (e == null) return;
            e.Slot = slot;
            e.SlotX = e.Target.x;
        }

        /// <summary>
        /// 48 (testçi: "kaleye geldiklerinde vurmak yerine eğer o rotadaki noktada değillerse oraya gidiyorlar"): savrulan düşman
        /// eski yuvasına (yana) dönmez; indiği hizada kale hattına düz yürür ve orada kuşatır. Hattaki yer doluysa o düşmanın
        /// arkasında durur (en çok slotRows sıra). Yuva doluluğu bu x'e en yakın yuvaya geçer. Boss değişmedi (kendi darbe döngüsü var).
        /// </summary>
        private void Retarget(Enemy e, Vector3 from)
        {
            var cfg = e.Config;
            if (!Fix48 || cfg == null || cfg.boss != null || slotSpacing <= 0f || castle == null) return;
            float half = HalfWidthFor(cfg);
            float lineZ = castle.FrontZ + Mathf.Max(cfg.radius, cfg.attackRange);
            var t = new Vector3(Mathf.Clamp(from.x, -half, half), 0f, lineZ);
            for (int row = 1; row < Mathf.Max(1, slotRows) && !SpotFree(e, t); row++) t.z = lineZ + row * slotRowSpacing;
            t.z = Mathf.Min(t.z, spawnPoint.position.z);
            e.Target = t;
            ClaimNearestSlot(e, t.x);
        }

        /// <summary>48: bulunduğu x'e en yakın yuvayı tutar (yuva doluluğu doğru kalsın; itme bu x'ten en çok slotDrift kaydırır).</summary>
        private void ClaimNearestSlot(Enemy e, float x)
        {
            e.SlotX = x;
            if (e.Slot < 0 || _slotX.Length == 0) return;
            int best = 0;
            for (int k = 1; k < _slotX.Length; k++) if (Mathf.Abs(_slotX[k] - x) < Mathf.Abs(_slotX[best] - x)) best = k;
            if (best == e.Slot) return;
            ReleaseSlot(e);
            var occ = e.Config.isFlying ? _slotAir : _slotGround;
            occ[best]++;
            e.Slot = best;
        }

        /// <summary>48: bu noktada kuşatabilir mi: kuşatan bir komşunun üstüne binmesin (yarıçaplar toplamının %80'i).</summary>
        private bool SpotFree(Enemy e, Vector3 p)
        {
            bool fly = e.Config.isFlying;
            for (int i = 0; i < _active.Count; i++)
            {
                var b = _active[i];
                if (b == e || !b.IsAlive || b.State != EnemyState.Sieging || b.Config.isFlying != fly) continue;
                Vector3 q = b.Body.position;
                float dx = q.x - p.x, dz = q.z - p.z, min = (e.Config.radius + b.Config.radius) * 0.8f;
                if (dx * dx + dz * dz < min * min) return false;
            }
            return true;
        }

        /// <summary>48: hatta varıp hedefinden bu kadar (m) yanda kalan düşman hat boyunca yürümez, yer boşsa olduğu yerde kuşatır.</summary>
        private const float ArriveInPlaceSide = 0.3f;

#if UNITY_EDITOR
        /// <summary>48 (yalnız editör testi): 48'den önceki davranış (savrulan düşman eski yuvasına döner; karşılaştırma için).</summary>
        public static bool Legacy48ForTest;
        private static bool Fix48 => !Legacy48ForTest;
#else
        private static bool Fix48 => true;
#endif

        /// <summary>36: yuvalar şeride göre (bloklu düzende kapının genişliği kadar: yan bloklara çapraz girilmesin).</summary>
        private void EnsureSlots()
        {
            float span = SideBlocks ? Mathf.Max(0.5f, SpawnSpan) : Mathf.Max(0.5f, castleHalfWidth - 0.5f);
            if (_slotX.Length > 0 && Mathf.Approximately(span, _slotKey)) return;
            _slotKey = span;
            int n = Mathf.Max(2, Mathf.FloorToInt(2f * span / Mathf.Max(0.3f, slotSpacing)) + 1);
            _slotX = new float[n];
            _slotGround = new int[n];
            _slotAir = new int[n];
            for (int k = 0; k < n; k++) _slotX[k] = Mathf.Lerp(-span, span, k / (float)(n - 1));
            for (int i = 0; i < _active.Count; i++) _active[i].Slot = -1;   // eski yuvalar geçersiz
        }

        private void ReleaseSlot(Enemy e)
        {
            if (e.Slot < 0) return;
            var occ = e.Config != null && e.Config.isFlying ? _slotAir : _slotGround;
            if (e.Slot < occ.Length && occ[e.Slot] > 0) occ[e.Slot]--;
            e.Slot = -1;
        }

        /// <summary>36 (test): yuvaların x'i ve doluluğu (yer).</summary>
        public string SlotReport()
        {
            var sb = new System.Text.StringBuilder();
            for (int k = 0; k < _slotX.Length; k++) sb.Append(_slotX[k].ToString("0.0")).Append(':').Append(_slotGround[k]).Append(' ');
            return sb.ToString();
        }

        /// <summary>
        /// 26: verilen yerden bir düşman çıkarır (boss'un çağırdıkları); kale hattında rastgele bir noktaya yürür. Yer şeridin
        /// ve alanın içinde tutulur; grace süresince zarın çarpmasına kapalı.
        /// </summary>
        public Enemy SpawnAt(EnemyConfig cfg, Vector3 position, float grace = 0f)
        {
            if (cfg == null || castle == null) return null;
            float half = HalfWidthFor(cfg);
            position.y = 0f;
            position.x = Mathf.Clamp(position.x, -half, half);
            position.z = Mathf.Clamp(position.z, castle.FrontZ + cfg.radius + 0.5f, spawnPoint.position.z);
            var target = TargetFor(cfg, position.x, out int slot);   // 36
            var e = Spawn(cfg, position, target);
            SetSlot(e, slot);
            e.GraceTimer = grace;
            return e;
        }

        public Enemy Spawn(EnemyConfig cfg, Vector3 position, Vector3 target)
        {
            var pool = PoolFor(cfg);
            var e = pool.Count > 0 ? pool.Pop() : Create(cfg);
            e.Activate(cfg, position, target);
            e.Hp = e.MaxHp = BaseHpOf(cfg) * HpMultiplier;   // 27: gezegenin can ayarı
            e.Index = _active.Count;
            _active.Add(e);
            Spawned?.Invoke(e);
            return e;
        }

        /// <summary>
        /// Hasar verir. Ölürse havuza döner ve true döner.
        /// Mermi hasarı ön kalkanın kapsadığı açıdan geliyorsa azalır (Shield Tank, GDD 5.1).
        /// </summary>
        public bool Damage(Enemy e, float amount, DamageType type = DamageType.Area, Vector3? source = null)
        {
            if (e == null || !e.IsAlive || amount <= 0f) return false;
            if (e.Invulnerable) return false;   // 26: boss eşik hareketinde
            var cfg = e.Config;
            if (type == DamageType.Projectile && cfg.frontShieldReduction > 0f && source.HasValue)
            {
                Vector3 to = source.Value - e.Position;
                to.y = 0f;
                Vector3 fwd = e.Body.rotation * Vector3.forward;
                fwd.y = 0f;
                if (to.sqrMagnitude > 1e-4f && Vector3.Angle(fwd, to) <= cfg.frontShieldArcDeg * 0.5f)
                {
                    amount *= 1f - cfg.frontShieldReduction;
                    Sfx.EmitAt(SfxId.ShieldBlock, e.Position);   // 31
                }
            }
            // 25 (Crystal Rock): kristal kalkan hasarı önce emer
            if (e.Shield > 0f)
            {
                // 26 (Prism Titan): yalnız zarın çarpması kabuğu aşındırır; başka hasar kabuklu boss'a hiç işlemez
                if (e.ShieldImpactOnly && type != DamageType.Impact)
                {
                    ShellBlocked += amount;
                    return false;
                }
                float a = Mathf.Min(e.Shield, amount);
                e.Shield -= a;
                amount -= a;
                ShieldAbsorbed += a;
                if (e.Shield <= 0f)
                {
                    e.Shield = 0f;
                    e.ShieldImpactOnly = false;
                    ShieldBroken?.Invoke(e);
                }
                if (amount <= 0f) return false;
            }
            // 26 (boss): tek vuruş sıradaki eşiği geçemez (BossSystem eşiğe inince hareketi başlatır)
            if (e.HpFloor > 0f && e.Hp - amount < e.HpFloor)
            {
                amount = e.Hp - e.HpFloor;
                if (amount <= 0f) return false;
            }
            e.Hp -= amount;
            Damaged?.Invoke(e, amount);
            DamagedBy?.Invoke(e, amount, type);
            if (e.Hp > 0f) return false;
            e.Hp = 0f;
            Killed?.Invoke(e);
            // 25: bölünme. Önce ölen havuza döner (geriye gezen döngüler parçalara bu çağrıda bakmaz), sonra parçalar çıkar
            Vector3 at = e.Position, facing = e.Body.rotation * Vector3.forward;
            Despawn(e);
            if (cfg.deathBlastRange > 0f) DeathBlast(cfg, at);
            if (!_noSplit && cfg.splitInto != null && cfg.splitCount > 0) Split(cfg, at, facing);   // 35: Devam Et temizlemesinde yok
            return true;
        }

        private bool _noSplit;

        /// <summary>
        /// 35: Devam Et temizlemesi. Düşmanı kalkanıyla birlikte öldürür (kalkanlı Crystal Infantry de temizlensin) ve ölen bölünmez
        /// (Shardback'in parçaları kale dibinde çıkmasın). Ödül, Killed olayı ve ölüm patlamasının efekti Damage'daki gibi (kale
        /// yıkıkken patlama barikata işlemez). Ölürse true.
        /// </summary>
        public bool Clear(Enemy e)
        {
            if (e == null || !e.IsAlive) return false;
            _noSplit = true;
            try { return Damage(e, e.Hp + Mathf.Max(0f, e.Shield) + 1f); }
            finally { _noSplit = false; }
        }

        /// <summary>25: ölüm patlamaları (Magma Hound) ve barikata değenleri; koşu boyunca sayılır (test ve denge için).</summary>
        public int DeathBlasts { get; private set; }
        public int DeathBlastHits { get; private set; }

        /// <summary>
        /// 25: Magma Hound ölünce patlar. Efekt her yerde; barikata deathBlastRange'den (kuşatma hattından) yakınken öldüyse
        /// barikat deathBlastDamage alır: onu barikata varmadan, uzakta öldürmek gerekir.
        /// </summary>
        private void DeathBlast(EnemyConfig cfg, Vector3 at)
        {
            at.y = 0f;
            bool near = castle != null && !castle.IsDestroyed && at.z - castle.FrontZ <= cfg.deathBlastRange;
            if (_fx != null && cfg.deathBlastCue != null) _fx.Play(cfg.deathBlastCue, at, cfg.deathBlastRadius, cfg.deathBlastColor);
            DeathBlasts++;
            if (!near) return;
            DeathBlastHits++;
            if (cfg.deathBlastDamage > 0f) castle.TakeDamage(cfg.deathBlastDamage, cfg);   // 50: kaynağıyla
        }

        /// <summary>
        /// 25: ölen düşmanın parçaları (Shardback → 2 Shard). Ölenin yerinden çıkarlar, iki yana savrulurlar, kale hattında
        /// kendi hedeflerine yürürler. Kısa bir süre (SplitGrace) zarın çarpmasına kapalıdırlar: içinden geçen zar onları hemen
        /// ezmesin, bölünme alan hasarını ödüllendirsin.
        /// </summary>
        private void Split(EnemyConfig parent, Vector3 at, Vector3 forward)
        {
            var child = parent.splitInto;
            if (child == null || child == parent || castle == null) return;
            int n = parent.splitCount;
            at.y = 0f;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.back;
            Vector3 side = Vector3.Cross(Vector3.up, forward.normalized);
            float half = HalfWidthFor(child);
            Sfx.EmitAt(SfxId.Split, at);   // 31
            for (int k = 0; k < n; k++)
            {
                float u = n == 1 ? 0f : k / (float)(n - 1) * 2f - 1f;   // -1 .. 1
                Vector3 p = at + side * (u * 0.15f);
                p.x = Mathf.Clamp(p.x, -half, half);
                p.z = Mathf.Max(p.z, castle.FrontZ + child.radius);
                // 36: parçalar savruldukları yana yakın yuvalara (eski: rastgele)
                var target = TargetFor(child, p.x + u * Mathf.Max(0.5f, parent.splitSpread), out int slot);
                var e = Spawn(child, p, target);
                SetSlot(e, slot);
                e.GraceTimer = SplitGrace;
                if (parent.splitSpread > 0f && u != 0f)
                    Knockback(e, side * Mathf.Sign(u), parent.splitSpread * Mathf.Abs(u), 0.3f, 0.35f, true);
                SplitSpawned?.Invoke(parent, e);
            }
        }

        /// <summary>
        /// Düşmanı yatay yönde savurur (kısa bir sıçrama ile). Bitince hedefine yeniden yürür.
        /// Mesafe tipin savrulma direnciyle azalır. Varış noktası arenanın içinde tutulur.
        /// 24: ignoreResistance (Devam Et: boss'u geri iter) direnci yok sayar.
        /// </summary>
        public void Knockback(Enemy e, Vector3 direction, float distance, float duration, float hop, bool ignoreResistance = false)
        {
            if (e == null || !e.IsAlive || duration <= 0f) return;
            float resist = ignoreResistance ? 0f : e.Config.knockbackResistance;
            if (resist >= 1f) return;
            // 25: buzdaki düşman daha uzağa kayar (SurfaceZone)
            if (SurfaceZone.Count > 0)
            {
                var surf = SurfaceZone.At(e.Body.position);
                if (surf != null) distance *= surf.KnockbackMultiplier;
            }
            // 25: düşük yerçekimi (Crystal Rock): düşman da hafif: daha uzağa, daha yükseğe, daha uzun
            float k = PlanetPhysics.KnockbackScale;
            if (k != 1f)
            {
                distance *= k;
                hop *= k * k;
                duration *= k;
            }
            distance *= 1f - resist;
            hop *= 1f - resist;
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f) return;
            float r = e.Config.radius;
            Vector3 from = e.Body.position;
            from.y = 0f;
            Vector3 to = from + direction.normalized * distance;
            // 25 (Storm Giant): rüzgâr koridorunda savrulan düşman rüzgâr yönünde fazladan kayar (direnciyle azalır)
            if (WindLane.Count > 0) to += WindLane.DriftAt(from) * (1f - resist);
            float half = HalfWidthFor(e.Config);
            to.x = Mathf.Clamp(to.x, -half, half);
            to.z = Mathf.Clamp(to.z, castle.FrontZ + r, spawnPoint.position.z);
            e.KnockFrom = from;
            e.KnockTo = to;
            e.KnockTime = 0f;
            e.KnockDuration = duration;
            e.KnockHop = hop;
            e.KnockFloat = false;   // 25: havadaki (Levitate) düşman savrulursa normal sıçramayla iner; iniş hasarı yine işler
            e.State = EnemyState.Knocked;
        }

        /// <summary>
        /// 26: düşmanı verilen noktaya savurur; direnç, zemin ve yerçekimi çarpanları yok (boss'un eşikte geri itilmesi, darbeden
        /// sonra alanın ortasına savrulması). Varış noktası şeridin ve alanın içinde tutulur.
        /// </summary>
        public void KnockTo(Enemy e, Vector3 to, float duration, float hop)
        {
            if (e == null || !e.IsAlive || duration <= 0f) return;
            Vector3 from = e.Body.position;
            from.y = 0f;
            to.y = 0f;
            float half = HalfWidthFor(e.Config);
            to.x = Mathf.Clamp(to.x, -half, half);
            to.z = Mathf.Clamp(to.z, castle.FrontZ + e.Config.radius, spawnPoint.position.z);
            e.KnockFrom = from;
            e.KnockTo = to;
            e.KnockTime = 0f;
            e.KnockDuration = duration;
            e.KnockHop = hop;
            e.KnockFloat = false;
            e.State = EnemyState.Knocked;
        }

        /// <summary>25: koşu boyunca havaya kaldırılan düşman sayısı (test ve denge için).</summary>
        public int Levitations { get; private set; }
        private readonly List<Enemy> _landings = new List<Enemy>(16);

        /// <summary>
        /// 25 (Crystal Rock, Levitate yüzü): düşmanı yerinde havaya kaldırır: hızla yükselir, süzülür, düşer (süre boyunca
        /// yürümez, vurmaz); inince landDamage alır. Yükseklik savrulma direnciyle azalır; direnci tam olan (boss) havalanmaz:
        /// false döner (yüz yalnız hasar verir). Aynı anda ikinci kez kaldırılırsa süre yeniden başlar, iniş hasarı büyüğü.
        /// </summary>
        public bool Levitate(Enemy e, float duration, float height, float landDamage, FxCue landCue, Color landColor)
        {
            if (e == null || !e.IsAlive || duration <= 0f) return false;
            float resist = e.Config.knockbackResistance;
            if (resist >= 1f) return false;
            Vector3 at = e.Body.position;
            at.y = 0f;
            e.KnockFrom = at;
            e.KnockTo = at;
            e.KnockTime = 0f;
            e.KnockDuration = duration;
            e.KnockHop = height * (1f - resist);
            e.KnockFloat = true;
            e.LandDamage = Mathf.Max(e.LandDamage, landDamage);
            e.LandCue = landCue;
            e.LandColor = landColor;
            e.State = EnemyState.Knocked;
            Levitations++;
            return true;
        }

        /// <summary>Levitate'in yükseklik eğrisi 0..1: hızlı yükselir, hafifçe salınarak süzülür, hızlanarak düşer.</summary>
        private static float FloatCurve(float u)
        {
            if (u < 0.2f) return Mathf.SmoothStep(0f, 1f, u / 0.2f);
            if (u < 0.75f) return 1f + 0.06f * Mathf.Sin((u - 0.2f) / 0.55f * Mathf.PI * 2f);
            float f = (u - 0.75f) / 0.25f;
            return 1f - f * f;
        }

        /// <summary>Kısa beyaz parlama (vuruş geri bildirimi).</summary>
        public void Flash(Enemy e, float duration)
        {
            if (e == null || !e.IsAlive) return;
            e.FlashTimer = duration;
            e.RefreshTint();
        }

        /// <summary>
        /// 10: vuruş hissi: görsel kısa bir an yana genişleyip basıklaşır (amount 0.3 = %30), sonra eski boyuna döner.
        /// </summary>
        public void Punch(Enemy e, float amount, float duration)
        {
            if (e == null || !e.IsAlive || e.Visual == null || duration <= 0f || amount <= 0f) return;
            e.PunchAmount = amount;
            e.PunchDuration = duration;
            e.PunchTimer = duration;
        }

        /// <summary>Dondurur: yürümez, duvara vurmaz. Daha uzun süre varsa kısaltılmaz. 25: süre soğuk direnciyle kısalır.</summary>
        public void Freeze(Enemy e, float duration)
        {
            if (e == null || !e.IsAlive || duration <= 0f) return;
            duration *= 1f - e.Config.freezeResistance;   // 25: Shardback donmaz, Frost Infantry yarı süre
            if (duration <= 0f) return;
            e.FrozenTimer = Mathf.Max(e.FrozenTimer, duration);
            e.RefreshTint();
        }

        /// <summary>Aktif listeden çıkarır (sona taşıyarak, sıra korunmaz) ve havuza koyar.</summary>
        public void Despawn(Enemy e)
        {
            int i = e.Index;
            if (i < 0 || i >= _active.Count || _active[i] != e) return;
            int last = _active.Count - 1;
            if (i != last)
            {
                _active[i] = _active[last];
                _active[i].Index = i;
            }
            _active.RemoveAt(last);
            e.Index = -1;
            ReleaseSlot(e);   // 36
            e.State = EnemyState.Pooled;
            e.FlashTimer = 0f;
            e.FrozenTimer = 0f;
            e.ResetPunch();
            e.RefreshTint();
            e.gameObject.SetActive(false);
            PoolFor(e.Config).Push(e);
        }

        public void DespawnAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--) Despawn(_active[i]);
        }

        private float HalfWidthFor(EnemyConfig cfg) => Mathf.Max(0f, castleHalfWidth - cfg.radius - 0.05f);

        /// <summary>Düşman şeridinin yarı genişliği (12: arenaya göre; hedef, zigzag ve savrulma bunun içinde). 0 ya da eksi: varsayılan.</summary>
        public void SetLaneHalfWidth(float halfWidth)
        {
            if (_defaultHalfWidth < 0f) _defaultHalfWidth = castleHalfWidth;
            castleHalfWidth = halfWidth > 0f ? halfWidth : _defaultHalfWidth;
            _slotKey = -1f;   // 36: yuvalar yeni şeride göre yeniden kurulur
            _slotX = new float[0];
        }

        /// <summary>Şu anki şerit yarı genişliği (m).</summary>
        public float LaneHalfWidth => castleHalfWidth;

        // ------------------------------------------------------------------ simülasyon

        private void FixedUpdate()
        {
            if (Paused) return;
            float dt = Time.fixedDeltaTime;
            int windShields = 0;
            ComputeSeparation();   // 27
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                bool frozen = e.FrozenTimer > 0f;
                bool held = e.HoldTimer > 0f;   // 26: boss eşikte duruyor
                if (held) e.HoldTimer = Mathf.Max(0f, e.HoldTimer - dt);
                if (e.Config.windShieldRadius > 0f && !frozen) windShields++;   // 25 (Storm Giant): Gale Walker
                if (frozen)
                {
                    e.FrozenTimer -= dt;
                    if (e.FrozenTimer <= 0f) { e.FrozenTimer = 0f; e.RefreshTint(); }
                }
                e.MoveFactor = SlowFactor(e) * WindFactor(e);   // 25: Glacier; Storm Courier rüzgârda hızlanır
                if (!frozen && e.Config.shieldAuraAmount > 0f) TickAura(e, dt);   // 25: Prism Warden
                switch (e.State)
                {
                    // donmuş düşman yürümez ve vurmaz; savrulma yine de tamamlanır
                    case EnemyState.Walking:
                        if (frozen || held) break;
                        if (WindLane.LaneCount > 0 && TickWindPush(e, dt)) break;   // 25 (Storm Giant): Gale
                        if (e.Config.movement == EnemyMovement.Zigzag) TickZigzag(e, dt);
                        else TickWalk(e, dt);
                        break;
                    case EnemyState.Sieging:
                        if (frozen || held) break;
                        // 25 (Storm Giant): Gale barikattaki düşmanı da geri iter (yeniden yürür)
                        if (WindLane.LaneCount > 0 && TickWindPush(e, dt)) { e.State = EnemyState.Walking; e.SiegeTimer = 0f; break; }
                        TickSiege(e, dt);
                        break;
                    case EnemyState.Knocked: TickKnock(e, dt); break;
                }
            }
            WindLane.ExtraCount = windShields;
            // 25: Levitate inişleri (hasar döngünün dışında: ölen düşman listeden çıkar)
            if (_landings.Count > 0)
            {
                for (int i = 0; i < _landings.Count; i++)
                {
                    var e = _landings[i];
                    float dmg = e.LandDamage;
                    e.LandDamage = 0f;
                    if (!e.IsAlive) continue;
                    if (_fx != null && e.LandCue != null) _fx.Play(e.LandCue, e.Position, e.Config.radius * 2f, e.LandColor);
                    if (dmg > 0f) Damage(e, dmg, DamageType.Area);
                }
                _landings.Clear();
            }
        }

        /// <summary>
        /// 25 (Crystal Rock): kalkan aurası. Her aralıkta yarıçaptaki diğer düşmanların kalkanını en az aura değerine çıkarır
        /// (üst üste binmez; aura verenler birbirine vermez: iki Warden birbirini sonsuza dek korumasın). Donmuşken atmaz.
        /// </summary>
        private void TickAura(Enemy w, float dt)
        {
            w.AuraTimer -= dt;
            if (w.AuraTimer > 0f) return;
            var c = w.Config;
            w.AuraTimer += c.shieldAuraInterval;
            float amount = c.shieldAuraAmount;
            Vector3 p = w.Position;
            for (int j = 0; j < _active.Count; j++)
            {
                var e = _active[j];
                if (e == w || !e.IsAlive || e.Config.shieldAuraAmount > 0f || e.Shield >= amount || e.ShieldImpactOnly) continue;
                Vector3 d = e.Position - p;
                d.y = 0f;
                float r = c.shieldAuraRadius + e.Config.radius;
                if (d.sqrMagnitude > r * r) continue;
                e.Shield = amount;
                e.ShieldMax = Mathf.Max(e.ShieldMax, amount);
                ShieldsGiven++;
                ShieldGiven?.Invoke(w, e);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _active.Count; i++)
            {
                var e = _active[i];
                if (e.GraceTimer > 0f) e.GraceTimer = Mathf.Max(0f, e.GraceTimer - dt);
                if (e.FlashTimer > 0f)
                {
                    e.FlashTimer -= dt;
                    if (e.FlashTimer <= 0f) { e.FlashTimer = 0f; e.RefreshTint(); }
                }
                if (e.PunchTimer > 0f)
                {
                    e.PunchTimer -= dt;
                    if (e.PunchTimer <= 0f) { e.ResetPunch(); continue; }
                    float k = e.PunchTimer / e.PunchDuration;   // 1 → 0
                    float s = e.PunchAmount * k * k;
                    e.Visual.localScale = Vector3.Scale(e.VisualScale, new Vector3(1f + s, 1f - 0.6f * s, 1f + s));
                }
            }
        }

        private void TickWalk(Enemy e, float dt)
        {
            Vector3 pos = e.Body.position;
            pos.y = 0f;
            Vector3 to = e.Target - pos;
            to.y = 0f;
            float speed = e.Config.moveSpeed * SpeedMultiplier * PaceScale * e.MoveFactor * e.SpeedScale;   // 26: SpeedScale; 27: PaceScale
            float step = speed * dt;
            float dist = to.magnitude;
            if (dist <= step)
            {
                Arrive(e);
                return;
            }
            // 48: kale hattına vardı ama hedefinin yanında: hat boyunca yürümez, yer boşsa olduğu yerde kuşatır (boss hariç)
            if (Fix48 && Mathf.Abs(to.z) <= Mathf.Max(step, 0.05f) && Mathf.Abs(to.x) > ArriveInPlaceSide && e.Config.boss == null &&
                SpotFree(e, pos))
            {
                e.Target.x = pos.x;
                ClaimNearestSlot(e, pos.x);
                Arrive(e);
                return;
            }
            Vector3 next = pos + to / dist * step;
            float sep = e.SepX != 0f ? SepFor(e, dist, speed) : 0f;   // 40
            if (sep != 0f)
            {
                // 27: komşulardan yana uzaklaş; hedef de kayar (şeridini değiştirir, geri dönmez)
                float half = HalfWidthFor(e.Config);
                float s = sep * dt;
                next.x = Mathf.Clamp(next.x + s, -half, half);
                e.Target.x = Mathf.Clamp(e.Target.x + s, -half, half);
                if (e.Slot >= 0) e.Target.x = Mathf.Clamp(e.Target.x, e.SlotX - slotDrift, e.SlotX + slotDrift);   // 36: yuvasında kalır
            }
            e.Body.MovePosition(next);
        }

        /// <summary>
        /// 27 (geliştiricinin testi): yürüyen düşmanlar komşularından (yarıçaplar + separationGap) uzak durmaya çalışır; yalnız
        /// yana itilir (ilerleme yavaşlamaz), barikattakiler ve boss itilmez ama başkalarını iter. Uçanlar yalnız uçanlarla.
        /// Zar bir sıradan geçince hepsine birden değmesin (toplu vuruş kalır, azalır).
        /// </summary>
        private void ComputeSeparation()
        {
            int n = _active.Count;
            for (int i = 0; i < n; i++) _active[i].SepX = 0f;
            if (separationGap <= 0f || separationSpeed <= 0f) return;
            for (int i = 0; i < n; i++)
            {
                var a = _active[i];
                if (a.State != EnemyState.Walking || a.Config.boss != null || !a.IsAlive) continue;
                Vector3 pa = a.Body.position;
                bool fa = a.Config.isFlying;
                float push = 0f;
                for (int j = 0; j < n; j++)
                {
                    if (i == j) continue;
                    var b = _active[j];
                    if (!b.IsAlive || b.Config.isFlying != fa) continue;
                    float min = a.Config.radius + b.Config.radius + separationGap;
                    Vector3 pb = b.Body.position;
                    float dx = pb.x - pa.x, dz = pb.z - pa.z;
                    if (dx > min || dx < -min || dz > min || dz < -min) continue;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d >= min) continue;
                    float side = Mathf.Abs(dx) > 1e-3f ? -Mathf.Sign(dx) : (i < j ? -1f : 1f);
                    push += side * (1f - d / min);
                }
                a.SepX = Mathf.Clamp(push, -1f, 1f) * separationSpeed;
            }
        }

        /// <summary>
        /// Keskin zigzag (üçgen dalga): kaleye doğru ilerleme hızı moveSpeed, yana sapma
        /// ±amplitüd. Başta ve sonda söner, hedefe tam varır (Design Session #4).
        /// </summary>
        private void TickZigzag(Enemy e, float dt)
        {
            var cfg = e.Config;
            float zspeed = cfg.moveSpeed * SpeedMultiplier * PaceScale * e.MoveFactor * e.SpeedScale;
            float sepZ = e.SepX != 0f ? SepFor(e, e.PathLength - e.PathS, zspeed) : 0f;   // 40
            if (sepZ != 0f)
            {
                // 27: komşulardan yana uzaklaş (yol yana kayar)
                float hw = HalfWidthFor(cfg);
                float s = sepZ * dt;
                e.PathOrigin.x += s;
                e.Target.x = Mathf.Clamp(e.Target.x + s, -hw, hw);
                if (e.Slot >= 0) e.Target.x = Mathf.Clamp(e.Target.x, e.SlotX - slotDrift, e.SlotX + slotDrift);   // 36
            }
            e.PathS += zspeed * dt;
            if (e.PathS >= e.PathLength)
            {
                Arrive(e);
                return;
            }
            float fade = Mathf.Clamp01(e.PathS / zigzagFade) * Mathf.Clamp01((e.PathLength - e.PathS) / zigzagFade);
            float wl = Mathf.Max(0.1f, cfg.zigzagWavelength);
            float offset = cfg.zigzagAmplitude * fade * Triangle(e.PathS / wl + e.PathPhase);
            Vector3 side = Vector3.Cross(Vector3.up, e.PathDir);
            Vector3 p = e.PathOrigin + e.PathDir * e.PathS + side * offset;
            float half = HalfWidthFor(cfg);
            p.x = Mathf.Clamp(p.x, -half, half);
            p.y = 0f;
            // 48: kale hattında ama hedefinin yanında: yer boşsa olduğu yerde kuşatır
            if (Fix48 && Mathf.Abs(p.z - e.Target.z) <= 0.05f && Mathf.Abs(e.Target.x - p.x) > ArriveInPlaceSide && cfg.boss == null &&
                SpotFree(e, p))
            {
                e.Target.x = p.x;
                ClaimNearestSlot(e, p.x);
                Arrive(e);
                return;
            }

            Vector3 d = p - e.Body.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-8f) e.Body.MoveRotation(Quaternion.LookRotation(d));
            e.Body.MovePosition(p);
        }

        /// <summary>
        /// 25: yavaşlatan zemin alanı (Glacier): yürüme hızı çarpanı. Soğuk direnci yavaşlatmayı azaltır (Shardback hiç
        /// yavaşlamaz). Uçanlar da (19: yüz etkileri uçanları da etkiler).
        /// </summary>
        private static float SlowFactor(Enemy e)
        {
            if (SurfaceZone.Count == 0) return 1f;
            float slow = SurfaceZone.EnemySlowAt(e.Body.position) * (1f - e.Config.freezeResistance);
            return Mathf.Clamp01(1f - slow);
        }

        /// <summary>
        /// 25 (Storm Giant, Gale yüzü): düşmanı iten rüzgâr koridorundaki (WindLane.enemyPush) düşman ilerleyemez, rüzgâr
        /// yönünde itilir (savrulma direnciyle azalır; tam dirençli boss etkilenmez). Yol bulunduğu yerden yeniden kurulur.
        /// Düzenlerdeki koridorlar düşmanı itmez (enemyPush 0). İtildiyse true.
        /// </summary>
        private bool TickWindPush(Enemy e, float dt)
        {
            Vector3 pos = e.Body.position;
            Vector3 push = WindLane.EnemyPushAt(pos);
            if (push.sqrMagnitude < 1e-6f) return false;
            float k = 1f - e.Config.knockbackResistance;
            if (k <= 0f) return false;
            Vector3 p = pos + push * (k * dt);
            p.y = 0f;
            float half = HalfWidthFor(e.Config);
            p.x = Mathf.Clamp(p.x, -half, half);
            p.z = Mathf.Clamp(p.z, castle.FrontZ + e.Config.radius, spawnPoint.position.z);
            e.Body.MovePosition(p);
            e.ResetPath(p, 0f);
            WindPushTime += dt;
            return true;
        }

        /// <summary>25: koşu boyunca düşmanların Gale ile itildiği toplam süre (düşman × sn; test için).</summary>
        public float WindPushTime { get; private set; }

        /// <summary>25 (Storm Giant): rüzgâr koridorundaki düşmanın yürüme hızı çarpanı (Storm Courier: rüzgârla gider).</summary>
        private static float WindFactor(Enemy e)
        {
            float k = e.Config.windSpeedMultiplier;
            if (Mathf.Approximately(k, 1f) || WindLane.LaneCount == 0) return 1f;
            return WindLane.AnyAt(e.Body.position) ? k : 1f;
        }

        /// <summary>
        /// 25 (Storm Giant): Gale Walker'ların rüzgâr kalkanı (WindLane.Extra): yarıçapındaki havadaki zar gövdenin çevresinde
        /// döndürülür (girdap: teğet ivme windShieldAccel, dışa doğru 0.4 katı); yere yakın zara (low) ve gövdenin epey
        /// üstünden geçen zara etkisiz. Adım 3 ilk denemesinde ivme yalnız dışa doğruydu: üstüne düz atılan zar yalnız
        /// yavaşlıyor, yine çarpıyordu (teğet bileşen zarı yana savurur). Donmuş Walker'ın rotoru durur: kalkanı yok (Frost
        /// Nova ile sinerji). Zar ve kılavuz aynı fonksiyonu okur (kılavuz savuşturmayı gösterir).
        /// </summary>
        private Vector3 WindShieldAt(Vector3 p, bool low)
        {
            if (low) return Vector3.zero;
            Vector3 a = Vector3.zero;
            for (int i = 0; i < _active.Count; i++)
            {
                var e = _active[i];
                var c = e.Config;
                float r = c.windShieldRadius;
                if (r <= 0f || !e.IsAlive || e.FrozenTimer > 0f) continue;
                if (p.y > c.TopHeight + 1f) continue;
                Vector3 d = p - e.Position;
                d.y = 0f;
                float m = d.magnitude;
                if (m > r) continue;
                Vector3 radial = m > 0.05f ? d / m : Vector3.back;
                Vector3 swirl = Vector3.Cross(Vector3.up, radial);   // üstten bakınca saat yönünde (yaylar da öyle döner)
                a += (swirl + radial * 0.4f) * c.windShieldAccel;
            }
            return a;
        }

        /// <summary>Üçgen dalga: 0 → 0, 0.25 → 1, 0.5 → 0, 0.75 → −1.</summary>
        private static float Triangle(float u)
        {
            float f = u - 0.25f;
            f -= Mathf.Floor(f);
            return 4f * Mathf.Abs(f - 0.5f) - 1f;
        }

        private static void Arrive(Enemy e)
        {
            e.Body.MovePosition(e.Target);
            // kaleye dönük dursun (kalkan önde). 19: savrulup geri giderek vardıysa (menzilli) yine kaleye
            Vector3 d = e.PathDir;
            d.y = 0f;
            if (d.z > 0f) d = Vector3.back;
            if (d.sqrMagnitude > 1e-6f) e.Body.MoveRotation(Quaternion.LookRotation(d));
            e.State = EnemyState.Sieging;
            e.SiegeTimer = FirstSiegeTimer(e);   // 43
            e.ShotIndex = 0;
        }

        /// <summary>
        /// 43: kuşatma sayacının varıştaki değeri. Yakın dövüşçüde (saldırı klibi hasara senkron) sayaç (1 − darbe anı) × aralıktan
        /// başlar: klip başından (hazırlanış) oynar, ilk hasar ilk darbe karesinde gelir, sonra her aralıkta bir. Eskiden 0'dan
        /// başlıyordu: varışta klip darbe karesindeydi ama hasar bir aralık sonra geliyordu (ilk görünen darbe sayılmıyordu).
        /// Menzilli ve boss'ta 0 (kendi zamanlamaları var).
        /// </summary>
        private static float FirstSiegeTimer(Enemy e)
        {
            var vat = e.Vat;
            if (vat == null || !vat.SyncsAttack) return 0f;
            return (1f - Mathf.Clamp01(vat.AttackImpact)) * e.Config.siegeInterval;
        }

        private void TickSiege(Enemy e, float dt)
        {
            if (castle == null || castle.IsDestroyed) return;
            if (e.Config.boss != null) { TickBossStrike(e, dt); return; }   // 26
            if (e.Config.IsRanged) { TickRanged(e, dt); return; }
            e.SiegeTimer += dt;
            if (e.SiegeTimer < e.Config.siegeInterval) return;
            e.SiegeTimer -= e.Config.siegeInterval;
            Sfx.EmitAt(SfxId.BarrierHit, e.Position);   // 31
            castle.TakeDamage(e.Config.siegeDamage * SiegeDamageScale, e.Config);   // 41; 50: kaynağıyla
        }

        /// <summary>
        /// 26 (K2, üç darbe): boss barikata varınca strikeWindup sonra ezer: Core'un azami canının strikeFraction'ı (kalkan önce
        /// emer); strikes'ıncı darbe Core'u bitirir. Sonra alanın ortasına (strikeKnockZ) savrulur, yeniden yürür. Bu sürede
        /// eşiğe vurulursa (BossSystem) sayaç sıfırlanır, boss geri itilir: darbe olmaz.
        /// </summary>
        private void TickBossStrike(Enemy e, float dt)
        {
            var b = e.Config.boss;
            e.SiegeTimer += dt;
            if (e.SiegeTimer < b.strikeWindup) return;
            e.SiegeTimer = 0f;
            e.BossStrikes++;
            bool last = e.BossStrikes >= Mathf.Max(1, b.strikes);
            castle.TakeDamage(last ? castle.Hp + castle.Shield + 1f : castle.MaxHp * b.strikeFraction, e.Config);   // 50: kaynağıyla
            BossStruck?.Invoke(e, e.BossStrikes);
            if (castle.IsDestroyed) return;
            Vector3 to = e.Body.position;
            to.z = b.strikeKnockZ;
            KnockTo(e, to, b.strikeKnockDuration, 0.8f);
        }

        /// <summary>
        /// 19: menzilli kuşatma. Aralık başına shotsPerSiege atış, ilki shotPhase'te, sonrakiler eşit arayla; sırayla
        /// sol / sağ namludan barikata düz çizgi (taretin oku gibi), vurduğu yerde efekt; hasar atış başına.
        /// Donunca sayaç durur (EnemyVat'ın klibi de durur: atışlar animasyonla eş kalır).
        /// </summary>
        private void TickRanged(Enemy e, float dt)
        {
            var cfg = e.Config;
            int shots = Mathf.Max(1, cfg.shotsPerSiege);
            float interval = Mathf.Max(0.05f, cfg.siegeInterval);
            e.SiegeTimer += dt;
            float at = cfg.shotPhase + e.ShotIndex * (interval / shots);
            if (e.SiegeTimer < at) return;
            Fire(e, e.ShotIndex % 2 == 0 ? -1f : 1f, cfg.siegeDamage * SiegeDamageScale / shots);   // 41
            e.ShotIndex++;
            if (e.ShotIndex < shots) return;
            e.ShotIndex = 0;
            e.SiegeTimer -= interval;
        }

        /// <summary>Bir atış: side -1 sol namlu, +1 sağ. Çizgi namludan barikatın tepesine, düşmanın hizasında.</summary>
        private void Fire(Enemy e, float side, float damage)
        {
            var cfg = e.Config;
            Vector3 m = cfg.muzzleOffset;
            m.x = Mathf.Abs(m.x) * side;
            Vector3 from = e.Position + e.Body.rotation * m;
            float half = HalfWidthFor(cfg);
            var to = new Vector3(Mathf.Clamp(from.x, -half, half), 0.4f, castle.FrontZ);
            if (_fx != null)
            {
                _fx.Bolt(from, to, cfg.shotColor, 0f);
                if (cfg.shotHitCue != null) _fx.Play(cfg.shotHitCue, to, 0.4f, cfg.shotColor);
            }
            Sfx.EmitAt(SfxId.CourierShot, from);   // 31 (vuruş sesi shotHitCue'da: Fx_CourierHit → CourierImpact)
            castle.TakeDamage(damage, cfg);   // 50: kaynağıyla
        }

        private void TickKnock(Enemy e, float dt)
        {
            e.KnockTime += dt;
            float u = Mathf.Clamp01(e.KnockTime / e.KnockDuration);
            float ease = 1f - (1f - u) * (1f - u);   // hızlı başlar, yavaşlayarak biter
            Vector3 p = Vector3.Lerp(e.KnockFrom, e.KnockTo, ease);
            p.y = e.KnockFloat ? e.KnockHop * FloatCurve(u) : e.KnockHop * 4f * u * (1f - u);
            e.Body.MovePosition(p);
            if (u < 1f) return;
            // 25: Levitate'ten (ya da havadayken savrulup) indi: iniş hasarı döngüden sonra
            e.KnockFloat = false;
            if (e.LandDamage > 0f) _landings.Add(e);
            // yol bulunduğu yerden yeniden kurulur; zigzag fazı 0'dan (yana zıplamaz)
            Retarget(e, e.KnockTo);   // 48: eski yuvasına dönmez, hatta düz yürür
            e.ResetPath(e.KnockTo, 0f);
            e.State = EnemyState.Walking;
            e.SiegeTimer = 0f;
            e.ShotIndex = 0;
        }
    }
}
