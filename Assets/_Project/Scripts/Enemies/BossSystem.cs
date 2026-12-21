using System;
using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data.Bosses;
using DiceSiege.Dice;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Enemies
{
    /// <summary>
    /// 26 (Design Session #26, K1 / K2 / K4): fazlı boss'ların çerçevesi. EnemyConfig.boss'u olan düşman çıkınca izlenir:
    /// - **Eşikler:** hasar boss'un canını sıradaki eşiğin altına indiremez (Enemy.HpFloor; tek vuruş eşiği geçemez). Eşiğe
    ///   inince boss durur (HoldTimer), kapıya doğru geri itilir, hasar almaz (Invulnerable); eşiğin imza hareketinin işareti
    ///   yerde dolar, dolunca hareket olur; durma bitince sıradaki eşik açılır.
    /// - **Sürekli hareket** (gezegen kuralı): yürürken aralıkla, aynı işaretle.
    /// - **Üç darbe:** darbenin kendisi EnemyManager'da (TickBossStrike); burada efekt, kamera sarsıntısı ve barikattaki
    ///   işaret (darbeye kalan süre).
    /// 26 (Glacier Maw): eldeki donmuş zarların çevresinde buz kabuğu (saydam küp) ve kalan süreyi gösteren halka.
    /// 26 (Cinder Colossus): yutma (SwallowDieAction) sürerken boss'a verilen hasar sayılır; spitDamage'a ulaşınca boss zarı
    /// tükürür (DieThrower.ReleaseSwallowed). Boss'un çevresinde tükürmeye kalanı gösteren halka dolar.
    /// 26 (Prism Titan): BossConfig.startAction çıkışta işaretsiz yapılır (kabuk); ShellAction'ın kabuğu kırılınca boss'un
    /// hızı geri gelir (EnemyManager.ShieldBroken).
    /// 26 (The Gambler): StealDieAction'ın çaldığı zar boss'un tepesinde döner (çevresinde dolan altın halka: atışa kalan);
    /// boss'a zar çarparsa (EnemyManager.DamagedBy, Impact) zar ele döner; süre biterse boss zarı yay çizerek barikata atar,
    /// Core hasar alır, zar ele döner. Elde zar yoksa pendingWindow içinde ele dönen ilk zar çalınır. Boss ölürse zar döner.
    /// İşaretler yerde tek birleşik ağ (M_FxLine): dış halka + içten dolan disk. HUD eşik çentiklerini ve darbeleri BossConfig'ten
    /// ve Enemy.BossStrikes'tan okur.
    /// 35: HUD'daki boss çubuğunun durum çipi StatusOf'tan (kabuk / yutulan zar / çalınan zar; sahadaki halkalarla aynı renk).
    /// </summary>
    public class BossSystem : MonoBehaviour
    {
        /// <summary>35: boss'un sahadaki durumu (HUD çipi).</summary>
        public enum Status { None, Shell, Swallowed, Stolen }

        [SerializeField] private EnemyManager enemies;
        [SerializeField] private Castle castle;
        [Tooltip("Köşe renkli, saydam (M_FxLine).")]
        [SerializeField] private Material material;
        [Tooltip("Darbede kamera sarsıntısı (genlik, süre).")]
        [SerializeField] private float strikeShake = 0.22f;   // 71: 0.35 → 0.22
        [SerializeField] private float strikeShakeTime = 0.45f;
        [Tooltip("71: darbede kenar parlaması (Çekirdek hasar aldı). Çalınan zarın fırlatılışında yarısı.")]
        [SerializeField] private Color strikeScreenColor = new Color(1f, 0.2f, 0.15f, 1f);
        [SerializeField, Range(0f, 1f)] private float strikeScreen = 0.3f;
        [SerializeField, Min(0.05f)] private float strikeScreenTime = 0.4f;
        [Tooltip("Donmuş zarın buz kabuğu ve halkası.")]
        [SerializeField] private Color frozenDieColor = new Color(0.62f, 0.92f, 1f, 1f);

        private sealed class Run
        {
            public Enemy E;
            public BossConfig B;
            public float MaxHp;
            public int Next;            // sıradaki eşik
            public bool InPhase;        // eşik hareketi sürüyor
            public BossAction Action;   // işareti dolan hareket
            public Vector3 At;
            public float T;
            public int ActionPhase;
            public float Periodic;
            public float SpitNeed;      // 26: yutma sürüyor (0: yok); tükürme için gereken hasar
            public float Spit;          // yutmadan beri verilen hasar
            public SwallowDieAction Swallow;
            public bool Shelled;        // 26: ShellAction'ın kabuğu duruyor (kırılınca hız geri gelir)
            public Color ShellColor;    // 35: kabuğun rengi (HUD çipi)
            public StealDieAction Steal; // 26: çalma (The Gambler)
            public int Stolen = -1;     // tuttuğu zar
            public float StealLeft;     // atışa kalan
            public float StealPending;  // elde zar yokken: ele dönen ilk zarı çalma penceresi
            public float ThrowT = -1f;  // atış sürüyorsa geçen süre
            public Vector3 ThrowFrom, ThrowTo;
        }

        private readonly List<Run> _runs = new List<Run>(2);
        private FxSystem _fx;
        private DieThrower _thrower;
        private CameraShake _shake;
        private Mesh _mesh;
        private readonly List<Vector3> _v = new List<Vector3>(256);
        private readonly List<Color> _c = new List<Color>(256);
        private readonly List<Vector2> _uv = new List<Vector2>(256);
        private readonly List<int> _t = new List<int>(512);

        /// <summary>Koşu boyunca (test): başlayan eşikler, yapılan hareketler, barikata inen darbeler.</summary>
        public int Phases { get; private set; }
        public int Actions { get; private set; }
        public int Strikes { get; private set; }
        /// <summary>26: koşu boyunca tükürülen yutma sayısı (test).</summary>
        public int Spits { get; private set; }
        /// <summary>26: koşu boyunca kurulan / kırılan kabuklar (test).</summary>
        public int ShellsMade { get; private set; }
        public int ShellsBroken { get; private set; }
        /// <summary>26: koşu boyunca çalınan / geri kazanılan / barikata atılan zarlar (test).</summary>
        public int Steals { get; private set; }
        public int WonBack { get; private set; }
        public int Thrown { get; private set; }
        /// <summary>(boss, eşik sırası)</summary>
        public event Action<Enemy, int> PhaseStarted;
        /// <summary>(boss, hareket, eşik sırası; sürekli hareket -1)</summary>
        public event Action<Enemy, BossAction, int> ActionExecuted;

        /// <summary>Test: boss'un sıradaki eşiği (0..); boss değilse ya da eşik kalmadıysa -1.</summary>
        public int NextPhaseOf(Enemy e)
        {
            var r = Find(e);
            return r != null && r.Next < r.B.PhaseCount ? r.Next : -1;
        }

        /// <summary>Test: boss'un işareti dolan bir hareketi var mı.</summary>
        public bool IsActing(Enemy e) => Find(e)?.Action != null;

        /// <summary>
        /// 35: HUD'daki durum çipi. Sırayla: çalınan zar (fill: atışa kalan süre, seconds: sn; atış sürerken 0), yutulan zar
        /// (fill: tükürmeye doğru verilen hasar, sahadaki halka gibi dolar), kabuk (fill: kabuğun kalanı). die: çalınan /
        /// yutulan zarın sırası (eldeki harfi DieThrower.Label), yoksa -1. color: sahadaki halkanın rengi. Durum yoksa None.
        /// </summary>
        public Status StatusOf(Enemy e, out float fill, out float seconds, out Color color, out int die)
        {
            fill = 0f;
            seconds = 0f;
            color = Color.white;
            die = -1;
            var r = e != null && e.IsAlive ? Find(e) : null;
            if (r == null) return Status.None;
            if (r.Stolen >= 0 && r.Steal != null)
            {
                seconds = r.ThrowT >= 0f ? 0f : Mathf.Max(0f, r.StealLeft);
                fill = Mathf.Clamp01(seconds / Mathf.Max(0.1f, r.Steal.holdTime));
                color = r.Steal.holdColor;
                die = r.Stolen;
                return Status.Stolen;
            }
            if (r.SpitNeed > 0f && _thrower != null && _thrower.SwallowedCount > 0)
            {
                fill = Mathf.Clamp01(r.Spit / r.SpitNeed);
                color = r.Swallow != null ? r.Swallow.color : r.B.telegraphColor;
                for (int i = 0; i < _thrower.Count; i++) if (_thrower.IsSwallowed(i)) { die = i; break; }
                return Status.Swallowed;
            }
            if (r.Shelled && e.Shield > 0f)
            {
                fill = e.ShieldMax > 0f ? Mathf.Clamp01(e.Shield / e.ShieldMax) : 1f;
                color = r.ShellColor.a > 0f ? r.ShellColor : Color.white;
                return Status.Shell;
            }
            return Status.None;
        }

        private void Awake()
        {
            if (enemies == null) enemies = FindFirstObjectByType<EnemyManager>();
            if (castle == null) castle = FindFirstObjectByType<Castle>();
            _fx = FindFirstObjectByType<FxSystem>();
            _thrower = FindFirstObjectByType<DieThrower>();
            _shake = FindFirstObjectByType<CameraShake>();
            _mesh = new Mesh { name = "BossTelegraphs" };
            _mesh.MarkDynamic();
            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = _mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void OnEnable()
        {
            if (enemies == null) return;
            enemies.Spawned += OnSpawned;
            enemies.Damaged += OnDamaged;
            enemies.BossStruck += OnStruck;
            enemies.ShieldBroken += OnShieldBroken;
            enemies.DamagedBy += OnDamagedBy;
        }

        private void OnDisable()
        {
            if (enemies == null) return;
            enemies.Spawned -= OnSpawned;
            enemies.Damaged -= OnDamaged;
            enemies.BossStruck -= OnStruck;
            enemies.ShieldBroken -= OnShieldBroken;
            enemies.DamagedBy -= OnDamagedBy;
        }

        private Run Find(Enemy e)
        {
            for (int i = 0; i < _runs.Count; i++) if (_runs[i].E == e) return _runs[i];
            return null;
        }

        private BossContext Ctx(Run r, int phase) => new BossContext
        {
            Boss = r.E, Enemies = enemies, Castle = castle, Fx = _fx, Thrower = _thrower, Phase = phase
        };

        private void OnSpawned(Enemy e)
        {
            var b = e.Config.boss;
            if (b == null) return;
            for (int i = _runs.Count - 1; i >= 0; i--) if (_runs[i].E == e) _runs.RemoveAt(i);   // havuzdan yeniden çıktı
            var r = new Run { E = e, B = b, MaxHp = Mathf.Max(1f, e.Hp), Periodic = b.periodicFirstDelay };
            _runs.Add(r);
            SetFloor(r);
            if (b.startAction != null)
            {
                b.startAction.Execute(Ctx(r, -1), e.Position);
                AfterExecute(r, b.startAction);
            }
        }

        /// <summary>Hareketten sonra boss'un kendi durumu (yutma, kabuk).</summary>
        private void AfterExecute(Run r, BossAction act)
        {
            if (act is SwallowDieAction sw && _thrower != null && _thrower.SwallowedCount > 0)
            {
                r.Swallow = sw;
                r.SpitNeed = sw.spitDamage;
                r.Spit = 0f;
            }
            if (act is ShellAction && r.E.Shield > 0f && r.E.ShieldImpactOnly)
            {
                r.Shelled = true;
                r.ShellColor = act.color;
                ShellsMade++;
            }
            if (act is StealDieAction st && _thrower != null && r.Stolen < 0)
            {
                r.Steal = st;
                int i = UnownedStolen();
                if (i >= 0) BeginHold(r, i);
                else r.StealPending = st.pendingWindow;
            }
        }

        // ------------------------------------------------------------------ çalma (The Gambler)

        /// <summary>Çalınmış ama hiçbir boss'un tutmadığı zar (hareket az önce çaldı); yoksa -1.</summary>
        private int UnownedStolen()
        {
            for (int i = 0; i < _thrower.Count; i++)
            {
                if (!_thrower.IsStolen(i)) continue;
                bool owned = false;
                for (int k = 0; k < _runs.Count; k++) if (_runs[k].Stolen == i) owned = true;
                if (!owned) return i;
            }
            return -1;
        }

        private void BeginHold(Run r, int i)
        {
            r.Stolen = i;
            r.StealLeft = r.Steal.holdTime;
            r.StealPending = 0f;
            r.ThrowT = -1f;
            Steals++;
        }

        private void TickSteal(Run r, float dt)
        {
            if (r.Steal == null || _thrower == null) return;
            if (r.Stolen < 0 && r.StealPending > 0f)
            {
                r.StealPending -= dt;
                for (int i = 0; i < _thrower.Count; i++)
                    if (StealDieAction.Stealable(_thrower, i) && _thrower.StealDie(i, r.Steal.holdTime)) { BeginHold(r, i); break; }
            }
            if (r.Stolen < 0) return;
            if (!_thrower.IsStolen(r.Stolen)) { r.Stolen = -1; r.ThrowT = -1f; return; }   // başka yoldan döndü (yeniden başlatma)
            var e = r.E;
            if (r.ThrowT < 0f)
            {
                r.StealLeft -= dt;
                Vector3 p = e.Position + Vector3.up * (e.Config.hoverHeight + e.Config.height + 0.75f + 0.12f * Mathf.Sin(Time.time * 3f));
                _thrower.PoseStolen(r.Stolen, p, Quaternion.Euler(Time.time * 70f, Time.time * 130f, 0f));
                if (r.StealLeft > 0f) return;
                r.ThrowT = 0f;
                r.ThrowFrom = p;
                float fz = castle != null ? castle.FrontZ : 0f;
                r.ThrowTo = new Vector3(Mathf.Clamp(e.Position.x, -3f, 3f), 0.5f, fz + 0.4f);
                return;
            }
            r.ThrowT += dt;
            float u = Mathf.Clamp01(r.ThrowT / Mathf.Max(0.05f, r.Steal.throwTime));
            Vector3 q = Vector3.Lerp(r.ThrowFrom, r.ThrowTo, u) + Vector3.up * (r.Steal.throwArc * 4f * u * (1f - u));
            _thrower.PoseStolen(r.Stolen, q, Quaternion.Euler(u * 720f, u * 540f, 0f));
            if (u < 1f) return;
            if (castle != null) castle.TakeDamage(castle.MaxHp * r.Steal.castleDamage);
            if (_fx != null && r.Steal.throwHitCue != null) _fx.Play(r.Steal.throwHitCue, r.ThrowTo, 1.2f, r.Steal.holdColor);
            if (_shake != null) _shake.Shake(strikeShake * 0.6f, strikeShakeTime);
            ScreenFx.Pulse(strikeScreenColor, strikeScreen * 0.6f, strikeScreenTime, exempt: true);   // 71
            _thrower.ReturnStolen(r.Stolen);
            r.Stolen = -1;
            r.ThrowT = -1f;
            Thrown++;
        }

        /// <summary>Boss'a zar çarptı: tuttuğu zar geri kazanılır (atış başlamadıysa).</summary>
        private void OnDamagedBy(Enemy e, float amount, DamageType type)
        {
            if (type != DamageType.Impact || _runs.Count == 0) return;
            var r = Find(e);
            if (r == null || r.Stolen < 0 || r.ThrowT >= 0f || _thrower == null) return;
            Vector3 at = _thrower.Dice[r.Stolen].Body.position;
            _thrower.ReturnStolen(r.Stolen);
            r.Stolen = -1;
            WonBack++;
            if (_fx != null && r.Steal != null && r.Steal.winBackCue != null) _fx.Play(r.Steal.winBackCue, at, 0.9f, r.Steal.holdColor);
        }

        private void OnShieldBroken(Enemy e)
        {
            if (_runs.Count == 0) return;
            var r = Find(e);
            if (r == null || !r.Shelled) return;
            r.Shelled = false;
            ShellsBroken++;
            e.SpeedScale = 1f;   // kabuk gitti: eski hızına döner
        }

        private static void SetFloor(Run r)
        {
            r.E.HpFloor = r.Next < r.B.PhaseCount ? r.MaxHp * Mathf.Clamp01(r.B.thresholds[r.Next]) : 0f;
        }

        private void OnDamaged(Enemy e, float amount)
        {
            if (_runs.Count == 0) return;
            var r = Find(e);
            if (r == null) return;
            if (r.SpitNeed > 0f) TickSpit(r, amount);
            if (r.InPhase || e.HpFloor <= 0f || e.Hp > e.HpFloor + 0.01f) return;
            StartPhase(r);
        }

        /// <summary>26: yutma sürerken boss'a verilen hasar; yeterse zar tükürülür.</summary>
        private void TickSpit(Run r, float amount)
        {
            if (_thrower == null || _thrower.SwallowedCount == 0) { r.SpitNeed = 0f; return; }
            r.Spit += Mathf.Max(0f, amount);
            if (r.Spit < r.SpitNeed) return;
            r.SpitNeed = 0f;
            _thrower.ReleaseSwallowed();
            Spits++;
            Sfx.EmitAt(SfxId.BossSpit, r.E.Position);   // 31
            if (_fx != null && r.Swallow != null && r.Swallow.spitCue != null)
                _fx.Play(r.Swallow.spitCue, r.E.Position, 1.2f, r.Swallow.color);
        }

        private void StartPhase(Run r)
        {
            var e = r.E;
            int i = r.Next++;
            r.InPhase = true;
            Phases++;
            e.Invulnerable = true;
            var act = r.B.ActionFor(i);
            e.HoldTimer = Mathf.Max(e.HoldTimer, Mathf.Max(r.B.staggerTime, act != null ? act.windup + 0.25f : 0f));
            e.SiegeTimer = 0f;   // barikattaysa darbe olmaz: geri itilir
            if (r.B.pushback > 0f)
                enemies.KnockTo(e, e.Position + Vector3.forward * r.B.pushback, r.B.pushbackDuration, 0.35f);
            if (_fx != null && r.B.phaseCue != null) _fx.Play(r.B.phaseCue, e.Position, e.Config.radius * 1.6f, r.B.telegraphColor);
            Begin(r, act, i);
            PhaseStarted?.Invoke(e, i);
        }

        private void Begin(Run r, BossAction act, int phase)
        {
            r.Action = act;
            r.T = 0f;
            r.ActionPhase = phase;
            if (act != null) r.At = act.TargetOf(Ctx(r, phase));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _runs.Count - 1; i >= 0; i--)
            {
                var r = _runs[i];
                var e = r.E;
                if (e == null || !e.IsAlive || e.Config.boss != r.B)
                {
                    if (r.Stolen >= 0 && _thrower != null && _thrower.IsStolen(r.Stolen)) { _thrower.ReturnStolen(r.Stolen); WonBack++; }   // boss öldü: zar döner
                    _runs.RemoveAt(i);
                    continue;
                }
                TickSteal(r, dt);
                if (r.SpitNeed > 0f && (_thrower == null || _thrower.SwallowedCount == 0)) r.SpitNeed = 0f;   // zar kendiliğinden döndü
                if (r.Action != null)
                {
                    if (r.Action.followBoss) r.At = r.Action.TargetOf(Ctx(r, r.ActionPhase));
                    r.T += dt;
                    if (r.T >= r.Action.windup)
                    {
                        var act = r.Action;
                        r.Action = null;
                        act.Execute(Ctx(r, r.ActionPhase), r.At);
                        Actions++;
                        AfterExecute(r, act);
                        ActionExecuted?.Invoke(e, act, r.ActionPhase);
                    }
                }
                if (r.InPhase)
                {
                    if (r.Action == null && e.HoldTimer <= 0f && e.State != EnemyState.Knocked)
                    {
                        r.InPhase = false;
                        e.Invulnerable = false;
                        SetFloor(r);
                    }
                    continue;
                }
                // sürekli hareket: yürürken, donmamışken
                var pa = r.B.periodicAction;
                if (pa == null || r.Action != null || e.State != EnemyState.Walking || e.IsFrozen) continue;
                r.Periodic -= dt;
                if (r.Periodic > 0f) continue;
                r.Periodic = r.B.periodicInterval;
                Begin(r, pa, -1);
            }
        }

        private void OnStruck(Enemy e, int n)
        {
            Strikes++;
            var b = e.Config.boss;
            Vector3 at = e.Position + Vector3.back * (e.Config.radius + 0.3f);
            at.y = 0f;
            if (_fx != null && b != null && b.strikeCue != null) _fx.Play(b.strikeCue, at, 2f, b.telegraphColor);
            if (_shake != null) _shake.Shake(strikeShake, strikeShakeTime);
            ScreenFx.Pulse(strikeScreenColor, strikeScreen, strikeScreenTime, exempt: true);   // 71: Çekirdek hasar aldı (geliştirici: "2 eklensin"); bekleme ve alışmadan muaf
        }

        // ------------------------------------------------------------------ işaretler

        private void LateUpdate()
        {
            _v.Clear(); _c.Clear(); _uv.Clear(); _t.Clear();
            for (int i = 0; i < _runs.Count; i++)
            {
                var r = _runs[i];
                var e = r.E;
                if (e == null || !e.IsAlive) continue;
                if (r.Action != null)
                    Telegraph(r.At, r.Action.telegraphRadius, r.Action.windup > 0f ? r.T / r.Action.windup : 1f, r.Action.color);
                else if (r.InPhase)
                    Telegraph(e.Position, e.Config.radius * 1.4f, 1f - Mathf.Clamp01(e.HoldTimer / Mathf.Max(0.01f, r.B.staggerTime)), r.B.telegraphColor);
                if (r.Stolen >= 0 && r.ThrowT < 0f && r.Steal != null)
                {
                    // 26: çalınan zarın atışına kalan süre (boss'un çevresinde altın halka)
                    Telegraph(e.Position, e.Config.radius * 1.3f, 1f - Mathf.Clamp01(r.StealLeft / Mathf.Max(0.1f, r.Steal.holdTime)), r.Steal.holdColor);
                }
                if (r.SpitNeed > 0f && !r.InPhase && r.Action == null)
                {
                    // 26: tükürmeye kalan hasar (yutma sürerken)
                    Color sc = r.Swallow != null ? r.Swallow.color : r.B.telegraphColor;
                    Telegraph(e.Position, e.Config.radius * 1.25f, r.Spit / r.SpitNeed, sc);
                }
                if (e.State == EnemyState.Sieging && !e.IsFrozen && e.HoldTimer <= 0f)
                {
                    // darbeye kalan süre: boss'un çevresinde (barikattaki halka zarların altında kalıyordu)
                    Telegraph(e.Position, e.Config.radius * 1.7f, e.SiegeTimer / r.B.strikeWindup, r.B.telegraphColor);
                }
            }
            // 26: donmuş zarlar (Glacier Maw)
            if (_thrower != null)
                for (int i = 0; i < _thrower.Count; i++)
                {
                    if (!_thrower.IsFrozen(i)) continue;
                    Vector3 p = _thrower.Dice[i].Body.position;
                    IceShell(p, 0.62f, frozenDieColor);
                    Telegraph(p, 0.85f, 1f - Mathf.Clamp01(_thrower.FrozenLeft(i) / 4f), frozenDieColor);
                }
            _mesh.Clear();
            if (_v.Count == 0) return;
            _mesh.SetVertices(_v);
            _mesh.SetColors(_c);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_t, 0);
            _mesh.bounds = new Bounds(new Vector3(0f, 1f, 11f), new Vector3(30f, 10f, 40f));
        }

        private static readonly int[] CubeTris = { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7 };

        /// <summary>26: saydam buz kabuğu (küp, yarım kenar h), merkez c.</summary>
        private void IceShell(Vector3 c, float h, Color col)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) col = col.linear;
            col.a = 0.38f;
            int s = _v.Count;
            for (int k = 0; k < 8; k++)
            {
                float x = (k == 1 || k == 2 || k == 5 || k == 6) ? h : -h;
                float z = (k == 2 || k == 3 || k == 6 || k == 7) ? h : -h;
                float y = k < 4 ? -h * 0.9f : h * 1.1f;
                _v.Add(c + new Vector3(x, y, z)); _c.Add(k < 4 ? col : new Color(col.r, col.g, col.b, 0.5f)); _uv.Add(new Vector2(0.5f, 0.5f));
            }
            foreach (int t in CubeTris) _t.Add(s + t);
        }

        /// <summary>Yerde işaret: dış halka + içten dolan disk (u 0..1).</summary>
        private void Telegraph(Vector3 c, float radius, float u, Color col)
        {
            u = Mathf.Clamp01(u);
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) col = col.linear;
            c.y = 0.045f;
            const int seg = 32;
            // dış halka
            Color ring = col;
            ring.a = 0.85f;
            int s0 = _v.Count;
            for (int k = 0; k <= seg; k++)
            {
                float a = k / (float)seg * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                _v.Add(c + d * (radius - 0.08f)); _c.Add(ring); _uv.Add(new Vector2(0.5f, 0f));
                _v.Add(c + d * radius); _c.Add(ring); _uv.Add(new Vector2(0.5f, 1f));
            }
            for (int k = 0; k < seg; k++)
            {
                int a = s0 + k * 2;
                _t.Add(a); _t.Add(a + 2); _t.Add(a + 1);
                _t.Add(a + 1); _t.Add(a + 2); _t.Add(a + 3);
            }
            // dolan disk
            if (u <= 0.01f) return;
            Color fill = col;
            fill.a = 0.25f + 0.35f * u;
            float rr = (radius - 0.08f) * u;
            int center = _v.Count;
            _v.Add(c + Vector3.up * 0.002f); _c.Add(fill); _uv.Add(new Vector2(0.5f, 0.5f));
            for (int k = 0; k <= seg; k++)
            {
                float a = k / (float)seg * Mathf.PI * 2f;
                _v.Add(c + new Vector3(Mathf.Sin(a) * rr, 0.002f, Mathf.Cos(a) * rr)); _c.Add(fill); _uv.Add(new Vector2(0.5f, 0.5f));
            }
            for (int k = 0; k < seg; k++)
            {
                _t.Add(center); _t.Add(center + 1 + k); _t.Add(center + 2 + k);
            }
        }
    }
}
