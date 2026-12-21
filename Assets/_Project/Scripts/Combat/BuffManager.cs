using System;
using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Dice;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>
    /// Buff'lar (09, Design Session #8). Dalga sırasında, öndeki düşmanlardan birinin birazdan varacağı
    /// yerde süreli alanlar çıkar. Hareket eden zar alçaktan (sekerken / yuvarlanırken) geçerse buff'ı alır;
    /// o atışın yüz etkisi (imza değeri dahil) ve çarpma hasarı çarpanla büyür. Aynı atışta iki buff:
    /// büyük olan geçer. Sonuç açıklandıktan sonra alınmaz. Yeni atışta ya da ele dönünce sıfırlanır.
    /// Dalga bitince ya da koşu yeniden başlayınca sahadaki buff'lar kalkar. Nesneler [Runtime]/Buffs altında havuzlanır.
    /// Buff'lı zar: altında buff renginde nabız gibi atan hale + yüzlerde buff renginde parlama.
    /// 10 (Design Session #9): zar iki yuva taşır: güç (×2 / ×3, büyüğü kalır) ve davranış (Sticky / Echo / Heavy,
    /// sonuncusu kalır). Hale: dış halka güç, iç halka davranış. Nişan alırken kılavuz bir buff'ın üstünden geçiyorsa
    /// buff büyüyüp parlar. Alma anında hale büyüyüp yerine oturur ve ses. Sticky zarı durdurur (DieBody), Echo'yu FaceResolver,
    /// Heavy'yi DieImpactSystem uygular.
    /// 11: Magnet eşyası alma mesafesini (ve nişan geri bildirimini) büyütür.
    /// 3b: Heroic kuralı "No buffs" için kapatılabilir (Disabled).
    /// 22 (Design Session #22, K1 A, K2): pad'ler BuffView'da (altıgen / yuvarlak, süre halkası, ikon); buff'lı zarın altında
    /// güç için altıgen, davranış için yuvarlak çizgi, aynı renklerde (çizgiler T_Fx_Line dokulu malzemeyle).
    /// </summary>
    public class BuffManager : MonoBehaviour
    {
        [SerializeField] private BuffSpawnConfig config;
        [SerializeField] private DieThrower thrower;
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private RunController run;
        [SerializeField] private Castle castle;
        [SerializeField] private Transform buffsParent;
        [Tooltip("Alınınca patlama halkası. Boş bırakılabilir.")]
        [SerializeField] private EffectRings rings;
        [Tooltip("10: nişan geri bildirimi için kılavuz. Boş bırakılabilir.")]
        [SerializeField] private ThrowGuide guide;
        [Tooltip("Ses çalar (10'da geçici sesler, 31'den beri SoundBank). Boş bırakılabilir.")]
        [SerializeField] private Sfx sfx;
        [Tooltip("10: alma anında halenin büyüme oranı (0.7 = %70 büyük başlar, 0.3 sn'de yerine oturur).")]
        [SerializeField] private float pickupPop = 0.7f;

        [Header("Görünüm")]
        [Tooltip("22: pad ve ikon malzemesi (M_FxLine: köşe renkli, saydam, T_Fx_Line dokulu; ikon dokusu blokla verilir).")]
        [SerializeField] private Material discMaterial;
        [Tooltip("22: buff'lı zarın altındaki çizgiler (M_FxLine).")]
        [SerializeField] private Material lineMaterial;
        [Tooltip("Buff'lı zarın yüz parlaması (emission; ikonla çarpılır, açık renkli yüzde belirgin).")]
        [SerializeField] private float dieGlow = 0.9f;
        [Tooltip("Buff'lı zarın altındaki hale yarıçapı (m). Zarı izler, buff renginde nabız gibi atar.")]
        [SerializeField] private float haloRadius = 0.9f;
        [Tooltip("10: davranış buff'ının iç halesi (m).")]
        [SerializeField] private float innerHaloRadius = 0.62f;
        [SerializeField] private int poolSize = 4;

        private readonly List<BuffView> _pool = new List<BuffView>(4);
        private readonly List<BuffView> _active = new List<BuffView>(4);
        private readonly List<DieBody> _dice = new List<DieBody>(4);
        private readonly Dictionary<DieBody, BuffConfig> _power = new Dictionary<DieBody, BuffConfig>();
        private readonly Dictionary<DieBody, BuffConfig> _behaviour = new Dictionary<DieBody, BuffConfig>();
        private readonly HashSet<DieBody> _resolved = new HashSet<DieBody>();
        private readonly List<Enemy> _front = new List<Enemy>(16);
        private readonly Dictionary<DieBody, LineRenderer> _halo = new Dictionary<DieBody, LineRenderer>();
        private readonly Dictionary<DieBody, LineRenderer> _haloInner = new Dictionary<DieBody, LineRenderer>();
        private readonly Dictionary<DieBody, float> _popAt = new Dictionary<DieBody, float>();
        private const float PopDuration = 0.3f;
        private readonly Vector3[] _haloPts = new Vector3[HaloSegments];
        private readonly Vector3[] _hexPts = new Vector3[6];
        private const int HaloSegments = 32;
        private float _nextSpawn = -1f;

        public IReadOnlyList<BuffView> Active => _active;
        public BuffSpawnConfig Config => config;
        private BuffSpawnConfig _defaultConfig;
        private bool _defaultSaved;

        private bool _disabled;

        /// <summary>True iken sahada buff çıkmaz (3b: Heroic "No buffs"). Açılınca sahadakiler kalkar.</summary>
        public bool Disabled
        {
            get => _disabled;
            set
            {
                _disabled = value;
                if (!value) return;
                ClearField();
                _nextSpawn = -1f;
            }
        }

        /// <summary>Arenanın buff ayarı (12). Null: sahnedeki varsayılan.</summary>
        public void SetConfig(BuffSpawnConfig c)
        {
            if (!_defaultSaved) { _defaultConfig = config; _defaultSaved = true; }
            config = c != null ? c : _defaultConfig;
            ClearField();
            _nextSpawn = -1f;
        }

        /// <summary>(zar, buff): zar bir buff aldı (daha zayıf olsa da). Geçici görseller için.</summary>
        public event Action<DieBody, BuffConfig> Collected;

        /// <summary>Zarın bu atıştaki güç buff'ı (×2 / ×3; yoksa null).</summary>
        public BuffConfig BuffOf(DieBody die) =>
            die != null && _power.TryGetValue(die, out var b) ? b : null;

        /// <summary>Zarın bu atıştaki davranış buff'ı (Sticky / Echo / Heavy; yoksa null, 10).</summary>
        public BuffConfig BehaviourOf(DieBody die) =>
            die != null && _behaviour.TryGetValue(die, out var b) ? b : null;

        /// <summary>Zarın bu atıştaki güç çarpanı (yoksa 1). Yüz etkisi ve imza değeri.</summary>
        public float MultiplierOf(DieBody die)
        {
            var b = BuffOf(die);
            return b != null ? b.multiplier : 1f;
        }

        /// <summary>Çarpma hasarı çarpanı: güç × Heavy (10).</summary>
        public float ImpactMultiplierOf(DieBody die)
        {
            var h = BehaviourOf(die);
            return MultiplierOf(die) * (h != null && h.kind == BuffKind.Heavy ? h.impactMultiplier : 1f);
        }

        /// <summary>Çarpmada savurma çarpanı: Heavy (10), yoksa 1.</summary>
        public float KnockbackMultiplierOf(DieBody die)
        {
            var h = BehaviourOf(die);
            return h != null && h.kind == BuffKind.Heavy ? h.knockbackMultiplier : 1f;
        }

        // ------------------------------------------------------------------ kurulum

        private void Awake()
        {
            for (int i = 0; i < poolSize; i++) _pool.Add(CreateView());
        }

        private BuffView CreateView()
        {
            var go = new GameObject("Buff");
            go.transform.SetParent(buffsParent != null ? buffsParent : transform, false);
            var v = go.AddComponent<BuffView>();
            v.Build(discMaterial);
            return v;
        }

        private void Start()
        {
            if (thrower == null) return;
            foreach (var d in thrower.Dice)
            {
                if (d == null || _dice.Contains(d)) continue;
                _dice.Add(d);
                _halo[d] = CreateHalo(0.085f, 6);
                _haloInner[d] = CreateHalo(0.065f, HaloSegments);
                d.Launched += OnLaunched;
                d.Held += OnHeld;
                d.Resolved += OnResolved;
            }
        }

        private LineRenderer CreateHalo(float width, int points)
        {
            var go = new GameObject("BuffHalo");
            go.transform.SetParent(buffsParent != null ? buffsParent : transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = points;
            lr.textureMode = LineTextureMode.Stretch;   // 22: doku genişlik boyunca (v) kenarı yumuşatır
            lr.widthMultiplier = width;
            lr.sharedMaterial = lineMaterial;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        private void OnEnable()
        {
            if (waves != null)
            {
                waves.WaveStarted += OnWaveStarted;
                waves.WaveCleared += OnWaveCleared;
            }
            if (run != null) run.StateChanged += OnRunStateChanged;
        }

        private void OnDisable()
        {
            if (waves != null)
            {
                waves.WaveStarted -= OnWaveStarted;
                waves.WaveCleared -= OnWaveCleared;
            }
            if (run != null) run.StateChanged -= OnRunStateChanged;
        }

        private void OnDestroy()
        {
            foreach (var d in _dice)
            {
                if (d == null) continue;
                d.Launched -= OnLaunched;
                d.Held -= OnHeld;
                d.Resolved -= OnResolved;
            }
            _dice.Clear();
        }

        // ------------------------------------------------------------------ akış olayları

        private void OnWaveStarted(int wave) => _nextSpawn = Time.time + (config != null ? config.firstDelay : 4f);

        private void OnWaveCleared(int wave)
        {
            ClearField();
            _nextSpawn = -1f;
        }

        private void OnRunStateChanged(RunState s)
        {
            ClearField();
            _nextSpawn = -1f;
            if (s != RunState.Playing) return;
            foreach (var d in _dice) ClearDie(d);
        }

        private void OnLaunched(DieBody die)
        {
            _resolved.Remove(die);
            ClearDie(die);
        }

        private void OnHeld(DieBody die)
        {
            _resolved.Remove(die);
            ClearDie(die);
        }

        // FaceResolver bu olayda buff'ı okur; burada sadece "artık alınamaz" işaretlenir
        private void OnResolved(DieBody die, ThrowReport r) => _resolved.Add(die);

        // ------------------------------------------------------------------ döngü

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _active.Count - 1; i >= 0; i--)
                if (_active[i].Tick(dt)) Despawn(_active[i]);

            if (!CanSpawn())
            {
                if (_nextSpawn >= 0f && waves != null && waves.Phase != WavePhase.Spawning && waves.Phase != WavePhase.Clearing)
                    _nextSpawn = -1f;
                return;
            }
            if (_nextSpawn < 0f) _nextSpawn = Time.time + config.firstDelay;
            if (Time.time < _nextSpawn || _active.Count >= config.maxActive) return;
            _nextSpawn = Time.time + (TrySpawn() ? UnityEngine.Random.Range(config.intervalMin, config.intervalMax) : config.retryDelay);
        }

        private bool CanSpawn() =>
            !_disabled && config != null && config.buffs != null && config.buffs.Length > 0 && enemies != null && enemies.ActiveCount > 0
            && waves != null && (waves.Phase == WavePhase.Spawning || waves.Phase == WavePhase.Clearing)
            && (run == null || run.State == RunState.Playing);

        private void FixedUpdate()
        {
            if (_active.Count == 0 || config == null) return;
            float minSpeed2 = config.pickupMinSpeed * config.pickupMinSpeed;
            for (int d = 0; d < _dice.Count; d++)
            {
                var die = _dice[d];
                if (die == null || die.State != DieState.Flying || _resolved.Contains(die)) continue;
                var body = die.Body;
                Vector3 p = body.position;
                if (p.y > config.pickupMaxHeight || body.linearVelocity.sqrMagnitude < minSpeed2) continue;
                float bonus = ReachBonus(die);
                for (int i = _active.Count - 1; i >= 0; i--)
                {
                    var b = _active[i];
                    float dx = b.Center.x - p.x, dz = b.Center.z - p.z;
                    float reach = b.Config.radius + config.dieReach + bonus;
                    if (dx * dx + dz * dz > reach * reach) continue;
                    Collect(die, b);
                }
            }
        }

        // buff'lı zarın haleleri zarı izler (gerçek zamanla nabız: draft'ta da atar); nişan geri bildirimi (10)
        private void LateUpdate()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
            for (int d = 0; d < _dice.Count; d++)
            {
                var die = _dice[d];
                Vector3 c = die.Body.position;
                // alma anı: hale büyük başlar, hızla yerine oturur
                float pop = 1f;
                if (_popAt.TryGetValue(die, out float at))
                {
                    float k = 1f - Mathf.Clamp01((Time.unscaledTime - at) / PopDuration);
                    pop = 1f + pickupPop * k * k;
                    if (k <= 0f) _popAt.Remove(die);
                }
                if (_halo.TryGetValue(die, out var outer) && outer.enabled)
                {
                    var p = BuffOf(die);
                    if (p == null) outer.enabled = false;
                    else DrawHalo(outer, c, haloRadius * pop * (0.92f + 0.08f * pulse), p.color, 0.55f + 0.45f * pulse);
                }
                if (_haloInner.TryGetValue(die, out var inner) && inner.enabled)
                {
                    var b = BehaviourOf(die);
                    if (b == null) inner.enabled = false;
                    else DrawHalo(inner, c, innerHaloRadius * pop * (0.95f + 0.05f * (1f - pulse)), b.color, 0.55f + 0.45f * (1f - pulse));
                }
            }

            bool aiming = guide != null && guide.IsShowing && config != null;
            float aimBonus = 0f;
            if (aiming && thrower != null && thrower.AimDie >= 0 && thrower.AimDie < thrower.Count)
                aimBonus = ReachBonus(thrower.Dice[thrower.AimDie]);   // 11: Magnet
            for (int i = 0; i < _active.Count; i++)
            {
                var b = _active[i];
                b.SetTargeted(aiming && guide.PassesNear(b.Center, b.Config.radius + config.dieReach + aimBonus));
            }
        }

        /// <summary>Zarın eşyalarından gelen alma mesafesi (11: Magnet; yoksa 0).</summary>
        private float ReachBonus(DieBody die)
        {
            var items = thrower != null ? thrower.ItemsOf(die) : null;
            return items != null ? items.PickupReachBonus : 0f;
        }

        // 22: güç altıgen (köşe yukarıda, pad'le aynı), davranış daire
        private void DrawHalo(LineRenderer lr, Vector3 c, float r, Color col, float alpha)
        {
            if (lr.positionCount == 6)
            {
                for (int i = 0; i < 6; i++)
                {
                    float a = (90f + 60f * i) * Mathf.Deg2Rad;
                    _hexPts[i] = new Vector3(c.x + Mathf.Cos(a) * r, 0.05f, c.z + Mathf.Sin(a) * r);
                }
                lr.SetPositions(_hexPts);
            }
            else
            {
                for (int i = 0; i < HaloSegments; i++)
                {
                    float a = i * Mathf.PI * 2f / HaloSegments;
                    _haloPts[i] = new Vector3(c.x + Mathf.Cos(a) * r, 0.05f, c.z + Mathf.Sin(a) * r);
                }
                lr.SetPositions(_haloPts);
            }
            col.a = alpha;
            lr.startColor = col;
            lr.endColor = col;
        }

        // ------------------------------------------------------------------ alma, çıkma

        private void Collect(DieBody die, BuffView b)
        {
            var cfg = b.Config;
            if (cfg.IsPower)
            {
                var current = BuffOf(die);
                if (current == null || cfg.multiplier > current.multiplier) _power[die] = cfg;
            }
            else
            {
                _behaviour[die] = cfg;   // davranış: sonuncusu geçer
                if (cfg.kind == BuffKind.Sticky) die.Stick(cfg.stickLinearDamping, cfg.stickAngularDamping);
            }
            RefreshDie(die);
            Vector3 at = b.Center;
            if (rings != null) rings.Show(at, cfg.radius * 1.6f, cfg.color);
            Despawn(b);
            _popAt[die] = Time.unscaledTime;
            if (sfx != null)   // 31: tür başına ses; ×3 güç daha tiz
            {
                SfxId id = cfg.kind == BuffKind.Sticky ? SfxId.BuffSticky
                         : cfg.kind == BuffKind.Echo ? SfxId.BuffEcho
                         : cfg.kind == BuffKind.Heavy ? SfxId.BuffHeavy : SfxId.BuffPower;
                sfx.PlayAt(id, at, cfg.IsPower && cfg.multiplier >= 3f ? 1.2f : 1f);
            }
            Collected?.Invoke(die, cfg);
        }

        private void ClearDie(DieBody die)
        {
            if (die == null) return;
            _power.Remove(die);
            _behaviour.Remove(die);
            RefreshDie(die);
        }

        // hale ve yüz parlaması: parlama güç rengi (yoksa davranış rengi)
        private void RefreshDie(DieBody die)
        {
            var p = BuffOf(die);
            var b = BehaviourOf(die);
            if (_halo.TryGetValue(die, out var outer)) outer.enabled = p != null;
            if (_haloInner.TryGetValue(die, out var inner)) inner.enabled = b != null;
            var faces = thrower != null ? thrower.FacesOf(die) : null;
            if (faces == null) return;
            var glow = p != null ? p : b;
            if (glow == null) faces.ClearBoost();
            else faces.SetBoost(glow.color, dieGlow);
        }

        /// <summary>
        /// Öndeki (kaleye en yakın) düşmanlardan birini seçer, onun leadTime sonra varacağı yere buff koyar.
        /// Yer arena içinde ve diğer buff'lardan uzakta olmalı. Yer bulunamazsa false.
        /// </summary>
        private bool TrySpawn()
        {
            var cfg = PickType();
            if (cfg == null) return false;
            _front.Clear();
            var list = enemies.Active;
            for (int i = 0; i < list.Count; i++) if (list[i].IsAlive) _front.Add(list[i]);
            if (_front.Count == 0) return false;
            _front.Sort((a, b) => a.Position.z.CompareTo(b.Position.z));
            int n = Mathf.Min(config.frontCandidates, _front.Count);

            float frontZ = castle != null ? castle.FrontZ : 0f;
            float zMin = frontZ + config.minDistanceFromFront + cfg.radius;
            float zMax = Mathf.Max(zMin, config.maxZ - cfg.radius);
            float xMax = Mathf.Max(0f, config.halfWidth - cfg.radius);
            for (int attempt = 0; attempt < n; attempt++)
            {
                var e = _front[UnityEngine.Random.Range(0, n)];
                Vector3 p = Predict(e, config.leadTime);
                p.x = Mathf.Clamp(p.x, -xMax, xMax);
                p.z = Mathf.Clamp(p.z, zMin, zMax);
                if (!FarFromOthers(p)) continue;
                Spawn(cfg, p);
                return true;
            }
            return false;
        }

        /// <summary>Düşmanın t sn sonraki yaklaşık yeri: hedefine doğru hızıyla (zigzag ortalama çizgisi).</summary>
        private Vector3 Predict(Enemy e, float t)
        {
            Vector3 p = e.Position;
            p.y = 0f;
            if (e.State != EnemyState.Walking) return p;
            Vector3 to = e.Target - p;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 1e-3f) return p;
            return p + to / dist * Mathf.Min(dist, e.Config.moveSpeed * enemies.SpeedMultiplier * t);
        }

        private bool FarFromOthers(Vector3 p)
        {
            float min2 = config.minSeparation * config.minSeparation;
            foreach (var b in _active)
            {
                float dx = b.Center.x - p.x, dz = b.Center.z - p.z;
                if (dx * dx + dz * dz < min2) return false;
            }
            return true;
        }

        private BuffConfig PickType()
        {
            float total = 0f;
            foreach (var b in config.buffs) if (b != null && b.weight > 0f) total += b.weight;
            if (total <= 0f) return null;
            float pick = UnityEngine.Random.value * total;
            BuffConfig last = null;
            foreach (var b in config.buffs)
            {
                if (b == null || b.weight <= 0f) continue;
                last = b;
                pick -= b.weight;
                if (pick <= 0f) return b;
            }
            return last;
        }

        /// <summary>Verilen türü verilen yere koyar (test ve arena kuralları için de).</summary>
        public BuffView Spawn(BuffConfig cfg, Vector3 position)
        {
            BuffView v = null;
            for (int i = 0; i < _pool.Count; i++) if (!_pool[i].gameObject.activeSelf && _pool[i].Index < 0) { v = _pool[i]; break; }
            if (v == null)
            {
                v = CreateView();
                _pool.Add(v);
            }
            v.Activate(cfg, position);
            v.Index = _active.Count;
            _active.Add(v);
            return v;
        }

        private void Despawn(BuffView v)
        {
            int i = v.Index;
            if (i < 0 || i >= _active.Count || _active[i] != v) return;
            int last = _active.Count - 1;
            if (i != last)
            {
                _active[i] = _active[last];
                _active[i].Index = i;
            }
            _active.RemoveAt(last);
            v.Deactivate();
        }

        /// <summary>Sahadaki tüm buff'ları kaldırır (zarların aldıkları kalır).</summary>
        public void ClearField()
        {
            for (int i = _active.Count - 1; i >= 0; i--) Despawn(_active[i]);
        }
    }
}
