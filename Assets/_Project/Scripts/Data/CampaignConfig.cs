using System;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>Gezegen yıldız sandığı (24): gezegende bu kadar yıldıza ulaşınca bir kez alınır (kilit değil, ödül).</summary>
    [Serializable]
    public class StarChest
    {
        [Min(1)] public int stars = 8;
        [Min(0)] public int crystals = 50;
        [Tooltip("28 (K7): sandıktaki Flux (24★ sandığı; gezegen çarpanı uygulanmaz).")]
        [Min(0)] public int flux;
    }

    /// <summary>Haritada soluk görünen, henüz seviyesi olmayan gezegen (18 K4; "Coming soon").</summary>
    [Serializable]
    public class UpcomingPlanet
    {
        [Tooltip("USS anahtarı (Menu.uss → .planet--<id>).")]
        public string id;
        public string displayName;
    }

    /// <summary>Kampanyada bir seviyenin yeri: gezegen sırası + gezegendeki sırası (ikisi de 0'dan).</summary>
    [Serializable]
    public struct LevelRef : IEquatable<LevelRef>
    {
        public int planet;
        public int level;

        public LevelRef(int planet, int level)
        {
            this.planet = planet;
            this.level = level;
        }

        public static readonly LevelRef None = new LevelRef(-1, -1);
        public bool IsValid => planet >= 0 && level >= 0;
        public bool Equals(LevelRef o) => planet == o.planet && level == o.level;
        public override bool Equals(object obj) => obj is LevelRef o && Equals(o);
        public override int GetHashCode() => planet * 1000 + level;
        public override string ToString() => "P" + planet + "L" + level;
    }

    /// <summary>
    /// Kampanya (24, Design Session #24): gezegenler sırayla, her gezegende seviyeler. Global seviye numarası buradan
    /// ("LEVEL 12" = önceki gezegenlerin seviyeleri + bu gezegendeki sıra + 1). Yıldız sandıkları bütün gezegenler için ortak.
    /// Açılma kuralları `DiceSiege.Run.Progression`'da.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Campaign Config", fileName = "Campaign")]
    public class CampaignConfig : ScriptableObject
    {
        [Tooltip("Gezegenler, sırayla (Karar 1).")]
        public PlanetConfig[] planets;
        [Tooltip("Haritada soluk, \"Coming soon\" (henüz seviyesi yok).")]
        public UpcomingPlanet[] upcoming;
        [Tooltip("Gezegen başına yıldız sandıkları (artan yıldız sırasıyla).")]
        public StarChest[] starChests =
        {
            new StarChest { stars = 8, crystals = 50 },
            new StarChest { stars = 16, crystals = 100 },
            new StarChest { stars = 24, crystals = 200, flux = 40 },
        };

        public int PlanetCount => planets != null ? planets.Length : 0;

        public PlanetConfig Planet(int index) => planets != null && index >= 0 && index < planets.Length ? planets[index] : null;

        public LevelConfig Level(LevelRef r) => Planet(r.planet) != null ? Planet(r.planet).Level(r.level) : null;

        /// <summary>Bütün gezegenlerdeki seviye sayısı.</summary>
        public int TotalLevels
        {
            get
            {
                int n = 0;
                for (int p = 0; p < PlanetCount; p++) if (planets[p] != null) n += planets[p].LevelCount;
                return n;
            }
        }

        /// <summary>Global seviye numarası (1'den): "LEVEL 12". Geçersizse 0.</summary>
        public int Number(LevelRef r)
        {
            if (Level(r) == null) return 0;
            int n = 0;
            for (int p = 0; p < r.planet; p++) if (planets[p] != null) n += planets[p].LevelCount;
            return n + r.level + 1;
        }

        /// <summary>Global numaradan (1'den) seviyenin yeri; yoksa None.</summary>
        public LevelRef FromNumber(int number)
        {
            if (number < 1) return LevelRef.None;
            int n = number - 1;
            for (int p = 0; p < PlanetCount; p++)
            {
                int count = planets[p] != null ? planets[p].LevelCount : 0;
                if (n < count) return new LevelRef(p, n);
                n -= count;
            }
            return LevelRef.None;
        }

        /// <summary>Seviye varlığının yeri; yoksa None.</summary>
        public LevelRef Find(LevelConfig level)
        {
            if (level == null) return LevelRef.None;
            for (int p = 0; p < PlanetCount; p++)
            {
                int i = planets[p] != null ? planets[p].IndexOf(level) : -1;
                if (i >= 0) return new LevelRef(p, i);
            }
            return LevelRef.None;
        }

        /// <summary>Kimliğe göre seviyenin yeri; yoksa None.</summary>
        public LevelRef Find(string levelId)
        {
            if (string.IsNullOrEmpty(levelId)) return LevelRef.None;
            for (int p = 0; p < PlanetCount; p++)
            {
                var pl = planets[p];
                if (pl == null || pl.levels == null) continue;
                for (int i = 0; i < pl.levels.Length; i++)
                    if (pl.levels[i] != null && pl.levels[i].id == levelId) return new LevelRef(p, i);
            }
            return LevelRef.None;
        }

        /// <summary>Sıradaki seviye (aynı gezegende ya da sonraki gezegenin ilki); yoksa None.</summary>
        public LevelRef Next(LevelRef r)
        {
            int n = Number(r);
            return n > 0 ? FromNumber(n + 1) : LevelRef.None;
        }
    }
}
