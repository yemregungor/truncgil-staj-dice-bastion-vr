using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Economy
{
    /// <summary>
    /// 28 (Design Session #28, K1–K5): Market'in kuralları, saf fonksiyonlar (MetaSystem, bot profilleri ve ekonomi simülatörü
    /// aynı kuralı kullanır).
    /// <para><b>Katman</b> (K3): 1 + boss'u geçilmiş gezegen sayısı (kampanya sırasıyla); en çok düğümlerin en yüksek seviyesi
    /// (MVP'de 5). Her katman her yükseltmeye +1 seviye açar (<see cref="MetaNodeConfig.CapAt"/>).</para>
    /// <para><b>Zar başına</b> (K1, K2): DICE düğümlerinin seviyesi her zarda ayrı ("id@zar").</para>
    /// <para>57 (geliştirici, 18.10.2026): <b>boss'tan gelen zar sıfırdan gelir</b>, öbür zarlar gibi adım adım yükseltilir
    /// (<see cref="DieFloor"/> 0). Eski kural (28 K4: zar önceki katmanın tavanında gelirdi, <see cref="LegacyDieFloor"/>) yalnız
    /// eski kayıtların taşınmasında kullanılır: o seviyeler kayda bir kez yazılır (MetaSystem.MigrateDieFloors), kimse güç kaybetmez.</para>
    /// </summary>
    public static class MarketRules
    {
        /// <summary>Açık katman (1'den).</summary>
        public static int Tier(CampaignConfig c, ProgressData d, int maxTier)
        {
            int t = 1;
            if (c != null && c.planets != null && d != null)
                foreach (var pl in c.planets)
                {
                    if (pl == null || pl.LevelCount == 0) continue;
                    if (!Progression.IsCleared(d, pl.BossLevel)) break;   // kampanya sırayla açılır
                    t++;
                }
            return Mathf.Clamp(t, 1, Mathf.Max(1, maxTier));
        }

        /// <summary>Bir sonraki katmanı açacak gezegen (boss'u geçilmemiş ilk gezegen); yoksa null.</summary>
        public static PlanetConfig NextTierPlanet(CampaignConfig c, ProgressData d)
        {
            if (c == null || c.planets == null || d == null) return null;
            foreach (var pl in c.planets)
                if (pl != null && pl.LevelCount > 0 && !Progression.IsCleared(d, pl.BossLevel)) return pl;
            return null;
        }

        /// <summary>Zarın taban seviyesi. 57'den beri her zar için 0 (yeni zar sıfırdan); imza çağıranlar için kaldı.</summary>
        public static int DieFloor(CampaignConfig c, ProgressData d, int die, int baseDice, int maxTier) => 0;

        /// <summary>57: eski taban kuralı (28 K4): taban zarlar 0; boss'tan gelen zar, onu veren gezegenin sırası + 1.
        /// Yalnız eski kayıtların taşınması için (MetaSystem.MigrateDieFloors).</summary>
        public static int LegacyDieFloor(CampaignConfig c, ProgressData d, int die, int baseDice, int maxTier)
        {
            if (die < baseDice || c == null || c.planets == null || d == null) return 0;
            int k = die - baseDice;   // kaçıncı ödül zarı
            int given = 0;
            for (int p = 0; p < c.planets.Length; p++)
            {
                var pl = c.planets[p];
                if (pl == null || pl.bossDiceReward <= 0 || pl.LevelCount == 0 || !Progression.IsCleared(d, pl.BossLevel)) continue;
                given += pl.bossDiceReward;
                if (k < given) return Mathf.Clamp(p + 1, 0, Mathf.Max(0, maxTier - 1));
            }
            return 0;
        }

        /// <summary>Düğümün seviyesi (DICE: o zarda; taban dahil).</summary>
        public static int Level(MetaNodeConfig n, ProgressData d, int die, int floor)
        {
            if (n == null || d == null) return 0;
            int saved = d.MetaLevelOf(n.Key(die));
            int lvl = n.perDie ? Mathf.Max(saved, Mathf.Min(floor, n.MaxLevel)) : saved;
            return Mathf.Clamp(lvl, 0, n.MaxLevel);
        }

        /// <summary>Alınabilecek seviyelerin hepsi (açık katmanlarda; zarlar ve CORE): toplam fiyat ve sayı (simülatör, rapor).</summary>
        public static void OpenStock(IReadOnlyList<MetaNodeConfig> nodes, ProgressData d, int tier, int dice, int[] floors,
            out int remainingCount, out int remainingCost, out int totalCount)
        {
            remainingCount = remainingCost = totalCount = 0;
            if (nodes == null) return;
            foreach (var n in nodes)
            {
                if (n == null) continue;
                int cap = n.CapAt(tier);
                int dieCount = n.perDie ? dice : 1;
                for (int z = 0; z < dieCount; z++)
                {
                    int floor = n.perDie && floors != null && z < floors.Length ? floors[z] : 0;
                    int lvl = Level(n, d, z, floor);
                    totalCount += Mathf.Max(0, cap - Mathf.Min(floor, cap));
                    for (int l = lvl + 1; l <= cap; l++)
                    {
                        remainingCount++;
                        remainingCost += Mathf.Max(0, n.PriceFor(l));
                    }
                }
            }
        }
    }
}
