using DiceSiege.Enemies;
using UnityEngine;

namespace DiceSiege.Data
{
    public enum EnemyMovement { Straight, Zigzag }

    /// <summary>
    /// Bir düşman tipinin değerleri. Sayılar GDD Ek A'dan. Kuşatma değerleri GDD'de yok:
    /// Design Session #2'de başlangıç olarak seçildi (vuruş hasarı = bütçe maliyeti).
    /// Hareket, uçuş, direnç ve kalkan: Design Session #4.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Enemy Config", fileName = "EnemyConfig")]
    public class EnemyConfig : ScriptableObject
    {
        [Header("Kimlik")]
        public string id = "infantry";
        public string displayName = "Infantry";
        public Enemy prefab;
        [Tooltip("30 (ilk açılış, K8): ilk görünüşünde üstünde bir kez çıkan işaret (en çok 4 kelime, İngilizce, büyük harf). Boş: yok.")]
        public string ftueTip;
        [Tooltip("Havuzda önceden oluşturulan adet.")]
        public int poolSize = 20;

        [Header("Savaş")]
        public float maxHp = 20f;
        [Tooltip("Kaleye doğru ilerleme hızı (birim/sn). Zigzag'da yan hareket buna eklenir.")]
        public float moveSpeed = 1f;
        [Tooltip("Dalga bütçesindeki maliyeti.")]
        public int budgetCost = 5;
        public int goldReward = 3;
        [Tooltip("Ölünce ek altın (GDD: Flying Courier +10). Altın sistemi gelince kullanılacak.")]
        public int bonusGold;

        [Header("Hareket")]
        public EnemyMovement movement = EnemyMovement.Straight;
        [Tooltip("Zigzag: yana sapma (m, ±).")]
        public float zigzagAmplitude = 1f;
        [Tooltip("Zigzag: bir tam gidiş-dönüşün ilerleme mesafesi (m).")]
        public float zigzagWavelength = 6f;

        [Header("Uçuş")]
        [Tooltip("Uçar: gövde hoverHeight'ta, zarın doğrudan çarpması için o yükseklikten geçmesi gerekir. " +
                 "19: yüz etkileri (Frost Nova, Acid Cloud, Vortex dahil) artık uçanları da etkiliyor.")]
        public bool isFlying;
        [Tooltip("Gövdenin altının zeminden yüksekliği (m). Pivot zeminde kalır.")]
        public float hoverHeight;

        [Header("Direnç")]
        [Tooltip("Savrulma mesafesini bu oranda azaltır (0: tam savrulur, 1: hiç).")]
        [Range(0f, 1f)] public float knockbackResistance;
        [Tooltip("Ön kalkan: önden gelen mermi hasarını bu oranda keser (GDD Shield Tank: 0.5).")]
        [Range(0f, 1f)] public float frontShieldReduction;
        [Tooltip("Kalkanın kapsadığı açı (derece, toplam).")]
        public float frontShieldArcDeg = 120f;

        [Header("Soğuk (25)")]
        [Tooltip("Soğuk direnci: donma süresi ve Glacier yavaşlatması bu oranda azalır (0: tam etkilenir, 1: hiç; " +
                 "Shardback 1, Frost Infantry 0.5). Frost Nova'nın hasarı yine işler.")]
        [Range(0f, 1f)] public float freezeResistance;

        [Header("Ateş (25, Volcanic World)")]
        [Tooltip("Ateş direnci: lav bacasının yakması bu oranda azalır (0: tam yanar, 1: hiç; Magma Hound, Molten Raider).")]
        [Range(0f, 1f)] public float fireResistance;

        [Header("Bölünme (25)")]
        [Tooltip("Ölünce bu düşmana bölünür (Shardback → Shard). Boş: bölünmez.")]
        public EnemyConfig splitInto;
        [Tooltip("Bölününce çıkan adet.")]
        [Min(0)] public int splitCount = 2;
        [Tooltip("Parçaların yana savrulma mesafesi (m).")]
        [Min(0f)] public float splitSpread = 0.7f;

        [Header("Kristal kalkan (25, Crystal Rock)")]
        [Tooltip("Doğuşta kalkan: hasarı önce kalkan emer (Crystal Infantry). 0: yok.")]
        [Min(0f)] public float spawnShield;
        [Tooltip("Kalkan aurası (Prism Warden): her shieldAuraInterval saniyede shieldAuraRadius içindeki diğer düşmanların " +
                 "kalkanını en az bu değere çıkarır (üst üste binmez; aura verenler birbirine vermez). 0: aura yok.")]
        [Min(0f)] public float shieldAuraAmount;
        [Tooltip("Auranın yarıçapı (m; hedefin gövdesi değse yeter).")]
        [Min(0f)] public float shieldAuraRadius = 3f;
        [Tooltip("Aura aralığı (sn). İlki doğuştan yarım aralık sonra.")]
        [Min(0.1f)] public float shieldAuraInterval = 4f;

        [Header("Rüzgâr (25, Storm Giant)")]
        [Tooltip("> 0 (Gale Walker): rüzgâr kalkanı: bu yarıçaptaki (m, gövde merkezinden, yatay) havadaki zarlar dışa itilir " +
                 "(windShieldAccel); yere yakın (yuvarlanan) zara etkisiz. Kılavuz hesaba katar. 0: yok.")]
        [Min(0f)] public float windShieldRadius;
        [Tooltip("Rüzgâr kalkanının ivmesi (m/sn²; yerçekimi 29.4).")]
        [Min(0f)] public float windShieldAccel = 45f;
        [Tooltip("Rüzgâr koridorunun içinde yürüme hızı × bu (Storm Courier: 1.5, rüzgârla gider). 1: etkilenmez.")]
        [Min(0f)] public float windSpeedMultiplier = 1f;

        [Header("Ölüm patlaması (25, Magma Hound)")]
        [Tooltip("> 0: ölünce patlar (efekt her yerde); barikata bu mesafeden (m, kuşatma hattından) yakınken öldüyse barikat " +
                 "deathBlastDamage alır. Uzakta öldürmek güvenli. 0: patlamaz.")]
        [Min(0f)] public float deathBlastRange;
        [Tooltip("Barikata verdiği hasar.")]
        [Min(0f)] public float deathBlastDamage;
        [Tooltip("Patlama efekti.")]
        public FxCue deathBlastCue;
        [Tooltip("Efektin yarıçapı (m, yalnız görsel).")]
        [Min(0f)] public float deathBlastRadius = 1.2f;
        public Color deathBlastColor = new Color(1f, 0.55f, 0.15f, 1f);

        [Header("Kuşatma")]
        [Tooltip("Kale duvarında her vuruşta verdiği hasar.")]
        public float siegeDamage = 5f;
        [Tooltip("Vuruşlar arası süre (sn). İlk vuruş duvara vardıktan bu kadar sonra.")]
        public float siegeInterval = 2f;

        [Header("Menzilli saldırı (19)")]
        [Tooltip("0: barikata gelip vurur. > 0: kuşatma hattının bu kadar (m) önünde durur ve ateş eder.")]
        [Min(0f)] public float attackRange;
        [Tooltip("Menzilli: bir kuşatma aralığındaki atış sayısı; atış başına hasar = siegeDamage / atış sayısı. " +
                 "Atışlar sırayla sol / sağ namludan (Attack klibiyle aynı anlarda).")]
        [Min(1)] public int shotsPerSiege = 1;
        [Tooltip("Menzilli: ilk atışın kuşatma başından sonraki anı (sn); sonrakiler siegeInterval / atış sayısı arayla.")]
        [Min(0f)] public float shotPhase;
        [Tooltip("Menzilli: sol namlu ağzı, düşmanın yerel uzayında (x sağ / sol için işaret değiştirir; z ileri).")]
        public Vector3 muzzleOffset = new Vector3(0.5f, 2f, 0.4f);
        [Tooltip("Menzilli: atış çizgisinin rengi.")]
        public Color shotColor = new Color(0.72f, 0.45f, 1f, 1f);
        [Tooltip("Menzilli: atışın barikata değdiği yerde (kıvılcım + ses).")]
        public FxCue shotHitCue;

        /// <summary>Menzilli mi (barikata gelmez, ateş eder).</summary>
        public bool IsRanged => attackRange > 0f;

        [Header("Boyut (mantık için; görsel prefab'da)")]
        public float radius = 0.45f;
        [Tooltip("Gövde yüksekliği (hoverHeight'tan itibaren).")]
        public float height = 1.6f;

        /// <summary>Gövdenin tepesinin zeminden yüksekliği.</summary>
        public float TopHeight => hoverHeight + height;

        [Header("Can çubuğu (24)")]
        [Tooltip("Açık: can çubuğu hep görünür (Shield Tank, elitler). Kapalı: yalnız hasar alınca birkaç saniye (EnemyHealthBars).")]
        public bool alwaysShowHpBar;

        [Header("Boss (24)")]
        [Tooltip("Boss: HUD'da ekranın üstünde büyük can çubuğu + adı; boss dalgasının başında çıkar.")]
        public bool isBoss;
        [Tooltip("26: fazlı boss (eşikler, imza hareketleri, üç darbe; BossSystem). Boş: eski davranış (kuşatma).")]
        public DiceSiege.Data.Bosses.BossConfig boss;
    }
}
