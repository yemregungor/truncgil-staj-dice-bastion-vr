using DiceSiege.Combat;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Bosses
{
    /// <summary>
    /// 26 (Cinder Colossus, Volcanic World'ün kuralı): boss yürürken önüne (barikata doğru) geçici bir lav bacası açar
    /// (LavaVent, gezegenin bacalarıyla aynı kural): kızarır, püskürür, sönük bekler, yeniden kızarır; ömrü bitince kaybolur.
    /// Püskürürken üstündeki, sonucu henüz kesinleşmemiş zarlar havaya fırlar (Steady güvencesi bozulur) ve bacadaki
    /// düşmanlar yanar; boss yanmaz (EnemyConfig.fireResistance 1), eşlik edenler yanar (oyuncu için ikili durum).
    /// İşaret dolunca baca kızarma aşamasından başlar (işaret + kızarma = uyarı).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Boss Actions/Vent Stomp", fileName = "BossAction_VentStomp")]
    public class VentStompAction : BossAction
    {
        [Header("Vent Stomp")]
        [Tooltip("Bacanın yarıçapı (m).")]
        [Min(0.3f)] public float ventRadius = 1.6f;
        [Tooltip("Boss'un önüne (barikata doğru) uzaklık (m).")]
        public float ahead = 2f;
        [Header("Ritim (sn): kızarma → püskürme → sönük → ...")]
        [Min(0f)] public float idleTime = 2f;
        [Min(0.1f)] public float warningTime = 1f;
        [Min(0.1f)] public float eruptTime = 1.2f;
        [Tooltip("Bacanın ömrü (sn).")]
        [Min(1f)] public float lifetime = 10f;
        [Tooltip("Püskürmede bacadaki düşmana saniyede hasar (ateş direnciyle azalır).")]
        [Min(0f)] public float burnPerSecond = 8f;
        [Header("Görünüm (Face_Eruption'daki gibi)")]
        public Material ventMaterial;
        public FxCue eruptCue;

        public override Vector3 TargetOf(in BossContext ctx)
        {
            Vector3 p = ctx.Boss.Position + Vector3.back * ahead;
            p.y = 0f;
            if (ctx.Castle != null) p.z = Mathf.Max(p.z, ctx.Castle.FrontZ + ventRadius * 0.8f);
            return p;
        }

        public override void Execute(in BossContext ctx, Vector3 at)
        {
            var go = new GameObject("BossVent");
            go.transform.position = new Vector3(at.x, 0f, at.z);
            var vent = go.AddComponent<LavaVent>();
            // kaydırma = sönük süre: baca kızarma aşamasından başlar
            vent.Configure(ventRadius, idleTime, warningTime, eruptTime, idleTime, ventMaterial, eruptCue);
            vent.SetBurn(burnPerSecond);
            Object.Destroy(go, lifetime);
            PlayCue(ctx, at, ventRadius);
        }
    }
}
