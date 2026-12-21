using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Bosses
{
    /// <summary>
    /// 26 (Cinder Colossus, "Dice Eater", GDD 5.1): eşikte, vurulduğu yerde (işaretin içinde) masadaki, sonucu açıklanmış
    /// zarı yutar (DieThrower.SwallowDie): zar görünmez, swallowTime boyunca ele dönmez (eldeki halka dönüşü gösterir).
    /// İşaret eşiğin başladığı yerde kalır (varlıkta followBoss kapalı): boss eşikte 3 m geri itildiği için boss'la giden
    /// işaret onu vuran zarları dışarıda bırakıyordu (ilk test: zar 0.73 m'deydi, itmeden sonra ~3.7 m).
    /// Karşılık: yutma sürerken boss'a spitDamage kadar hasar verilirse zarı tükürür, zar hemen ele döner (BossSystem;
    /// boss'un çevresinde dolan halka). Sonucu açıklanmamış (havadaki) zar yutulmaz: atışın etkisi her zaman olur.
    /// En çok maxDice zar (varsayılan 1: elin tamamı yutulursa tükürtecek zar kalmaz).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Boss Actions/Swallow Die", fileName = "BossAction_SwallowDie")]
    public class SwallowDieAction : BossAction
    {
        [Header("Swallow Die")]
        [Tooltip("Yutulan zarın ele dönmediği süre (sn).")]
        [Min(0.5f)] public float swallowTime = 6f;
        [Tooltip("Bir eşikte yutulan en çok zar.")]
        [Min(1)] public int maxDice = 1;
        [Tooltip("Zarı tükürtmek için yutma sürerken boss'a verilecek hasar.")]
        [Min(1f)] public float spitDamage = 120f;
        [Tooltip("Tükürünce, boss'un yerinde.")]
        public FxCue spitCue;

        public override void Execute(in BossContext ctx, Vector3 at)
        {
            var t = ctx.Thrower;
            if (t == null) return;
            float r2 = telegraphRadius * telegraphRadius;
            int eaten = 0;
            for (int k = 0; k < maxDice; k++)
            {
                int best = -1;
                float bd = r2;
                for (int i = 0; i < t.Count; i++)
                {
                    if (!t.CanSwallow(i)) continue;
                    Vector3 d = t.Dice[i].Body.position - at;
                    d.y = 0f;
                    if (d.sqrMagnitude <= bd) { bd = d.sqrMagnitude; best = i; }
                }
                if (best < 0 || !t.SwallowDie(best, swallowTime)) break;
                eaten++;
            }
            if (eaten > 0) PlayCue(ctx, at, 1.2f);
        }
    }
}
