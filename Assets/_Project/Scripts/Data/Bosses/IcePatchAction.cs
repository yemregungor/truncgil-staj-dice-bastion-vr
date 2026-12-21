using DiceSiege.Combat;
using UnityEngine;

namespace DiceSiege.Data.Bosses
{
    /// <summary>
    /// 26 (Glacier Maw, Frost Moon'un kuralı): boss yürürken önüne süreli bir buz yaması serer (SurfaceZone, Ice): zarlar
    /// yamada az sönümle uzağa kayar, kılavuz kuyruğu uzar, yamadaki düşmanlar daha uzağa savrulur (gezegenin buz kuralı).
    /// Düşmanı yavaşlatmaz (Glacier yüzünün yamasından farkı). Boss donmaz (EnemyConfig.freezeResistance 1).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Boss Actions/Ice Patch", fileName = "BossAction_IcePatch")]
    public class IcePatchAction : BossAction
    {
        [Header("Ice Patch")]
        [Min(0.3f)] public float patchRadius = 2.2f;
        [Min(0.5f)] public float duration = 9f;
        [Tooltip("Boss'un önüne (barikata doğru) uzaklık (m).")]
        public float ahead = 2.4f;
        [Tooltip("Yamanın görünüşü (M_FxLine).")]
        public Material zoneMaterial;
        public Color fill = new Color(0.78f, 0.94f, 1f, 0.16f);
        public Color rim = new Color(0.86f, 0.97f, 1f, 0.9f);

        public override Vector3 TargetOf(in BossContext ctx)
        {
            Vector3 p = ctx.Boss.Position + Vector3.back * ahead;
            p.y = 0f;
            if (ctx.Castle != null) p.z = Mathf.Max(p.z, ctx.Castle.FrontZ + patchRadius * 0.6f);
            return p;
        }

        public override void Execute(in BossContext ctx, Vector3 at)
        {
            var go = new GameObject("BossIce");
            go.transform.position = new Vector3(at.x, 0f, at.z);
            var zone = go.AddComponent<SurfaceZone>();
            float d = patchRadius * 2f;
            zone.Configure(SurfaceZone.Shape.Ellipse, new Vector2(d, d), zoneMaterial, duration, 0f);
            zone.SetLook(fill, rim);
            PlayCue(ctx, at, patchRadius);
        }
    }
}
