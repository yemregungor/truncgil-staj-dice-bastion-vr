using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Economy
{
    /// <summary>Koşu sonunda kazanılan kristalin kırılımı (14; özet ekranında satır satır).</summary>
    public struct CrystalReward
    {
        /// <summary>Ulaşılan dalga sayısı ve karşılığı (dalga × crystalPerWave).</summary>
        public int WavesReached, Waves;
        /// <summary>Zafer bonusu.</summary>
        public int Victory;
        /// <summary>Normal versiyonda ilk kez kazanılan yıldız sayısı ve karşılığı (tek sefer).</summary>
        public int NewStarCount, NewStars;
        /// <summary>Meta çarpanı (Adım 4: kristal +%10).</summary>
        public float MetaMultiplier;
        /// <summary>24: seviyenin ilk geçişi (normal versiyon, tek sefer; LevelConfig.firstClearCrystals).</summary>
        public int LevelFirst;
        /// <summary>Çarpanlardan önceki toplam.</summary>
        public int Base;
        /// <summary>Kazanılan kristal.</summary>
        public int Total;

        /// <summary>Çarpanların eklediği (Total − Base).</summary>
        public int FromMultipliers => Total - Base;
        /// <summary>Meta çarpanının eklediği.</summary>
        public int MetaBonus => Total - Base;
        /// <summary>46 (Adım 5): koşu payı (dalga + zafer, meta çarpanıyla); Ganimet ×2 bunu katlar.</summary>
        public int RunTotal => Mathf.RoundToInt((Waves + Victory) * MetaMultiplier);
    }

    /// <summary>
    /// Koşu sonu kristal formülü (14, Design Session #12, karar 6; GDD 6.3, 8.2):
    /// (ulaşılan dalga × 5 + zafer 30 + ilk kez kazanılan yıldız × 25 + seviyenin ilk geçişi) × meta. Kaybedince de dalga payı
    /// kazanılır ("kaybettim ama ilerledim"). 75 (2.1): Hazard basamaklarının kristali (çarpan ×1.2^basamak, ilk geçiş bonusları)
    /// Hazard'la birlikte silindi.
    /// Sayılar EconomyConfig'te. Koşu yarıda bırakılırsa (Restart, Arenas) kristal yok.
    /// </summary>
    public static class CrystalRewards
    {
        /// <param name="wavesReached">Kazanınca toplam dalga, kaybedince kalenin düştüğü dalga.</param>
        /// <param name="newStars">Normal versiyonda en iyi yıldızın bu koşuyla artışı.</param>
        /// <param name="levelFirstClear">24: seviyenin ilk geçiş kristali (zaten ilk geçişse; değilse 0).</param>
        /// <param name="planetScale">28 (K5): gezegenin kristal çarpanı; her kaleme (dalga, zafer, yıldız, ilk geçiş) uygulanır.</param>
        /// <param name="waveWeight">75 (1b): dalga payının çarpanı (LevelConfig.CrystalWaveWeight; kısalan seviyede seviye başı kristal korunur).</param>
        public static CrystalReward Compute(EconomyConfig cfg, bool victory, int wavesReached, int newStars,
            float metaMultiplier = 1f, int levelFirstClear = 0, float planetScale = 1f, float waveWeight = 1f)
        {
            float ps = planetScale > 0f ? planetScale : 1f;
            var r = new CrystalReward { MetaMultiplier = Mathf.Max(0f, metaMultiplier) };
            if (cfg == null) return r;
            r.WavesReached = Mathf.Max(0, wavesReached);
            r.Waves = Mathf.RoundToInt(r.WavesReached * cfg.crystalPerWave * ps * (waveWeight > 0f ? waveWeight : 1f));   // 75 (1b)
            r.Victory = victory ? Mathf.RoundToInt(cfg.crystalVictory * ps) : 0;
            r.NewStarCount = victory ? Mathf.Max(0, newStars) : 0;
            r.NewStars = Mathf.RoundToInt(r.NewStarCount * cfg.crystalPerNewStar * ps);
            r.LevelFirst = victory ? Mathf.RoundToInt(Mathf.Max(0, levelFirstClear) * ps) : 0;
            r.Base = r.Waves + r.Victory + r.NewStars + r.LevelFirst;
            r.Total = Mathf.RoundToInt(r.Base * r.MetaMultiplier);
            return r;
        }
    }
}
