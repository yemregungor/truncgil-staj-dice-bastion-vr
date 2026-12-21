using DiceSiege.Dice;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Data.Bosses
{
    /// <summary>
    /// 26 (The Gambler, GDD 5.1 "Kumarbaz"): eşikte eldeki bir zarı çalar (DieThrower.StealDie): zar boss'un şapkasının
    /// üstünde döner, oyuncu onu atamaz. Karşılık: boss'a bir zar çarparsa (DamageType.Impact) zar geri kazanılır, hemen ele
    /// döner. Kazanılmazsa holdTime sonunda boss zarı barikata atar (yay çizerek uçar): Core castleDamage kadar hasar alır
    /// (kalkan önce emer), zar ele döner. Çalma, tutma, atma BossSystem'de.
    /// İşaret hedef zarın altında dolar (FreezeDie gibi): zar işaret dolmadan atılırsa elde kalan başka bir zar çalınır; elde
    /// zar yoksa ele ilk dönen zar (pendingWindow içinde). Varlıkta followBoss kapalı.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Boss Actions/Steal Die", fileName = "BossAction_StealDie")]
    public class StealDieAction : BossAction
    {
        [Header("Steal Die")]
        [Tooltip("Çalınan zarın boss'ta kaldığı süre (sn); bitince boss onu barikata atar.")]
        [Min(0.5f)] public float holdTime = 6f;
        [Tooltip("Boss zarı barikata atınca: Core'un azami canının oranı (kalkan önce emer).")]
        [Range(0f, 1f)] public float castleDamage = 0.1f;
        [Tooltip("Atışın süresi (sn).")]
        [Min(0.1f)] public float throwTime = 0.7f;
        [Tooltip("Atışın yay yüksekliği (m).")]
        [Min(0f)] public float throwArc = 2.5f;
        [Tooltip("İşaretin yerinde kalan zar (m) bu kadar yakınsa o çalınır.")]
        [Min(0.1f)] public float reach = 1.2f;
        [Tooltip("Elde zar yoksa ele ilk dönen zarın çalınacağı süre penceresi (sn).")]
        [Min(0f)] public float pendingWindow = 3f;
        [Tooltip("Zar geri kazanılınca, zarın yerinde.")]
        public FxCue winBackCue;
        [Tooltip("Boss'un attığı zar barikata çarpınca.")]
        public FxCue throwHitCue;
        [Tooltip("Tutma halkasının rengi.")]
        public Color holdColor = new Color(1f, 0.82f, 0.25f, 1f);

        public override Vector3 TargetOf(in BossContext ctx)
        {
            var t = ctx.Thrower;
            if (t == null) return ctx.Boss.Position;
            int n = 0, pick = -1;
            for (int i = 0; i < t.Count; i++)
            {
                if (!Stealable(t, i)) continue;
                n++;
                if (Random.Range(0, n) == 0) pick = i;   // eşit olasılıkla biri
            }
            if (pick < 0) return ctx.Boss.Position;
            Vector3 p = t.Dice[pick].Body.position;
            p.y = 0f;
            return p;
        }

        /// <summary>Elde, donmamış, çalınmamış zar.</summary>
        public static bool Stealable(DieThrower t, int i) =>
            t.Dice[i].State == DieState.Held && !t.IsFrozen(i) && !t.IsStolen(i);

        public override void Execute(in BossContext ctx, Vector3 at)
        {
            var t = ctx.Thrower;
            if (t == null) return;
            int best = -1;
            float bd = reach * reach;
            for (int i = 0; i < t.Count; i++)
            {
                if (!Stealable(t, i)) continue;
                Vector3 d = t.Dice[i].Body.position - at;
                d.y = 0f;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = i; }
            }
            if (best < 0)
                for (int i = 0; i < t.Count; i++)
                    if (Stealable(t, i)) { best = i; break; }
            if (best >= 0 && t.StealDie(best, holdTime)) PlayCue(ctx, at, 0.8f);
            // elde zar yoksa BossSystem pendingWindow boyunca ele dönen ilk zarı çalar
        }
    }
}
