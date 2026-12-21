using DiceSiege.Combat;
using DiceSiege.Dice;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Bosses
{
    /// <summary>26: boss hareketinin çalıştığı an (BossSystem kurar).</summary>
    public struct BossContext
    {
        public Enemy Boss;
        public EnemyManager Enemies;
        public Castle Castle;
        public FxSystem Fx;
        public DieThrower Thrower;
        /// <summary>Eşik hareketiyse eşiğin sırası (0..), sürekli hareketse -1.</summary>
        public int Phase;
    }

    /// <summary>
    /// 26 (K3, K4): boss'un imza hareketi (veri). BossSystem önce hareketin yerinde (TargetOf) yerde dolan bir işaret
    /// gösterir (windup, telegraphRadius, color), dolunca Execute çağrılır. Yeni boss = yeni hareket(ler) + BossConfig.
    /// </summary>
    public abstract class BossAction : ScriptableObject
    {
        [Header("İşaret (telegraph)")]
        [Tooltip("İşaretin dolma süresi (sn); dolunca hareket olur.")]
        [Min(0f)] public float windup = 1f;
        [Tooltip("İşaretin yarıçapı (m).")]
        [Min(0.1f)] public float telegraphRadius = 2.5f;
        public Color color = new Color(1f, 0.45f, 0.2f, 1f);
        [Tooltip("Hareket olunca, yerinde (boş: yok).")]
        public FxCue cue;
        [Tooltip("İşaret boss'la birlikte gider, yeri her karede TargetOf'tan (çağırma gibi). Kapalı: hareketin başladığı yerde kalır.")]
        public bool followBoss = true;

        /// <summary>Hareketin yeri (işaret orada). Varsayılan: boss'un yeri.</summary>
        public virtual Vector3 TargetOf(in BossContext ctx) => ctx.Boss.Position;

        public abstract void Execute(in BossContext ctx, Vector3 at);

        protected void PlayCue(in BossContext ctx, Vector3 at, float radius)
        {
            if (ctx.Fx != null && cue != null) ctx.Fx.Play(cue, at, radius, color);
        }
    }
}
