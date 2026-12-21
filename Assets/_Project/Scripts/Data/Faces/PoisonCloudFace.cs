using DiceSiege.Combat;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Zehir Bulutu (13, 4b; GDD 4: 3 m, 6/sn, 5 sn): zarın indiği yerde kalan bulut; zar normal ele döner
    /// (Design Session #11 karar 3). Saniye başı hasar kısa tiklerle verilir. 19'dan beri uçanlara da işler (GDD 5.1'de
    /// işlemiyordu: bulut yerde; asset'te hitsFlying açık, geliştiricinin kararı).
    /// Bulutlar üst üste biner. Buff hasarı ve süreyi büyütür. Echo: ikinci bulut. Dalga temizlenince söner.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Poison Cloud", fileName = "Face_PoisonCloud")]
    public class PoisonCloudFace : FaceConfig
    {
        [Header("Poison Cloud")]
        public float radius = 3f;
        [Tooltip("Süre (sn, GDD: 5). Buff'la çarpılır.")]
        public float duration = 5f;
        [Tooltip("Tik aralığı (sn). Tik hasarı = saniye başı hasar (basePower) × aralık.")]
        [Min(0.05f)] public float tick = 0.5f;
        [Tooltip("Uçanlara da işler mi (19: açık; GDD 5.1'de kapalıydı).")]
        public bool hitsFlying = true;
        [Tooltip("Süre boyunca yerde döngülü bulut.")]
        public FxCue loopCue;

        public override void Resolve(in FaceContext ctx)
        {
            ctx.Play(cue, ctx.Position, radius, color);
            var e = new PoisonCloudEffect
            {
                Duration = duration * ctx.Buff,
                Interval = tick,
                EndOnWaveClear = true,
                Face = this,
                Position = ctx.Position,
                TickDamage = basePower * ctx.PowerMultiplier * tick,
                Enemies = ctx.Enemies,
                Fx = ctx.Fx
            };
            if (ctx.Effects != null) ctx.Effects.Run(e);
        }

        public override string Describe(int level) =>
            Text(hitsFlying ? "{0} damage/s for {1} s\n{2} m cloud" : "{0} damage/s for {1} s\n{2} m cloud, not flyers",
                 Num(PowerAt(level)), Num(duration), Num(radius));
    }

    /// <summary>Yerde duran bir zehir bulutu (13, 4b). Her tetiklemede yeni nesne.</summary>
    public sealed class PoisonCloudEffect : TimedEffect
    {
        public PoisonCloudFace Face;
        public Vector3 Position;
        public float TickDamage;
        public EnemyManager Enemies;
        public FxSystem Fx;

        private int _loop;

        /// <summary>Verilen toplam hasar (test).</summary>
        public float DamageDealt { get; private set; }
        public int Ticks { get; private set; }

        protected internal override void OnBegin()
        {
            if (Fx != null && Face.loopCue != null)
                _loop = Fx.Attach(Face.loopCue, Position, Face.radius, Face.color, 1e6f);
        }

        protected internal override void OnTick()
        {
            if (Enemies == null) return;
            Ticks++;
            var enemies = Enemies;
            float dmg = TickDamage;
            FaceConfig.ForEachInRadius(enemies, Position, Face.radius, Face.hitsFlying, (e, d) =>
            {
                DamageDealt += Mathf.Min(dmg, e.Hp);
                enemies.Damage(e, dmg);
            });
        }

        protected internal override void OnEnd(bool cancelled)
        {
            if (Fx != null) Fx.Stop(_loop);
            _loop = 0;
        }
    }
}
