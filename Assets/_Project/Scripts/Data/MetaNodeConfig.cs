using System.Globalization;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>Meta ağacının dalı (GDD 7.1; Upgrades ekranında sütun).</summary>
    public enum MetaBranch { Castle, Dice, Economy }

    /// <summary>Düğümün etkisi. Aynı etkili düğümlerin değerleri toplanır (MetaSystem.Total).</summary>
    public enum MetaEffect
    {
        /// <summary>Kale azami canı + değer.</summary>
        CastleHp,
        /// <summary>Dalga arası kaleye + değer can.</summary>
        WaveRepair,
        /// <summary>Koşu başında + değer kalkan.</summary>
        StartShield,
        /// <summary>Zarın ele dönüş süresi − değer (oran).</summary>
        ReturnTime,
        /// <summary>Çarpma hasarı + değer.</summary>
        ImpactDamage,
        /// <summary>Elde + değer zar (3. / 4. el slotu).</summary>
        ExtraDie,
        /// <summary>Altın kazancı + değer (oran).</summary>
        GoldGain,
        /// <summary>Draft'ta + değer kart.</summary>
        DraftCard,
        /// <summary>Koşu başına + değer bedava dükkan yüz kartı.</summary>
        FreeShopCard,
        /// <summary>Kristal kazancı + değer (oran).</summary>
        CrystalGain,
        /// <summary>Koşuya + değer altınla başla ("görev ödülü +%25" yerine, karar 9).</summary>
        StartGold,
        /// <summary>15: Steady eşiği + değer (güç; 0.05 ≈ kayan zar +1.2 m). Sona eklendi: kayıttaki sıra bozulmasın.</summary>
        SteadyRange,
        /// <summary>28 (K2): zar başına çarpma hasarı + değer.</summary>
        DieImpact,
        /// <summary>28 (K2): zar başına ele dönüş süresi − değer (oran).</summary>
        DieReturn,
        /// <summary>28 (K2): zar başına yüz etkileri gücü + değer (oran).</summary>
        DiePower,
        /// <summary>28 (K2): zar başına Steady eşiği + değer (güç).</summary>
        DieSteady
    }

    /// <summary>
    /// Meta ağacının bir düğümü (14, Design Session #12, karar 7; GDD 7.1). Seviye fiyatları sabit (düğüm başına liste,
    /// uzunluğu en yüksek seviye). Ön koşul: requires düğümü en az 1. seviyede (4. el slotu 3.'yü ister). Seviyeler kayıtta
    /// (ProgressData.meta, id ile); etkiyi MetaSystem koşu başında uygular. Sayılar ilk değerler (simülatör, Adım 6).
    /// <para>28 (Design Session #28): Market = DICE (<see cref="perDie"/>: her zarın kendi seviyesi, kayıtta "id@zar") + CORE.
    /// Katmanlı tavan (K3): her gezegenin boss'u bir katman açar, katman başına +1 seviye (<see cref="CapAt"/>);
    /// tek seferlik kilitler <see cref="unlockTier"/>'da açılır.</para>
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Meta Node", fileName = "Meta_")]
    public class MetaNodeConfig : ScriptableObject
    {
        [Header("Kimlik")]
        [Tooltip("Kayıttaki anahtar: değiştirilirse eski kayıttaki seviye kaybolur.")]
        public string id;
        public string displayName;
        public MetaBranch branch;
        [Tooltip("Dal içindeki sıra (Upgrades ekranında yukarıdan aşağı).")]
        public int order;

        [Header("Etki")]
        public MetaEffect effect;
        [Tooltip("Seviye başına değer: can +10, süre 0.1 (−%10), altın 0.1 (+%10), zar 1…")]
        public float valuePerLevel = 1f;

        [Header("Fiyat")]
        [Tooltip("Seviye fiyatları (kristal), sırayla. Uzunluk = en yüksek seviye (GDD 7.1).")]
        public int[] prices = { 100 };
        [Tooltip("Ön koşul: bu düğüm en az 1. seviyede olmalı. Boş: yok.")]
        public MetaNodeConfig requires;

        [Header("Katman (28)")]
        [Tooltip("DICE: her zarın kendi seviyesi (bütün yükseltmeler her zarda, K1). Kapalı: CORE (ortak).")]
        public bool perDie;
        [Tooltip("İlk seviyenin açıldığı katman (1: baştan; 2: Home Moon boss'undan sonra …). Katman başına +1 seviye (K3).")]
        [Min(1)] public int unlockTier = 1;

        public int MaxLevel => prices != null ? prices.Length : 0;

        /// <summary>28 (K3): açık katman sayısında alınabilecek en yüksek seviye.</summary>
        public int CapAt(int tier) => Mathf.Clamp(tier - unlockTier + 1, 0, MaxLevel);

        /// <summary>28: kayıttaki anahtar (DICE: "id@zar").</summary>
        public string Key(int die) => perDie ? id + "@" + Mathf.Max(0, die) : id;

        /// <summary>level. seviyeye çıkmanın fiyatı (1: ilk alım). Yoksa -1.</summary>
        public int PriceFor(int level) => prices != null && level >= 1 && level <= prices.Length ? prices[level - 1] : -1;

        /// <summary>Bu seviyedeki toplam etki, kısa ("+20 HP", "−10% return time").</summary>
        public string ValueText(int level)
        {
            float v = valuePerLevel * Mathf.Max(0, level);
            string n = Num(v);
            string pct = Num(v * 100f);
            switch (effect)
            {
                case MetaEffect.CastleHp: return L("+{0} core HP", n);
                case MetaEffect.WaveRepair: return L("+{0} HP after each wave", n);
                case MetaEffect.StartShield: return L("Start with {0} shield", n);
                case MetaEffect.ReturnTime: return L("Dice return {0}% faster", pct);
                case MetaEffect.ImpactDamage: return L("+{0} impact damage", n);
                case MetaEffect.ExtraDie: return L("+{0} dice in hand", n);
                case MetaEffect.GoldGain: return L("+{0}% scrap", pct);
                case MetaEffect.DraftCard: return L("+{0} draft card", n);
                case MetaEffect.FreeShopCard: return L("{0} free shop face card per run", n);
                case MetaEffect.CrystalGain: return L("+{0}% crystals", pct);
                case MetaEffect.SteadyRange: return L("Steady throws +{0}% reach", pct);
                case MetaEffect.DieImpact: return L("+{0} impact damage", n);
                case MetaEffect.DieReturn: return L("Returns {0}% faster", pct);
                case MetaEffect.DiePower: return L("+{0}% face power", pct);
                case MetaEffect.DieSteady: return L("Steady reach +{0} m", Num(v / 0.05f * 1.2f));
                default: return L("Start runs with {0} scrap", n);
            }
        }

        private static string Num(float v) => v.ToString("0.#", DiceSiege.Core.Loc.Culture);   // 33: Türkçede ondalık virgül

        private static string L(string en, string arg) => DiceSiege.Core.Loc.F(en, arg);
    }
}
