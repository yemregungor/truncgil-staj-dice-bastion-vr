using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Enemies;
using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Chain Lightning: zara en yakın düşmana çarpar, oradan en yakın vurulmamış düşmana sıçrar
    /// (GDD 4: 3 × 15, uçanlara da vurur). Menzilde yeni hedef yoksa son hedefe yeniden vurur:
    /// tek güçlü düşmana 3 × 15 (GDD: "tekil güçlü düşmana verimli").
    /// Menziller GDD'de yok, 07'de seçildi. Hasar türü alan: Tank'ın ön kalkanı sadece ok/taret keser (GDD 5.1).
    /// 13: zarda cue (kıvılcım + ses), her vuruşta zikzak çizgi + hitCue (kıvılcım).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Chain Lightning", fileName = "Face_ChainLightning")]
    public class ChainLightningFace : FaceConfig
    {
        private const float DieFxHeight = 0.5f;
        private const float SkyFxHeight = 2.5f;

        [Header("Chain Lightning")]
        [Tooltip("Toplam vuruş sayısı (GDD: 3).")]
        [Min(1)] public int strikes = 3;
        [Tooltip("İlk hedefin zara en fazla uzaklığı (m). Düşmanın yarıçapı eklenir.")]
        public float firstRange = 4f;
        [Tooltip("Bir hedeften sonrakine en fazla sıçrama (m). Düşmanın yarıçapı eklenir.")]
        public float jumpRange = 3f;
        public bool hitsFlying = true;
        [Tooltip("Menzilde yeni hedef yoksa son hedefe yeniden vurur.")]
        public bool restrikeLast = true;
        [Tooltip("Alan: Tank'ın ön kalkanı kesmez. Mermi: önden %50 keser.")]
        public DamageType damageType = DamageType.Area;
        [Tooltip("13: her vuruşta hedefte oynayan tarif (kıvılcım).")]
        public FxCue hitCue;

        // tek iş parçacığı, iç içe çağrı yok: paylaşılan geçici liste güvenli (asset'e durum yazılmaz)
        private static readonly List<Enemy> Hit = new List<Enemy>(8);

        public override void Resolve(in FaceContext ctx)
        {
            var enemies = ctx.Enemies;
            if (enemies == null) return;
            float dmg = basePower * ctx.PowerMultiplier;
            Vector3 from = ctx.Position;
            Vector3 fromFx = from + Vector3.up * DieFxHeight;
            float range = firstRange;
            Enemy last = null;
            Hit.Clear();
            ctx.Play(cue, ctx.Position, 0.6f, color);

            for (int s = 0; s < strikes; s++)
            {
                Enemy target = Nearest(enemies, from, range, hitsFlying, Hit);
                bool restrike = false;
                if (target == null)
                {
                    if (!restrikeLast || last == null || !last.IsAlive) break;
                    target = last;
                    restrike = true;
                }

                Vector3 p = target.Position;
                p.y = 0f;
                Vector3 pFx = p + Vector3.up * (target.Config.hoverHeight + target.Config.height * 0.5f);
                // yeniden vuruş: gökten inen çizgi
                ctx.Bolt(restrike ? pFx + Vector3.up * SkyFxHeight : fromFx, pFx, color);
                // 75 (DS #3): sekmeler de yukarıdan: her hedefe gökten ince bir çakma
                if (!restrike) ctx.Bolt(pFx + Vector3.up * 9f, pFx, Color.Lerp(color, Color.white, 0.35f));
                ctx.Play(hitCue, pFx, 0.5f, color);

                if (!restrike) Hit.Add(target);
                bool killed = enemies.Damage(target, dmg, damageType, from);
                last = killed ? null : target;
                from = p;
                fromFx = pFx;
                range = jumpRange;
            }
            Hit.Clear();
        }

        /// <summary>Menzildeki en yakın canlı düşman (gövde kenarına göre); dışlananlar hariç.</summary>
        private static Enemy Nearest(EnemyManager enemies, Vector3 from, float range, bool includeFlying, List<Enemy> exclude)
        {
            Enemy best = null;
            float bestGap = float.MaxValue;
            var list = enemies.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (!e.IsAlive || exclude.Contains(e)) continue;
                if (!includeFlying && e.Config.isFlying) continue;
                Vector3 d = e.Position - from;
                d.y = 0f;
                float gap = d.magnitude - e.Config.radius;
                if (gap > range || gap >= bestGap) continue;
                best = e;
                bestGap = gap;
            }
            return best;
        }

        public override string Describe(int level) =>
            Text("Hits {0} times, {1} each\nJumps to nearest, hits flyers", strikes, Num(PowerAt(level)));
    }
}
