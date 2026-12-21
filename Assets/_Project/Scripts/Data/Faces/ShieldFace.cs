using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Shield: kaleye anında kalkan puanı (GDD 4: 20; üst sınır 50, Ek A). Kalkan, hasarı candan önce emer.
    /// Seviye ve bölge kalkan miktarını ölçekler (imza değeri gücün kendisi).
    /// 13: zarda küçük halka, zardan duvara çizgi, duvarda parıltı (cue: duvar boyunca).
    /// 27 (K5): kalkan geçici (Castle.FaceShieldLifetime saniye sonra söner).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Shield", fileName = "Face_Shield")]
    public class ShieldFace : FaceConfig
    {
        public override void Resolve(in FaceContext ctx)
        {
            float amount = basePower * ctx.PowerMultiplier;
            ctx.Play(null, ctx.Position, 1f, color);
            if (ctx.Castle == null) return;
            ctx.Castle.AddTimedShield(amount);   // 27 (K5): geçici kalkan
            // zardan kale duvarına çizgi, duvar boyunca parıltı
            var wall = new Vector3(ctx.Position.x, 0.5f, ctx.Castle.FrontZ);
            ctx.Bolt(ctx.Position + Vector3.up * 0.5f, wall, color);
            ctx.Play(cue, new Vector3(0f, 0f, ctx.Castle.FrontZ), 1f, color);
        }

        public override bool NeedsEnemies => false;

        public override string Describe(int level) => Text("+{0} core shield\nBlocks damage, fades in a few seconds", Num(PowerAt(level)));
    }
}
