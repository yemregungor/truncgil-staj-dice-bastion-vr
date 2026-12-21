using UnityEngine;

namespace DiceSiege.Data.Bosses
{
    /// <summary>
    /// 26: boss'un çevresine yardımcı çıkarır (Juggernaut / Bloonarius: boss + yardımcılar savunmayı yaymaya zorlar).
    /// Çıkanlar boss'un çevresinde eşit aralıkla, kısa bir süre zarın çarpmasına kapalı (aynı atış hepsini ezmesin);
    /// kale hattında kendi hedeflerine yürürler.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Boss Actions/Summon", fileName = "BossAction_Summon")]
    public class SummonAction : BossAction
    {
        [Header("Summon")]
        public EnemyConfig enemy;
        [Min(1)] public int count = 4;
        [Tooltip("Boss'un merkezinden uzaklık (m).")]
        [Min(0f)] public float radius = 2f;
        [Tooltip("Çıkanların zarın çarpmasına kapalı kaldığı süre (sn).")]
        [Min(0f)] public float grace = 0.4f;

        public override void Execute(in BossContext ctx, Vector3 at)
        {
            if (enemy == null || ctx.Enemies == null) return;
            float a0 = Random.value * 360f;
            for (int k = 0; k < count; k++)
            {
                float a = (a0 + k * 360f / count) * Mathf.Deg2Rad;
                ctx.Enemies.SpawnAt(enemy, at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius, grace);
            }
            PlayCue(ctx, at, radius);
        }
    }
}
