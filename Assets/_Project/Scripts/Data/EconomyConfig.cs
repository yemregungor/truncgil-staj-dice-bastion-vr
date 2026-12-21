using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// Ekonominin bütün sayıları (14, Design Session #12; GDD 6.2, 8, Ek A). Altın koşu içi (koşu bitince yanar),
    /// kristal kalıcı. Sayılar ilk değerler: fiyat / gelir oranı bot koşularıyla ve ekonomi simülatörüyle ayarlanır,
    /// denge cila aşamasında.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Economy Config", fileName = "EconomyConfig")]
    public class EconomyConfig : ScriptableObject
    {
        [Header("Altın: kaynaklar (karar 2)")]
        [Tooltip("Öldürme altını çarpanı: düşmanın goldReward + bonusGold'u × bu (elitlerin değeri kendi varlığında, ×3).")]
        [Min(0f)] public float killGoldMultiplier = 1f;
        [Tooltip("Dalga temizleme bonusu: taban + dalga × artış (Final'de yok). 15: ilk dükkanda en ucuz kalem alınabilsin. " +
                 "32: 15 → 23: kaldırılan \"Start now\" bonusunun ortalaması (hazırlıkta kalan saniye × 1; bot 8 / dalga) buraya taşındı.")]
        [Min(0)] public int waveClearBase = 23;
        [Min(0)] public int waveClearPerWave = 2;
        [Tooltip("Koşu başındaki altın (meta düğümü ayrıca ekler).")]
        [Min(0)] public int startGold;

        [Header("Dükkan (karar 3–4)")]
        [Tooltip("Kale onarımı: can ve ilk fiyat; her alımda fiyat × artış (GDD: 30 altın, ×1.5).")]
        [Min(0f)] public float repairAmount = 30f;
        [Min(0)] public int repairPrice = 30;
        [Min(1f)] public float repairPriceGrowth = 1.5f;
        [Tooltip("Rastgele yüz kartı (GDD: 50). Artış ×1.25: sabit fiyatla geç dalgalarda dalga başı 2–3 alım olur (bot ölçümü, 14).")]
        [Min(0)] public int faceCardPrice = 50;
        [Min(1f)] public float faceCardPriceGrowth = 1.25f;
        [Tooltip("Bu koşuda zar gücü +adım (GDD: +%10, 40 altın, yığılır). Artış ×1.25: dalga başı ~1 alım (bot ölçümü, 14).")]
        [Min(0f)] public float powerStep = 0.1f;
        [Min(0)] public int powerPrice = 40;
        [Min(1f)] public float powerPriceGrowth = 1.25f;

        [Header("Kristal (karar 6)")]
        [Tooltip("Ulaşılan her dalga için (GDD: 5).")]
        [Min(0)] public int crystalPerWave = 5;
        [Tooltip("Zafer bonusu (GDD: 30).")]
        [Min(0)] public int crystalVictory = 30;
        [Tooltip("Normal versiyonda ilk kez kazanılan her yıldız için (tek sefer).")]
        [Min(0)] public int crystalPerNewStar = 25;

        [Header("Flux (28, Design Session #28: K7, K8, K11)")]
        [Tooltip("Hangar'da kalıcı yüzün fiyatı (bir kez alınır, bir zara takılır).")]
        [Min(0)] public int permanentFacePrice = 120;
        [Tooltip("Flux'la Devam Et (reklamlı Devam Et'ten sonra ya da reklam yokken; denemede 1).")]
        [Min(0)] public int continueFluxPrice = 30;
        [Tooltip("75 (4.4): Hangar yuvasını yükseltme fiyatı (Flux): [0] Sv1 → Sv2, [1] Sv2 → Sv3. Sv2'de kalıcı yüz Market " +
                 "seviyesinin 1, Sv3'te 2 üstünde başlar (yüzün tavanını aşmaz). Sv açılışı seviyelerde (LevelConfig.unlocksHangarSlot).")]
        public int[] hangarSlotPrices = { 150, 300 };
        [Tooltip("75 (4.9): yıldız sandığının bedava yüz seviyesi verilemezse (bütün açık yüzler tavanda) yerine verilen kristal.")]
        [Min(0)] public int chestFaceFallbackCrystals = 100;
        [Tooltip("75 (4.9): Level 1'den sonraki İLK SANDIK'ın kristali (yanında Plazma +1 seviye).")]
        [Min(0)] public int firstChestCrystals = 50;

        [Header("Ödüllü reklamlar (46, Adım 5; ilk değerler, denge sonra)")]
        [Tooltip("Ganimet ×2: özetteki koşu payının (dalga + zafer, çarpanlarıyla) çarpanı. İlk geçiş / yıldız / basamak bonusları katlanmaz.")]
        [Min(1)] public int lootAdMultiplier = 2;
        [Tooltip("Draft Yenile: seviye (sonsuzda koşu) başına reklamla yenileme hakkı.")]
        [Min(0)] public int draftRerollsPerLevel = 1;
        [Tooltip("Market'te reklamla Flux: bir reklamın Flux'u.")]
        [Min(0)] public int adFlux = 10;
        [Tooltip("Market'te reklamla Flux: günlük hak.")]
        [Min(0)] public int adFluxPerDay = 3;

        [Header("Yüz seviyeleri (64, Design Session #64; ilk değerler, denge sonra)")]
        [Tooltip("Market'te yüz seviyesinin fiyatı: [0] Sv1→Sv2, [1] Sv2→Sv3, [2] Sv3→Sv4, [3] Sv4→Sv5.")]
        public int[] faceUpgradePrices = { 120, 250, 450, 750 };
        [Tooltip("K2: Market katmanına göre yüz seviyesi tavanı: [0] katman 1 (Üs Ayı), [1] katman 2 … Son değer sonraki katmanlarda da geçerli.")]
        public int[] faceLevelCaps = { 2, 3, 4, 5, 5 };

        /// <summary>64: yüzün seviye -> seviye+1 fiyatı; yoksa -1.</summary>
        public int FaceUpgradePrice(int level)
        {
            if (faceUpgradePrices == null || level < 1 || level > faceUpgradePrices.Length) return -1;
            return Mathf.Max(0, faceUpgradePrices[level - 1]);
        }

        /// <summary>64 (K2): açık katmandaki yüz seviyesi tavanı.</summary>
        public int FaceLevelCap(int tier)
        {
            if (faceLevelCaps == null || faceLevelCaps.Length == 0) return 1;
            return Mathf.Max(1, faceLevelCaps[Mathf.Clamp(tier - 1, 0, faceLevelCaps.Length - 1)]);
        }


        /// <summary>n. alımın fiyatı (0: ilk): taban × artış^n, yukarı yuvarlanır.</summary>
        public static int PriceAt(int basePrice, float growth, int bought) =>
            Mathf.CeilToInt(basePrice * Mathf.Pow(Mathf.Max(1f, growth), Mathf.Max(0, bought)) - 1e-3f);
    }
}
