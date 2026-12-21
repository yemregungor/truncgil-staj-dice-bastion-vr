using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Data.Items;

namespace DiceSiege.Run
{
    /// <summary>
    /// Açılma kuralları (24, Design Session #24). Hepsi kayıttan (ProgressData) ve kampanyadan (CampaignConfig) türetilir;
    /// "açık" bilgisi ayrıca saklanmaz.
    /// <list type="bullet">
    /// <item>Normal: Level 1 baştan açık; Level n, Level n−1 geçilince (yıldız kapısı yok, 12). Gezegenin ilk seviyesi, önceki
    /// gezegenin boss'u geçilince.</item>
    /// <item>Yüz / eşya / Supply Drop (Karar 8): bir seviyenin açtığı şey o seviye geçilince; hiçbir seviyenin açmadığı şey baştan açık.</item>
    /// <item>Yıldız sandıkları: gezegendeki yıldız toplamı eşiğe ulaşınca alınabilir.</item>
    /// </list>
    /// </summary>
    public static class Progression
    {
        // ------------------------------------------------------------------ seviye kaydı

        public static LevelProgress Record(ProgressData d, LevelConfig level) =>
            d != null && level != null ? d.FindLevel(level.id) : null;

        /// <summary>Normal versiyonda geçildi mi.</summary>
        public static bool IsCleared(ProgressData d, LevelConfig level)
        {
            var r = Record(d, level);
            return r != null && r.bestStars > 0;
        }

        public static int Stars(ProgressData d, LevelConfig level)
        {
            var r = Record(d, level);
            return r != null ? r.bestStars : 0;
        }

        // ------------------------------------------------------------------ açılma

        /// <summary>Gezegenin ilk seviyesi açık mı (önceki seviyeli gezegenin boss'u geçildi mi).</summary>
        public static bool IsPlanetUnlocked(CampaignConfig c, ProgressData d, int planet)
        {
            var pl = c != null ? c.Planet(planet) : null;
            if (pl == null || pl.LevelCount == 0) return false;
            for (int p = planet - 1; p >= 0; p--)
            {
                var prev = c.Planet(p);
                if (prev == null || prev.LevelCount == 0) continue;
                return IsCleared(d, prev.BossLevel);
            }
            return true;
        }

        /// <summary>Seviye kampanyada oynanabilir mi (75 / 2.1: Hazard basamakları kalktı).</summary>
        public static bool IsUnlocked(CampaignConfig c, ProgressData d, LevelRef r)
        {
            var pl = c != null ? c.Planet(r.planet) : null;
            var level = pl != null ? pl.Level(r.level) : null;
            if (level == null) return false;
            if (!IsPlanetUnlocked(c, d, r.planet)) return false;
            return r.level == 0 || IsCleared(d, pl.Level(r.level - 1));
        }

        /// <summary>
        /// Oynanacak sıradaki seviye (normal): kampanya sırasıyla açık ve henüz geçilmemiş ilk seviye. Hepsi geçildiyse açık son seviye.
        /// </summary>
        public static LevelRef NextLevel(CampaignConfig c, ProgressData d)
        {
            if (c == null) return LevelRef.None;
            var last = LevelRef.None;
            for (int p = 0; p < c.PlanetCount; p++)
            {
                var pl = c.Planet(p);
                if (pl == null) continue;
                for (int i = 0; i < pl.LevelCount; i++)
                {
                    var r = new LevelRef(p, i);
                    if (!IsUnlocked(c, d, r)) continue;
                    last = r;
                    if (!IsCleared(d, pl.Level(i))) return r;
                }
            }
            return last;
        }

        /// <summary>
        /// Gezegende oynanacak sıradaki seviye: açık ve henüz geçilmemiş ilk seviye; hepsi geçildiyse açık son seviye; hiçbiri
        /// açık değilse None.
        /// </summary>
        public static LevelRef NextInPlanet(CampaignConfig c, ProgressData d, int planet)
        {
            var pl = c != null ? c.Planet(planet) : null;
            if (pl == null) return LevelRef.None;
            var last = LevelRef.None;
            for (int i = 0; i < pl.LevelCount; i++)
            {
                var r = new LevelRef(planet, i);
                if (!IsUnlocked(c, d, r)) continue;
                last = r;
                if (!IsCleared(d, pl.Level(i))) return r;
            }
            return last;
        }

        // ------------------------------------------------------------------ boss ödülü zarlar (27)

        /// <summary>
        /// 27: boss'u normal versiyonda geçilmiş gezegenlerin zar ödülü toplamı (PlanetConfig.bossDiceReward). Elde taban
        /// zarların (A, B) üstüne bu kadar zar olur; Market'te zar düğümü yok.
        /// </summary>
        public static int BonusDice(CampaignConfig c, ProgressData d)
        {
            if (c == null || c.planets == null || d == null) return 0;
            int n = 0;
            foreach (var pl in c.planets)
                if (pl != null && pl.bossDiceReward > 0 && pl.LevelCount > 0 && IsCleared(d, pl.BossLevel)) n += pl.bossDiceReward;
            return n;
        }

        // ------------------------------------------------------------------ içerik açılımı (Karar 8)

        /// <summary>Yüz draft havuzunda mı: hiçbir seviye açmıyorsa baştan açık; açan bir seviye geçildiyse açık.</summary>
        public static bool IsFaceUnlocked(CampaignConfig c, ProgressData d, FaceConfig face)
        {
            if (face == null) return false;
            bool gated = false;
            foreach (var level in AllLevels(c))
            {
                if (!Contains(level.unlockFaces, face)) continue;
                gated = true;
                if (IsCleared(d, level)) return true;
            }
            return !gated;
        }

        /// <summary>28 (K8): yüzü açan ilk seviye (Hangar'da "LEVEL n"); hiçbir seviye açmıyorsa None.</summary>
        public static LevelRef UnlockLevelOf(CampaignConfig c, FaceConfig face)
        {
            if (c == null || c.planets == null || face == null) return LevelRef.None;
            for (int p = 0; p < c.planets.Length; p++)
            {
                var pl = c.planets[p];
                if (pl == null || pl.levels == null) continue;
                for (int i = 0; i < pl.levels.Length; i++)
                    if (pl.levels[i] != null && Contains(pl.levels[i].unlockFaces, face)) return new LevelRef(p, i);
            }
            return LevelRef.None;
        }

        /// <summary>Eşya draft havuzunda mı (yüzle aynı kural).</summary>
        public static bool IsItemUnlocked(CampaignConfig c, ProgressData d, DieItemConfig item)
        {
            if (item == null) return false;
            bool gated = false;
            foreach (var level in AllLevels(c))
            {
                if (!Contains(level.unlockItems, item)) continue;
                gated = true;
                if (IsCleared(d, level)) return true;
            }
            return !gated;
        }

        /// <summary>Supply Drop açık mı: açan seviye yoksa baştan, varsa o seviye geçilince.</summary>
        public static bool IsShopUnlocked(CampaignConfig c, ProgressData d)
        {
            bool gated = false;
            foreach (var level in AllLevels(c))
            {
                if (!level.unlocksShop) continue;
                gated = true;
                if (IsCleared(d, level)) return true;
            }
            return !gated;
        }

        /// <summary>
        /// Seviyenin ilk draft'ında garanti gelecek yüzler (Karar 8): kampanyada bir önceki seviyenin açtıkları. Seviye daha önce
        /// geçildiyse (tekrar oynanıyorsa) yok.
        /// </summary>
        public static FaceConfig[] IntroFaces(CampaignConfig c, ProgressData d, LevelRef r)
        {
            if (c == null || IsCleared(d, c.Level(r))) return System.Array.Empty<FaceConfig>();
            var prev = c.Level(c.FromNumber(c.Number(r) - 1));
            return prev != null && prev.unlockFaces != null ? prev.unlockFaces : System.Array.Empty<FaceConfig>();
        }

        // ------------------------------------------------------------------ yıldız sandıkları

        /// <summary>Gezegendeki yıldız toplamı (normal versiyon, seviye başına en iyi).</summary>
        public static int PlanetStars(CampaignConfig c, ProgressData d, int planet)
        {
            var pl = c != null ? c.Planet(planet) : null;
            if (pl == null) return 0;
            int n = 0;
            for (int i = 0; i < pl.LevelCount; i++) n += Stars(d, pl.Level(i));
            return n;
        }

        /// <summary>Yıldız toplamının ulaştığı sandık sayısı.</summary>
        public static int ChestsReached(CampaignConfig c, ProgressData d, int planet)
        {
            if (c == null || c.starChests == null) return 0;
            int stars = PlanetStars(c, d, planet), n = 0;
            foreach (var chest in c.starChests) if (chest != null && stars >= chest.stars) n++;
            return n;
        }

        /// <summary>28: gezegenin index. sandığının kristali (gezegenin kristal çarpanıyla).</summary>
        public static int ChestCrystals(CampaignConfig c, int planet, int index)
        {
            var pl = c != null ? c.Planet(planet) : null;
            if (pl == null || c.starChests == null || index < 0 || index >= c.starChests.Length || c.starChests[index] == null) return 0;
            return UnityEngine.Mathf.RoundToInt(UnityEngine.Mathf.Max(0, c.starChests[index].crystals) * pl.CrystalScale);
        }

        /// <summary>28 (K7): gezegenin index. sandığının Flux'u (çarpansız).</summary>
        public static int ChestFlux(CampaignConfig c, int index)
        {
            if (c == null || c.starChests == null || index < 0 || index >= c.starChests.Length || c.starChests[index] == null) return 0;
            return System.Math.Max(0, c.starChests[index].flux);
        }

        /// <summary>Ulaşılıp henüz alınmamış sandık sayısı.</summary>
        public static int ChestsClaimable(CampaignConfig c, ProgressData d, int planet)
        {
            var pl = c != null ? c.Planet(planet) : null;
            if (pl == null || d == null) return 0;
            var rec = d.FindPlanet(pl.id);
            int claimed = rec != null ? rec.chestsClaimed : 0;
            return System.Math.Max(0, ChestsReached(c, d, planet) - claimed);
        }

        // ------------------------------------------------------------------ yardımcılar

        private static System.Collections.Generic.IEnumerable<LevelConfig> AllLevels(CampaignConfig c)
        {
            if (c == null || c.planets == null) yield break;
            foreach (var pl in c.planets)
            {
                if (pl == null || pl.levels == null) continue;
                foreach (var level in pl.levels) if (level != null) yield return level;
            }
        }

        private static bool Contains<T>(T[] list, T item) where T : class
        {
            if (list == null) return false;
            foreach (var x in list) if (x == item) return true;
            return false;
        }
    }
}
