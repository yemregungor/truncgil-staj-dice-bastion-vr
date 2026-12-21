using DiceSiege.Core;

namespace DiceSiege.Run
{
    /// <summary>
    /// 64-C (Design Session #64-C, C4; geliştirici: "2 kayıpta reklamla, 4'te bedava"): üst üste kaybedene destek.
    /// Henüz geçilmemiş bir seviyede (normal basamak) <see cref="AdLosses"/> kayıptan sonra ödüllü reklamla düşman canı
    /// −<see cref="AdCut"/>; <see cref="FreeLosses"/> kayıptan sonra reklamsız −<see cref="FreeCut"/>. Seviye geçilince biter.
    /// Kayıp = seviyenin başlatılan koşuları (geçilmemiş seviyede her koşu kayıp ya da bırakma). Ödüller tam.
    /// </summary>
    public static class AssistRules
    {
        public const int AdLosses = 2, FreeLosses = 4;
        public const float AdCut = 0.15f, FreeCut = 0.25f;

        public static bool Cleared(LevelProgress p) => p != null && (p.wins > 0 || p.bestStars > 0);

        /// <summary>Geçilmemiş seviyede biten koşu sayısı (koşu açıkken çağrılmaz: açık koşu da sayılır).</summary>
        public static int Losses(LevelProgress p) => p == null || Cleared(p) ? 0 : p.plays;

        /// <summary>Sıradaki koşunun düşman canı indirimi (0: yok).</summary>
        public static float Cut(LevelProgress p)
        {
            int l = Losses(p);
            if (l >= FreeLosses) return FreeCut;
            if (l >= AdLosses && p.assist > 0) return AdCut;
            return 0f;
        }

        /// <summary>Reklamla destek sunulur mu (2–3 kayıp, henüz açılmadı).</summary>
        public static bool AdOffer(LevelProgress p)
        {
            int l = Losses(p);
            return l >= AdLosses && l < FreeLosses && p.assist == 0;
        }
    }
}
