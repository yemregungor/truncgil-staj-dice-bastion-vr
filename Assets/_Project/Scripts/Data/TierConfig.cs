using System;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>Heroic II ve üstünde bir basamak: varsa bir kural daha (birikimli).</summary>
    [Serializable]
    public class TierStep
    {
        [Tooltip("Bu basamakta eklenen kural (boş: sadece çarpanlar). Üst basamaklarda da geçerli.")]
        public ArenaRule rule;
    }

    /// <summary>
    /// 75 (2.1): Günlük Meydan Okuma'nın zorluk basamakları (1 Hard, 2 Very hard, 3 Extreme). Kampanyadaki Hazard modu silindi
    /// (geliştirici: "Hazard kodunu da silelim gereksiz kod kalmasın"); basamak sistemi yalnız Meydan Okuma'da yaşıyor. Kayıttaki
    /// LevelProgress.topTier alanı ilerleme kaybolmasın diye durur, yazılmaz.
    /// Tarihçe: zorluk basamakları (14, Design Session #12, karar 8; GDD 9: Zorluk Kademesi): tüm arenalar için ortak liste.
    /// Basamak 0 normal, 1 Heroic (arenanın kendi kuralları), 2 ve üstü Heroic II, III…: Heroic kuralları + her basamakta
    /// bütçe ×1.25, can ×1.1 (birikimli) + bazı basamaklarda bir kural daha (birikimli). Kristal çarpanı EconomyConfig'te
    /// (×1.2^basamak). Açılma: arenanın bir basamağını kazanınca sıradaki (ArenaProgress.topTier). Sayılar cilada.
    /// 15 (#5, Design Session #15): her basamakta bir kural (II Lean Purse … X Last Stand); çarpanlar denge aşamasında.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Tier Config", fileName = "TierConfig")]
    public class TierConfig : ScriptableObject
    {
        [Tooltip("Heroic'ten sonraki her basamakta dalga bütçesi çarpanı (GDD: ×1.25, birikimli).")]
        [Min(1f)] public float budgetPerTier = 1.25f;
        [Tooltip("Heroic'ten sonraki her basamakta düşman canı çarpanı (GDD: ×1.1, birikimli).")]
        [Min(1f)] public float hpPerTier = 1.1f;
        [Tooltip("Heroic II'den başlayarak basamaklar (ilk eleman Heroic II). Uzunluk + 1 = en yüksek basamak.")]
        public TierStep[] steps = new TierStep[9];
        [Tooltip("Meydan Okuma'nın en yüksek basamağı (3: Extreme). Üstündeki basamaklar veride durur.")]
        [Min(1)] public int maxTier = 3;

        /// <summary>En yüksek basamak (Hard = 1; maxTier ile sınırlı).</summary>
        public int MaxTier => Mathf.Min(1 + (steps != null ? steps.Length : 0), Mathf.Max(1, maxTier));

        /// <summary>Basamağın ek kuralı (2 ve üstü); yoksa null.</summary>
        public TierStep StepFor(int tier) => steps != null && tier >= 2 && tier - 2 < steps.Length ? steps[tier - 2] : null;

        /// <summary>"Normal", "Hard", "Very hard", "Extreme" (75 / 2.1). İngilizce (günlük, test); ekranda LocalName.</summary>
        public static string NameOf(int tier) => tier <= 0 ? "Normal" : tier >= 3 ? "Extreme" : tier == 2 ? "Very hard" : "Hard";

        /// <summary>Ekranda görünen ad, dile göre. Büyük harf için Loc.Upper.</summary>
        public static string LocalName(int tier) => DiceSiege.Core.Loc.T(NameOf(tier));
    }
}
