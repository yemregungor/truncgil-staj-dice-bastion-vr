using DiceSiege.Core;

namespace DiceSiege.Run
{
    /// <summary>
    /// 64-C (Design Session #64-C, C4): üst üste kaybedene destek. Henüz geçilmemiş bir seviyede (normal basamak)
    /// <see cref="FreeLosses"/> kayıptan sonra düşman canı −<see cref="FreeCut"/>. Seviye geçilince biter.
    /// Kayıp = seviyenin başlatılan koşuları (geçilmemiş seviyede her koşu kayıp ya da bırakma). Ödüller tam.
    /// </summary>
    public static class AssistRules
    {
        public const int FreeLosses = 4;
        public const float FreeCut = 0.25f;

        public static bool Cleared(LevelProgress p) => p != null && (p.wins > 0 || p.bestStars > 0);

        /// <summary>Geçilmemiş seviyede biten koşu sayısı (koşu açıkken çağrılmaz: açık koşu da sayılır).</summary>
        public static int Losses(LevelProgress p) => p == null || Cleared(p) ? 0 : p.plays;

        /// <summary>Sıradaki koşunun düşman canı indirimi (0: yok).</summary>
        public static float Cut(LevelProgress p) => Losses(p) >= FreeLosses ? FreeCut : 0f;
    }
}
