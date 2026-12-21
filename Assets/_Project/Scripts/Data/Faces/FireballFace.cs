using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Fireball: iniş noktasında patlama (GDD: 2 m yarıçap, 30 güç).
    /// Heat Shock sinerjisi: donmuş düşmana +%50 (GDD 3.5).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Fireball", fileName = "Face_Fireball")]
    public class FireballFace : FaceConfig
    {
        [Header("Fireball")]
        public float radius = 2f;
        [Tooltip("Heat Shock: donmuş düşmana ek hasar oranı.")]
        public float frozenBonus = 0.5f;
        public bool hitsFlying = true;

        public override void Resolve(in FaceContext ctx)
        {
            var enemies = ctx.Enemies;
            float dmg = basePower * ctx.PowerMultiplier;
            float heat = 1f + frozenBonus;
            ForEachInRadius(enemies, ctx.Position, radius, hitsFlying,
                (e, d) => enemies.Damage(e, e.IsFrozen ? dmg * heat : dmg));
            ctx.Play(cue, ctx.Position, radius, color);
        }

        public override string Describe(int level) =>
            Text("{0} damage, {1} m\n+{2}% vs frozen", Num(PowerAt(level)), Num(radius), Num(frozenBonus * 100f));
    }
}
