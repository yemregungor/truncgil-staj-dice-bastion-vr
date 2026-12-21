using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>Heroic kuralının türü (12, 3b; 14: kademe kuralları). Yeni kural = yeni varlık (aynı türden); yeni tür = kod
    /// (RunModifiers). Sıra kayıtlı varlıklarda sayı olarak durur: yeni tür hep sona.</summary>
    public enum RuleKind
    {
        /// <summary>Düşman hızı çarpanı (1.2 = %20 hızlı).</summary>
        EnemySpeed,
        /// <summary>Düşman canı çarpanı (1.3 = %30 fazla).</summary>
        EnemyHp,
        /// <summary>Dalga bütçesi çarpanı (daha kalabalık dalgalar).</summary>
        WaveBudget,
        /// <summary>Sahada buff çıkmaz (değer kullanılmaz).</summary>
        NoBuffs,
        /// <summary>Draft'taki kart sayısı (değer: kart sayısı).</summary>
        DraftCards,
        /// <summary>Dalga arası hazırlık süresi (değer: saniye).</summary>
        PrepTime,
        /// <summary>Dükkan fiyatı çarpanı (14: kademe kuralı, 1.25 = %25 pahalı).</summary>
        ShopPrices,
        /// <summary>Elit düşman sayısı çarpanı (14: kademe kuralı, 2 = her elit iki kez).</summary>
        EliteCount,
        /// <summary>15 (#5): altın kazancı çarpanı (0.75 = %25 az; meta çarpanından ayrı).</summary>
        GoldGain,
        /// <summary>15 (#5): kale koşuya azami canının bu oranıyla başlar (0.75).</summary>
        CastleStartHp,
        /// <summary>15 (#5): zarın ele dönüş süresi çarpanı (1.3 = %30 yavaş).</summary>
        ReturnTime,
        /// <summary>15 (#5): çarpma hasarı çarpanı (0.7 = %30 az).</summary>
        ImpactDamage,
        /// <summary>15 (#5): Steady eşiğine eklenen güç (eksi: ceza, −0.1 ≈ kayan zar −2.5 m).</summary>
        SteadyRange,
        /// <summary>15 (#5): son dalganın (Final Assault) bütçe çarpanı (2).</summary>
        FinalBudget
    }

    /// <summary>
    /// Arenanın zorlaştırılmış versiyonunun (Heroic) bir kuralı (12, 3b; Design Session #10: arenaya özel kurallar).
    /// Arena 3★ ile bitirilince açılır; aynı arena, 2–3 sabit kural. Yazı arena listesinde ve özette görünür.
    /// Sayılar cila aşamasında.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Arena Rule", fileName = "Rule")]
    public class ArenaRule : ScriptableObject
    {
        public RuleKind kind = RuleKind.EnemySpeed;
        [Tooltip("Çarpan (hız, can, bütçe, dükkan, altın, ele dönüş, çarpma, son dalga), kart / elit sayısı, saniye (hazırlık), " +
                 "oran (kale başlangıç canı) ya da güç farkı (Steady). NoBuffs'ta kullanılmaz.")]
        public float value = 1f;
        [Tooltip("Ekranda yazı (İngilizce): \"Enemies move 20% faster\".")]
        public string label = "Enemies move 20% faster";
    }
}
