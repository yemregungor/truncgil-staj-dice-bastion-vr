using DiceSiege.Economy;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Altın Yüz (14, Design Session #12, karar 5; GDD 4: ekonomi yüzü, "açgözlülük kararı: kalabalıkta at!"):
    /// küçük patlama (GDD: 10) + patlamanın içindeki her düşman başına altın. GDD'de "ekrandaki her düşman" idi:
    /// zar nereye düşerse düşsün aynı ödül olurdu; burada ödül nişana bağlı ("kalabalığın içine at", sütun 1: Şansı Bük).
    /// Seviye, buff ve Kutsama hem hasarı hem altını çarpar. Pullar düşmanlardan HUD sayacına uçar (RunWallet → HUD).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Gold", fileName = "Face_Gold")]
    public class GoldFace : FaceConfig
    {
        [Header("Gold")]
        public float radius = 2.5f;
        [Tooltip("Patlamanın içindeki düşman başına altın (seviye × buff × Kutsama çarpar).")]
        public float goldPerEnemy = 3f;
        public bool hitsFlying = true;

        public override void Resolve(in FaceContext ctx)
        {
            ctx.Play(cue, ctx.Position, radius, color);
            var enemies = ctx.Enemies;
            if (enemies == null) return;
            var wallet = ctx.Wallet;
            float dmg = basePower * ctx.PowerMultiplier;
            float gold = goldPerEnemy * ctx.PowerMultiplier;
            // altın önce (ölen düşman da sayılır), sonra hasar
            ForEachInRadius(enemies, ctx.Position, radius, hitsFlying, (e, d) =>
            {
                if (wallet != null)
                {
                    Vector3 p = e.Position;
                    p.y += e.Config.hoverHeight + e.Config.height * 0.5f;
                    wallet.Add(gold, GoldSource.GoldFace, p);
                }
                enemies.Damage(e, dmg);
            });
        }

        public override string Describe(int level) =>
            Text("+{0} scrap per enemy hit\n{1} damage, {2} m", Num(goldPerEnemy * LevelMultiplier(level)), Num(PowerAt(level)), Num(radius));
    }
}
