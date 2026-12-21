#if UNITY_EDITOR
using System.Globalization;
using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>39: insan modelinin öğrendiği mekanikler.</summary>
    public enum HumanMech
    {
        /// <summary>Genel deneyim: kılavuzun kuyruğu (zarı hedefin önüne düşürmek), Steady, hareket edenin önüne atmak.</summary>
        General,
        /// <summary>Uçan düşman: yayla vurmak.</summary>
        Flyer,
        /// <summary>Menzilden ateş eden düşman: öncelik vermek.</summary>
        Ranged,
        /// <summary>Rüzgâr kalkanı (Gale Walker): zarı kalkanın dışına düşürmek.</summary>
        WindShield,
        /// <summary>Buz: zar daha çok kayar, daha kısa atmak.</summary>
        Ice,
        /// <summary>Lav bacası: kızaran / püsküren bacaya atmamak.</summary>
        Vent,
        /// <summary>Kalabalığa atmak (alan hasarı).</summary>
        Crowd
    }

    /// <summary>
    /// Yalnız editör (39): insana yakın botun oyuncusu. Tek gizli beceri z ~ N(0, 1) (iyi oyuncu büyük z); parametreler z'ye
    /// bağlı + küçük bağımsız gürültü (tohumlu). Değerler başlangıç; kalibrasyon aimScale ile (39, Adım 3).
    /// </summary>
    public sealed class HumanPersona
    {
        public float Z;
        public int Seed;
        /// <summary>Halkayı hedefe getirmede ekranda hata (mm, sabit hedef, sakin an; Gauss σ).</summary>
        public float AimSdMm;
        /// <summary>Bırakırken sürükleme vektörüne titreme (mm, σ).</summary>
        public float ReleaseJitterMm;
        /// <summary>Hazır zarı fark etme (sn, oyun zamanı).</summary>
        public float ReactBase;
        /// <summary>Hick–Hyman eğimi (sn / bit; görünen düşman sayısıyla).</summary>
        public float HickB;
        /// <summary>Sürükleme süresi (sn).</summary>
        public float DragTime;
        /// <summary>Dikkat kayması olasılığı (karar başına; 0.5–1.5 sn ek).</summary>
        public float LapseP;
        /// <summary>Hareket edenin önüne atma payı (tam deneyimde; 0 = hiç).</summary>
        public float LeadMax;
        /// <summary>Öğrenme süresi (seviye; k = 1 − e^(−c/τ)).</summary>
        public float LearnTau;
        /// <summary>Hedef ve kart seçiminde softmax sıcaklığı (büyük = rastgele).</summary>
        public float SelectTemp;
        /// <summary>Hazırlıkta "Start now"a basma olasılığı.</summary>
        public float Impatience;
        /// <summary>Dükkanda bu can oranının altında onarım.</summary>
        public float RepairBelow;

        public static HumanPersona FromZ(float z, int seed, float aimScale = 1f)
        {
            var rng = new System.Random(seed);
            float N(float sd) => Mathf.Exp(sd * Gauss(rng));
            return new HumanPersona
            {
                Z = z,
                Seed = seed,
                AimSdMm = aimScale * 1.6f * Mathf.Exp(-0.35f * z) * N(0.1f),
                ReleaseJitterMm = 0.6f * Mathf.Exp(-0.3f * z) * N(0.1f),
                ReactBase = 0.35f * Mathf.Exp(-0.15f * z) * N(0.1f),
                HickB = 0.15f * Mathf.Exp(-0.15f * z) * N(0.1f),
                DragTime = 0.5f * Mathf.Exp(-0.2f * z) * N(0.1f),
                LapseP = Mathf.Clamp(0.06f * Mathf.Exp(-0.5f * z), 0.01f, 0.25f),
                LeadMax = Mathf.Clamp(0.3f + 0.2f * z, 0f, 0.7f),
                LearnTau = Mathf.Clamp(3f * Mathf.Exp(-0.3f * z) * N(0.1f), 1f, 8f),
                SelectTemp = 0.6f * Mathf.Exp(-0.35f * z),
                Impatience = Mathf.Clamp01(0.5f + 0.2f * z),
                RepairBelow = 0.55f
            };
        }

        public string Describe()
        {
            var inv = CultureInfo.InvariantCulture;
            return string.Format(inv, "z {0:0.00} aim {1:0.00}mm jit {2:0.00}mm rt {3:0.00}s hick {4:0.00}s drag {5:0.00}s lapse {6:0.00} lead {7:0.00} tau {8:0.0} temp {9:0.00}",
                Z, AimSdMm, ReleaseJitterMm, ReactBase, HickB, DragTime, LapseP, LeadMax, LearnTau, SelectTemp);
        }

        public static float Gauss(System.Random rng)
        {
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(System.Math.Max(1e-9, u1))) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }
    }

    /// <summary>
    /// Yalnız editör (39): seviye N'ye gelen oyuncunun her mekaniği daha önceki kaç seviyede gördüğü (kampanya sırası; her
    /// seviye bir kez). Uçan / menzilli / rüzgâr kalkanı düşmanın kadrosundan, buz / baca gezegenden.
    /// </summary>
    public static class HumanKnowledge
    {
        public const int Count = 7;

        public static float[] PriorExposure(CampaignConfig c, int levelNumber)
        {
            var e = new float[Count];
            if (c == null) return e;
            for (int n = 1; n < levelNumber; n++)
            {
                var r = c.FromNumber(n);
                if (!r.IsValid) continue;
                var lv = c.Level(r);
                var pl = c.Planet(r.planet);
                e[(int)HumanMech.General] += 1f;
                e[(int)HumanMech.Crowd] += 1f;
                for (int m = 1; m < Count; m++)
                    if (m != (int)HumanMech.Crowd && Has(lv, pl, (HumanMech)m)) e[m] += 1f;
            }
            return e;
        }

        public static bool Has(LevelConfig lv, PlanetConfig pl, HumanMech m)
        {
            switch (m)
            {
                case HumanMech.General:
                case HumanMech.Crowd: return true;
                case HumanMech.Ice: return IsPlanet(pl, "frost");
                case HumanMech.Vent: return IsPlanet(pl, "volcan");
            }
            if (lv == null || lv.sections == null) return false;
            foreach (var s in lv.sections)
            {
                if (s == null) continue;
                if (AnyIn(s.roster, m)) return true;
                if (s.waves == null) continue;
                foreach (var w in s.waves)
                {
                    if (w == null) continue;
                    if (AnyIn(w.enemies, m)) return true;
                    if (w.elites != null) foreach (var el in w.elites) if (Matches(el, m)) return true;
                }
            }
            return false;
        }

        private static bool AnyIn(WaveEnemyEntry[] list, HumanMech m)
        {
            if (list == null) return false;
            foreach (var x in list) if (x.weight > 0f && Matches(x.enemy, m)) return true;
            return false;
        }

        public static bool Matches(EnemyConfig e, HumanMech m)
        {
            if (e == null) return false;
            switch (m)
            {
                case HumanMech.Flyer: return e.isFlying;
                case HumanMech.Ranged: return e.IsRanged;
                case HumanMech.WindShield: return e.windShieldRadius > 0f;
            }
            return false;
        }

        private static bool IsPlanet(PlanetConfig pl, string key)
        {
            if (pl == null) return false;
            string s = ((pl.id ?? "") + " " + (pl.displayName ?? "")).ToLowerInvariant();
            return s.Contains(key);
        }
    }
}
#endif
