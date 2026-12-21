using DiceSiege.Combat;
using DiceSiege.Dice;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Taret (13, 4b; GDD 4: 6 atış × 8, 4 sn): zar masada kalır (Design Session #11 karar 3: zar etkinin kendisi) ve
    /// menzildeki en yakın düşmana ok atar. Mermi hasarı: Shield Tank'ın ön kalkanı keser (GDD 5.1); uçanlara vurur.
    /// Buff hasarı ve atış sayısını büyütür (süre aynı, atışlar sıklaşır). Echo: çalışan taretin atışları ×2 (ikinci taret yok).
    /// Hedef yoksa atış bekler; hedef gelince kalan atışlar kalan süreye sığacak kadar sıklaşır (bekleyen atış boşa
    /// gitmesin). Atışlar bitince, süre (+ kısa pay) dolunca ya da dalga temizlenince biter; zar ele döner.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Turret", fileName = "Face_Turret")]
    public class TurretFace : FaceConfig
    {
        [Header("Turret")]
        [Tooltip("Atışların yayıldığı süre (sn, GDD: 4). Zar atışlar bitince ele döner.")]
        public float duration = 4f;
        [Tooltip("Hedef yokken bekleyen atışlar için ek süre (sn); sonra kalan atışlar yanar.")]
        public float grace = 0.5f;
        [Tooltip("Atış sayısı (GDD: 6). Buff'la çarpılır.")]
        [Min(1)] public int shots = 6;
        [Tooltip("Menzil (m, zardan; düşmanın yarıçapı eklenir).")]
        public float range = 5.5f;
        public bool hitsFlying = true;
        [Tooltip("Mermi: Shield Tank'ın ön kalkanı önden keser (GDD 5.1).")]
        public DamageType damageType = DamageType.Projectile;
        [Tooltip("Okun çıktığı yükseklik (m, zeminden; zar 1.1 m: üst yüzü).")]
        public float muzzleHeight = 1f;
        [Tooltip("Süre boyunca zarda döngülü görsel.")]
        public FxCue auraCue;
        [Tooltip("Her okta hedefte (kıvılcım + ses).")]
        public FxCue hitCue;

        public override bool CanTwin => false;

        public override void Resolve(in FaceContext ctx)
        {
            var die = ctx.Die;
            int n = Mathf.Max(1, Mathf.RoundToInt(shots * ctx.Buff));
            ctx.Play(cue, ctx.Position, range, color);
            if (ctx.Effects == null || die == null) return;

            var running = ctx.Effects.Find<TurretEffect>(t => t.Die == die);
            if (running != null)
            {
                running.AddShots(n);   // Echo / Lucky Echo: atış ×2
                return;
            }
            if (ctx.Thrower != null) ctx.Thrower.HoldOnTable(die, duration + grace + 0.5f);
            // 76: kapsül zarın önünde taret olur (oklar ondan); kapsül yoksa eskisi gibi zardan
            var floor = new Vector3(ctx.Position.x, 0f, ctx.Position.z);
            bool pod = SkyStrikes.Main != null && SkyStrikes.Main.HoldPod(floor, duration + grace);
            var e = new TurretEffect
            {
                Duration = duration + grace,
                ShootTime = duration,
                EndOnWaveClear = true,
                Face = this,
                Die = die,
                Position = ctx.Position,
                HasPod = pod,
                Muzzle = pod ? floor + SkyStrikes.PodOffset + Vector3.up * SkyStrikes.PodMuzzle : ctx.Position + Vector3.up * muzzleHeight,
                Damage = basePower * ctx.PowerMultiplier,
                Enemies = ctx.Enemies,
                Fx = ctx.Fx,
                Thrower = ctx.Thrower
            };
            e.SetShots(n);
            ctx.Effects.Run(e);
        }

        public override string Describe(int level) =>
            Text("{0} shots × {1} in {2} s\nDie stays, hits flyers", Num(shots), Num(PowerAt(level)), Num(duration));
    }

    /// <summary>Çalışan bir taret (13, 4b). Her tetiklemede yeni nesne.</summary>
    public sealed class TurretEffect : TimedEffect
    {
        private const float MinInterval = 0.15f;

        public TurretFace Face;
        public DieBody Die;
        public Vector3 Position;
        /// <summary>76: okların çıktığı yer (kapsülün ağzı ya da zarın üstü).</summary>
        public Vector3 Muzzle;
        public bool HasPod;
        public float Damage;
        public EnemyManager Enemies;
        public FxSystem Fx;
        public DieThrower Thrower;
        /// <summary>Atışların yayıldığı süre (sn); Duration bundan biraz uzun (hedef bekleme payı).</summary>
        public float ShootTime;

        private int _left;
        private float _interval;
        private float _next;
        private int _aura;

        /// <summary>Atılan ok sayısı (test).</summary>
        public int ShotsFired { get; private set; }
        /// <summary>Kalan ok.</summary>
        public int ShotsLeft => _left;

        internal void SetShots(int n)
        {
            _left = Mathf.Max(1, n);
            _interval = ShootTime / _left;
            _next = _interval * 0.5f;   // 6 atış 4 sn'ye eşit yayılır: 0.33, 1.0 ... 3.67
        }

        /// <summary>Ek atış (Echo). Kalan süreye sığdırılır: zar daha uzun kalmaz, atışlar sıklaşır.</summary>
        public void AddShots(int n)
        {
            if (n <= 0) return;
            _left += n;
            float remaining = Mathf.Max(0.2f, ShootTime - Elapsed);
            _interval = remaining / _left;
            _next = Mathf.Min(_next, _interval);
        }

        protected internal override void OnBegin()
        {
            if (Fx != null && Face.auraCue != null && Die != null)
                _aura = Fx.Attach(Face.auraCue, Position, 0.6f, Face.color, 1e6f, Die.transform);
        }

        protected internal override void OnUpdate(float dt)
        {
            // R / yeniden başlatma zarı ele aldıysa taret de biter
            if (Die == null || Die.State == DieState.Held) { Finish(); return; }
            _next -= dt;
            if (_next > 0f || _left <= 0) return;
            var target = FaceConfig.Nearest(Enemies, Position, Face.range, Face.hitsFlying);
            if (target == null) { _next = 0f; return; }   // hedef yok: atış bekler
            Shoot(target);
            _left--;
            ShotsFired++;
            _next += _interval;   // ritim korunur (kare yuvarlaması birikmez)
            if (_left <= 0) { Finish(); return; }
            // hedef beklendiyse geride kalındı: kalan atışlar kalan süreye sığsın
            float fit = Mathf.Max(0f, ShootTime - Elapsed) / _left;
            if (fit < _interval)
            {
                _interval = Mathf.Max(MinInterval, fit);
                _next = Mathf.Min(_next, _interval);
            }
        }

        private void Shoot(Enemy target)
        {
            Vector3 from = Muzzle;
            Vector3 p = target.Position;
            p.y = target.Config.hoverHeight + target.Config.height * 0.5f;
            if (Fx != null)
            {
                Fx.Bolt(from, p, Face.color, 0f);
                Fx.Play(Face.hitCue, p, 0.4f, Face.color);
            }
            Enemies.Damage(target, Damage, Face.damageType, Position);
        }

        protected internal override void OnEnd(bool cancelled)
        {
            if (Fx != null) Fx.Stop(_aura);
            _aura = 0;
            if (HasPod && SkyStrikes.Main != null) SkyStrikes.Main.ReleasePod(new Vector3(Position.x, 0f, Position.z));
            if (Thrower != null && Die != null) Thrower.ReleaseHold(Die);
        }
    }
}
