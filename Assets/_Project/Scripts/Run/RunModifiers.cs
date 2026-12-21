using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Run
{
    /// <summary>
    /// Koşuya uygulanan kuralların toplamı (12, 3b: Heroic). ArenaDirector (24: LevelDirector) seviyeyi kurarken hesaplar ve sistemlere
    /// dağıtır (EnemyManager, WaveSpawner, BuffManager, DraftController). Normal koşuda hepsi varsayılan.
    /// Aynı türden birden çok kural: çarpanlar çarpılır, kart sayısı ve hazırlık süresi en küçüğü.
    /// 15 (#5): altın, kale başlangıç canı (en küçüğü), ele dönüş, çarpma, Steady (toplanır), son dalga bütçesi.
    /// </summary>
    public struct RunModifiers
    {
        public float EnemySpeed;
        public float EnemyHp;
        public float WaveBudget;
        public bool NoBuffs;
        /// <summary>Draft kart sayısı; 0: DraftConfig'teki.</summary>
        public int DraftCards;
        /// <summary>Hazırlık süresi (sn); eksi: arenanınki.</summary>
        public float PrepTime;
        /// <summary>Dükkan fiyat çarpanı (14: kademe).</summary>
        public float ShopPrices;
        /// <summary>Elit sayısı çarpanı (14: kademe; her elit bu kadar kez).</summary>
        public int EliteCount;
        /// <summary>15 (#5): altın kazancı çarpanı.</summary>
        public float GoldGain;
        /// <summary>15 (#5): kalenin koşu başındaki canı (azaminin oranı; en küçüğü).</summary>
        public float CastleStartHp;
        /// <summary>15 (#5): zarın ele dönüş süresi çarpanı.</summary>
        public float ReturnTime;
        /// <summary>15 (#5): çarpma hasarı çarpanı.</summary>
        public float ImpactDamage;
        /// <summary>15 (#5): Steady eşiğine eklenen güç (eksi: ceza).</summary>
        public float SteadyRange;
        /// <summary>15 (#5): son dalganın bütçe çarpanı.</summary>
        public float FinalBudget;

        public static RunModifiers Default => new RunModifiers
        {
            EnemySpeed = 1f, EnemyHp = 1f, WaveBudget = 1f, NoBuffs = false, DraftCards = 0, PrepTime = -1f,
            ShopPrices = 1f, EliteCount = 1,
            GoldGain = 1f, CastleStartHp = 1f, ReturnTime = 1f, ImpactDamage = 1f, SteadyRange = 0f, FinalBudget = 1f
        };

        public bool IsDefault =>
            Mathf.Approximately(EnemySpeed, 1f) && Mathf.Approximately(EnemyHp, 1f) && Mathf.Approximately(WaveBudget, 1f)
            && !NoBuffs && DraftCards <= 0 && PrepTime < 0f && Mathf.Approximately(ShopPrices, 1f) && EliteCount <= 1
            && Mathf.Approximately(GoldGain, 1f) && Mathf.Approximately(CastleStartHp, 1f) && Mathf.Approximately(ReturnTime, 1f)
            && Mathf.Approximately(ImpactDamage, 1f) && Mathf.Approximately(SteadyRange, 0f) && Mathf.Approximately(FinalBudget, 1f);

        public static RunModifiers From(ArenaRule[] rules)
        {
            var m = Default;
            m.Add(rules);
            return m;
        }

        /// <summary>
        /// Zorluk basamağının kuralları (14, Design Session #12, karar 8): 1 = Heroic (arenanın kuralları); 2 ve üstü: Heroic
        /// kuralları + bütçe × budgetPerTier^(basamak−1), can × hpPerTier^(basamak−1) + Heroic II'den bu basamağa kadarki ek
        /// kurallar (birikimli). 0: normal.
        /// </summary>
        public static RunModifiers ForTier(ArenaRule[] heroicRules, TierConfig tiers, int tier)
        {
            if (tier <= 0) return Default;
            var m = From(heroicRules);
            if (tier < 2 || tiers == null) return m;
            int extra = tier - 1;
            m.WaveBudget *= Mathf.Pow(Mathf.Max(1f, tiers.budgetPerTier), extra);
            m.EnemyHp *= Mathf.Pow(Mathf.Max(1f, tiers.hpPerTier), extra);
            for (int t = 2; t <= tier; t++)
            {
                var step = tiers.StepFor(t);
                if (step != null && step.rule != null) m.Add(new[] { step.rule });
            }
            return m;
        }

        /// <summary>
        /// 24: seviyenin kuralları (her versiyonda) + Meydan Okuma'da gezegenin kuralları ve basamak çarpanları (ForTier; 0 normal).
        /// </summary>
        public static RunModifiers ForLevel(ArenaRule[] levelRules, ArenaRule[] challengeRules, TierConfig tiers, int tier)
        {
            var m = ForTier(challengeRules, tiers, tier);
            m.Add(levelRules);
            return m;
        }

        /// <summary>Kuralları ekler (aynı türden birden çok kural: çarpanlar çarpılır, kart ve hazırlık en küçüğü).</summary>
        public void Add(ArenaRule[] rules)
        {
            if (rules == null) return;
            var m = this;
            foreach (var r in rules)
            {
                if (r == null) continue;
                switch (r.kind)
                {
                    case RuleKind.EnemySpeed: m.EnemySpeed *= Mathf.Max(0.1f, r.value); break;
                    case RuleKind.EnemyHp: m.EnemyHp *= Mathf.Max(0.1f, r.value); break;
                    case RuleKind.WaveBudget: m.WaveBudget *= Mathf.Max(0.1f, r.value); break;
                    case RuleKind.NoBuffs: m.NoBuffs = true; break;
                    case RuleKind.DraftCards:
                    {
                        int n = Mathf.Max(1, Mathf.RoundToInt(r.value));
                        m.DraftCards = m.DraftCards > 0 ? Mathf.Min(m.DraftCards, n) : n;
                        break;
                    }
                    case RuleKind.PrepTime:
                    {
                        float s = Mathf.Max(0f, r.value);
                        m.PrepTime = m.PrepTime >= 0f ? Mathf.Min(m.PrepTime, s) : s;
                        break;
                    }
                    case RuleKind.ShopPrices: m.ShopPrices *= Mathf.Max(0.1f, r.value); break;
                    case RuleKind.EliteCount: m.EliteCount = Mathf.Max(1, m.EliteCount * Mathf.Max(1, Mathf.RoundToInt(r.value))); break;
                    // 15 (#5)
                    case RuleKind.GoldGain: m.GoldGain *= Mathf.Max(0f, r.value); break;
                    case RuleKind.CastleStartHp: m.CastleStartHp = Mathf.Min(m.CastleStartHp, Mathf.Clamp(r.value, 0.05f, 1f)); break;
                    case RuleKind.ReturnTime: m.ReturnTime *= Mathf.Max(0.1f, r.value); break;
                    case RuleKind.ImpactDamage: m.ImpactDamage *= Mathf.Max(0f, r.value); break;
                    case RuleKind.SteadyRange: m.SteadyRange += r.value; break;
                    case RuleKind.FinalBudget: m.FinalBudget *= Mathf.Max(0.1f, r.value); break;
                }
            }
            this = m;
        }

        public override string ToString() => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "speed x{0:0.##}, hp x{1:0.##}, budget x{2:0.##}, buffs {3}, cards {4}, prep {5}, shop x{6:0.##}, elites x{7}, " +
            "gold x{8:0.##}, castle start {9:0.##}, return x{10:0.##}, impact x{11:0.##}, steady {12:+0.##;-0.##;0}, final x{13:0.##}",
            EnemySpeed, EnemyHp, WaveBudget, NoBuffs ? "off" : "on", DraftCards > 0 ? DraftCards.ToString() : "default",
            PrepTime >= 0f ? PrepTime.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "default",
            ShopPrices, EliteCount, GoldGain, CastleStartHp, ReturnTime, ImpactDamage, SteadyRange, FinalBudget);
    }
}
