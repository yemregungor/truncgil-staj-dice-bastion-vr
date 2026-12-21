using DiceSiege.Data.Faces;
using UnityEngine;

namespace DiceSiege.Data.Items
{
    /// <summary>
    /// Blank Spark (11): bu zarda Blank gelirse küçük patlama ("ölü sonuç yok"). Buff çarpanıyla büyür
    /// (×2 buff'lı Blank boşa gitmez); Echo'da ikinci kez patlar.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Items/Blank Spark", fileName = "Item_BlankSpark")]
    public class BlankSparkItem : DieItemConfig
    {
        [Header("Blank Spark")]
        public float damage = 12f;
        public float radius = 1.5f;
        public bool hitsFlying = true;

        public override bool ActsOn(FaceConfig face) => face is BlankFace;

        public override void OnFaceResolved(in FaceContext ctx, FaceConfig face)
        {
            if (!(face is BlankFace) || ctx.Enemies == null) return;
            var enemies = ctx.Enemies;
            float dmg = damage * ctx.Buff;
            Vector3 c = ctx.Position;
            float r = radius;
            var list = enemies.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count) continue;
                var e = list[i];
                if (!e.IsAlive || (!hitsFlying && e.Config.isFlying)) continue;
                Vector3 d = e.Position - c;
                d.y = 0f;
                float reach = r + e.Config.radius;
                if (d.sqrMagnitude > reach * reach) continue;
                enemies.Damage(e, dmg);
            }
            ctx.Play(cue, c, r, color);
        }

        public override string Describe() => Text("Blank result:\n{0} damage, {1} m", Num(damage), Num(radius));
    }
}
