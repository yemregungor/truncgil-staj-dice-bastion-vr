using DiceSiege.Data.Faces;
using DiceSiege.Data.Items;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>Seviyenin türü (24, Karar 5): gezegenin 4. seviyesi elit, 8. seviyesi boss.</summary>
    public enum LevelKind
    {
        Normal,
        /// <summary>Gezegenin ortasında ara zirve (mevcut elitlerle).</summary>
        Elite,
        /// <summary>Gezegenin son seviyesi: son dalga boss + eskort; geçilince sıradaki gezegen açılır.</summary>
        Boss
    }

    /// <summary>
    /// Bir seviye (24, Design Session #24): bir koşu = bir seviye. Gezegenin (PlanetConfig) çevresini, kuralını ve akışını paylaşır;
    /// kendi bölümleri / dalga tarifleri, zorluk değeri, özelliği (ad + açıklama + tanıtılan düşman), kuralları ve ilk geçişte
    /// açtıkları var. Önde global numara ("LEVEL 12"), arkada gezegen + seviye (Karar 6).
    /// Karar 3: bölüm sayısı seviyeye göre (Level 1 tek bölüm, Level 2 iki, sonra üç; boss seviyesi iki bölüm + boss).
    /// Karar 4: her seviyeye bir özellik (kurallar `rules`'ta, normal versiyonda da geçerli).
    /// Karar 8: yüz / eşya havuzu seviyelerle açılır (`unlockFaces`, `unlockItems`); hiçbir seviyenin açmadığı yüz baştan açık.
    /// Zorluk (geliştirici: "seviyeler gittikçe zorlaşsın az az"): dalga bütçeleri `difficulty` ile çarpılır. Sayılar cila aşamasında.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Level Config", fileName = "Level")]
    public class LevelConfig : ScriptableObject
    {
        [Header("Kimlik")]
        [Tooltip("Kayıttaki anahtar; değişirse ilerleme kaybolur.")]
        public string id = "home_moon_01";
        public LevelKind kind = LevelKind.Normal;

        [Header("Özellik (Karar 4)")]
        [Tooltip("Kısa ad, İngilizce (\"TANK WALL\"). Seviye şeridinde, tanıtım kartında ve özette.")]
        public string featureName = "Training";
        [Tooltip("Tek satır açıklama, İngilizce (tanıtım kartı ve gezegen paneli).")]
        [TextArea(1, 3)] public string featureText;
        [Tooltip("Bu seviyede tanıtılan yeni düşman (tanıtım kartında). Boş olabilir.")]
        public EnemyConfig introEnemy;

        [Header("Zorluk")]
        [Tooltip("Dalga bütçelerinin çarpanı (seviye numarasıyla az az artar, arada nefes; Meydan Okuma'nın basamak çarpanları bunun üstüne).")]
        [Min(0.1f)] public float difficulty = 1f;
        [Tooltip("27 (K8, seviye dişi): düşman canı çarpanı (gezegenin can ayarının üstüne). 0: 1.")]
        [Min(0f)] public float enemyHpScale;
        [Tooltip("27 (K8, seviye dişi): düşman hızı çarpanı (gezegenin hız basamağının üstüne). 0: 1.")]
        [Min(0f)] public float enemySpeedScale;
        [Tooltip("Seviyenin kendi kuralları (özellik: elit ×2, Core %75 …); normal ve Meydan Okuma versiyonunda geçerli.")]
        public ArenaRule[] rules;

        [Header("Dalgalar")]
        public LevelSection[] sections;

        [Header("Yerleşim (boş: gezegeninki)")]
        [Tooltip("[Arena] altına kurulur (engeller, sektirme blokları). Boş: gezegenin yerleşimi.")]
        public GameObject layoutPrefab;
        [Tooltip("Düşman şeridinin yarı genişliği (m). 0: gezegeninki.")]
        [Min(0f)] public float enemyLaneHalfWidth;

        [Header("Açılanlar (ilk geçişte, Karar 8)")]
        [Tooltip("Bu seviye ilk kez geçilince draft havuzuna giren yüzler; sıradaki seviyenin ilk draft'ında garanti gelir.")]
        public FaceConfig[] unlockFaces;
        [Tooltip("Bu seviye ilk kez geçilince havuza giren zar eşyaları.")]
        public DieItemConfig[] unlockItems;
        [Tooltip("Bu seviye ilk kez geçilince Supply Drop (koşu içi dükkan) açılır.")]
        public bool unlocksShop;

        [Header("Ödül")]
        [Tooltip("İlk geçişte kristal (dalga payı ve yıldız bonusu ayrıca).")]
        [Min(0)] public int firstClearCrystals = 20;
        [Tooltip("75 (4.4): ilk geçişte Flux (açılım boşluklarındaki ara ödül; boss Flux'u PlanetConfig'te ayrı).")]
        [Min(0)] public int firstClearFlux;
        [Tooltip("75 (4.4): ilk geçişte Hangar yuvasının bu seviyesi açılır (2 ya da 3; 0: yok). Yükseltme Flux'la, Hangar'da.")]
        [Range(0, 3)] public int unlocksHangarSlot;
        [Tooltip("75 (1b): kristal hesabındaki dalga sayısı (seviye kısaltılmadan önceki). Dalga payı bu sayıya göre ölçeklenir: " +
                 "kısalan seviyede seviye başı kristal aynı kalır. 0: gerçek dalga sayısı.")]
        [Min(0)] public int crystalWaves;

        [Header("Yıldız (12)")]
        [Tooltip("Kazanınca Core canı (kalkan hariç) bu oranda ya da fazlaysa 3 yıldız.")]
        [Range(0f, 1f)] public float star3HpFraction = 0.8f;
        [Tooltip("Bu oranda ya da fazlaysa 2 yıldız; altı 1 yıldız (kazanmak).")]
        [Range(0f, 1f)] public float star2HpFraction = 0.4f;

        /// <summary>Toplam dalga sayısı.</summary>
        public int WaveCount
        {
            get
            {
                int n = 0;
                if (sections != null)
                    foreach (var s in sections) if (s != null && s.waves != null) n += s.waves.Length;
                return n;
            }
        }

        public int SectionCount => sections != null ? sections.Length : 0;

        /// <summary>75 (1b): dalga payının çarpanı (crystalWaves ÷ gerçek dalga sayısı; 0 ya da dalga yoksa 1).</summary>
        public float CrystalWaveWeight
        {
            get
            {
                int n = WaveCount;
                return crystalWaves > 0 && n > 0 ? (float)crystalWaves / n : 1f;
            }
        }

        public bool IsBoss => kind == LevelKind.Boss;

        /// <summary>27: düşman canı çarpanı (0 → 1).</summary>
        public float EnemyHpScale => enemyHpScale > 0f ? enemyHpScale : 1f;
        /// <summary>27: düşman hızı çarpanı (0 → 1).</summary>
        public float EnemySpeedScale => enemySpeedScale > 0f ? enemySpeedScale : 1f;

        /// <summary>1'den başlayan dalga numarasının bölümü (1'den), bölümdeki sırası (1'den) ve tarifi. Yoksa false.</summary>
        public bool TryGetWave(int wave, out int section, out int indexInSection, out WaveRecipe recipe)
        {
            section = 0;
            indexInSection = 0;
            recipe = null;
            if (sections == null || wave < 1) return false;
            int n = wave;
            for (int s = 0; s < sections.Length; s++)
            {
                var sec = sections[s];
                int count = sec != null && sec.waves != null ? sec.waves.Length : 0;
                if (n <= count)
                {
                    section = s + 1;
                    indexInSection = n;
                    recipe = sec.waves[n - 1];
                    return recipe != null;
                }
                n -= count;
            }
            return false;
        }

        /// <summary>Bölümdeki dalga sayısı (bölüm 1'den).</summary>
        public int WavesInSection(int section)
        {
            if (sections == null || section < 1 || section > sections.Length || sections[section - 1] == null) return 0;
            var w = sections[section - 1].waves;
            return w != null ? w.Length : 0;
        }

        /// <summary>Dalganın kadrosu: tarifinki, yoksa bölümünki.</summary>
        public WaveEnemyEntry[] RosterFor(int wave)
        {
            if (!TryGetWave(wave, out int section, out _, out var recipe)) return null;
            if (recipe.enemies != null && recipe.enemies.Length > 0) return recipe.enemies;
            return sections[section - 1].roster;
        }

        /// <summary>Kazanılan koşunun yıldızı (1–3): bitişteki Core canı oranına göre (kalkan sayılmaz).</summary>
        public int StarsFor(float hpFraction)
        {
            if (hpFraction >= star3HpFraction) return 3;
            if (hpFraction >= star2HpFraction) return 2;
            return 1;
        }

        /// <summary>Seviyenin kurallarının yazıları, ayraçla. Kural yoksa boş.</summary>
        public string RulesText(string separator = "  ·  ") => ArenaRuleText.Join(rules, separator);
    }

    /// <summary>Kural listelerinin ekrandaki yazısı (seviye, gezegenin Meydan Okuma kuralları).</summary>
    public static class ArenaRuleText
    {
        public static string Join(ArenaRule[] rules, string separator = "  ·  ")
        {
            if (rules == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var r in rules)
            {
                if (r == null || string.IsNullOrEmpty(r.label)) continue;
                if (sb.Length > 0) sb.Append(separator);
                sb.Append(DiceSiege.Core.Loc.T(r.label));   // 33
            }
            return sb.ToString();
        }

        public static bool Any(ArenaRule[] rules)
        {
            if (rules == null) return false;
            foreach (var r in rules) if (r != null) return true;
            return false;
        }
    }
}
