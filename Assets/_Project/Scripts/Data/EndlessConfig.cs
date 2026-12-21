using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>
    /// 49 (Design Session #49): sonsuz modun sayıları. Arena = gezegen (çevresi, kuralı, düşmanları); oyuncu seçer, ulaşılan
    /// gezegenler açık (K1, K2). Zorluk yavaş yavaş artar, boss yok (K3); ödül yok, yalnız rekor (K4). Dalgalar
    /// <see cref="DiceSiege.Waves.EndlessWaves"/>'te bu sayılarla ve gezegenin seviyelerindeki kadrolarla kurulur.
    /// Sayılar ilk değerler (botlarla ayarlanır). <see cref="enabled"/> kapalıysa sonsuz görünmez (final sürüme yetişmezse).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Endless Config", fileName = "EndlessConfig")]
    public class EndlessConfig : ScriptableObject
    {
        [Tooltip("Kapalıysa ana ekranda SONSUZ sekmesi görünmez, sonsuz başlatılamaz.")]
        public bool enabled = true;

        [Header("Ritim")]
        [Tooltip("Bir bölümdeki dalga sayısı: bölümün son dalgası büyük dalga (elitlerle), ardından büyük draft.")]
        [Min(2)] public int wavesPerSection = 5;
        [Tooltip("Draft'ın doluluk eğrisi için sayılan dalga sayısı (seviyelerdeki 'toplam dalga'nın yerine): zarlar bu kadar " +
                 "dalgada dolar, sonra birleştirme / yükseltme / eşya.")]
        [Min(1)] public int fillWaves = 9;
        [Tooltip("Düşman kadrosu bu kadar dalgada bir sonraki seviyeninkine geçer (gezegenin seviyeleri sırayla: kampanyadaki " +
                 "tanıtım sırası). Boss seviyesi sayılmaz.")]
        [Min(1)] public int wavesPerRosterStep = 3;

        [Header("Bütçe (düşman sayısı)")]
        [Tooltip("Dalga bütçesi = taban + dalga × artış (maliyet: Infantry 5, Raider 7, Flying Courier 12, Tank 30). Sahada üst " +
                 "sınır olduğu için büyük bütçe dalgayı yoğunlaştırmaz, uzatır.")]
        [Min(1f)] public float baseBudget = 20f;
        [Min(0f)] public float budgetPerWave = 10f;
        [Tooltip("Büyük dalganın bütçe ve grup çarpanı (bot ölçümü: ×1.5 / ×1.5'le ölümlerin 10'da 9'u büyük dalgadaydı).")]
        [Min(1f)] public float hugeBudgetScale = 1.3f;
        [Min(1f)] public float hugeGroupScale = 1.25f;

        [Header("Can ve hız")]
        [Tooltip("İlk dalganın can çarpanı = gezegenin normal seviyelerindeki en düşük can çarpanı × bu.")]
        [Min(0.1f)] public float startHpScale = 1f;
        [Tooltip("Her dalgada can çarpanı (bileşik): 1.07 → 10. dalga ×1.84, 20. ×3.6, 30. ×7.1 (ilk bot ölçümünde 1.04 güçlü botu 40. dalgaya, ~40 dk taşıdı).")]
        [Min(1f)] public float hpGrowth = 1.07f;
        [Tooltip("Yürüyüş temposu (seviyelerdeki 27 rampası gibi: bölüm 1 0.85, 2 0.93, 3 1): ilk dalga bu; paceWaves. dalgada 1'e çıkar.")]
        [Range(0.5f, 1f)] public float startPace = 0.85f;
        [Min(1)] public int paceWaves = 9;
        [Tooltip("İlk dalganın hızı = gezegenin ilk seviyesinin hız çarpanı; her dalga + bu.")]
        [Min(0f)] public float speedPerWave = 0.01f;
        [Tooltip("Hızın tavanı = gezegenin seviyelerindeki en yüksek hız çarpanı + bu.")]
        [Min(0f)] public float speedCapOverMax = 0.1f;

        [Header("Elitler")]
        [Tooltip("Büyük dalgadaki elit sayısı: 1 + (dalga − ilk büyük dalga) / bu (5. dalga 1, 15. 2, 25. 3…). Elitler o ana kadar " +
                 "tanıtılanlardan sırayla; ilk iki büyük dalga ilk elitle (Elite Infantry), ikincisi (Elite Shield Tank) 15. dalgadan.")]
        [Min(1)] public int wavesPerExtraElite = 10;
        [Min(1)] public int maxElites = 6;

        /// <summary>Normal dalganın bütçesi (büyük dalga çarpanı hariç).</summary>
        public float BudgetAt(int wave) => baseBudget + budgetPerWave * Mathf.Max(1, wave);

        /// <summary>Dalganın yürüyüş temposu (WaveRecipe.speedScale → EnemyManager.SetPace): startPace'ten paceWaves. dalgada 1'e.</summary>
        public float PaceAt(int wave) => Mathf.Lerp(startPace, 1f, (Mathf.Max(1, wave) - 1) / (float)Mathf.Max(1, paceWaves - 1));

        /// <summary>Dalganın bölümün son (büyük) dalgası olup olmadığı.</summary>
        public bool IsHuge(int wave) => wave > 0 && wave % Mathf.Max(2, wavesPerSection) == 0;

        /// <summary>Büyük dalgadaki elit sayısı.</summary>
        public int ElitesAt(int wave)
        {
            if (!IsHuge(wave)) return 0;
            int first = Mathf.Max(2, wavesPerSection);
            return Mathf.Clamp(1 + (wave - first) / Mathf.Max(1, wavesPerExtraElite), 0, Mathf.Max(0, maxElites));
        }
    }
}
