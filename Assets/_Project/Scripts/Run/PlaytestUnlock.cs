#if DS_PLAYTEST_UNLOCK   // 37: yalnız test build'inde (tanımı build süresince eklenir); normal build'de bu kod hiç yok
using DiceSiege.Core;
using DiceSiege.Data;

namespace DiceSiege.Run
{
    /// <summary>
    /// Telefonda test için (03.10.2026, geliştirici: "build alalım bu haliyle ama tüm seviyeler açık olsun telefonda oynamak
    /// istiyorum"; seçenek "Kayda işle"): kayıttaki bütün seviyeleri geçilmiş yazar (en iyi yıldız en az 1, zafer en az 1; var
    /// olan yıldızlar düşmez). Yüz / eşya / Supply Drop / gezegen açılımları kayıttan türediği için (Progression) hepsi açılır.
    /// Yalnız <c>DS_PLAYTEST_UNLOCK</c> tanımlı build'de ve editör dışında çağrılır (RunController.ReloadProgress); tanım build
    /// süresince proje ayarına eklenip build'den sonra kaldırılır. Yayından önce silinecek (Roadmap, Faz 4 temizliği).
    /// </summary>
    public static class PlaytestUnlock
    {
        /// <summary>Değişen seviye kaydı sayısı (0: zaten hepsi geçilmiş).</summary>
        public static int Apply(CampaignConfig c, ProgressData d)
        {
            if (c == null || c.planets == null || d == null) return 0;
            int changed = 0;
            foreach (var pl in c.planets)
            {
                if (pl == null || pl.levels == null) continue;
                foreach (var level in pl.levels)
                {
                    if (level == null || string.IsNullOrEmpty(level.id)) continue;
                    var rec = d.GetLevel(level.id);
                    if (rec.bestStars >= 1 && rec.wins >= 1) continue;
                    if (rec.bestStars < 1) rec.bestStars = 1;
                    if (rec.wins < 1) rec.wins = 1;
                    changed++;
                }
            }
            return changed;
        }
    }
}
#endif
