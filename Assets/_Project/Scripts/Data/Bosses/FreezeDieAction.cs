using UnityEngine;

namespace DiceSiege.Data.Bosses
{
    /// <summary>
    /// 26 (Glacier Maw, dondurucu nefes): eldeki bir zarı birkaç saniye dondurur (DieThrower.FreezeDie: seçilemez, atılamaz;
    /// buz kabuğu BossSystem'de). İşaret hedef zarın altında dolar: zar işaret dolmadan atılırsa nefes boşa gider (karşılık).
    /// Hedef: eldeki, donmamış zarlardan rastgele biri. Hedef zar işaret dolmadan atıldıysa elde kalan başka bir zar donar; elde
    /// hiç zar yoksa nefes ele ilk dönen zarı (pendingWindow içinde) dondurur: bot (ve hızlı oyuncu) zarı hep havada tuttuğu için
    /// ilk sürümde nefes hiç tutmuyordu (L16 botu: 3 eşikte 0 donma). Varlıkta followBoss kapalı (işaret zarda kalır).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Boss Actions/Freeze Die", fileName = "BossAction_FreezeDie")]
    public class FreezeDieAction : BossAction
    {
        [Header("Freeze Die")]
        [Tooltip("Donma süresi (sn).")]
        [Min(0.5f)] public float freezeTime = 4f;
        [Tooltip("İşaretin yerinde kalan zar (m) bu kadar yakınsa donar.")]
        [Min(0.1f)] public float reach = 1.2f;
        [Tooltip("Elde zar yoksa ele ilk dönen zarın donacağı süre penceresi (sn).")]
        [Min(0f)] public float pendingWindow = 3f;

        public override Vector3 TargetOf(in BossContext ctx)
        {
            var t = ctx.Thrower;
            if (t == null) return ctx.Boss.Position;
            int n = 0, pick = -1;
            for (int i = 0; i < t.Count; i++)
            {
                if (t.Dice[i].State != DiceSiege.Dice.DieState.Held || t.IsFrozen(i)) continue;
                n++;
                if (Random.Range(0, n) == 0) pick = i;   // eşit olasılıkla biri
            }
            if (pick < 0) return ctx.Boss.Position;
            Vector3 p = t.Dice[pick].Body.position;
            p.y = 0f;
            return p;
        }

        public override void Execute(in BossContext ctx, Vector3 at)
        {
            var t = ctx.Thrower;
            if (t == null) return;
            int best = -1;
            float bd = reach * reach;
            for (int i = 0; i < t.Count; i++)
            {
                if (t.Dice[i].State != DiceSiege.Dice.DieState.Held || t.IsFrozen(i)) continue;
                Vector3 d = t.Dice[i].Body.position - at;
                d.y = 0f;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = i; }
            }
            if (best >= 0 && t.FreezeDie(best, freezeTime)) { PlayCue(ctx, t.Dice[best].Body.position, 0.8f); return; }
            if (t.FreezeAnyOrNext(freezeTime, pendingWindow)) PlayCue(ctx, at, 0.8f);
        }
    }
}
