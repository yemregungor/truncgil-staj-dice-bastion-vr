using System;
using DiceSiege.Combat;
using DiceSiege.Ads;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Data.Items;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Waves;
using UnityEngine;
using UnityEngine.Serialization;

namespace DiceSiege.Run
{
    /// <summary>28 (K11): Devam Et'in ödemesi.</summary>
    public enum ContinuePay { Ad, Flux }

    /// <summary>Koşu durumu. Duraklatma ayrı bir bayrak (IsPaused): durum değişmez, draft ve sahadaki buff'lar kalır.</summary>
    public enum RunState { Playing, Defeated, Victory, Menu }

    /// <summary>Biten koşunun özeti (12, 3b: özet ekranı; 24: seviye).</summary>
    public struct RunResult
    {
        public LevelConfig Level;
        public PlanetConfig Planet;
        public LevelRef Ref;
        /// <summary>Global seviye numarası ("LEVEL 12").</summary>
        public int Number;
        public bool Victory;
        /// <summary>Kazanınca 1–3 (Core canına göre), kaybedince 0.</summary>
        public int Stars;
        /// <summary>Bitişte Core canı oranı (kalkan hariç).</summary>
        public float HpFraction;
        public int Section, SectionCount, Wave, TotalWaves;
        public int Kills;
        public float BestHit;
        public float Seconds;
        /// <summary>Normal versiyonda seviyenin en iyi yıldızı bu koşuyla arttı.</summary>
        public bool NewBestStars;
        /// <summary>Seviye normal versiyonda ilk kez geçildi (24: açılanlar bununla).</summary>
        public bool FirstClear;
        /// <summary>Basamak: 0 normal; Meydan Okuma'da 1 Hard, 2 Very hard, 3 Extreme (75 / 2.1: kampanyada hep 0).</summary>
        public int Tier;
        /// <summary>Bu koşuyla açılan sıradaki seviye; yoksa None.</summary>
        public LevelRef UnlockedLevel;
        /// <summary>Açılan seviye yeni bir gezegenin ilki.</summary>
        public bool PlanetUnlocked;
        /// <summary>24 (Karar 8): ilk geçişle draft havuzuna giren yüzler / eşyalar; Supply Drop açıldı mı.</summary>
        public FaceConfig[] NewFaces;
        public DieItemConfig[] NewItems;
        public bool ShopUnlocked;
        /// <summary>27: boss ödülü olarak ele eklenen zar (gezegenin boss'u ilk kez geçilince; PlanetConfig.bossDiceReward).</summary>
        public int NewDice;
        /// <summary>27: NewDice varsa sonraki koşuda eldeki zar sayısı.</summary>
        public int DiceInHand;
        /// <summary>Kazanılan kristal ve kırılımı (14).</summary>
        public CrystalReward Crystals;
        /// <summary>24: bu denemede kullanılan Devam Et sayısı.</summary>
        public int Continues;
        /// <summary>75 (3.4): yenilgide son dalgadaydı (Final / Boss dalgası).</summary>
        public bool FinalWave;
        /// <summary>75 (3.4): yenilgide düşen dalgada kalan düşman (sahada + doğmayı bekleyen).</summary>
        public int WaveLeft;
        /// <summary>75 (3.4): yenilgide boss sahadaysa canı (0..1); BossAlive değilse anlamsız.</summary>
        public float BossHpLeft;
        public bool BossAlive;
        /// <summary>28 (K7): kazanılan Flux (boss'un ilk geçişi; 75 / 4.4: boşluk seviyelerinin ara ödülü de).</summary>
        public int Flux;
        /// <summary>75 (4.4): bu ilk geçişle açılan Hangar yuva seviyesi (2 / 3; 0: yok).</summary>
        public int HangarSlot;
        /// <summary>49: sonsuz koşusu (Wave = ulaşılan dalga; yıldız, kristal, açılma yok).</summary>
        public bool Endless;
        /// <summary>59: Günlük Meydan Okuma koşusu (seviye ve basamak günün; ilerleme, kristal, Flux, açılma yok).</summary>
        public bool Challenge;
        /// <summary>49: koşu başındaki rekorlar (arenanın).</summary>
        public int PrevBestWave, PrevBestKills;
        public float PrevBestHit, PrevBestSeconds;
        /// <summary>49: bu koşuyla kırılan rekorlar.</summary>
        public bool NewBestWave, NewBestKills, NewBestHit, NewBestSeconds;

        /// <summary>49: herhangi bir rekor kırıldı.</summary>
        public bool AnyEndlessRecord => Endless && (NewBestWave || NewBestKills || NewBestHit || NewBestSeconds);
    }

    /// <summary>
    /// Koşu akışı (12, 3b; Design Session #10; 24: seviyeler): ana ekran (Menu) → koşu (Playing, duraklatılabilir) → özet
    /// (Victory / Defeated) → tekrar / sıradaki seviye / ana ekran. İlk açılışta (hiç koşu yoksa) ana ekran atlanır, doğrudan Level 1.
    /// Yıldız: kazanınca bitişteki Core canına göre (LevelConfig.StarsFor). 75 (2.1): kampanyadaki Hazard modu silindi;
    /// zorluk basamakları yalnız Günlük Meydan Okuma'da (PlayChallenge). Açılma kuralları Progression'da (Level n, Level n−1
    /// geçilince; yüz / eşya / Supply Drop seviyelerle). İlerleme koşu bitince, ana ekrana dönünce, uygulama arka plana geçince ve
    /// kapanırken kaydedilir (SaveSystem; koşu ortası kayıt yok). Duraklatma: süre durur (timeScale 0), zar atılmaz;
    /// uygulama arka plana geçince ya da odak kaybolunca kendiliğinden (editörde değil). Android geri tuşu (Escape)
    /// duraklatır / devam ettirir; 32: önce açık pencereler işler (BackKey). Editörde Enter = Tekrar (özet ekranında).
    /// 14: koşu bitince kristal (CrystalRewards; kaybedince de dalga payı), kayıtta birikir; meta ağacı harcar (SpendCrystals).
    /// 24: Devam Et kancası: offerContinue açıkken Core düşünce yenilgiden önce oyun donar ve teklif açılır (ContinueOffer);
    /// arayüz (reklam / Flux, monetizasyon paketinde) AcceptContinue (Core %50, barikata yakın düşmanlar temizlenir, aynı dalgadan
    /// devam) ya da DeclineContinue (normal yenilgi) çağırır. Teklif sırasında durum Playing kalır (koşu sıfırlanmaz).
    /// 28 (Design Session #28, K7, K11): Flux (premium para; boss'un ilk geçişi, 24★ sandığı; SpendFlux). Devam Et iki türlü:
    /// reklamla (denemede maxContinues; reklam Adım 7'de, AdsAvailable) ve Flux'la (denemede fluxContinues, reklamlıdan sonra ya da
    /// reklam yokken). Teklif yalnız bir seçenek varsa açılır (ContinueScreen).
    /// Görevler için olaylar: LevelStarted, LevelEnded (sonuç kayda işlendikten sonra), Continued, ChestClaimed.
    /// 49 (sonsuz mod, Design Session #49): <see cref="PlayEndless"/> ulaşılan gezegenin arenasında sonsuz koşu başlatır. Zafer yok;
    /// koşu yenilgiyle (Devam Et teklifinden sonra) ya da menüye dönüşle biter. Ödül yok, yalnız rekor (arena başına: en iyi dalga,
    /// öldürme, en yüksek vuruş, süre; ProgressData.endless): her dalga temizlenince, uygulama arka plana geçince ve koşu bitince
    /// yazılır (K7: koşu ortası kayıt yok, rekor kalır). Sonuç LevelEnded'de Endless işaretiyle (günlük görevlere sayılmaz).
    /// </summary>
    [DefaultExecutionOrder(100)]   // diğer sistemlerin Start'ından sonra: menüde dalga akışı durmuş olsun
    public class RunController : MonoBehaviour
    {
        [SerializeField] private Castle castle;
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private DieThrower thrower;
        [Tooltip("24: seviyeyi kurar (12–23'te ArenaDirector).")]
        [SerializeField] private LevelDirector director;

        [Header("Akış (3b)")]
        [Tooltip("İlk açılışta (hiç koşu yoksa) ana ekran atlanır, doğrudan Level 1 başlar.")]
        [FormerlySerializedAs("firstLaunchStraightToArena")]
        [SerializeField] private bool firstLaunchStraightToLevel = true;
        [Tooltip("Odak kaybolunca (bildirim perdesi, arama) da duraklat. Arka plana geçince her zaman duraklar.")]
        [SerializeField] private bool pauseOnFocusLoss = true;
        [SerializeField] private bool logRuns = true;

        [Header("Ekonomi (14)")]
        [Tooltip("Kristal formülünün sayıları. Boşsa kristal kazanılmaz.")]
        [SerializeField] private EconomyConfig economy;

        [Header("Devam Et (24)")]
        [Tooltip("Core düşünce yenilgiden önce Devam Et teklifi. Arayüzü (reklam / Flux) monetizasyon paketinde; o gelene kadar kapalı " +
                 "(kapalıyken doğrudan yenilgi).")]
        [SerializeField] private bool offerContinue;
        [Tooltip("Bir denemede reklamla Devam Et sayısı (28, K11: 1; reklam Adım 7'de).")]
        [SerializeField, Min(0)] private int maxContinues = 1;
        [Tooltip("28 (K11): bir denemede Flux'la Devam Et sayısı (reklamlıdan sonra ya da reklam yokken). Fiyat EconomyConfig'te.")]
        [SerializeField, Min(0)] private int fluxContinues = 1;
        [Tooltip("Devam edince Core canı = azami × bu oran.")]
        [SerializeField, Range(0.1f, 1f)] private float continueHpFraction = 0.5f;
        [Tooltip("Devam edince kale hattına bu mesafeden (m) yakın ve kuşatan bütün düşmanlar ölür; boss ölmez, geri savrulur.")]
        [SerializeField, Min(0f)] private float continueClearDepth = 5f;
        [Tooltip("Boss'un geri savrulma mesafesi (m).")]
        [SerializeField, Min(0f)] private float continueBossPush = 6f;

        private ProgressData _progress = new ProgressData();
        private float _timeScaleBeforePause = 1f;
        private int _kills;
        private float _bestHit, _seconds;
        private bool _statsCommitted = true;
        /// <summary>55: başlamış ve sonucu analiz olayına yazılmamış koşu (bırakılırsa "quit").</summary>
        private bool _runOpen;
        private float _timeScaleBeforeOffer = 1f;

        public RunState State { get; private set; } = RunState.Menu;
        public bool IsPaused { get; private set; }
        /// <summary>Kurulu seviye (24).</summary>
        public LevelConfig Level => director != null ? director.Current : null;
        public PlanetConfig Planet => director != null ? director.Planet : null;
        /// <summary>Kurulu seviyenin yeri (gezegen + sıra).</summary>
        public LevelRef LevelRef => director != null ? director.Ref : LevelRef.None;
        /// <summary>Global seviye numarası ("LEVEL 12").</summary>
        public int LevelNumber => director != null ? director.Number : 0;
        public CampaignConfig Campaign => director != null ? director.Campaign : null;
        public LevelDirector Director => director;
        public Castle Castle => castle;
        public WaveSpawner Waves => waves;

        /// <summary>Bu koşunun öldürme sayısı, en yüksek tek vuruşu ve süresi (oyun zamanı, draft ve duraklatma hariç).</summary>
        public int Kills => _kills;
        public float BestHit => _bestHit;
        public float Seconds => _seconds;

        /// <summary>Son biten koşunun özeti (Victory / Defeated).</summary>
        public RunResult LastResult { get; private set; }
        public ProgressData Progress => _progress;
        /// <summary>İlerlemenin nereden okunduğu (test: bozuk dosya → yedek).</summary>
        public SaveSource LoadSource { get; private set; }

        /// <summary>Harcanabilir kristal (14; kayıtta).</summary>
        public int Crystals => _progress.crystals;
        /// <summary>28 (K7): premium para (kayıtta).</summary>
        public int Flux => _progress.flux;
        /// <summary>Kristal çarpanı (Adım 4: meta "kristal +%10"). 1: yok.</summary>
        public float CrystalMultiplier { get; set; } = 1f;
        /// <summary>Koşunun basamağı: 0 normal; Meydan Okuma'da 1 Hard, 2 Very hard, 3 Extreme.</summary>
        public int Tier => director != null ? director.Tier : 0;
        /// <summary>64-C: bu koşunun destek indirimi (düşman canı; 0 yok).</summary>
        public float AssistCut { get; private set; }

        /// <summary>64-C: kurulu (son oynanan) seviyede reklamla destek sunulur mu (yalnız normal basamak).</summary>
        public bool AssistAdOffer => Level != null && !IsEndless && !IsChallenge && Tier == 0 && AssistRules.AdOffer(_progress.GetLevel(Level.id));

        /// <summary>64-C: bir seviyede sıradaki koşunun destek indirimi (0 yok; ekranlar gösterir).</summary>
        public float AssistCutFor(LevelConfig lv) => lv != null ? AssistRules.Cut(_progress.GetLevel(lv.id)) : 0f;

        /// <summary>64-C: reklam izlendi: kurulu seviyede destek açılır (seviye geçilene kadar).</summary>
        public void UnlockAssist()
        {
            if (!AssistAdOffer) return;
            _progress.GetLevel(Level.id).assist = 1;
            SaveNow();
            Analytics.Event("assist_unlock", "level", LevelNumber, "planet", PlanetId(Planet));
        }
        /// <summary>Basamağın adı ("Normal", "Hard", "Very hard", "Extreme").</summary>
        public string TierName => TierConfig.NameOf(Tier);
        /// <summary>Meydan Okuma'nın en yüksek basamağı.</summary>
        public int MaxTier => director != null ? director.MaxTier : 1;
        public EconomyConfig Economy => economy;

        // ------------------------------------------------------------------ 49: sonsuz mod

        /// <summary>49: kurulu koşu sonsuz.</summary>
        public bool IsEndless => director != null && director.IsEndless;
        /// <summary>59: şu anki (ya da son) koşu Günlük Meydan Okuma mı.</summary>
        public bool IsChallenge { get; private set; }
        /// <summary>49: sonsuz mod var ve açık (EndlessConfig.enabled).</summary>
        public bool EndlessAvailable => director != null && director.EndlessAvailable;
        /// <summary>49: sonsuzun arenası (gezegenin sırası); sonsuz değilse −1.</summary>
        public int EndlessPlanet => director != null ? director.EndlessPlanet : -1;
        /// <summary>49: gezegenin sonsuzu açık mı (K2: ulaşılan gezegenler).</summary>
        public bool IsEndlessUnlocked(int planet) => EndlessAvailable && Progression.IsPlanetUnlocked(Campaign, _progress, planet);
        /// <summary>49: gezegenin sonsuz rekorları; hiç oynanmadıysa null.</summary>
        public EndlessRecord EndlessRecordFor(int planet)
        {
            var pl = Campaign != null ? Campaign.Planet(planet) : null;
            return pl != null ? _progress.FindEndless(pl.id) : null;
        }
        /// <summary>49: bu koşunun başındaki en iyi dalga (HUD: rekor satırı, YENİ REKOR).</summary>
        public int EndlessBestAtStart => _endlessStart.bestWave;
        private EndlessRecord _endlessStart = new EndlessRecord();

        public event Action<RunState> StateChanged;
        /// <summary>Kristal değişti (koşu sonu, meta alımı).</summary>
        public event Action CrystalsChanged;
        /// <summary>28: Flux değişti (boss, sandık, Hangar alımı, Devam Et).</summary>
        public event Action FluxChanged;
        /// <summary>Koşu başlıyor: sistemler sıfırlanmadan önce (14: meta etkileri burada uygulanır, kale yeni azamiyle dolar).</summary>
        public event Action RunStarting;
        /// <summary>(duraklatıldı mı) Duraklatma durumu değişti; State değişmez.</summary>
        public event Action<bool> PauseChanged;

        // 24: görevler ve Devam Et
        /// <summary>Seviye başladı (seviye, basamak); StateChanged(Playing)'den sonra.</summary>
        public event Action<LevelRef, int> LevelStarted;
        /// <summary>Seviye bitti (zafer ya da kesin yenilgi); sonuç kayda işlendikten sonra. Yıldız, açılanlar sonuçta.</summary>
        public event Action<RunResult> LevelEnded;
        /// <summary>Core düştü, Devam Et teklifi açıldı (oyun donuk). Arayüz AcceptContinue ya da DeclineContinue çağırır.</summary>
        public event Action ContinueOffer;
        /// <summary>Devam Et kabul edildi, koşu aynı dalgadan sürüyor.</summary>
        public event Action Continued;
        /// <summary>Yıldız sandığı açıldı (gezegen, kristal).</summary>
        public event Action<int, int> ChestClaimed;

        /// <summary>Devam Et teklifi açık (oyun donuk; durum Playing).</summary>
        public bool ContinuePending { get; private set; }
        /// <summary>Bu denemede kullanılan Devam Et sayısı (reklam + Flux).</summary>
        public int ContinuesUsed => AdContinuesUsed + FluxContinuesUsed;
        /// <summary>28: bu denemede reklamla / Flux'la kullanılan Devam Et.</summary>
        public int AdContinuesUsed { get; private set; }
        public int FluxContinuesUsed { get; private set; }
        /// <summary>
        /// 46 (Adım 5): bu oturumda reklam var mı (reklam servisi kurulu; bot koşularında kapalı). Reklamın şu an hazır olup
        /// olmadığından bağımsız: hazır değilse düğme soluk görünür ("İnternet gerekli" / "Reklam yükleniyor").
        /// </summary>
        public bool AdsAvailable => AdService.Instance != null && !AdService.Disabled;
        /// <summary>46 (Adım 5): yerin reklamı şu an gösterilebilir mi.</summary>
        public static bool AdReady(AdPlacement p) => AdService.Instance != null && !AdService.Disabled && AdService.Instance.IsReady(p);
        /// <summary>28: Flux'la Devam Et'in fiyatı.</summary>
        public int ContinueFluxPrice => economy != null ? Mathf.Max(0, economy.continueFluxPrice) : 30;
        /// <summary>28 (K11) + 46 (Adım 5): bu denemede reklamlı Devam Et hakkı kaldı (reklam hazır olmayabilir: düğme soluk).</summary>
        public bool AdContinueLeft => AdsAvailable && AdContinuesUsed < maxContinues;
        /// <summary>28 (K11): reklamlı Devam Et hakkı var ve reklam hazır.</summary>
        public bool CanAdContinue => AdContinueLeft && AdReady(AdPlacement.Continue);
        /// <summary>
        /// 28 (K11) + 46 (Adım 5; geliştirici: "ilkinde reklam izleyerek ikinci de flux"): Flux'la Devam Et hakkı var: reklamlı
        /// kullanıldıysa, reklam yoksa ya da teklif açılırken reklam hazır değildiyse / gösterilemediyse (çevrimdışı oyun açık). Flux
        /// yetmeyebilir.
        /// </summary>
        public bool CanFluxContinue => FluxContinuesUsed < fluxContinues
                                       && (!AdContinueLeft || (ContinuePending ? _fluxOpenedThisOffer : !CanAdContinue));
        /// <summary>28: Flux'la Devam Et hakkı var ve Flux yetiyor.</summary>
        public bool CanAffordFluxContinue => CanFluxContinue && Flux >= ContinueFluxPrice;
        /// <summary>Core düşerse teklif açılır mı (açık ve bir seçenek var: reklam hazır ya da Flux yetiyor).</summary>
        /// <remarks>
        /// 53 (geliştirici: "İlk seviyelerden itibaren ölünce reklam izleme çıksın ilk seçenek olarak sonra flux harcansın"):
        /// reklamlı hak kaldıysa reklam hazır olmasa da teklif açılır (düğme "Reklam yükleniyor" / "İnternet gerekli", teklif
        /// açıkken yüklenir); önce reklam hazır değilse ve Flux yetmiyorsa teklif hiç açılmıyordu (L3, zayıf internet).
        /// </remarks>
        public bool CanOfferContinue => offerContinue && (AdContinueLeft || CanAffordFluxContinue);
        /// <summary>Test / arayüz: teklifi aç / kapat (monetizasyon paketi gelince sahnede açılacak).</summary>
        public bool OfferContinueEnabled { get => offerContinue; set => offerContinue = value; }

        private bool _fluxOpenedThisOffer;   // 46 (Adım 5): teklif açılırken reklam hazır değildi (ya da sonra gösterilemedi)

        /// <summary>72: Level 1 geçildi (rıza soruları bundan sonra; geliştirici: "ilk seviyeden sonra sorsun").</summary>
        public bool FirstLevelCleared
        {
            get
            {
                var c = Campaign;
                if (c == null || _progress == null) return false;
                var lv = c.Level(c.FromNumber(1));
                return lv != null && Progression.IsCleared(_progress, lv);
            }
        }

        /// <summary>46 (Adım 6): Level 1–3 geçildi (geçiş reklamı ancak bundan sonra).</summary>
        public bool EarlyLevelsCleared
        {
            get
            {
                var c = Campaign;
                if (c == null || _progress == null) return false;
                var lv = c.Level(c.FromNumber(InterstitialPolicy.ProtectedLevels));
                return lv != null && Progression.IsCleared(_progress, lv);
            }
        }

        /// <summary>
        /// 46 (Adım 6): biten koşudan sonra geçiş reklamı için hâlâ ilk seviyeler mi: Level 1–3 geçilmedi ya da bu koşu onlardan
        /// birinin ilk geçişiydi (Level 3'ün ilk zaferinde de reklam yok).
        /// </summary>
        public bool InEarlyLevelsForAd
        {
            get
            {
                if (!EarlyLevelsCleared) return true;
                var r = LastResult;
                return !r.Endless && r.Tier == 0 && r.FirstClear && r.Number <= InterstitialPolicy.ProtectedLevels;
            }
        }

        /// <summary>46 (Adım 5): Devam Et reklamı gösterilemedi: bu teklifte Flux'lı devam da açılır.</summary>
        public void ContinueAdFailed()
        {
            if (!ContinuePending || _fluxOpenedThisOffer) return;
            _fluxOpenedThisOffer = true;
            if (logRuns) Debug.Log("[RUN] continue ad failed: flux continue opened");
        }

        // ------------------------------------------------------------------ yaşam döngüsü

        private void Awake()
        {
            ReloadProgress();
            // 55: kullanıcı özellikleri (Firebase; yalnız oyuncunun açık rızası varsa gider)
            Analytics.MaxLevelSource = () =>
            {
                var c = Campaign;
                var next = c != null ? Progression.NextLevel(c, _progress) : LevelRef.None;
                return next.IsValid ? c.Number(next) : 0;
            };
            Analytics.DiceCountSource = DiceInHand;
        }

        private void OnEnable()
        {
            AdService.Busy = AdsBusy;   // 53: dalga sürerken reklam yüklenmez
            if (castle != null) castle.Destroyed += OnCastleDestroyed;
            if (waves != null)
            {
                waves.AllWavesCleared += OnAllWavesCleared;
                waves.WaveCleared += OnWaveCleared;   // 49
            }
            if (enemies != null)
            {
                enemies.Killed += OnKilled;
                enemies.Damaged += OnDamaged;
            }
        }

        private void OnDisable()
        {
            if (AdService.Busy == (Func<bool>)AdsBusy) AdService.Busy = null;
            if (castle != null) castle.Destroyed -= OnCastleDestroyed;
            if (waves != null)
            {
                waves.AllWavesCleared -= OnAllWavesCleared;
                waves.WaveCleared -= OnWaveCleared;   // 49
            }
            if (enemies != null)
            {
                enemies.Killed -= OnKilled;
                enemies.Damaged -= OnDamaged;
            }
        }

        /// <summary>
        /// 53 (performans): oyun meşgul mü (reklam yüklemesi beklesin): seviye oynanıyor ve süre akıyor. Draft, dükkan,
        /// duraklatma, Devam Et teklifi, brifing (süre durur), menü ve özet sakin sayılır.
        /// </summary>
        private bool AdsBusy() => State == RunState.Playing && !IsPaused && !ContinuePending && Time.timeScale > 0f;

        /// <summary>53: bütün reklam yerleri baştan istenir (menüde sırayla yüklenir; önceden seviye başında hepsi birden).</summary>
        private void WarmAllAds()
        {
            if (!AdsAvailable) return;
            AdService.Instance.Warm(AdPlacement.Continue, AdPlacement.DoubleLoot, AdPlacement.DraftReroll, AdPlacement.DailyChest, AdPlacement.Flux);
            if (InterstitialPolicy.WorthWarming(!EarlyLevelsCleared)) AdService.Instance.Warm(AdPlacement.LevelEnd);
        }

        private void Start()
        {
            WarmAllAds();   // 53
            var first = Campaign != null ? Campaign.FromNumber(1) : LevelRef.None;
            if (firstLaunchStraightToLevel && _progress.IsFresh && first.IsValid) Play(first);
            else EnterMenu();
        }

        private void Update()
        {
            if (State == RunState.Playing && !IsPaused) _seconds += Time.deltaTime;

            // Android geri tuşu = Escape. 32: önce açık pencereler (BackKey: çıkış onayı, ana ekran sekmeleri, Daily, özetteki Market)
            if (Input.GetKeyDown(KeyCode.Escape) && !BackKey.Handle())
            {
                if (State == RunState.Playing) { if (IsPaused) Resume(); else Pause(); }
                else if (State == RunState.Defeated || State == RunState.Victory) ToMenu();
            }
#if UNITY_EDITOR
            // test tuşu (37: yalnız editörde derlenir)
            if ((State == RunState.Defeated || State == RunState.Victory)
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                Retry();
#endif
        }

        // editörde play modunu duraklatmak da bu olayları çağırır: oyun duraklatması sadece cihazda
        private void OnApplicationPause(bool paused)
        {
            if (!Application.isEditor) HandleAppPause(paused);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!Application.isEditor && !focused && pauseOnFocusLoss && State == RunState.Playing) Pause();
        }

        private void OnApplicationQuit() => SaveNow();

        /// <summary>Uygulama arka plana geçti: koşu duraklar, ilerleme yazılır (test için dışarıdan da çağrılır).</summary>
        public void HandleAppPause(bool paused)
        {
            if (!paused) return;   // dönüşte duraklatma ekranı bekler, oyuncu Resume'a basar
            if (State == RunState.Playing) Pause();
            if (State == RunState.Playing && IsEndless) UpdateEndlessRecord();   // 49 (K7): uygulama kapanırsa rekor kalsın
            SaveNow();
        }

        // ------------------------------------------------------------------ akış (ekranlar çağırır)

        /// <summary>Kampanya seviyesini başlatır (75 / 2.1: Hazard basamakları silindi, kampanya hep normal). Kilitliyse false.</summary>
        public bool Play(LevelRef r)
        {
            if (director == null || !IsUnlocked(r)) return false;
            LogAbandon();   // 55
            if (State == RunState.Playing && IsEndless) UpdateEndlessRecord();   // 49: bırakılan sonsuz koşusu sayılır
            CommitStats();
            if (!director.Load(r, 0)) return false;
            IsChallenge = false;   // 59
            BeginRun();
            return true;
        }

        /// <summary>
        /// 59 (Design Session #59, K2): Günlük Meydan Okuma. Seviye ve basamak günün (GoalSystem seçer: oyuncunun geçtiği
        /// seviyelerden, basamak kilitli olsa da). Sonuç ilerlemeye, kristale, Flux'a, açılmalara dokunmaz (EndChallenge).
        /// </summary>
        public bool PlayChallenge(LevelRef r, int tier)
        {
            if (director == null || Campaign == null || Campaign.Level(r) == null) return false;
            LogAbandon();
            if (State == RunState.Playing && IsEndless) UpdateEndlessRecord();
            CommitStats();
            if (!director.Load(r, Mathf.Clamp(tier, 0, MaxTier))) return false;
            IsChallenge = true;
            BeginRun();
            return true;
        }

        /// <summary>
        /// 49: gezegenin arenasında sonsuz koşu başlatır. Sonsuz kapalıysa ya da gezegene kampanyada ulaşılmadıysa false.
        /// </summary>
        public bool PlayEndless(int planet)
        {
            if (director == null || !IsEndlessUnlocked(planet)) return false;
            LogAbandon();   // 55
            if (State == RunState.Playing && IsEndless) UpdateEndlessRecord();   // bırakılan sonsuz koşusu (Restart) sayılır
            CommitStats();
            if (!director.LoadEndless(planet)) return false;
            IsChallenge = false;   // 59
            BeginRun();
            return true;
        }

        /// <summary>Aynı seviyeyi (aynı basamak) baştan başlatır. 49: sonsuzda aynı arena.</summary>
        public void Retry()
        {
            if (director == null || director.Current == null) return;
            if (director.IsEndless) PlayEndless(director.EndlessPlanet);
            else if (IsChallenge) PlayChallenge(director.Ref, director.Tier);   // 59
            else Play(director.Ref);
        }

        /// <summary>Koşuyu aynı seviyede baştan başlatır (duraklatma menüsü "Restart").</summary>
        public void Restart() => Retry();

        /// <summary>Kampanyada sıradaki seviye (24); açık değilse None.</summary>
        public LevelRef NextTarget()
        {
            var c = Campaign;
            var r = LevelRef;
            if (c == null || !r.IsValid) return LevelRef.None;
            var n = c.Next(r);
            return IsUnlocked(n) ? n : LevelRef.None;
        }

        public bool HasNextLevel => NextTarget().IsValid;

        /// <summary>Sıradaki seviyeye geçer (NextTarget). Yoksa false.</summary>
        public bool PlayNext()
        {
            var r = NextTarget();
            return r.IsValid && Play(r);
        }

        /// <summary>Koşuyu bırakır, ana ekrana döner.</summary>
        public void ToMenu() => EnterMenu();

        public void Pause()
        {
            if (State != RunState.Playing || IsPaused || ContinuePending) return;
            IsPaused = true;
            _timeScaleBeforePause = Time.timeScale;   // draft açıksa 0: devamda da 0 kalır
            Time.timeScale = 0f;
            AudioListener.pause = true;
            if (thrower != null) thrower.enabled = false;   // nişan iptal, atış yok
            if (logRuns) Debug.Log("[RUN] paused");
            PauseChanged?.Invoke(true);
        }

        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;
            Time.timeScale = _timeScaleBeforePause;
            AudioListener.pause = false;
            if (thrower != null && State == RunState.Playing) thrower.enabled = true;
            if (logRuns) Debug.Log("[RUN] resumed");
            PauseChanged?.Invoke(false);
        }

        // ------------------------------------------------------------------ ilerleme

        /// <summary>Seviye kampanyada oynanabilir mi (Progression).</summary>
        public bool IsUnlocked(LevelRef r) => Progression.IsUnlocked(Campaign, _progress, r);

        /// <summary>Seviyenin kaydı (yoksa null).</summary>
        public LevelProgress ProgressFor(LevelConfig level) => Progression.Record(_progress, level);

        /// <summary>
        /// Gezegenin sıradaki yıldız sandığını açar (24): yıldız toplamı eşiğe ulaştıysa kristali verir, kaydeder. Açılan kristal; yoksa 0.
        /// </summary>
        public int ClaimChest(int planet)
        {
            var c = Campaign;
            var pl = c != null ? c.Planet(planet) : null;
            if (pl == null || c.starChests == null || Progression.ChestsClaimable(c, _progress, planet) <= 0) return 0;
            var rec = _progress.GetPlanet(pl.id);
            if (rec.chestsClaimed < 0 || rec.chestsClaimed >= c.starChests.Length) return 0;
            int amount = Progression.ChestCrystals(c, planet, rec.chestsClaimed);   // 28: gezegenin kristal çarpanı
            int flux = Progression.ChestFlux(c, rec.chestsClaimed);                  // 28 (K7): 24★ sandığı
            rec.chestsClaimed++;
            _progress.crystals += amount;
            _progress.totals.crystalsEarned += amount;
            AddFlux(flux);
            SaveNow();
            if (logRuns) Debug.Log("[RUN] chest " + rec.chestsClaimed + " on " + pl.displayName + ": +" + amount + " crystals (" + _progress.crystals + ")"
                                   + (flux > 0 ? ", +" + flux + " flux (" + _progress.flux + ")" : ""));
            CrystalsChanged?.Invoke();
            if (flux > 0) FluxChanged?.Invoke();
            Earn("crystal", amount, "star_chest");   // 55
            Earn("flux", flux, "star_chest");
            ChestClaimed?.Invoke(planet, amount);
            return amount;
        }

        /// <summary>
        /// İlerlemeyi kaydeder. 28: ilerleme dosyadan okunmadan (Awake) yazılmaz: bu bileşen DefaultExecutionOrder(100) ile geç
        /// uyanır; başka bir sistemin daha erken kaydı (ör. Play'e girerken / açılışta OnApplicationFocus) dosyayı boş ilerlemeyle
        /// ezerdi (Adım 4 testinde yakalandı).
        /// </summary>
        public bool SaveNow()
        {
            if (Practice) return true;   // 75 (#6): eğitim tekrarı kayda yazılmaz
            if (!IsLoaded)
            {
                Debug.LogWarning("[SAVE] skipped: progress not loaded yet");
                return false;
            }
            return SaveSystem.Save(_progress, SaveSystem.ActiveFile);
        }

        /// <summary>28: ilerleme dosyadan okundu (Awake / ReloadProgress / ResetProgress). Okunmadan kayıt yazılmaz.</summary>
        public bool IsLoaded { get; private set; }

        /// <summary>
        /// 75 (#6, "Eğitimi tekrar oyna"): koşu alıştırma; kayda hiçbir şey yazılmaz (deneme, istatistik, kristal, yıldız, günlük ve
        /// stil sayaçları, analiz olayları). Yalnız <see cref="TrainingSystem.Replay"/> açar; menüye dönünce kapanır.
        /// </summary>
        public bool Practice { get; set; }

        /// <summary>75 (#6): eğitim Level 1'in kendisi; bitince Level 1 kazanılmış olur (dalgalar oynanmadan).</summary>
        public void WinTraining()
        {
            if (State != RunState.Playing || Practice || IsEndless || IsChallenge) return;
            End(true);
        }

        /// <summary>Kristal harcar ve kaydeder (14: meta ağacı). Yetmiyorsa false. 55: <paramref name="item"/> analiz olayı için.</summary>
        public bool SpendCrystals(int amount, string item = null)
        {
            if (amount < 0 || _progress.crystals < amount) return false;
            _progress.crystals -= amount;
            SaveNow();
            CrystalsChanged?.Invoke();
            Spend("crystal", amount, item);
            return true;
        }

        /// <summary>28: Flux harcar ve kaydeder (Hangar, Devam Et). Yetmiyorsa false. 55: <paramref name="item"/> analiz olayı için.</summary>
        public bool SpendFlux(int amount, string item = null)
        {
            if (amount < 0 || _progress.flux < amount) return false;
            _progress.flux -= amount;
            SaveNow();
            FluxChanged?.Invoke();
            Spend("flux", amount, item);
            return true;
        }

        /// <summary>28 (K10): kristal ve / veya Flux verir, kaydeder (günlük takvim, görevler, Günlük Sandık).</summary>
        public void Grant(int crystals, int flux, string source)
        {
            crystals = Mathf.Max(0, crystals);
            flux = Mathf.Max(0, flux);
            if (crystals == 0 && flux == 0) return;
            _progress.crystals += crystals;
            _progress.totals.crystalsEarned += crystals;
            AddFlux(flux);
            SaveNow();
            if (logRuns) Debug.Log("[RUN] " + source + ": +" + crystals + " crystals (" + _progress.crystals + "), +" + flux + " flux (" + _progress.flux + ")");
            if (crystals > 0) CrystalsChanged?.Invoke();
            if (flux > 0) FluxChanged?.Invoke();
            string key = SourceKey(source);   // 55
            Earn("crystal", crystals, key);
            Earn("flux", flux, key);
        }

        /// <summary>28: Flux ekler (kaydetmez, olay atmaz; çağıran kaydeder).</summary>
        private void AddFlux(int amount)
        {
            if (amount <= 0) return;
            _progress.flux += amount;
            _progress.totals.fluxEarned += amount;
        }

        /// <summary>İlerlemeyi dosyadan yeniden okur (test: bozuk dosya, sürüm).</summary>
        public void ReloadProgress()
        {
            _progress = SaveSystem.Load(SaveSystem.ActiveFile, out var src);
            LoadSource = src;
            IsLoaded = true;
#if DS_PLAYTEST_UNLOCK && !UNITY_EDITOR
            // test build'i (03.10.2026): bütün seviyeler geçilmiş yazılır (PlaytestUnlock); normal build'de yok
            if (PlaytestUnlock.Apply(Campaign, _progress) > 0) SaveSystem.Save(_progress, SaveSystem.ActiveFile);
#endif
        }

        /// <summary>Geliştirme: ilerlemeyi siler (bir sonraki açılış ilk açılış olur).</summary>
        [ContextMenu("Reset progress")]
        public void ResetProgress()
        {
            SaveSystem.Delete(SaveSystem.ActiveFile);
            _progress = new ProgressData();
            LoadSource = SaveSource.Fresh;
            IsLoaded = true;
            _statsCommitted = true;
            Debug.Log("[SAVE] progress reset (" + SaveSystem.ActiveFile + ")");
            if (Application.isPlaying && State != RunState.Menu) EnterMenu();
        }

        // ------------------------------------------------------------------ iç akış

        private void BeginRun()
        {
            RunStarting?.Invoke();
            bool wasPaused = IsPaused;
            IsPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            enemies.DespawnAll();
            enemies.Paused = false;
            castle.ResetHp();
            if (waves != null) waves.ResetRun();
            if (thrower != null)
            {
                thrower.enabled = true;
                thrower.InputLocked = false;
                thrower.ResetLoadouts();   // draft değişiklikleri koşuyla biter (07)
                thrower.ResetToHand();
            }
            _kills = 0;
            _bestHit = 0f;
            _seconds = 0f;
            _statsCommitted = false;
            ContinuePending = false;
            AdContinuesUsed = 0;
            FluxContinuesUsed = 0;
            var lv = Level;
            if (IsEndless)
            {
                // 49: rekorlar arenanın kaydında (seviye kaydı açılmaz); koşu başındaki rekorlar "yeni rekor" için
                var rec = EndlessRec();
                if (rec != null)
                {
                    rec.runs++;
                    _endlessStart = new EndlessRecord { id = rec.id, bestWave = rec.bestWave, bestKills = rec.bestKills, bestHit = rec.bestHit, bestSeconds = rec.bestSeconds, runs = rec.runs };
                }
                else _endlessStart = new EndlessRecord();
            }
            // 64-C (C4): üst üste kaybedene destek (seviyenin kurulu can çarpanının üstüne; her koşuda seviye yeniden kurulur)
            AssistCut = 0f;
            if (lv != null && !IsEndless && !IsChallenge && Tier == 0 && enemies != null)
            {
                AssistCut = AssistRules.Cut(_progress.GetLevel(lv.id));
                if (AssistCut > 0f)
                {
                    enemies.SetModifiers(enemies.SpeedMultiplier, enemies.HpMultiplier * (1f - AssistCut));
                    if (logRuns) Debug.Log("[RUN] assist: enemy hp -" + Mathf.RoundToInt(AssistCut * 100f) + "%");
                }
            }
            if (!IsEndless && lv != null && !IsChallenge && !Practice) _progress.GetLevel(lv.id).plays++;   // 59: Meydan Okuma seviyenin denemesi sayılmaz; 75: alıştırma da
            // 64-C: bu koşu kaybedilirse özette destek reklamı sunulabilir; önceden yüklensin
            if (AdsAvailable && lv != null && !IsEndless && !IsChallenge && Tier == 0)
            {
                var lp = _progress.GetLevel(lv.id);
                if (!AssistRules.Cleared(lp) && lp.assist == 0 && lp.plays >= AssistRules.AdLosses && lp.plays < AssistRules.FreeLosses)
                    AdService.Instance.Warm(AdPlacement.Assist);
            }
            if (!Practice) _progress.totals.runs++;
            State = RunState.Playing;
            // 46 (Adım 5): seviyenin ödüllü reklamları önceden yüklenir (Devam Et, Draft Yenile, özetteki Ganimet ×2)
            if (AdsAvailable) AdService.Instance.Warm(AdPlacement.Continue, AdPlacement.DraftReroll, AdPlacement.DoubleLoot);
            // 46 (Adım 6): seviye sonu geçiş reklamı yalnız gösterilebilecekse (ilk oturum değil, Level 1–3 geçilmiş)
            if (InterstitialPolicy.WorthWarming(!EarlyLevelsCleared)) AdService.Instance.Warm(AdPlacement.LevelEnd);
            if (logRuns)
            {
                if (IsEndless) Debug.Log("[RUN] start ENDLESS " + (Planet != null ? Planet.displayName : "?") + " (best wave " + _endlessStart.bestWave + ")");
                else Debug.Log("[RUN] start LEVEL " + LevelNumber + (lv != null ? " " + lv.featureName : "") + (Tier > 0 ? " " + TierName.ToUpperInvariant() : ""));
            }
            if (wasPaused) PauseChanged?.Invoke(false);
            StateChanged?.Invoke(State);
            Time.timeScale = 1f;   // açık draft iptal edilirken eski ölçeği geri yüklemiş olabilir
            _runOpen = true;   // 55
            if (Practice) { }   // 75 (#6): eğitim tekrarı analize yazılmaz
            else if (IsChallenge)   // 59
                Analytics.Event("challenge_start", "level", LevelNumber, "planet", PlanetId(Planet), "tier", Tier, "dice", DiceInHand());
            else if (!IsEndless)
                Analytics.Event("level_start", "level", LevelNumber, "planet", PlanetId(Planet), "tier", Tier,
                    "attempt", lv != null ? _progress.GetLevel(lv.id).plays : 0, "dice", DiceInHand(), "assist", Mathf.RoundToInt(AssistCut * 100f));
            LevelStarted?.Invoke(LevelRef, Tier);
        }

        private void EnterMenu()
        {
            LogAbandon();   // 55
            bool wasPaused = IsPaused;
            bool fromRun = State == RunState.Playing;
            IsPaused = false;
            ContinuePending = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (fromRun && IsEndless) UpdateEndlessRecord();   // 49 (K7): menüye dönülürse koşu biter ve sayılır
            CommitStats();
            if (fromRun) SaveNow();   // bırakılan koşunun istatistiği
            enemies.DespawnAll();
            enemies.Paused = true;
            castle.ResetHp();
            if (waves != null)
            {
                waves.ResetRun();
                waves.Running = false;
            }
            if (thrower != null)
            {
                thrower.InputLocked = false;
                thrower.ResetToHand();
                thrower.enabled = false;
            }
            State = RunState.Menu;
            Practice = false;   // 75 (#6): alıştırma biter (kayıt yukarıda atlandı)
            // 46 (Adım 5): ana ekranın ödüllü reklamları (Günlük Sandık, Market'te +Flux); 53: hepsi (menüde sırayla yüklenir)
            WarmAllAds();
            if (wasPaused) PauseChanged?.Invoke(false);
            StateChanged?.Invoke(State);
            Time.timeScale = 1f;
        }

        private void OnCastleDestroyed(Castle c)
        {
            if (State != RunState.Playing || ContinuePending) return;
            if (CanOfferContinue && Level != null) OpenContinueOffer();
            else End(false);
        }

        // ------------------------------------------------------------------ Devam Et (24)

        private void OpenContinueOffer()
        {
            _fluxOpenedThisOffer = !CanAdContinue;   // 46 (Adım 5): reklam hazır değilse Flux'lı devam hemen
            if (AdContinueLeft && !CanAdContinue) AdService.Instance.Request(AdPlacement.Continue);   // 53: teklif açıkken yüklensin
            ContinuePending = true;
            _timeScaleBeforeOffer = Time.timeScale;
            Time.timeScale = 0f;
            enemies.Paused = true;
            if (waves != null) waves.Running = false;
            if (thrower != null) thrower.enabled = false;
            if (logRuns) Debug.Log("[RUN] continue offered (ad " + (CanAdContinue ? "yes" : AdContinueLeft ? "not ready" : "no") + ", flux " + (CanAffordFluxContinue ? ContinueFluxPrice + "/" + Flux : "no")
                                   + "; used " + ContinuesUsed + ")");
            ContinueOffer?.Invoke();
        }

        /// <summary>
        /// Devam Et (arayüz): Core azami × continueHpFraction, kale hattına yakın ve kuşatan düşmanlar ölür (boss geri savrulur),
        /// oyun aynı dalgadan sürer. 28 (K11): <paramref name="pay"/> Ad: reklam izlendikten sonra (hak sayılır); Flux: fiyat burada
        /// düşülür. Teklif yoksa, hak kalmadıysa ya da Flux yetmiyorsa false.
        /// </summary>
        public bool AcceptContinue(ContinuePay pay = ContinuePay.Ad)
        {
            if (!ContinuePending || State != RunState.Playing) return false;
            if (pay == ContinuePay.Flux)
            {
                if (!CanFluxContinue || !SpendFlux(ContinueFluxPrice, "continue")) return false;
                FluxContinuesUsed++;
            }
            else
            {
                if (AdContinuesUsed >= maxContinues) return false;
                AdContinuesUsed++;
            }
            ContinuePending = false;
            int cleared = 0, pushed = 0;
            float line = castle.FrontZ;
            var list = enemies.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (i >= list.Count) continue;   // ölüm listeyi kısaltır
                var e = list[i];
                if (e == null || !e.IsAlive) continue;
                bool near = e.State == EnemyState.Sieging || e.Position.z - line <= continueClearDepth;
                if (!near) continue;
                if (e.Config.isBoss)
                {
                    enemies.Knockback(e, Vector3.forward, continueBossPush, 0.6f, 0.4f, true);
                    pushed++;
                }
                else if (enemies.Clear(e)) cleared++;   // 35: bölünmez, kalkanı da aşar
            }
            castle.Revive(continueHpFraction);
            Time.timeScale = _timeScaleBeforeOffer;
            enemies.Paused = false;
            if (waves != null) waves.Running = true;
            if (thrower != null && !IsPaused) thrower.enabled = true;
            if (logRuns) Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[RUN] continue {0} ({1}): core {2:0}/{3:0}, cleared {4}, boss pushed {5}{6}", ContinuesUsed, pay == ContinuePay.Flux ? "flux" : "ad",
                castle.Hp, castle.MaxHp, cleared, pushed, pay == ContinuePay.Flux ? ", flux left " + Flux : ""));
            Analytics.Event("continue_used", "level", IsEndless ? 0 : LevelNumber, "type", pay == ContinuePay.Flux ? "flux" : "ad",
                "count", ContinuesUsed, "endless", IsEndless ? 1 : 0);   // 55
            Continued?.Invoke();
            return true;
        }

        /// <summary>Teklif reddedildi (ya da süresi doldu): normal yenilgi.</summary>
        public void DeclineContinue()
        {
            if (!ContinuePending) return;
            ContinuePending = false;
            Time.timeScale = _timeScaleBeforeOffer;
            if (logRuns) Debug.Log("[RUN] continue declined");
            End(false);
        }

        private void OnAllWavesCleared() => End(true);

        /// <summary>49: sonsuzda her temizlenen dalgada rekor yazılır (K7).</summary>
        private void OnWaveCleared(int wave)
        {
            if (State != RunState.Playing || !IsEndless) return;
            UpdateEndlessRecord();
            SaveNow();
        }

        /// <summary>49: arenanın sonsuz kaydı (yoksa oluşturur); sonsuz değilse null.</summary>
        private EndlessRecord EndlessRec()
        {
            var pl = IsEndless ? Planet : null;
            return pl != null ? _progress.GetEndless(pl.id) : null;
        }

        /// <summary>49: bu koşunun değerleriyle arenanın rekorlarını yükseltir (kaydetmez). Dalga: ulaşılan dalga.</summary>
        private void UpdateEndlessRecord()
        {
            var rec = EndlessRec();
            if (rec == null || waves == null) return;
            rec.bestWave = Mathf.Max(rec.bestWave, waves.CurrentWave);
            rec.bestKills = Mathf.Max(rec.bestKills, _kills);
            rec.bestHit = Mathf.Max(rec.bestHit, _bestHit);
            rec.bestSeconds = Mathf.Max(rec.bestSeconds, _seconds);
        }

        /// <summary>49: sonsuz koşunun sonu (yenilgi): sonuç, rekorlar, kayıt. Kristal / yıldız / açılma yok.</summary>
        private void EndEndless()
        {
            var r = new RunResult
            {
                Level = Level,
                Planet = Planet,
                Ref = LevelRef.None,
                Endless = true,
                Victory = false,
                HpFraction = 0f,
                Wave = waves != null ? waves.CurrentWave : 0,
                Section = waves != null ? Mathf.Max(1, waves.CurrentSection) : 0,
                Kills = _kills,
                BestHit = _bestHit,
                Seconds = _seconds,
                Continues = ContinuesUsed,
                UnlockedLevel = LevelRef.None,
                NewFaces = Array.Empty<FaceConfig>(),
                NewItems = Array.Empty<DieItemConfig>(),
                PrevBestWave = _endlessStart.bestWave,
                PrevBestKills = _endlessStart.bestKills,
                PrevBestHit = _endlessStart.bestHit,
                PrevBestSeconds = _endlessStart.bestSeconds
            };
            r.NewBestWave = r.Wave > r.PrevBestWave;
            r.NewBestKills = r.Kills > r.PrevBestKills;
            r.NewBestHit = r.BestHit > r.PrevBestHit + 0.5f;
            r.NewBestSeconds = r.Seconds > r.PrevBestSeconds + 0.5f;
            UpdateEndlessRecord();
            CommitStats();
            SaveNow();
            LastResult = r;

            if (IsPaused)
            {
                IsPaused = false;
                AudioListener.pause = false;
                PauseChanged?.Invoke(false);
            }
            State = RunState.Defeated;
            enemies.Paused = true;
            if (waves != null) waves.Running = false;
            if (thrower != null) thrower.enabled = false;
            if (logRuns)
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[RUN] ENDLESS END {0}: wave {1} (best {2}{3}), kills {4}, best hit {5:0}, {6:0.0}s, continues {7}",
                    r.Planet != null ? r.Planet.displayName : "?", r.Wave, Mathf.Max(r.Wave, r.PrevBestWave), r.NewBestWave ? ", NEW" : "",
                    r.Kills, r.BestHit, r.Seconds, r.Continues));
            InterstitialPolicy.LevelFinished();   // 46 (Adım 6)
            _runOpen = false;   // 55
            Analytics.Event("endless_end", "planet", PlanetId(r.Planet), "result", "lose", "wave", r.Wave, "kills", r.Kills,
                "duration_s", Mathf.RoundToInt(r.Seconds), "best_wave", r.PrevBestWave, "new_best", r.NewBestWave ? 1 : 0, "continues", r.Continues);
            StateChanged?.Invoke(State);
            LevelEnded?.Invoke(r);
        }

        /// <summary>59: Meydan Okuma'nın sonu: sonuç ve istatistik; seviye ilerlemesi, kristal, Flux, açılma yok (GoalSystem sayar).</summary>
        private void EndChallenge(bool victory)
        {
            var lv = Level;
            float hpFrac = castle != null && castle.MaxHp > 0f ? castle.Hp / castle.MaxHp : 0f;
            var r = new RunResult
            {
                Level = lv,
                Planet = Planet,
                Ref = LevelRef,
                Number = LevelNumber,
                Challenge = true,
                Victory = victory,
                HpFraction = hpFrac,
                Stars = 0,   // Meydan Okuma'da yıldız yok (kayda yazılmaz; günlük görevlerin yıldız görevleri de saymasın)
                Section = waves != null ? Mathf.Max(1, waves.CurrentSection) : 0,
                SectionCount = waves != null ? waves.SectionCount : 0,
                Wave = waves != null ? waves.CurrentWave : 0,
                TotalWaves = waves != null ? waves.TotalWaves : 0,
                Kills = _kills,
                BestHit = _bestHit,
                Seconds = _seconds,
                Tier = Tier,
                Continues = ContinuesUsed,
                UnlockedLevel = LevelRef.None,
                NewFaces = Array.Empty<FaceConfig>(),
                NewItems = Array.Empty<DieItemConfig>()
            };
            if (victory) _progress.totals.wins++;
            CommitStats();
            SaveNow();
            LastResult = r;
            if (IsPaused)
            {
                IsPaused = false;
                AudioListener.pause = false;
                PauseChanged?.Invoke(false);
            }
            State = victory ? RunState.Victory : RunState.Defeated;
            enemies.Paused = true;
            if (waves != null) waves.Running = false;
            if (thrower != null) thrower.enabled = false;
            if (logRuns)
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[RUN] CHALLENGE {0} LEVEL {1} {2}: wave {3}/{4}, kills {5}, {6:0.0}s, continues {7}",
                    victory ? "VICTORY" : "DEFEAT", r.Number, TierConfig.NameOf(r.Tier).ToUpperInvariant(), r.Wave, r.TotalWaves, r.Kills, r.Seconds, r.Continues));
            InterstitialPolicy.LevelFinished();
            _runOpen = false;
            Analytics.Event("challenge_end", "level", r.Number, "tier", r.Tier, "result", victory ? "win" : "lose", "wave", r.Wave,
                "duration_s", Mathf.RoundToInt(r.Seconds), "continues", r.Continues);
            StateChanged?.Invoke(State);
            LevelEnded?.Invoke(r);
        }

        /// <summary>
        /// 75 (3.4): yenilgide düşen dalganın durumu: son dalga mı, kaç düşman kaldı (sahada + bekleyen), boss sahadaysa canı.
        /// Yalnız gösterim (özet) ve analiz için; dürüst sayı (Larche ve ark. 2017: "az kaldı" bilgisi tekrar isteğini artırır, uydurulmaz).
        /// </summary>
        private void NearMiss(ref RunResult r)
        {
            if (waves == null || enemies == null) return;
            r.FinalWave = waves.IsFinal;
            int alive = 0;
            float boss = -1f;
            var list = enemies.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e == null || !e.IsAlive) continue;
                alive++;
                var cfg = e.Config;
                if (cfg != null && (cfg.isBoss || cfg.boss != null) && e.MaxHp > 0f) boss = Mathf.Max(boss, e.Hp / e.MaxHp);
            }
            r.WaveLeft = alive + waves.PendingCount;
            r.BossAlive = boss >= 0f;
            r.BossHpLeft = Mathf.Clamp01(boss);
        }

        private void End(bool victory)
        {
            if (State != RunState.Playing) return;
            if (IsEndless) { EndEndless(); return; }   // 49: sonsuzda zafer yok
            if (IsChallenge) { EndChallenge(victory); return; }   // 59
            var lv = Level;
            var c = Campaign;
            float hpFrac = castle != null && castle.MaxHp > 0f ? castle.Hp / castle.MaxHp : 0f;
            var r = new RunResult
            {
                Level = lv,
                Planet = Planet,
                Ref = LevelRef,
                Number = LevelNumber,
                Victory = victory,
                HpFraction = hpFrac,
                Stars = victory && lv != null ? lv.StarsFor(hpFrac) : 0,
                Section = waves != null ? Mathf.Max(1, waves.CurrentSection) : 0,
                SectionCount = waves != null ? waves.SectionCount : 0,
                Wave = waves != null ? waves.CurrentWave : 0,
                TotalWaves = waves != null ? waves.TotalWaves : 0,
                Kills = _kills,
                BestHit = _bestHit,
                Seconds = _seconds,
                Tier = Tier,
                Continues = ContinuesUsed,
                UnlockedLevel = LevelRef.None,
                NewFaces = Array.Empty<FaceConfig>(),
                NewItems = Array.Empty<DieItemConfig>()
            };

            if (!victory) NearMiss(ref r);   // 75 (3.4): yenilgi özetinde ne kadar yaklaşıldığı

            if (lv != null)
            {
                var p = _progress.GetLevel(lv.id);
                // açılma: önce / sonra (sıradaki seviye, Supply Drop)
                var cand = c != null ? c.Next(r.Ref) : LevelRef.None;
                bool candWasLocked = cand.IsValid && !IsUnlocked(cand);
                bool shopBefore = Progression.IsShopUnlocked(c, _progress);

                int prevStars = p.bestStars;
                r.FirstClear = victory && prevStars <= 0;
                if (victory)
                {
                    p.wins++;
                    _progress.totals.wins++;
                    if (r.Stars > p.bestStars)
                    {
                        r.NewBestStars = true;
                        p.bestStars = r.Stars;
                    }
                }

                if (candWasLocked && IsUnlocked(cand))
                {
                    r.UnlockedLevel = cand;
                    r.PlanetUnlocked = cand.planet != r.Ref.planet;
                }
                if (r.FirstClear)
                {
                    if (lv.unlockFaces != null) r.NewFaces = lv.unlockFaces;
                    if (lv.unlockItems != null) r.NewItems = lv.unlockItems;
                    r.ShopUnlocked = !shopBefore && Progression.IsShopUnlocked(c, _progress);
                    if (r.Planet != null && lv == r.Planet.BossLevel) r.NewDice = Mathf.Max(0, r.Planet.bossDiceReward);   // 27
                    if (r.NewDice > 0) r.DiceInHand = (thrower != null ? thrower.BaseCount : 2) + Progression.BonusDice(c, _progress);
                    if (r.Planet != null && lv == r.Planet.BossLevel) r.Flux = Mathf.Max(0, r.Planet.bossFlux);   // 28 (K7)
                    r.Flux += Mathf.Max(0, lv.firstClearFlux);                    // 75 (4.4): ara ödül
                    if (lv.unlocksHangarSlot > 1) r.HangarSlot = lv.unlocksHangarSlot;   // 75 (4.4)
                }
                AddFlux(r.Flux);

                // 14: kristal (kaybedince de dalga payı); 24: seviyenin ilk geçişi
                int reached = victory ? r.TotalWaves : Mathf.Max(0, r.Wave);
                int newStars = victory ? Mathf.Max(0, r.Stars - prevStars) : 0;
                r.Crystals = CrystalRewards.Compute(economy, victory, reached, newStars, CrystalMultiplier,
                    r.FirstClear ? lv.firstClearCrystals : 0, r.Planet != null ? r.Planet.CrystalScale : 1f,   // 28: gezegen çarpanı
                    lv.CrystalWaveWeight);   // 75 (1b): kısalan seviyede seviye başı kristal korunur
                _progress.crystals += r.Crystals.Total;
                _progress.totals.crystalsEarned += r.Crystals.Total;
            }
            CommitStats();
            SaveNow();
            LastResult = r;

            if (IsPaused)
            {
                IsPaused = false;
                AudioListener.pause = false;
                PauseChanged?.Invoke(false);
            }
            State = victory ? RunState.Victory : RunState.Defeated;
            enemies.Paused = true;
            if (waves != null) waves.Running = false;
            if (thrower != null) thrower.enabled = false;
            if (logRuns)
            {
                string unlocked = "";
                if (r.UnlockedLevel.IsValid && c != null) unlocked += ", unlocked LEVEL " + c.Number(r.UnlockedLevel) + (r.PlanetUnlocked ? " (new planet)" : "");
                if (r.NewDice > 0) unlocked += ", +" + r.NewDice + " die (boss reward)";
                foreach (var f in r.NewFaces) if (f != null) unlocked += ", face " + f.name;
                foreach (var it in r.NewItems) if (it != null) unlocked += ", item " + it.name;
                if (r.ShopUnlocked) unlocked += ", Supply Drop";
                if (r.Flux > 0) unlocked += ", +" + r.Flux + " flux (" + _progress.flux + ")";
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[RUN] {0} LEVEL {1}{2}: stars {3} (core {4:0}%), wave {5}/{6}, kills {7}, best hit {8:0}, {9:0.0}s{10}, crystals +{11} ({12})",
                    victory ? "VICTORY" : "DEFEAT", r.Number, "", r.Stars,
                    hpFrac * 100f, r.Wave, r.TotalWaves, r.Kills, r.BestHit, r.Seconds, unlocked, r.Crystals.Total, _progress.crystals));
            }
            InterstitialPolicy.LevelFinished();   // 46 (Adım 6)
            // 55: analiz olayları
            _runOpen = false;
            LogLevelEnd(r.Number, r.Planet, r.Tier, victory ? "win" : "lose", r.Wave, r.TotalWaves, r.Seconds, r.HpFraction, r.Stars, r.Continues);
            Earn("crystal", r.Crystals.Total, "level");
            Earn("flux", r.Flux, r.Planet != null && c != null && c.Level(r.Ref) == r.Planet.BossLevel ? "boss_first_clear" : "level_first_clear");   // 75 (4.4)
            if (r.PlanetUnlocked && c != null) Analytics.Event("planet_unlock", "planet", PlanetId(c.Planet(r.UnlockedLevel.planet)), "level", r.Number);
            if (r.FirstClear || r.NewDice > 0) Analytics.RefreshUserProperties();
            StateChanged?.Invoke(State);
            if (r.Crystals.Total > 0) CrystalsChanged?.Invoke();
            if (r.Flux > 0) FluxChanged?.Invoke();
            LevelEnded?.Invoke(r);
        }

        // ------------------------------------------------------------------ 55: analiz olayları (Firebase; yalnız açık rızayla gider)

        /// <summary>Elde başlayan zar sayısı (temel + boss ödülleri).</summary>
        private int DiceInHand() => (thrower != null ? thrower.BaseCount : 2) + Progression.BonusDice(Campaign, _progress);

        private static string PlanetId(PlanetConfig p) => p != null ? p.id : "";

        private void LogLevelEnd(int number, PlanetConfig planet, int tier, string result, int wave, int wavesTotal, float seconds, float hpFraction,
            int stars, int continues)
        {
            var lv = Level;
            Analytics.Event("level_end", "level", number, "planet", PlanetId(planet), "tier", tier, "result", result, "success", result == "win" ? 1 : 0,
                "wave", wave, "waves_total", wavesTotal, "duration_s", Mathf.RoundToInt(seconds), "core_pct", Mathf.RoundToInt(hpFraction * 100f),
                "stars", stars, "continues", continues, "attempt", lv != null ? _progress.GetLevel(lv.id).plays : 0);
        }

        /// <summary>Koşu bitmeden bırakıldı (menü, baştan başlatma, başka seviye): sonuç "quit" (veriler sıfırlanmadan önce).</summary>
        private void LogAbandon()
        {
            if (!_runOpen) return;
            if (Practice) { _runOpen = false; return; }   // 75 (#6)
            _runOpen = false;
            if (State != RunState.Playing) return;
            int wave = waves != null ? waves.CurrentWave : 0;
            if (IsEndless)
            {
                Analytics.Event("endless_end", "planet", PlanetId(Planet), "result", "quit", "wave", wave, "kills", _kills,
                    "duration_s", Mathf.RoundToInt(_seconds), "best_wave", _endlessStart.bestWave, "new_best", wave > _endlessStart.bestWave ? 1 : 0,
                    "continues", ContinuesUsed);
                return;
            }
            float hp = castle != null && castle.MaxHp > 0f ? castle.Hp / castle.MaxHp : 0f;
            if (IsChallenge)   // 59
            {
                Analytics.Event("challenge_end", "level", LevelNumber, "tier", Tier, "result", "quit", "wave", wave, "duration_s", Mathf.RoundToInt(_seconds));
                return;
            }
            LogLevelEnd(LevelNumber, Planet, Tier, "quit", wave, waves != null ? waves.TotalWaves : 0, _seconds, hp, 0, ContinuesUsed);
        }

        private static void Earn(string currency, int value, string source)
        {
            if (value <= 0) return;
            Analytics.Event("earn_virtual_currency", "virtual_currency_name", currency, "value", value, "source", source);
        }

        private static void Spend(string currency, int value, string item)
        {
            if (value <= 0) return;
            Analytics.Event("spend_virtual_currency", "virtual_currency_name", currency, "value", value, "item_name", string.IsNullOrEmpty(item) ? "other" : item);
        }

        /// <summary>Kaynak metninin sabit kısmı ("daily: calendar day 3" → "daily: calendar day"; rapor satırları çoğalmasın).</summary>
        private static string SourceKey(string source)
        {
            if (string.IsNullOrEmpty(source)) return "other";
            int cut = source.Length;
            for (int i = 0; i < source.Length; i++)
                if (char.IsDigit(source[i]) || source[i] == ',') { cut = i; break; }
            var k = source.Substring(0, cut).Trim();
            return k.Length == 0 ? "other" : k.Length > 60 ? k.Substring(0, 60) : k;
        }

        /// <summary>Koşunun istatistiğini (ulaşılan dalga, genel toplam) bir kez ekler: bitiş ya da bırakma.</summary>
        private void CommitStats()
        {
            if (_statsCommitted) return;
            _statsCommitted = true;
            if (Practice) return;   // 75 (#6): eğitim tekrarı istatistiğe yazılmaz
            var lv = Level;
            if (lv != null && waves != null && !IsEndless && !IsChallenge)   // 49: sonsuzun rekoru arenanın kaydında; 59: Meydan Okuma seviyeye yazılmaz
            {
                var p = _progress.GetLevel(lv.id);
                p.bestWave = Mathf.Max(p.bestWave, waves.CurrentWave);
            }
            var t = _progress.totals;
            t.kills += _kills;
            t.bestHit = Mathf.Max(t.bestHit, _bestHit);
            t.playSeconds += _seconds;
        }

        private void OnKilled(Enemy e)
        {
            if (State == RunState.Playing) _kills++;
        }

        private void OnDamaged(Enemy e, float amount)
        {
            if (State == RunState.Playing && amount > _bestHit) _bestHit = amount;
        }
    }
}
