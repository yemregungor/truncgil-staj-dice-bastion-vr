using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Shockwave: geniş itme dalgası (GDD: 10 güç + itme). Yarıçap ve itme GDD'de yok,
    /// 02 Adım 4'te seçildi. Yön: merkezden dışarı, kapıya doğru eğimli (zaman kazandırır).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Shockwave", fileName = "Face_Shockwave")]
    public class ShockwaveFace : FaceConfig
    {
        [Header("Shockwave")]
        public float radius = 3.5f;
        public float pushDistance = 3f;
        [Tooltip("İtme yönünün kapıya (+z) eğimi. 0: sadece merkezden dışarı.")]
        public float backBias = 0.5f;
        public float pushDuration = 0.35f;
        public float pushHop = 0.3f;

        public override void Resolve(in FaceContext ctx)
        {
            var enemies = ctx.Enemies;
            Vector3 center = ctx.Position;
            float dmg = basePower * ctx.PowerMultiplier;
            // imza değeri: buff itme mesafesini de ölçekler
            float push = pushDistance * ctx.Buff, bias = backBias, dur = pushDuration, hop = pushHop;
            ForEachInRadius(enemies, center, radius, true, (e, d) =>
            {
                if (enemies.Damage(e, dmg)) return;
                Vector3 radial = e.Position - center;
                radial.y = 0f;
                radial = radial.sqrMagnitude > 1e-4f ? radial.normalized : Vector3.forward;
                enemies.Knockback(e, (radial + Vector3.forward * bias).normalized, push, dur, hop);
            });
            ctx.Play(cue, center, radius, color);
        }

        public override string Describe(int level) =>
            Text("{0} damage, {1} m\nPushes back {2} m", Num(PowerAt(level)), Num(radius), Num(pushDistance));
    }
}
