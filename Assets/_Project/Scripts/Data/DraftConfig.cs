using DiceSiege.Data.Faces;
using DiceSiege.Data.Items;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// Draft (07; GDD 2.2, 3.4): dalga sonunda sunulan kartlar. Her draft'ta cardCount kart, aynı kart iki kez gelmez.
    /// 11 (paket 2): kart türleri karışık: yeni yüz, yükseltme, zar eşyası, kale onarımı. Tür ağırlıklı çekilir
    /// ("rastgele ama kurallı"): zarlarda Blank azaldıkça yüz ağırlığı düşer, yükseltme artar; Blank varken en az
    /// bir yüz kartı; onarım yalnızca kale eşiğin altındayken; aynı türden en fazla maxSameKind.
    /// Yüz kartı hep cardLevel (Design Session #6); en yüksek seviye yüzün kendisinde (FaceConfig.MaxLevel).
    /// 12: bölüm sonunda büyük draft (yüz kartları bigFaceLevel, eşya garanti, onarım büyük).
    /// 14: onarım normal draft'tan kalktı, dükkana taşındı (Design Session #12, karar 4); büyük draft'ta kalır.
    /// 15 (#4, Design Session #14): meta'nın fazla zarları için koşu başında başlangıç seçimi (zar başına 1 yüz kartı).
    /// 24 (Karar 9): hedef doluluk eğrisi (useFillCurve, fillTarget).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Draft Config", fileName = "DraftConfig")]
    public class DraftConfig : ScriptableObject
    {
        [Header("Kartlar")]
        [Tooltip("Yüz kartı havuzu. Ağırlık yüzün draftWeight'i; 0 olan gelmez.")]
        public FaceConfig[] pool;
        [Tooltip("Eşya kartı havuzu (11). Ağırlık eşyanın draftWeight'i; 0 olan gelmez.")]
        public DieItemConfig[] itemPool;
        [Tooltip("Her draft'taki kart sayısı (GDD: 3; meta ile 4).")]
        [Min(1)] public int cardCount = 3;
        [Tooltip("Yüz kartının seviyesi (Design Session #6: hep Sv1).")]
        [Min(1)] public int cardLevel = 1;

        [Header("Kart türleri (11)")]
        [Tooltip("Zarlarda en az blanksForFullFaceWeight Blank varken tür ağırlıkları.")]
        [Min(0f)] public float faceWeight = 45f;
        [Min(0f)] public float upgradeWeight = 25f;
        [Min(0f)] public float itemWeight = 20f;
        [Min(0f)] public float repairWeight = 10f;
        [Tooltip("Blank sayısı bu kadar ya da fazlaysa yüz / yükseltme ağırlığı tam. Azaldıkça doğrusal kayar.")]
        [Min(1)] public int blanksForFullFaceWeight = 4;
        [Tooltip("Hiç Blank kalmayınca yüz kartı ağırlığı.")]
        [Min(0f)] public float faceWeightNoBlanks = 15f;
        [Tooltip("Hiç Blank kalmayınca yükseltme kartı ağırlığı.")]
        [Min(0f)] public float upgradeWeightNoBlanks = 45f;
        [Tooltip("Zarlarda Blank varken en az bir yüz kartı. 24: yalnız doluluk eğrisi kapalıyken.")]
        public bool guaranteeFaceWhileBlanks = true;
        [Tooltip("Aynı türden en fazla bu kadar kart. Yükseltme ve onarım kartları tek çeşit: tekrarsız çekilişte en fazla 1.")]
        [Min(1)] public int maxSameKind = 2;

        [Header("Yükseltme (11)")]
        [Tooltip("Yükseltme kartının verdiği seviye.")]
        [Min(1)] public int upgradeLevels = 1;

        [Header("Onarım (11)")]
        [Tooltip("14: normal draft'ta da onarım kartı gelsin mi. Kapalı: yalnız büyük draft'ta (onarım dükkanda satılır).")]
        public bool repairInNormalDraft;
        [Tooltip("Onarım kartı yalnızca kale canı bu oranın altındayken gelir.")]
        [Range(0f, 1f)] public float repairBelowHpFraction = 0.7f;
        [Tooltip("Onarımın verdiği can (en fazla kalenin azamisine kadar).")]
        [Min(0f)] public float repairAmount = 25f;

        [Header("Büyük draft (12)")]
        [Tooltip("Bölüm sonunda (büyük dalgadan sonra) yüz kartlarının seviyesi.")]
        [Min(1)] public int bigFaceLevel = 2;
        [Tooltip("Büyük draft'ta en az bir eşya kartı (eşya takılabiliyorsa).")]
        public bool bigGuaranteeItem = true;
        [Tooltip("Büyük draft'ta onarımın verdiği can.")]
        [Min(0f)] public float bigRepairAmount = 40f;
        [Tooltip("75 (1b): büyük draft'ta alınan kart sayısı (aynı teklifin kalanından; ders olan draft'ta 1). " +
                 "Seviyeler 9 → 6 dalgaya inince draft 8 → 5'e düştü; kalan büyük draft'lar bunu telafi eder.")]
        [Min(1)] public int bigPicks = 2;

        [Header("Başlangıç seçimi (15, #4)")]
        [Tooltip("Meta'dan alınan fazla zarlar (3. / 4.) için koşu başında seçim: yeni zara yüz kartlarından 1'i (Design Session #14). " +
                 "Kapalı: fazla zar 6 × Blank başlar.")]
        public bool starterPickForExtraDice = true;
        [Tooltip("Başlangıç seçimindeki kart sayısı (hep yüz kartı, seviye cardLevel). Heroic'in kart kuralı ve meta'nın ek kartı uygulanmaz.")]
        [Min(1)] public int starterCardCount = 3;

        [Header("Hedef doluluk eğrisi (24, Karar 9)")]
        [Tooltip("Açık: draft, koşu başında Blank olan yuvaların doldurulmuş oranına bakar; hedefin altındaysa yüz kartı garanti, " +
                 "üstündeyse yüz kartı gelmez (yükseltme / eşya / onarım). Kapalı: eski kural (Blank varken yüz kartı garanti).")]
        public bool useFillCurve = true;
        [Tooltip("(seviyenin ilerleyişi = dalga / toplam dalga, hedef doluluk) noktaları, artan x; aralar doğrusal. " +
                 "İlk değer (24): dalga 3'te %35, 6'da %65, 8'de %90 (9 dalgalık seviye). Sayılar cila aşamasında.")]
        public Vector2[] fillTarget =
        {
            new Vector2(0f, 0f), new Vector2(0.33f, 0.35f), new Vector2(0.67f, 0.65f), new Vector2(0.89f, 0.9f), new Vector2(1f, 1f)
        };

        /// <summary>Seviyenin ilerleyişine (0–1) göre hedef doluluk (0–1); noktalar arası doğrusal.</summary>
        public float FillTargetAt(float progress)
        {
            if (fillTarget == null || fillTarget.Length == 0) return 1f;
            if (progress <= fillTarget[0].x) return Mathf.Clamp01(fillTarget[0].y);
            for (int i = 1; i < fillTarget.Length; i++)
            {
                var a = fillTarget[i - 1];
                var b = fillTarget[i];
                if (progress <= b.x) return Mathf.Clamp01(Mathf.Lerp(a.y, b.y, b.x > a.x ? (progress - a.x) / (b.x - a.x) : 1f));
            }
            return Mathf.Clamp01(fillTarget[fillTarget.Length - 1].y);
        }

        [Header("Akış")]
        [Tooltip("Dalga bitince zarların ele dönmesi en fazla bu kadar beklenir (sn); sonra zorla ele alınır.")]
        public float diceReturnTimeout = 6f;
        [Tooltip("Zarlar ele döndükten sonra draft açılmadan önceki bekleme (sn, gerçek zaman): 'WAVE CLEARED' görünsün.")]
        public float openDelay = 0.6f;
    }
}
