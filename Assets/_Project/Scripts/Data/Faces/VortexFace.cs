using DiceSiege.Combat;
using DiceSiege.Dice;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Vortex (13, 4b; GDD 4 "Mıknatıs", Design Session #11 karar 5: yüzün adı Vortex, eşya Magnet kalır): zar masada
    /// kalır ve çevresindeki yer düşmanlarını kendine çeker. Hasar yok (zarın çarpması var): "Topla ve Patlat" sinerjisi,
    /// çeken zarın üstüne ikinci zar at. Çekme kısa savrulmalarla (EnemyManager.Knockback): Tank'ın savrulma direnci
    /// işler (az çekilir), arenanın dışına taşmaz. 19: uçanları da çeker (önce etkilenmiyordu; geliştiricinin kararı).
    /// Hasarı olmadığı için seviye ve buff süreyi büyütür
    /// (Sv2 ×1.6, Sv3 ×2.2; yükseltme kartı boşa gitmesin). Echo: süre ×2 (ikinci girdap yok).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Vortex", fileName = "Face_Vortex")]
    public class VortexFace : FaceConfig
    {
        [Header("Vortex")]
        public float radius = 3.5f;
        [Tooltip("Süre (sn). Seviye ve buff'la çarpılır.")]
        public float duration = 2.5f;
        [Tooltip("Çekme hızı (m/sn; Tank'ın direnci düşer).")]
        public float pullSpeed = 3f;
        [Tooltip("Çekme adımı (sn): her adımda bir kısa savrulma.")]
        [Min(0.05f)] public float interval = 0.2f;
        [Tooltip("Merkeze bundan (m, gövde kenarına) fazla yaklaştırmaz.")]
        public float minDistance = 0.6f;
        [Tooltip("19: uçanları da çeker.")]
        public bool pullsFlying = true;
        [Tooltip("Süre boyunca yerde döngülü girdap.")]
        public FxCue loopCue;

        public override bool CanTwin => false;

        public override void Resolve(in FaceContext ctx)
        {
            var die = ctx.Die;
            float dur = duration * ctx.PowerMultiplier;   // seviye × buff × Kutsama
            ctx.Play(cue, ctx.Position, radius, color);
            if (ctx.Effects == null || die == null) return;

            var running = ctx.Effects.Find<VortexEffect>(v => v.Die == die);
            if (running != null)
            {
                running.Extend(dur);   // Echo / Lucky Echo: süre ×2
                return;
            }
            if (ctx.Thrower != null) ctx.Thrower.HoldOnTable(die, dur + 0.5f);
            ctx.Effects.Run(new VortexEffect
            {
                Duration = dur,
                Interval = interval,
                EndOnWaveClear = true,
                Face = this,
                Die = die,
                Position = ctx.Position,
                Enemies = ctx.Enemies,
                Fx = ctx.Fx,
                Thrower = ctx.Thrower
            });
        }

        public override string Describe(int level) =>
            Text(pullsFlying ? "Pulls enemies in\n{0} m, {1} s, dice stays" : "Pulls ground enemies in\n{0} m, {1} s, dice stays",
                 Num(radius), Num(duration * LevelMultiplier(level)));
    }

    /// <summary>Çalışan bir girdap (13, 4b). Her tetiklemede yeni nesne.</summary>
    public sealed class VortexEffect : TimedEffect
    {
        public VortexFace Face;
        public DieBody Die;
        public Vector3 Position;
        public EnemyManager Enemies;
        public FxSystem Fx;
        public DieThrower Thrower;

        private int _loop;

        /// <summary>Çekilen toplam mesafe istenen (direnç öncesi, test).</summary>
        public int Pulls { get; private set; }

        /// <summary>Süreyi uzatır (Echo); zar da o kadar uzun kalır.</summary>
        public void Extend(float seconds)
        {
            if (seconds <= 0f) return;
            Duration += seconds;
            if (Thrower != null && Die != null) Thrower.HoldOnTable(Die, Duration - Elapsed + 0.5f);
        }

        protected internal override void OnBegin()
        {
            if (Fx != null && Face.loopCue != null)
                _loop = Fx.Attach(Face.loopCue, Position, Face.radius, Face.color, 1e6f);
        }

        protected internal override void OnUpdate(float dt)
        {
            if (Die == null || Die.State == DieState.Held) Finish();
        }

        protected internal override void OnTick()
        {
            if (Enemies == null) return;
            var enemies = Enemies;
            Vector3 c = Position;
            float step = Face.pullSpeed * Interval;
            float min = Face.minDistance;
            float dur = Interval;
            FaceConfig.ForEachInRadius(enemies, c, Face.radius, Face.pullsFlying, (e, d) =>
            {
                float gap = d - e.Config.radius - min;
                if (gap <= 0.01f) return;
                Vector3 dir = c - e.Position;
                dir.y = 0f;
                enemies.Knockback(e, dir, Mathf.Min(step, gap), dur, 0f);
                Pulls++;
            });
        }

        protected internal override void OnEnd(bool cancelled)
        {
            if (Fx != null) Fx.Stop(_loop);
            _loop = 0;
            if (Thrower != null && Die != null) Thrower.ReleaseHold(Die);
        }
    }
}
