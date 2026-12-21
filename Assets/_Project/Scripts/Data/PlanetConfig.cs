using System;
using UnityEngine;

namespace DiceSiege.Data
{
    /// <summary>27 (K8): gezegende bir düşmanın canı (PlanetConfig.enemyHp).</summary>
    [Serializable]
    public class EnemyHpOverride
    {
        public EnemyConfig enemy;
        [Tooltip("Can (0: config'teki).")]
        [Min(0f)] public float hp;
        [Tooltip("75 (Ö1): bu gezegende dalga bütçesindeki maliyeti (0: config'teki budgetCost). Düşük maliyet = aynı bütçeyle daha çok düşman.")]
        [Min(0)] public int budgetCost;
        [Tooltip("75 (Ö1): bu gezegende öldürme altını (0: config'teki goldReward). Sayı artınca dükkân ekonomisi şişmesin diye.")]
        [Min(0f)] public float gold;
    }

    /// <summary>Dalga akışı (12'de arenadaydı; 24'te gezegenin, seviyeler paylaşır).</summary>
    [Serializable]
    public class LevelFlow
    {
        [Tooltip("Koşu başında ilk dalgaya kadar (sn).")]
        public float firstWaveDelay = 3f;
        [Tooltip("Dalga arası hazırlık (sn). Design Session #10: 10. 32 (geliştirici: \"3 sn panel, zar kilitli\"): 3.")]
        public float prepDuration = 3f;
        [Tooltip("Bir gruptaki düşman sayısı (büyük dalgada groupScale ile büyür).")]
        public int groupSizeMin = 3;
        public int groupSizeMax = 5;
        [Tooltip("Gruplar arası süre (sn).")]
        public float groupIntervalMin = 3f;
        public float groupIntervalMax = 5f;
        [Tooltip("Aynı anda en fazla bu kadar düşman (GDD performans tavanı). Doluysa spawner bekler.")]
        public int maxAlive = 50;
    }

    /// <summary>
    /// Bir gezegen (24, Design Session #24, Karar 1: gezegen = bölüm). Çevre (18), gezegen kuralı (18 K3), varsayılan yerleşim /
    /// düşman şeridi / buff ayarı / akış ve sıralı seviyeler (Karar 2: 8; 4. elit, 8. boss). Günlük Meydan Okuma: aynı seviyeler +
    /// `challengeRules` + basamak çarpanları (TierConfig; 75 / 2.1: kampanyadaki Hazard modu silindi, kurallar Meydan Okuma'da).
    /// Kodsuz yeni gezegen: yeni varlık + seviyeleri + kampanyaya ekleme.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Planet Config", fileName = "Planet")]
    public class PlanetConfig : ScriptableObject
    {
        [Header("Kimlik")]
        [Tooltip("Kayıttaki ve USS'teki anahtar (Menu.uss → .planet--<id>).")]
        public string id = "home";
        public string displayName = "Home Moon";

        [Header("Gezegen ekranı (21)")]
        [Tooltip("Haritada ve panelde gösterilen kural / fark (kısa, İngilizce, büyük harf). Boş: \"NO PLANET RULE\".")]
        public string planetRule;
        [Tooltip("30 (ilk açılış, K8): gezegenin ilk seviyesinde, tanıtım kartı kalkınca kuralın üstünde bir kez çıkan işaret (en çok 4 kelime). Boş: yok.")]
        public string ftueTip;

        [Header("Çevre (18)")]
        [Tooltip("Gezegenin görsel çevresi ve ışığı. Boş: sahnedeki çevre olduğu gibi kalır.")]
        public ArenaEnvironment environment;
        [Tooltip("38: koşu sürerken çalan ortam sesi döngüsü (MusicPlayer; efekt düzeyiyle). Boş: yok.")]
        public AudioClip ambient;

        [Header("Fizik (25, Crystal Rock)")]
        [Tooltip("Zarın yerçekimi çarpanı (0: 1). Crystal Rock: düşük yerçekimi. Düşmanlar etkilenmez (PlanetPhysics).")]
        [Min(0f)] public float diceGravityScale;
        [Tooltip("Atış hızı çarpanı (0: 1): düşük yerçekiminde zar fazla uzağa gitmesin.")]
        [Min(0f)] public float throwSpeedScale;
        [Tooltip("Kılavuzun yerdeki kuyruğunun boy çarpanı (0: 1; ölçümle ayarlanır).")]
        [Min(0f)] public float guideTailScale;
        [Tooltip("Düşman savrulması çarpanı (0: 1): mesafe ×, sıçrama ×², süre ×.")]
        [Min(0f)] public float knockbackScale;

        [Header("Varsayılanlar (seviye boş bırakırsa)")]
        [Tooltip("[Arena] altına kurulur. Boş: sadece masa.")]
        public GameObject layoutPrefab;
        [Tooltip("Düşman şeridinin yarı genişliği (m, ±x). 0: arena genişliği.")]
        [Min(0f)] public float enemyLaneHalfWidth;
        [Tooltip("Boşsa varsayılan buff ayarı.")]
        public BuffSpawnConfig buffs;
        public LevelFlow flow = new LevelFlow();

        [Header("Seviyeler (Karar 2)")]
        [Tooltip("Sırayla; sonuncusu boss seviyesi.")]
        public LevelConfig[] levels;

        [Header("Meydan Okuma kuralları")]
        [Tooltip("Günlük Meydan Okuma'da bu gezegenin seviyelerine eklenen kurallar (eski adı Hazard kuralları). Boş: basamak yok.")]
        [UnityEngine.Serialization.FormerlySerializedAs("hazardRules")]
        public ArenaRule[] challengeRules;

        [Header("Zorluk basamağı (27, K8)")]
        [Tooltip("Bu gezegende düşmanın canı (EnemyConfig.maxHp yerine). Düşman düşman, çarpma eşiklerine göre seçilir " +
                 "(zar çarpması 10: Infantry 20 = 2 çarpma, 21 = 3). Boss dahil (K6). Boş: config'teki.")]
        public EnemyHpOverride[] enemyHp;
        [Tooltip("Düşmanların yürüme hızı çarpanı (kuralların çarpanıyla çarpılır). 0: 1.")]
        [Min(0f)] public float enemySpeedScale;

        [Header("Ödül (27)")]
        [Tooltip("Boss'u (son seviye) normal versiyonda geçilince elde kalıcı olarak kaç zar daha olur (27: 3. ve 4. zar " +
                 "Market'ten boss ödülüne geçti; 3. zar Frost Moon, 4. zar Crystal Rock). 0: ödül yok.")]
        [Min(0)] public int bossDiceReward;
        [Tooltip("28 (Design Session #28, K5): bu gezegende kazanılan kristalin çarpanı (seviye ödülü + yıldız sandıkları). " +
                 "Sonraki gezegenlerde Market katmanı pahalanıyor (zar sayısı da artıyor); ana yol katmanın ~%75'ini karşılasın. 0: 1.")]
        [Min(0f)] public float crystalScale;
        [Tooltip("28 (Design Session #28, K7): boss'un ilk geçişinde verilen Flux. Home Moon 120 = ilk kalıcı yüz bedava (K8).")]
        [Min(0)] public int bossFlux;

        /// <summary>28: kristal çarpanı (0 → 1).</summary>
        public float CrystalScale => crystalScale > 0f ? crystalScale : 1f;

        /// <summary>Yürüme hızı çarpanı (0 → 1).</summary>
        public float EnemySpeedScale => enemySpeedScale > 0f ? enemySpeedScale : 1f;

        public int LevelCount => levels != null ? levels.Length : 0;

        public LevelConfig Level(int index) => levels != null && index >= 0 && index < levels.Length ? levels[index] : null;

        /// <summary>Seviyenin bu gezegendeki sırası (0'dan); yoksa −1.</summary>
        public int IndexOf(LevelConfig level)
        {
            if (levels == null || level == null) return -1;
            for (int i = 0; i < levels.Length; i++) if (levels[i] == level) return i;
            return -1;
        }

        /// <summary>Son seviye (boss).</summary>
        public LevelConfig BossLevel => LevelCount > 0 ? levels[levels.Length - 1] : null;

        /// <summary>Gezegendeki en fazla yıldız (seviye × 3).</summary>
        public int MaxStars => LevelCount * 3;

        /// <summary>Meydan Okuma kuralları var mı (yoksa basamak 0'a iner).</summary>
        public bool HasChallengeRules => ArenaRuleText.Any(challengeRules);
    }
}
