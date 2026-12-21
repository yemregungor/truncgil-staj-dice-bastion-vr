#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Economy;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>Botun oynadığı oyuncunun gücü (27, K1).</summary>
    public enum BotProfileKind
    {
        /// <summary>Boş kayıt: hiçbir seviye geçilmemiş, meta yok, 2 zar (yalnız Level 1 açık).</summary>
        Fresh,
        /// <summary>Beklenen oyuncu: o seviyeye kadar kazandığı kristalin hepsini harcamış.</summary>
        Expected,
        /// <summary>Taban oyuncu: beklenenin yarısı kadar harcamış (zarlar boss ödülü olduğu için zar eksik değil).</summary>
        Floor,
        /// <summary>Elle verilen meta (CustomMeta) ve kristal (CustomCrystals): ör. geliştiricinin kaydı (kalibrasyon).</summary>
        Custom
    }

    /// <summary>
    /// Yalnız editör (27, Adım 1): toplu bot ölçümü için hazır oyuncu kaydı. Seviye N'den önceki seviyelerin hepsi geçilmiş
    /// (2★; yüzler, eşyalar, Supply Drop Progression'la açılır), o noktaya kadar kazanılması beklenen kristal gerçek formülle
    /// (CrystalRewards: her seviyede 1 zafer 2★ + ilk geçiş kristali + dalgaların yarısında biten 1 kayıp; gezegenin yıldız
    /// sandıkları). Düzeltme turu (27): 3. / 4. zar boss ödülü (Progression.BonusDice; L16 ve L32), Market'te zar yok: kristalin
    /// hepsi en ucuz düğümden başlayarak harcanır. Taban oyuncu yarısını harcar. Kayıt test dosyasına yazılır (BotBatchRunner),
    /// gerçek ilerlemeye dokunulmaz.
    /// </summary>
    public static class BotProfiles
    {
        /// <summary>Custom profilin meta seviyeleri: "meta_quick_return=1,meta_castle_hp=1".</summary>
        public static string CustomMeta = "";
        /// <summary>Custom profilin harcanmamış kristali.</summary>
        public static int CustomCrystals;

        /// <summary>Elin taban zar sayısı (A, B; DieThrower.BaseCount).</summary>
        public const int BaseDice = 2;

        /// <summary>Seviye N (1'den) için kayıt kurar. summary: kısa açıklama (zar, kristal, düğümler).</summary>
        public static ProgressData Build(CampaignConfig c, EconomyConfig eco, IReadOnlyList<MetaNodeConfig> nodes, int levelNumber,
            BotProfileKind kind, out string summary, out int dice)
        {
            var d = new ProgressData();
            int tier = 1;
            d.totals.runs = 1;   // ilk açılış sayılmasın
            var inv = CultureInfo.InvariantCulture;
            var target = c != null ? c.FromNumber(levelNumber) : LevelRef.None;
            dice = BaseDice;
            if (kind == BotProfileKind.Fresh || c == null || !target.IsValid)
            {
                summary = "fresh, 2 dice";
                return d;
            }

            // 1) seviye N'den öncekiler geçilmiş; kazanılması beklenen kristal
            int earned = 0;
            for (int n = 1; n < levelNumber; n++)
            {
                var r = c.FromNumber(n);
                var lv = c.Level(r);
                if (lv == null) continue;
                var p = d.GetLevel(lv.id);
                p.bestStars = 2;
                p.wins = 1;
                p.plays = 2;
                p.bestWave = lv.WaveCount;
                int waves = Mathf.Max(1, lv.WaveCount);
                float ps = c.Planet(r.planet) != null ? c.Planet(r.planet).CrystalScale : 1f;   // 28: gezegen çarpanı
                float ww = lv.CrystalWaveWeight;   // 75 (1b)
                earned += CrystalRewards.Compute(eco, true, waves, 2, 1f, lv.firstClearCrystals, ps, ww).Total;
                earned += CrystalRewards.Compute(eco, false, waves / 2, 0, 1f, 0, ps, ww).Total;
            }
            // yıldız sandıkları (gezegen başına 2★ × geçilen seviye)
            for (int pIdx = 0; pIdx < c.PlanetCount; pIdx++)
            {
                var pl = c.Planet(pIdx);
                if (pl == null || c.starChests == null) continue;
                int stars = 0;
                for (int i = 0; i < pl.LevelCount; i++) if (Progression.IsCleared(d, pl.Level(i))) stars += 2;
                int claimed = 0;
                for (int k = 0; k < c.starChests.Length; k++)
                {
                    var chest = c.starChests[k];
                    if (chest == null || stars < chest.stars) break;
                    earned += Progression.ChestCrystals(c, pIdx, k);   // 28: gezegen çarpanı
                    claimed++;
                }
                if (claimed > 0) d.GetPlanet(pl.id).chestsClaimed = claimed;
            }
            d.totals.crystalsEarned = earned;
            dice = BaseDice + Progression.BonusDice(c, d);   // 27: boss ödülü

            var sb = new StringBuilder();
            if (kind == BotProfileKind.Custom)
            {
                // 2a) elle verilen meta ve kristal (kalibrasyon: geliştiricinin kaydı)
                if (!string.IsNullOrEmpty(CustomMeta))
                    foreach (var part in CustomMeta.Split(','))
                    {
                        var kv = part.Split('=');
                        if (kv.Length == 2 && int.TryParse(kv[1].Trim(), NumberStyles.Integer, inv, out int lvl))
                            d.SetMetaLevel(kv[0].Trim(), lvl);
                    }
                d.crystals = Mathf.Max(0, CustomCrystals);
                sb.Append("Custom L").Append(levelNumber).Append(": ").Append(dice).Append(" dice, [").Append(CustomMeta)
                  .Append("], crystals ").Append(d.crystals.ToString(inv));
                summary = sb.ToString();
                return d;
            }

            // 2) harcama: en ucuz seviyeden başlayarak (taban oyuncu yarısı). 28: Market zar başına + katmanlı (MarketRules):
            // açık katmanın tavanına kadar; boss'tan gelen zar önceki katmanın tavanında başlar
            int others = earned;
            if (kind == BotProfileKind.Floor) others /= 2;
            int spentOthers = 0;
            var bought = new List<string>();
            int maxTier = 1;
            if (nodes != null) foreach (var n in nodes) if (n != null) maxTier = Mathf.Max(maxTier, n.MaxLevel + n.unlockTier - 1);
            tier = MarketRules.Tier(c, d, maxTier);
            var floors = new int[dice];
            for (int z = 0; z < dice; z++) floors[z] = MarketRules.DieFloor(c, d, z, BaseDice, maxTier);
            while (true)
            {
                MetaNodeConfig pick = null;
                int pickDie = -1;
                int price = int.MaxValue;
                if (nodes != null)
                    foreach (var n in nodes)
                    {
                        if (n == null || n.effect == MetaEffect.ExtraDie) continue;
                        if (n.requires != null && d.MetaLevelOf(n.requires.id) < 1) continue;
                        int cap = n.CapAt(tier);
                        for (int z = 0; z < (n.perDie ? dice : 1); z++)
                        {
                            int lvl = MarketRules.Level(n, d, z, n.perDie ? floors[z] : 0);
                            if (lvl >= cap) continue;
                            int pr = n.PriceFor(lvl + 1);
                            if (pr < 0 || pr > others - spentOthers) continue;
                            if (pr < price) { pick = n; pickDie = n.perDie ? z : -1; price = pr; }
                        }
                    }
                if (pick == null) break;
                int cur = MarketRules.Level(pick, d, pickDie, pick.perDie ? floors[pickDie] : 0);
                d.SetMetaLevel(pick.Key(pickDie), cur + 1);
                spentOthers += price;
            }
            foreach (var m in d.meta)
                if (m != null && m.level > 0) bought.Add(m.id + (m.level > 1 ? " " + m.level : ""));
            d.crystals = Mathf.Max(0, earned - spentOthers);
            sb.Append(kind).Append(" L").Append(levelNumber).Append(": ").Append(dice).Append(" dice, earned ").Append(earned.ToString(inv))
              .Append(", tier ").Append(tier.ToString(inv)).Append(", spent ").Append(spentOthers.ToString(inv))
              .Append(", left ").Append(d.crystals.ToString(inv)).Append(" [").Append(string.Join(", ", bought)).Append("]");
            summary = sb.ToString();
            return d;
        }
    }
}
#endif
