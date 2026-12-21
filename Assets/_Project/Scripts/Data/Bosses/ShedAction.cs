using DiceSiege.Enemies;
using UnityEngine;

namespace DiceSiege.Data.Bosses
{
    /// <summary>
    /// 26 (Scrap Golem, GDD'nin "Kemik Golemi"): boss eşikte gövdesinden bir parça döker (EnemyAnimator.Shed: o eşiğin
    /// parçası gizlenir), dökülen hurda çevresinde küçük hızlı düşmanlara (Scrap Crawler) dönüşür; boss hafifler: biraz
    /// küçülür, hızlanır. Parçalar kısa bir süre zarın çarpmasına kapalı (dökülürken aynı atış hepsini ezmesin): alan yüzleri
    /// için. Ölünce son kırılma EnemyConfig.splitInto ile (var olan bölünme).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Boss Actions/Shed", fileName = "BossAction_Shed")]
    public class ShedAction : BossAction
    {
        [Header("Shed")]
        public EnemyConfig enemy;
        [Min(0)] public int count = 3;
        [Tooltip("Boss'un merkezinden uzaklık (m).")]
        [Min(0f)] public float radius = 1.8f;
        [Min(0f)] public float grace = 0.4f;
        [Tooltip("Her dökmede boss'un yürüme hızı çarpanı (hafifler, hızlanır).")]
        [Min(0.1f)] public float speedGain = 1.2f;
        [Tooltip("Her dökmede boss'un görsel boyu çarpanı.")]
        [Range(0.5f, 1f)] public float scaleLoss = 0.94f;

        public override void Execute(in BossContext ctx, Vector3 at)
        {
            var b = ctx.Boss;
            if (b == null) return;
            b.SpeedScale *= speedGain;
            b.ScaleVisual(scaleLoss);
            var anim = b.GetComponent<EnemyAnimator>();
            if (anim != null) anim.Shed(ctx.Phase);
            if (enemy != null && ctx.Enemies != null && count > 0)
            {
                float a0 = Random.value * 360f;
                for (int k = 0; k < count; k++)
                {
                    float a = (a0 + k * 360f / count) * Mathf.Deg2Rad;
                    ctx.Enemies.SpawnAt(enemy, at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius, grace);
                }
            }
            PlayCue(ctx, at, radius);
        }
    }
}
