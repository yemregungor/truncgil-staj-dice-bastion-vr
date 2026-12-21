using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// 59 (Design Session #59, K1, K4): yüz ustalığı. Ustalık: yüzün n. basamağı <see cref="masteryUses"/>[n] kullanım +
    /// <see cref="masteryCrystals"/>[n] kristal ister; yalnız görünüş açar (rozet, tetiklenince ışık halkası). Fiyatlar ilk değer
    /// (LOG 59, simülasyonla).
    /// 75 (2.2, geliştirici: "STYLE şimdilik kalksın"): kozmetik kataloğu (zar kaplaması, atış izi, nişan rengi), iz ayarları ve
    /// StyleItem / StyleKind / StyleSource silindi; varlıktaki eski satırlar okunmaz. Eski kod yedekte
    /// (Docs/Backup/style22_2026-11-23/). Flux iadesi SaveSystem'in sürüm 6 taşımasında (fiyat tablosu orada).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Style Config", fileName = "StyleConfig")]
    public class StyleConfig : ScriptableObject
    {
        [Tooltip("Kapalıyken MASTERY sekmesi ve ustalık rozetleri görünmez.")]
        public bool enabled = true;

        [Header("Yüz ustalığı")]
        public int[] masteryUses = { 50, 200, 500 };
        public int[] masteryCrystals = { 200, 500, 1000 };

        /// <summary>Ustalık basamağı sayısı (en çok 3).</summary>
        public int MasteryTiers => Mathf.Min(masteryUses != null ? masteryUses.Length : 0, masteryCrystals != null ? masteryCrystals.Length : 0);
    }
}
