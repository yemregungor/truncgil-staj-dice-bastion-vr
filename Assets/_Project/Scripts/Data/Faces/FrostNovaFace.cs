using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Frost Nova: alandaki düşmanları dondurur (GDD: 2.5 m, 2 sn, 5 güç).
    /// Donmuş düşman yürümez, duvara vurmaz. 19'dan beri uçanlar da donar (GDD 5.1'de etkilenmiyordu; geliştiricinin
    /// kararı: "zar etkilerimiz de onu vurabilsin etkilesin"); donmuş Courier havada durur, ateş etmez.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Frost Nova", fileName = "Face_FrostNova")]
    public class FrostNovaFace : FaceConfig
    {
        [Header("Frost Nova")]
        public float radius = 2.5f;
        public float freezeDuration = 2f;
        [Tooltip("19: uçanları da dondurur (GDD 5.1'de etkilenmiyordu).")]
        public bool hitsFlying = true;
        [Header("Buz yaması (75, 2.0: Glacier bu yüze katıldı)")]
        [Tooltip("Dondurduktan sonra bırakılan yavaşlatan buz yamasının tarifi (Glacier yüzünün varlığı: yarıçap, yavaşlatma, görünüş). " +
                 "Boş: yama yok.")]
        public GlacierFace slowPatch;
        [Tooltip("Yamanın süresi (sn). Buff'la çarpılır.")]
        [Min(0f)] public float patchDuration = 3f;

        public override void Resolve(in FaceContext ctx)
        {
            var enemies = ctx.Enemies;
            float dmg = basePower * ctx.PowerMultiplier;
            float dur = freezeDuration * ctx.Buff;   // imza değeri: buff donma süresini de ölçekler
            ForEachInRadius(enemies, ctx.Position, radius, hitsFlying, (e, d) =>
            {
                if (!enemies.Damage(e, dmg)) enemies.Freeze(e, dur);
            });
            ctx.Play(cue, ctx.Position, radius, color);
            // 75 (2.0): donma bitince de yavaş kalsınlar (Glacier'ın iyi yanı)
            if (slowPatch != null && patchDuration > 0f && ctx.Effects != null)
                ctx.Effects.Run(new GlacierEffect { Duration = patchDuration * ctx.Buff, EndOnWaveClear = true, Face = slowPatch, Position = ctx.Position, Fx = ctx.Fx });
        }

        public override string Describe(int level) =>
            slowPatch != null && patchDuration > 0f
                ? Text("Freeze {0} s, {1} m, then slow\n{2} damage", Num(freezeDuration), Num(radius), Num(PowerAt(level)))   // 75 (2.0)
                : Text(hitsFlying ? "Freeze {0} s, {1} m\n{2} damage" : "Freeze {0} s, {1} m\n{2} damage, not flyers",
                       Num(freezeDuration), Num(radius), Num(PowerAt(level)));
    }
}
