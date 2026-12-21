using UnityEngine;

namespace DiceSiege.Data.Bosses
{
    /// <summary>
    /// 26 (Prism Titan, Crystal Rock): kristal kabuk (BTD6'nın Dreadbloon'u gibi). Boss kabuğuyla doğar (BossConfig.startAction)
    /// ve her eşikte yeniler (thresholdActions). Kabuk yalnız zarın çarpmasıyla aşınır (Enemy.ShieldImpactOnly: yüz
    /// etkileri, taret, baca kabuklu boss'a hiç işlemez); kabuk dururken boss'un canı inmez, eşiğe varılamaz. Kabukluyken
    /// yavaş (speedWhileShelled); kırılınca eski hızına döner (BossSystem). Görünüş: EnemyShieldView'un kristal kabuğu (kalkan
    /// azaldıkça soluklaşır, kırılınca kırılma efekti), Crystal Rock'ın Prism Warden kalkanlarıyla aynı dil.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Boss Actions/Shell", fileName = "BossAction_Shell")]
    public class ShellAction : BossAction
    {
        [Header("Shell")]
        [Tooltip("Kabuğun canı (yalnız zarın çarpması; zar çarpması tabanı 10).")]
        [Min(1f)] public float shellHp = 100f;
        [Tooltip("Kabukluyken yürüme hızı çarpanı.")]
        [Range(0.1f, 1f)] public float speedWhileShelled = 0.6f;

        public override void Execute(in BossContext ctx, Vector3 at)
        {
            var e = ctx.Boss;
            if (e == null || !e.IsAlive) return;
            e.Shield = e.ShieldMax = shellHp;
            e.ShieldImpactOnly = true;
            e.SpeedScale = speedWhileShelled;
            PlayCue(ctx, e.Position, e.Config.radius * 1.4f);
        }
    }
}
