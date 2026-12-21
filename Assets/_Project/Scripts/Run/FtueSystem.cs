using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.UI;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Run
{
    /// <summary>
    /// 30 (Design Session #30): ilk açılış. Dersler oyunun içinde, Level 1–3'te (K1); yalnız ilk atış, ilk yüz yerleştirme ve ilk
    /// Market alımı beklenir (K2), gerisi tek seferlik işaret. Kayıt: ProgressData.ftue (görülen kimlikler); seviye geçilmiş eski
    /// kayıtta dersler görülmüş sayılır (K10). Huni: <see cref="Analytics.FtueStep"/> (K11). Çizim FtueOverlay'de.
    /// <para><b>Level 1 (K3, K4)</b>: A zarının eldeki üst yüzü Plasma Blast'e çevrilir; hayalet el A zarından kısa (Steady) bir
    /// çekiş gösterir. İlk dalga ilk atışı bekler: düşmanlar kapıdan normal yürür, öndeki Steady atışın düşeceği yerin biraz
    /// ötesine gelince yürüyüş neredeyse durur (EnemyManager.SetPace), 32: çizgiye varan düşman bekler (Enemy.HoldTimer); ilk atışla
    /// normale döner. Level 1–2'de nişan alırken kılavuz
    /// halkasının üstünde "STEADY · THIS FACE" / "WILD · RANDOM FACE". İlk atıştan sonra ilk buff pad'inin üstünde bir kez
    /// "ROLL THROUGH IT".</para>
    /// <para><b>Draft (K5)</b>: Level 1'in ilk draft'ı sade (iki yüz kartı, geçilemez, eşya yuvaları eşya açılana kadar gizli); el kartı
    /// A zarının bir Blank yüzüne götürür, yerleşince CONTINUE'ya dokunur. İkinci draft'ta zarda olan bir yüz gelir, el onu aynı yüze
    /// götürür ("MATCH = LEVEL UP"); geçilebilir. Upgrade kartı üçüncü draft'tan itibaren.</para>
    /// <para><b>Market (K6)</b>: Level 1'den sonra özetin ana düğmesi MARKET; Market'te el alınabilen en ucuz yükseltmede; alınca BACK
    /// "PLAY LEVEL 2" olur. <b>Özellikler (K7)</b>: Daily Level 2'den, Hangar Home Moon'un boss'undan sonra görünür; ilk görünüşte NEW
    /// rozeti ve el.</para>
    /// <para><b>Tek seferlik işaretler (K8)</b>: yeni düşman ilk doğuşunda üstünde (EnemyConfig.ftueTip), gezegenin kuralı ilk seviyesinde
    /// (PlanetConfig.ftueTip; buz / baca / rüzgâr nesnesinin üstünde, yoksa A zarının yanında), ilk eşya kartı, ilk Supply Drop (scrap
    /// göstergesi), ilk Devam Et (75 / 2.1: Hazard seçicisi işareti silindi). Hepsi en çok 4 kelime, oyun durmaz.</para>
    /// <para><b>48 (testçiler: "herkes ekranın en aşağısında olduğu için uzağa atamadıklarını söylüyorlar")</b>: ilk atış dersinden
    /// sonra, Normal bir koşunun 2. dalgasında bir kez hayalet el ekranın ortasından uzun bir çekiş gösterir ("START HIGHER, THROW
    /// FARTHER"; tam güç). Oyun durmaz; oyuncu nişan almaya başlayınca kalkar ve görülmüş sayılır. Eski kayıtta da bir kez çıkar
    /// (Level 1'i geçmiş testçiler bir sonraki seviyede görür).</para>
    /// <para><b>50 (Design Session #50; geliştirici: "Genel olarak her şeyi anlatalım … üssü zarlarla savunuyoruz")</b>:
    /// <list type="bullet">
    /// <item>K1 hikâye: boş kayıtta Level 1'den önce 3 ekranlık brifing (BriefingScreen; sayfa 2–3'te Çekirdek ve A zarı işaretli);
    /// her gezegene ilk varışta, zaferde ve yenilgide Komuta'nın tek satırı (FtueOverlay.Say, SummaryScreen).</item>
    /// <item>K2–K3 görevler: Level 1'de HUD'un altında görev satırı: Kontrollü atış → Serbest atış (el ortadan orta boy çeker) →
    /// ortadan tam güç (48'in ipucu buraya taşındı) → yüz yerleştir → birleştir; sıra zorunlu değil, biten tiklenir. Level 2'de
    /// "pad'in üstünden yuvarla", Level 3'te "Shield Tank'ı yok et". Çekirdek'in HUD'daki göstergesinde işaret, zarın ilk dönüşünde
    /// "ZAR GERİ GELDİ".</item>
    /// <item>K4 savaş: barikata ilk varan düşmanda işaret; pad türlerinin her birine ilk görünüşte kendi işareti; koşuda Çekirdek'e
    /// en çok hasar verene göre yenilgi öğüdü (<see cref="DefeatAdvice"/>).</item>
    /// <item>K5 draft: Upgrade / onarım kartı, II–III seviyesi, SKIP için ilk görünüşte işaret (draft başına bir tane).</item>
    /// <item>K6 menü: Market, Hangar, Günlük, yıldız → sandık, SONSUZ (NEW) ilk ziyaretlerinde işaret; Kristal / Akı / Hurda
    /// çiplerine dokununca açıklama.</item>
    /// <item>K8: ilk açılış sürümü 3; Level 1'i geçmiş kayıt brifingi ve Level 1 görevlerini görmez, yeni işaretleri ilk karşılaşmada görür.</item>
    /// </list></para>
    /// </summary>
    public class FtueSystem : MonoBehaviour
    {
        // kimlikler (kayıtta)
        public const string LessonThrow = "lesson_throw";
        public const string LessonPlace = "lesson_place";
        public const string LessonMerge = "lesson_merge";
        public const string LessonMarket = "lesson_market";
        public const string OpenedDaily = "open_daily";
        public const string OpenedHangar = "open_hangar";
        public const string TipBuff = "tip_buff";
        public const string LessonHangarBuy = "lesson_hangar_buy";
        public const string TipItem = "tip_item";
        public const string TipShop = "tip_shop";
        public const string TipContinue = "tip_continue";
        /// <summary>48: "ortadan çek" ipucu (bir kez).</summary>
        public const string TipLongPull = "tip_long_pull";
        public const string TipEnemyPrefix = "tip_enemy:";
        public const string TipPlanetPrefix = "tip_planet:";
        // 50 (Design Session #50)
        public const string BriefSeen = "brief";
        public const string LessonWild = "lesson_wild";
        public const string LessonFar = "lesson_far";
        public const string TipDieBack = "tip_die_back";
        public const string TipCore = "tip_core";
        public const string MissionL1 = "missions_l1";
        public const string MissionPad = "mission_pad";
        public const string MissionTank = "mission_tank";
        public const string TipBarrier = "tip_barrier";
        public const string TipUpgradeCard = "tip_card_upgrade";
        public const string TipRepairCard = "tip_card_repair";
        public const string TipFaceLevel = "tip_face_level";
        public const string TipSkip = "tip_skip";
        /// <summary>72: yenilgi özetinde "kısa çek" öğüdü (bir kez; Level 2+, atışların çoğu uzun çekişse).</summary>
        public const string TipShortPull = "tip_short_pull";
        /// <summary>72: yenilgi öğüdü olarak kullanılan kısa çekiş cümlesi (açılış ekranının 1. ipucuyla aynı anahtar).</summary>
        public const string ShortPullAdvice = "Short pull: the die lands close and comes back sooner.";
        public const string TipMarket = "tip_market";
        public const string TipHangarScreen = "tip_hangar";
        /// <summary>51 (K11): Hangar'ın ilk açılışındaki kalıcı yüz anlatımı (bir kez; eski kayıtlar da görür).</summary>
        public const string TipHangarIntro = "tip_hangar_intro";
        public const string TipDailyScreen = "tip_daily";
        public const string TipStars = "tip_stars";
        public const string OpenedEndless = "open_endless";
        /// <summary>69 (K2): Kontrollü / Serbest videolu kartı görüldü.</summary>
        public const string CardSteady = "card_steady";
        /// <summary>50 (15.10): Daily / Hangar açılınca menüde bir kez karartmalı el (kapanınca işaretlenir).</summary>
        public const string SpotDaily = "spot_daily";
        public const string SpotHangar = "spot_hangar";
        private const string SpotCallout = "spot";
        private const float SpotCalloutDrop = 100f;   // Daily'de yazının elin altından çıkması için (panel pikseli)
        public const string TipBuffPrefix = "tip_buff:";
        public const string PlanetBriefPrefix = "brief_planet:";
        private const int MaxStep = 19;   // 69: 19 = Kontrollü / Serbest kartı
        /// <summary>Kaydın ilk açılış sürümü: 1 dersler (Adım 1–5), 2 tek seferlik işaretler (Adım 6), 3 brifing ve görevler (50).</summary>
        private const int FtueVersion = 5;   // 69: videolu kartlar; 75 (#6): özetin yükseltme kartı
        /// <summary>75 (#6): Level 1 özetindeki tek yükseltme kartı (ilk Market dersinin yerine; Market ilk kez Level 3'ün özetinde).</summary>
        public const string LessonUpgradeCard = "lesson_upgrade_card";
        /// <summary>75 (#6): Level 1 özetinin ana düğmesi artık MARKET değil (yükseltme kartı + PLAY LEVEL 2). Eski K6 kodu duruyor.</summary>
        private static readonly bool MarketLessonInSummary = false;

        [SerializeField] private RunController run;
        [SerializeField] private DieThrower thrower;
        [SerializeField] private ThrowGuide guide;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private BuffManager buffs;
        [SerializeField] private FtueOverlay overlay;
        [Header("Draft, Market, ana ekran (K5–K7)")]
        [SerializeField] private DraftController draft;
        [SerializeField] private DraftScreen draftScreen;
        [SerializeField] private SummaryScreen summary;
        [SerializeField] private UpgradesScreen upgrades;
        [SerializeField] private MetaSystem meta;
        [SerializeField] private ArenaListScreen home;
        [SerializeField] private DailyScreen dailyScreen;
        [SerializeField] private HangarScreen hangarScreen;
        [SerializeField] private HangarSystem hangar;
        [Header("Tek seferlik işaretler (K8)")]
        [SerializeField] private ShopController shop;
        [SerializeField] private ShopScreen shopScreen;
        [SerializeField] private ContinueScreen continueScreen;
        [Tooltip("Yeni düşman doğduktan bu kadar sonra (sn, oyun zamanı; kapıdan çıkıp görünsün) üstünde işaret.")]
        [SerializeField] private float enemyTipDelay = 1.5f;
        [Tooltip("Düşman işaretinin süresi (sn, oyun zamanı).")]
        [SerializeField] private float enemyTipSeconds = 3.5f;
        [Tooltip("Tanıtım kartı kalkana kadar bekleme: ilk dalga başladıktan bu kadar sonra (sn; HudScreen.introLinger 0.4 + geçiş 0.18; " +
                 "32'den önce 2.5 / 2). Gezegen kuralı işareti bu anda, düşman işaretleri en erken bu anda.")]
        [SerializeField] private float planetTipDelay = 1f;
        [Tooltip("Gezegen kuralı işaretinin süresi (sn, oyun zamanı).")]
        [SerializeField] private float planetTipSeconds = 4f;

        [Header("Level 1 (K3, K4)")]
        [Tooltip("Hayalet elin çekişinin gücü, Steady sınırının bu oranı (Steady kalsın).")]
        [SerializeField, Range(0.3f, 0.95f)] private float handPowerOfSteady = 0.8f;
        [Tooltip("İlk dalganın bekleme çizgisi: elin atışının ilk değdiği yerin bu kadar ötesi (m).")]
        [SerializeField] private float holdBeyondLanding = 1.2f;
        [Tooltip("Bekleme çizgisine gelen ilk dalganın yürüyüş çarpanı (EnemyManager en az 0.1).")]
        [SerializeField, Range(0.1f, 1f)] private float holdPace = 0.1f;
        // 32: çizgideki düşmanın bekleme süresi her karede bu kadar tazelenir (atışla bırakılınca en çok bu kadar sonra yürür)
        private const float holdRefresh = 0.2f;
        [Tooltip("Steady / Wild yazısı bu seviyeye kadar (dahil) nişan alırken görünür.")]
        [SerializeField] private int steadyLabelUntilLevel = 2;
        [Tooltip("Buff işaretinin süresi (sn, oyun zamanı).")]
        [SerializeField] private float buffTipSeconds = 4f;

        [Header("Özelliklerin açılışı (K7)")]
        [Tooltip("Daily bu seviye (global numara) geçilince görünür.")]
        [SerializeField] private int dailyUnlockLevel = 2;
        [Tooltip("Hangar bu seviye geçilince görünür (Home Moon'un boss'u).")]
        [SerializeField] private int hangarUnlockLevel = 8;

        [Header("50: brifing, görevler, yeni işaretler")]
        [SerializeField] private BriefingScreen briefing;
        [Tooltip("69 (K1–K2): videolu kart (oynanış; Kontrollü / Serbest). Boşsa eski 3 sayfalık brifing.")]
        [SerializeField] private VideoCardScreen videoCard;
        [SerializeField] private HudScreen hud;
        [SerializeField] private Castle castle;
        [Tooltip("Çekirdek'in görünen modeli (brifingin 2. sayfasındaki işaret tepesini gösterir; boşsa barikat hattı).")]
        [SerializeField] private Transform coreVisual;
        [Tooltip("Serbest / uzak atış görevlerinde güç eşiği (uzak: tam çekişe yakın).")]
        [SerializeField, Range(0.5f, 1f)] private float farPower = 0.85f;

        [SerializeField] private bool logFtue = true;

        private bool _awaitThrow;
        private float _holdZ = float.NegativeInfinity;
        private bool _slowed;
        private float _dragPanelPx = 120f;
        private readonly List<DieBody> _hooked = new List<DieBody>(4);
        private Enemy _tipEnemy;
        private float _tipEnemyAt;
        private bool _planetTipPending;
        private float _wave1At = -1f;
        private int _itemTipCard = -1;
        private bool _shopTip, _continueTip;
        // 48: "ortadan çek" ipucu
        private const int LongPullTipWave = 2;
        private const float LongPullTipDelay = 1f;   // dalga başladıktan sonra (sn, oyun zamanı)
        private const float LongPullStartY = 0.56f;  // elin başladığı yer: panel boyunun bu oranı (üstten; giriş alt yarıda, < 0.5 alttan)
        private float _waveAt = -1f;
        private float _longPullPx = 300f;

        // 50
        private bool _briefOpen, _coreTipPending, _planetSayPending;
        private bool _hangarIntroOpen;   // 51 (K11)
        private bool _briefAfterPrivacy;   // 46 (Adım 4)
        private string _missionShown;
        private Mission[] _missionSet;
        private bool _missionsSaid;
        private string _draftTipId;
        private bool _draftTipDone;
        private readonly Dictionary<EnemyConfig, float> _coreDamage = new Dictionary<EnemyConfig, float>();
        private float _coreDamageOther;
        /// <summary>72: bu seviyedeki atışlar ve uzun çekişler (Serbest); yenilgi öğüdü için.</summary>
        private int _runThrows, _runLongThrows;
        /// <summary>72: bu yenilgide kısa çekiş öğüdü seçildi (özet yeniden doldurulursa aynı kalsın).</summary>
        private bool _shortPullChosen;
        private readonly HashSet<UnityEngine.UIElements.VisualElement> _chipHooks = new HashSet<UnityEngine.UIElements.VisualElement>();

        private ProgressData Data => run != null ? run.Progress : null;

        /// <summary>İlk atış dersi sürüyor (Level 1, ilk atış henüz yapılmadı).</summary>
        public bool AwaitingFirstThrow => _awaitThrow;
        /// <summary>İlk dalganın bekleme çizgisi (z; test).</summary>
        public float HoldZ => _holdZ;
        /// <summary>İlk dalga şu an yavaşlatılmış mı (test).</summary>
        public bool HoldingWave => _slowed;
        public int DailyUnlockLevel => dailyUnlockLevel;
        public int HangarUnlockLevel => hangarUnlockLevel;

        // ------------------------------------------------------------------ kayıt

        /// <summary>Bu kimlik görüldü / tamamlandı mı.</summary>
        public bool Seen(string id)
        {
            EnsureInit();
            return Data != null && Data.FtueSeen(id);
        }

        /// <summary>Kimliği görüldü yazar (yeni ise kaydeder). Yeni eklendiyse true.</summary>
        public bool Mark(string id, bool save = true)
        {
            EnsureInit();
            if (Data == null || !Data.MarkFtue(id)) return false;
            if (logFtue) Debug.Log("[FTUE] " + id);
            if (save && run.IsLoaded) run.SaveNow();
            return true;
        }

        /// <summary>Huninin adımı (bir kez; K11).</summary>
        public void Step(int step, string stepName)
        {
            EnsureInit();
            if (Data == null || !Data.MarkFtue("step:" + step)) return;
            Analytics.FtueStep(step, stepName);
            if (run.IsLoaded) run.SaveNow();
        }

        /// <summary>
        /// İlk açılış kaydını kurar ya da yükseltir (sürüm başına bir kez). Seviye geçilmiş kayıt (K10): sürüm 0'dan gelince dersler,
        /// açılmış özellikler ve huni adımları; sürüm 2'nin altından gelince geçilmiş seviyelerin işaretleri (düşman, gezegen, eşya,
        /// Supply Drop, Devam Et) görülmüş sayılır. Yeni oyuncu: yalnız sürüm yazılır.
        /// </summary>
        private void EnsureInit()
        {
            var d = Data;
            if (d == null || run == null || !run.IsLoaded) return;
            if (d.ftue == null) d.ftue = new FtueProgress();
            if (d.ftue.version >= FtueVersion) return;
            int from = d.ftue.version;
            d.ftue.version = FtueVersion;
            int cleared = HighestCleared();
            if (cleared <= 0) return;
            if (from < 1)
            {
                foreach (var id in new[] { LessonThrow, LessonPlace, LessonMerge, LessonMarket, TipBuff }) d.MarkFtue(id);
                if (cleared >= dailyUnlockLevel) d.MarkFtue(OpenedDaily);
                if (cleared >= hangarUnlockLevel) d.MarkFtue(OpenedHangar);
                if (cleared >= hangarUnlockLevel || (d.ownedFaces != null && d.ownedFaces.Count > 0)) d.MarkFtue(LessonHangarBuy);
                for (int i = 1; i <= MaxStep; i++) d.MarkFtue("step:" + i);
            }
            if (from < 3)
            {
                // 50 (K8): Level 1'i geçmiş kayıt brifingi ve Level 1 görevlerini görmez; yeni savaş / draft / menü işaretleri
                // görülmemiş kalır (ilk karşılaşmada çıkar)
                foreach (var id in new[] { BriefSeen, LessonWild, LessonFar, TipDieBack, TipCore, MissionL1, TipLongPull }) d.MarkFtue(id);
                for (int i = 15; i <= MaxStep; i++) d.MarkFtue("step:" + i);
                if (cleared >= 2) d.MarkFtue(MissionPad);
                if (cleared >= 3) d.MarkFtue(MissionTank);
                MarkPlanetBriefsUpTo(cleared);
            }
            if (from < 4)
            {
                // 69 (K4): Level 1'i geçmiş kayıt yeni kartları görmez (Nasıl Oynanır'da var)
                d.MarkFtue(CardSteady);
                d.MarkFtue("step:19");
            }
            if (from < 5) d.MarkFtue(LessonUpgradeCard);   // 75 (#6): Level 1'i geçmiş kayıt yükseltme kartını görmez
            int tips = MarkTipsUpTo(cleared);
            if (logFtue) Debug.Log("[FTUE] existing save v" + from + " (cleared up to LEVEL " + cleared + "): "
                                   + (from < 1 ? "lessons and " : "") + tips + " tips marked seen" + (from < 3 ? ", briefing and missions seen" : ""));
            run.SaveNow();
        }

        /// <summary>Global numarası cleared'a kadar olan seviyelerin tanıttığı şeylerin işaretleri görülmüş (eski kayıt). Yazılan sayı.</summary>
        private int MarkTipsUpTo(int cleared)
        {
            var c = run != null ? run.Campaign : null;
            var d = Data;
            if (c == null || d == null) return 0;
            int n = 0;
            for (int p = 0; p < c.PlanetCount; p++)
            {
                var pl = c.Planet(p);
                for (int l = 0; pl != null && l < pl.LevelCount; l++)
                {
                    var lv = pl.Level(l);
                    if (lv == null || c.Number(new LevelRef(p, l)) > cleared) continue;
                    if (!string.IsNullOrEmpty(pl.ftueTip) && d.MarkFtue(TipPlanetPrefix + pl.id)) n++;
                    var e = lv.introEnemy;
                    if (e != null && !string.IsNullOrEmpty(e.ftueTip) && d.MarkFtue(TipEnemyPrefix + e.id)) n++;
                    if (lv.unlockItems != null && lv.unlockItems.Length > 0 && d.MarkFtue(TipItem)) n++;
                    if (lv.unlocksShop && d.MarkFtue(TipShop)) n++;
                }
            }
            if (d.MarkFtue(TipContinue)) n++;
            return n;
        }

        /// <summary>50: ilk seviyesi geçilmiş gezegenlerin Komuta satırı görülmüş (eski kayıt).</summary>
        private void MarkPlanetBriefsUpTo(int cleared)
        {
            var c = run != null ? run.Campaign : null;
            if (c == null || Data == null) return;
            for (int p = 0; p < c.PlanetCount; p++)
                if (c.Planet(p) != null && c.Number(new LevelRef(p, 0)) <= cleared) Data.MarkFtue(PlanetBriefPrefix + c.Planet(p).id);
        }

        /// <summary>Geçilmiş en yüksek seviyenin global numarası (yoksa 0).</summary>
        public int HighestCleared()
        {
            var c = run != null ? run.Campaign : null;
            var d = Data;
            if (c == null || d == null) return 0;
            int best = 0;
            for (int p = 0; p < c.PlanetCount; p++)
            {
                var pl = c.Planet(p);
                for (int l = 0; pl != null && l < pl.LevelCount; l++)
                    if (Progression.IsCleared(d, pl.Level(l))) best = Mathf.Max(best, c.Number(new LevelRef(p, l)));
            }
            return best;
        }

        /// <summary>Global numarası verilen seviye geçildi mi.</summary>
        public bool IsLevelCleared(int number)
        {
            var c = run != null ? run.Campaign : null;
            if (c == null || Data == null) return false;
            var r = c.FromNumber(number);
            return r.IsValid && Progression.IsCleared(Data, c.Level(r));
        }

        /// <summary>K7: Daily görünür mü (Level 2 geçilince).</summary>
        public bool DailyUnlocked => IsLevelCleared(dailyUnlockLevel);

        /// <summary>K7: Hangar görünür mü (Home Moon'un boss'u geçilince ya da yüz alınmışsa).</summary>
        public bool HangarUnlocked =>
            IsLevelCleared(hangarUnlockLevel) || (Data != null && Data.ownedFaces != null && Data.ownedFaces.Count > 0);

        /// <summary>Test / Ayarlar ("Reset tips", K10): dersler ve işaretler baştan.</summary>
        [ContextMenu("Reset tips")]
        public void ResetTips()
        {
            if (Data == null) return;
            Data.ftue = new FtueProgress { version = FtueVersion };
            if (run.IsLoaded) run.SaveNow();
            if (overlay != null) { overlay.HideHand(); overlay.ClearWorld(); overlay.ClearCommand(); }
            _missionShown = null;
            if (logFtue) Debug.Log("[FTUE] tips reset");
        }

        // ------------------------------------------------------------------ yaşam döngüsü

        // 72: eğitim (TrainingSystem) aynı nesnede, aynı bağlantılarla
        /// <summary>72: Level 1'in eski dersleri (ilk atış eli, oynanış kartı, "uzağa at" ipucu) kapalı; eğitim (TrainingSystem) öğretiyor.</summary>
        private static readonly bool Level1Lessons = false;

        internal RunController RunRef => run;
        internal DieThrower ThrowerRef => thrower;
        internal ThrowGuide GuideRef => guide;
        internal WaveSpawner WavesRef => waves;
        internal EnemyManager EnemiesRef => enemies;
        internal FtueOverlay OverlayRef => overlay;
        internal Castle CastleRef => castle;

        private void Awake()
        {
            // 72 (LOG 71 Adım 17): Level 1'den önceki eğitim; sahneye dokunmadan bu nesneye eklenir
            if (GetComponent<TrainingSystem>() == null) gameObject.AddComponent<TrainingSystem>();
        }

        private void OnEnable()
        {
            if (run != null)
            {
                run.LevelStarted += OnLevelStarted;
                run.LevelEnded += OnLevelEnded;
                run.StateChanged += OnStateChanged;
            }
            if (waves != null)
            {
                waves.WaveStarted += OnWaveStarted;
                waves.WaveCleared += OnWaveCleared;
            }
            if (enemies != null)
            {
                enemies.Killed += OnKilled;
                enemies.Spawned += OnEnemySpawned;
            }
            if (shop != null)
            {
                shop.Opened += OnShopOpened;
                shop.Closed += OnShopClosed;
            }
            if (draft != null)
            {
                draft.LessonProvider = ProvideLesson;
                draft.Applied += OnDraftApplied;
                draft.Closed += OnDraftClosed;
            }
            if (meta != null) meta.Bought += OnMetaBought;
            if (hangar != null) hangar.Changed += OnHangarChanged;
            PrivacyScreen.FlowDone += OnPrivacyDone;   // 46 (Adım 4)
            if (castle != null) castle.Damaged += OnCoreDamaged;   // 50
            if (buffs != null) buffs.Collected += OnBuffCollected;   // 50
        }

        private void OnDisable()
        {
            if (run != null)
            {
                run.LevelStarted -= OnLevelStarted;
                run.LevelEnded -= OnLevelEnded;
                run.StateChanged -= OnStateChanged;
            }
            if (waves != null)
            {
                waves.WaveStarted -= OnWaveStarted;
                waves.WaveCleared -= OnWaveCleared;
            }
            if (enemies != null)
            {
                enemies.Killed -= OnKilled;
                enemies.Spawned -= OnEnemySpawned;
            }
            if (shop != null)
            {
                shop.Opened -= OnShopOpened;
                shop.Closed -= OnShopClosed;
            }
            if (draft != null)
            {
                if (draft.LessonProvider == (System.Func<DraftController, DraftLesson>)ProvideLesson) draft.LessonProvider = null;
                draft.Applied -= OnDraftApplied;
                draft.Closed -= OnDraftClosed;
            }
            if (meta != null) meta.Bought -= OnMetaBought;
            if (hangar != null) hangar.Changed -= OnHangarChanged;
            PrivacyScreen.FlowDone -= OnPrivacyDone;
            if (castle != null) castle.Damaged -= OnCoreDamaged;
            if (buffs != null) buffs.Collected -= OnBuffCollected;
            foreach (var d in _hooked)
                if (d != null)
                {
                    d.Launched -= OnLaunched;
                    d.Held -= OnDieHeld;   // 50
                }
            _hooked.Clear();
            if (_briefOpen && briefing != null) briefing.Cancel();
            if (videoCard != null && videoCard.IsShown) videoCard.Cancel();   // 69
            _briefOpen = false;
        }

        private void Start() => EnsureInit();

        private void HookDice()
        {
            if (thrower == null || thrower.Dice.Count == _hooked.Count) return;
            foreach (var d in thrower.Dice)
                if (d != null && !_hooked.Contains(d))
                {
                    d.Launched += OnLaunched;
                    d.Held += OnDieHeld;   // 50
                    _hooked.Add(d);
                }
        }

        private bool Playing => run != null && run.State == RunState.Playing && !run.IsPaused;
        private bool Normal => run != null && run.Tier <= 0;

        // ------------------------------------------------------------------ olaylar

        private void OnLevelStarted(LevelRef r, int tier)
        {
            HookDice();
            EndThrowLesson(false);
            _tipEnemy = null;
            _wave1At = -1f;
            var pl = run.Planet;
            _planetTipPending = pl != null && !string.IsNullOrEmpty(pl.ftueTip) && !Seen(TipPlanetPrefix + pl.id);
            // 50
            _coreDamage.Clear();
            _coreDamageOther = 0f;
            _runThrows = 0; _runLongThrows = 0; _shortPullChosen = false;   // 72
            _missionShown = null;
            _missionSet = null;
            _missionsSaid = false;
            _coreTipPending = false;
            _planetSayPending = false;
            if (overlay != null) overlay.ClearCommand();
            if (tier > 0 || run.IsEndless) return;
            int n = run.LevelNumber;
            // 72: Level 1'in ilk atış dersi, brifing / oynanış kartı, görevler ve Kontrollü / Serbest kartı eğitime (TrainingSystem) taşındı
            if (n == 1) Step(1, "level1_start");
            if (n == 2) Step(11, "level2_start");
            // 50 (K1): ilk açılışın brifingi. 71: Çekirdek'in işareti seviye başında değil, Çekirdek ilk hasar alınca (OnCoreDamaged)
            if (Level1Lessons && n == 1 && !Seen(BriefSeen) && briefing != null)   // 72: Level 1 artık ders değil (eğitim)
            {
                // 46 (Adım 4): ilk açılışın yaş / rıza ekranı açıksa brifing onun bitmesini bekler
                if (PrivacyScreen.Blocking)
                {
                    _briefAfterPrivacy = true;
                    if (thrower != null) thrower.InputLocked = true;   // atış dersinin eli yaş / rıza ekranının üstünde görünmesin
                }
                else OpenBriefing();
            }
            // 50 (K1): gezegene ilk varış (Home Moon'u brifing anlatır)
            _planetSayPending = pl != null && r.level == 0 && r.planet > 0 && !Seen(PlanetBriefPrefix + pl.id);
        }

        private void OnLevelEnded(RunResult r)
        {
            if (!r.Victory || r.Tier > 0 || r.Endless) return;
            // 50: Level 1 bitti: kalan görevler kapanır (birleştirme dersi gibi zorunlu değil)
            if (r.Number == 1 && Mark(MissionL1)) Step(18, "missions_done");
            if (r.Number == 1) Step(8, "level1_clear");
            if (r.Number == 2) Step(12, "level2_clear");
            if (r.Number == 3) Step(14, "level3_clear");
        }

        private void OnStateChanged(RunState s)
        {
            if (s == RunState.Playing) return;
            EndThrowLesson(false);
            _tipEnemy = null;
            _planetTipPending = false;
            if (overlay != null)
            {
                overlay.ClearWorld();
                overlay.HideCallout("aim");
                if (overlay.HandKey == "throw" || overlay.HandKey == "wild") overlay.HideHand();
                HideLongPull();   // 48
                overlay.ClearCommand();   // 50
                overlay.HideCallout("core");
                overlay.HideCallout("brief");
            }
            if (_briefOpen && briefing != null) briefing.Cancel();   // 50: menüye dönüldü
            if (videoCard != null && videoCard.IsShown) videoCard.Cancel();   // 69
            _steadyCardPending = false;
            _steadyCardOpen = false;
            _briefOpen = false;
            _briefAfterPrivacy = false;   // 46
            if (thrower != null && s == RunState.Menu) thrower.InputLocked = false;
            _missionShown = null;
            _waveAt = -1f;
        }

        private void OnWaveStarted(int wave)
        {
            _waveAt = Time.time;   // 48
            if (wave == 1) _wave1At = Time.time;
            if (wave == 1 && _planetSayPending && overlay != null && run.Planet != null && Mark(PlanetBriefPrefix + run.Planet.id))   // 50 (K1)
                overlay.Say(Loc.F("The swarm reached {0}. Hold the line!", Loc.T(run.Planet.displayName)), 5f);
            _planetSayPending = false;
            if (wave == 1 && _awaitThrow) UpdateHold();
        }

        private void OnWaveCleared(int wave)
        {
            if (wave == 1 && Normal && run.LevelNumber == 1) Step(5, "wave1_clear");
        }

        private void OnKilled(Enemy e)
        {
            if (run != null && run.State == RunState.Playing && Normal) Step(4, "first_kill");
            // 50 (K2): Level 3'ün görevi
            if (run != null && run.State == RunState.Playing && Normal && !run.IsEndless && run.LevelNumber == 3 && e != null && e.Config != null
                && (e.Config.id == "shield_tank" || e.Config.id == "elite_shield_tank")) Mark(MissionTank);
        }

        private void OnLaunched(DieBody die)
        {
            if (run == null || run.State != RunState.Playing) return;
            _runThrows++;
            if (!die.IsSteady) _runLongThrows++;   // 72: yenilgi öğüdü için
            if (Normal) Step(3, "first_throw");
            // 50 (K3): Level 1 görevleri: Serbest atış, ortadan tam güç (ilk atış dersinden sonra; sıra zorunlu değil)
            if (InLevel1Missions && Seen(LessonThrow))
            {
                if (!die.IsSteady && Mark(LessonWild)) Step(16, "wild_throw");
                // 53 (F) "Serbest görevi önce bitmeli" kuralı 69'da kalktı (Serbest görevi yok, uzağa atış onu da sayar)
                if (die.Power >= farPower && Mark(LessonFar))
                {
                    Step(17, "far_throw");
                    Mark(TipLongPull);
                }
            }
            if (_awaitThrow) EndThrowLesson(true);
        }

        // ------------------------------------------------------------------ ilk atış (K3)

        private void BeginThrowLesson()
        {
            _awaitThrow = true;
            _slowed = false;
            // A zarının eldeki üst yüzü Plasma Blast (Steady: kısa çekişte bu yüz kesin gelir; dürüst fizik)
            var faces = thrower != null ? thrower.FacesAt(0) : null;
            for (int s = 0; faces != null && s < DieFaces.SlotCount; s++)
                if (faces.Face(s) is FireballFace)
                {
                    thrower.PoseTopFace(0, s);
                    break;
                }
            // elin çekişi: Steady sınırının handPowerOfSteady'si; o atışın ilk değdiği yerin biraz ötesi bekleme çizgisi
            float limit = thrower != null ? thrower.SteadyLimitOf(0) : 0.4f;
            float power = Mathf.Clamp01(limit * handPowerOfSteady);
            var cfg = thrower != null ? thrower.Config : null;
            if (cfg != null)
            {
                float t = Mathf.Pow(power, 1f / Mathf.Max(0.05f, cfg.powerExponent));
                float cm = cfg.deadZoneCm + t * (cfg.maxDragCm - cfg.deadZoneCm);
                _dragPanelPx = DragPanelPx(cm);
            }
            _holdZ = float.NegativeInfinity;
            if (thrower != null && guide != null && thrower.Dice.Count > 0)
            {
                var start = thrower.Dice[0].Body.position;
                if (guide.Predict(start, thrower.LaunchVelocity(Vector3.forward, power), out var contact, out _))
                    _holdZ = contact.z + holdBeyondLanding;
            }
            if (logFtue) Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[FTUE] first throw lesson: hand power {0:0.00} (steady {1:0.00}), drag {2:0} px, hold line z {3:0.0}", power, limit, _dragPanelPx, _holdZ));
        }

        /// <summary>Çekiş uzunluğu (cm) → katman pikseli (DieThrower'ın dpi hesabı).</summary>
        private float DragPanelPx(float cm)
        {
            var cfg = thrower != null ? thrower.Config : null;
            if (cfg == null) return 120f;
            float dpi = Application.isEditor ? Screen.width / Mathf.Max(0.5f, cfg.editorPhoneWidthInches)
                : Screen.dpi > 1f ? Screen.dpi : cfg.fallbackDpi;
            return cm / 2.54f * dpi * (overlay != null ? overlay.PanelPerScreenPixel : 1f);
        }

        private void EndThrowLesson(bool thrown)
        {
            if (thrown)
            {
                Mark(LessonThrow);
                if (logFtue) Debug.Log("[FTUE] first throw done");
            }
            _awaitThrow = false;
            if (_slowed) RestorePace();
            if (overlay != null && overlay.HandKey == "throw") overlay.HideHand();
        }

        /// <summary>İlk dalga: öndeki düşman bekleme çizgisine geldiyse yürüyüş yavaşlar; çizgiye varan düşman durur.</summary>
        private void UpdateHold()
        {
            if (!_awaitThrow || enemies == null || waves == null || waves.CurrentWave != 1) return;
            float lead = float.PositiveInfinity;
            foreach (var e in enemies.Active)
                if (e != null && e.IsAlive) lead = Mathf.Min(lead, e.Position.z);
            bool near = lead <= _holdZ;
            if (near && !_slowed)
            {
                enemies.SetPace(holdPace);
                _slowed = true;
                if (logFtue) Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[FTUE] first wave waits at z {0:0.0}", lead));
            }
            // 32 (hata turu): çizgiye varan düşman ilk atışa kadar bekler (HoldTimer kısa tutulur, atışla kendiliğinden biter).
            // Önce %10 hızla yürümeye devam edip ~70 sn'de Core'u yıkıyordu: atmayan oyuncu Level 1'i kaybediyordu
            if (_slowed)
                foreach (var e in enemies.Active)
                    if (e != null && e.IsAlive && e.State == EnemyState.Walking && e.Position.z <= _holdZ)
                        e.HoldTimer = Mathf.Max(e.HoldTimer, holdRefresh);
        }

        private void RestorePace()
        {
            _slowed = false;
            if (enemies == null) return;
            var rec = waves != null ? waves.CurrentRecipe : null;
            enemies.SetPace(rec != null && rec.speedScale > 0f ? rec.speedScale : 1f);
        }

        // ------------------------------------------------------------------ kare

        private void Update()
        {
            HookDice();
            if (overlay == null || run == null) return;
            UpdateThrowLesson();
            UpdateSteadyCard();    // 69
            UpdateWildHand();      // 50
            UpdateLongPullTip();   // 48
            UpdateAimLabel();
            UpdateMissions();      // 50
            UpdateCoreTip();       // 50
            UpdateBuffTip();
            UpdateDieBackTip();    // 71
            UpdateEnemyTip();
            UpdatePlanetTip();
            UpdateDraftHand();
            UpdateItemTip();
            UpdateShopTip();
            UpdateContinueTip();
            UpdateDraftTip();      // 50
            UpdateMenuTips();      // 50
            UpdateChipHooks();     // 50
            UpdateMenuHand();
        }

        private void UpdateThrowLesson()
        {
            if (!_awaitThrow) return;
            if (!Playing)
            {
                if (overlay.HandKey == "throw") overlay.HideHand();
                return;
            }
            UpdateHold();
            if (thrower.IsAiming)
            {
                Step(2, "first_aim");
                if (overlay.HandKey == "throw") overlay.HideHand();
                return;
            }
            var die = thrower.Dice.Count > 0 ? thrower.Dice[0] : null;
            if (die == null || die.State != DieState.Held || thrower.InputLocked)
            {
                if (overlay.HandKey == "throw") overlay.HideHand();
                return;
            }
            float px = _dragPanelPx;
            overlay.ShowDrag("throw", () => overlay.World(die.Body.position), () =>
            {
                var p = overlay.World(die.Body.position);
                return p.HasValue ? p.Value + new Vector2(0f, px) : (Vector2?)null;
            });
        }

        /// <summary>
        /// 48: ilk atış dersinden sonra bir kez (Normal koşu, 2. dalga): hayalet el ekranın ortasından tam güçlü uzun bir çekiş
        /// gösterir, üstünde "START HIGHER, THROW FARTHER". Oyuncu nişan almaya başlayınca kalkar ve görülmüş sayılır. Elde zar yokken,
        /// girdi kilitliyken ya da başka bir el / ders varken beklenir.
        /// </summary>
        private void UpdateLongPullTip()
        {
            // 72: "START HIGHER, THROW FARTHER" kalktı: eğitim uzun ve kısa çekişi birlikte öğretiyor; yalnız uzağa atmayı öğütlemesin
            if (!Level1Lessons)
            {
                if (overlay.HandKey == "long-pull") HideLongPull();
                return;
            }
            // 50 (K3): Level 1'in "ortadan uzağa at" görevinde her dalgada; el nişan alınınca kalkar, görev tam güçlü atışla biter
            bool mission = _missionShown == LessonFar;
            bool shown = overlay.HandKey == "long-pull";
            if (shown && thrower != null && thrower.IsAiming)
            {
                if (!mission) Mark(TipLongPull);
                HideLongPull();
                return;
            }
            bool want = Playing && Normal && Time.timeScale > 0f && !_awaitThrow && thrower != null && !thrower.InputLocked && !thrower.IsAiming
                        && waves != null && (mission || (waves.CurrentWave >= LongPullTipWave && _waveAt >= 0f && Time.time >= _waveAt + LongPullTipDelay))
                        && AnyDieHeld() && (shown || overlay.HandKey == null) && Seen(LessonThrow) && (mission || !Seen(TipLongPull));
            if (!want)
            {
                if (shown) HideLongPull();
                return;
            }
            if (shown) return;
            var cfg = thrower.Config;
            _longPullPx = DragPanelPx(cfg != null ? cfg.maxDragCm : 3.5f);
            float px = _longPullPx;
            overlay.ShowDrag("long-pull", () => LongPullFrom(), () =>
            {
                var a = LongPullFrom();
                if (!a.HasValue) return null;
                float bottom = overlay.Size.y * 0.94f;
                return new Vector2(a.Value.x, Mathf.Min(bottom, a.Value.y + px));
            });
            // 71: yazı kutusu kalktı (görev satırı aynı şeyi söylüyor: "Ortadan çek, uzağa at"); el yeter
            if (logFtue) Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[FTUE] long pull tip: wave {0}, drag {1:0} px", waves.CurrentWave, px));
        }

        /// <summary>48: ipucundaki elin başladığı yer (katmanın ortası, alt yarının üst kısmı).</summary>
        private Vector2? LongPullFrom()
        {
            var size = overlay.Size;
            if (size.x <= 0f || size.y <= 0f) return null;
            return new Vector2(size.x * 0.5f, size.y * LongPullStartY);
        }

        private bool AnyDieHeld()
        {
            if (thrower == null) return false;
            foreach (var d in thrower.Dice)
                if (d != null && d.State == DieState.Held) return true;
            return false;
        }

        private void HideLongPull()
        {
            if (overlay == null) return;
            if (overlay.HandKey == "long-pull") overlay.HideHand();
            overlay.HideCallout("long-pull");
        }

        private void UpdateAimLabel()
        {
            // 74 (geliştirici: "level1deki o zarın rastgele ve serbest yazıalrını falan kaldır çok fazla çıkıyor level2de falan da"):
            // nişan halkasının üstündeki KONTROLLÜ · BU YÜZ / SERBEST · RASTGELE YÜZ yazısı kapalı (eğitim öğretiyor).
            const bool aimLabelOn = false;
            bool on = aimLabelOn && Playing && Normal && run.LevelNumber <= steadyLabelUntilLevel && guide != null && guide.IsShowing && thrower.IsAiming;
            if (!on)
            {
                overlay.HideCallout("aim");
                return;
            }
            bool steady = thrower.AimSteady;
            overlay.ShowCallout("aim", Loc.T(steady ? "STEADY  ·  THIS FACE" : "WILD  ·  RANDOM FACE"), () => overlay.World(guide.LastContact), -1f, true);
        }

        /// <summary>
        /// İlk pad'de "ÜSTÜNDEN YUVARLA"; 50 (K4): her pad türünün ilk görünüşünde kendi işareti (×2, ×3, Sticky, Echo, Heavy).
        /// Aynı anda bir işaret.
        /// </summary>
        private void UpdateBuffTip()
        {
            if (buffs == null || !Playing || Time.timeScale <= 0f || buffs.Active.Count == 0 || _awaitThrow || !Seen(LessonThrow)
                || overlay.HasCallout("buff")) return;
            foreach (var v in buffs.Active)
            {
                if (v == null || v.Config == null) continue;
                bool first = !Seen(TipBuff);
                bool kind = !Seen(TipBuffPrefix + v.Config.id);
                if (!first && !kind) continue;
                string text = PadTip(v.Config);
                // 71: "ÜSTÜNDEN YUVARLA" ön satırı kalktı (Level 2'nin görevi öğretiyor); işaret tek kısa satır
                if (text == null) continue;
                var view = v;
                overlay.ShowCallout("buff", text, () => view != null && view.isActiveAndEnabled ? overlay.World(view.transform.position) : null,
                    buffTipSeconds + 1f, true);
                Mark(TipBuff);
                Mark(TipBuffPrefix + v.Config.id);
                return;
            }
        }

        /// <summary>50 (K4): pad türünün işareti (yoksa null).</summary>
        private static string PadTip(BuffConfig b)
        {
            switch (b.id)
            {
                // 71: kısa (geliştirici: tutorial yazıları kalabalık)
                case "double": return Loc.T("×2 POWER");
                case "triple": return Loc.T("×3 POWER");
                case "sticky": return Loc.T("STICKY: STOPS WHERE IT LANDS");
                case "echo": return Loc.T("ECHO: FACE TWICE");
                case "heavy": return Loc.T("HEAVY: HITS HARDER");
                default: return null;
            }
        }

        // ------------------------------------------------------------------ draft (K5)

        private DraftLesson ProvideLesson(DraftController d)
        {
            // 75 (#6): Level 1 eğitim (kart yok); kart dersi Level 2'nin ilk draft'ında (Level 1'i eski düzenle oynayanda yine Level 1)
            if (run == null || run.State != RunState.Playing || run.Tier > 0 || run.LevelNumber > 2) return DraftLesson.None;
            if (!Seen(LessonPlace)) return DraftLesson.FirstPlace;
            if (!Seen(LessonMerge) && d.MergeCandidate() != null) return DraftLesson.Merge;
            return DraftLesson.None;
        }

        private void OnDraftApplied(DraftController d, DraftPlacement p)
        {
            if (run == null || run.Tier > 0) return;
            bool face = p.Kind == PlaceKind.Replace || p.Kind == PlaceKind.Merge;
            if (face || p.Kind == PlaceKind.Upgrade || p.Kind == PlaceKind.Equip || p.Kind == PlaceKind.EquipReplace) Step(6, "first_place");
            if (d.Lesson == DraftLesson.FirstPlace) Mark(LessonPlace);
            if (p.Kind == PlaceKind.Merge)
            {
                Step(7, "first_merge");
                if (d.Lesson == DraftLesson.Merge) Mark(LessonMerge);
            }
        }

        private void OnDraftClosed(DraftController d, bool applied)
        {
            // 69 (K2): Level 1'in ilk draft'ından sonra Kontrollü / Serbest kartı
            // 72: kart kalktı; Kontrollü / Serbest eğitimde elle öğretiliyor (TrainingSystem)
            // birleştirme dersi zorunlu değil (K2): geçilse de görülmüş sayılır
            if (d.LastLesson == DraftLesson.Merge) Mark(LessonMerge);
            if (overlay != null)
            {
                if (overlay.HandKey != null && overlay.HandKey.StartsWith("draft")) overlay.HideHand();
                overlay.HideCallout("draft");
            }
        }

        /// <summary>Ders sürerken: kart → hedef yüz sürüklemesi; yerleşim seçilince CONTINUE'ya dokunma.</summary>
        private void UpdateDraftHand()
        {
            if (draft == null || draftScreen == null || !draft.IsOpen || !draftScreen.IsShown || draft.Lesson == DraftLesson.None)
            {
                if (overlay.HandKey != null && overlay.HandKey.StartsWith("draft")) overlay.HideHand();
                overlay.HideCallout("draft");
                return;
            }
            if (draft.Pending.IsValid)
            {
                var cont = draftScreen.ContinueButton;
                overlay.ShowTap("draft-confirm", () => overlay.On(cont));
                overlay.HideCallout("draft");
                return;
            }
            int die, slot;
            bool merge = draft.Lesson == DraftLesson.Merge;
            if (!LessonTarget(merge, out die, out slot))
            {
                overlay.HideHand();
                return;
            }
            var card = draftScreen.CardElement(0);
            var cell = draftScreen.CellElement(die, slot);
            var net = draftScreen.NetElement(die);
            overlay.ShowDrag(merge ? "draft-merge" : "draft-place", () => overlay.On(card), () => overlay.On(cell));
            // 32 (hata turu; 30'un açık konusu): işaret hedef hücrenin hemen üstündeyken komşu yüzü örtüyordu. Zar açılımının
            // üstüne (harfin üstü) çıkar, oku hedef hücrenin hizasında kalır
            draftScreen.QuietIdleHint = true;   // 71: ders işareti varken alttaki genel ipucu satırı gizli (üst üste binmesin)
            overlay.ShowCallout("draft", Loc.T(merge ? "MATCH = LEVEL UP" : "FILL A BLANK FACE"), () =>
            {
                var at = overlay.On(cell, 0.5f, 0f);
                var top = overlay.On(net, 0.5f, 0f);
                return at.HasValue && top.HasValue ? new Vector2(at.Value.x, Mathf.Min(at.Value.y, top.Value.y)) : at;
            });
        }

        /// <summary>Dersin hedef yüzü: FirstPlace'te A zarının ilk Blank'i (yoksa Blank'i olan ilk zar); Merge'de ilk kartın yüzü.</summary>
        private bool LessonTarget(bool merge, out int die, out int slot)
        {
            die = slot = -1;
            if (draft.Offer.Count == 0) return false;
            var want = merge ? draft.Offer[0].Face : null;
            for (int d = 0; d < thrower.Count; d++)
            {
                var f = thrower.FacesAt(d);
                for (int s = 0; f != null && s < DieFaces.SlotCount; s++)
                {
                    var cur = f.Slot(s);
                    bool ok = merge ? cur.face == want && cur.level < cur.face.MaxLevel : cur.face == null || cur.face is BlankFace;
                    if (!ok) continue;
                    die = d;
                    slot = s;
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ Market (K6)

        /// <summary>K6: Level 1 ilk kez geçildi, Market dersi görülmedi ve bir yükseltme alınabiliyor: özetin ana düğmesi MARKET.</summary>
        public bool MarketLessonPending(RunResult r)
        {
            if (!MarketLessonInSummary) return false;   // 75 (#6): yerine yükseltme kartı (UpgradeCardNode)
            if (!r.Victory || r.Tier > 0 || r.Number != 1 || Seen(LessonMarket) || meta == null) return false;
            foreach (var n in meta.Nodes)
                if (meta.Check(n, n.perDie ? 0 : -1) == MetaBlock.None) return true;
            return false;
        }

        /// <summary>Özetin MARKET düğmesi (K6).</summary>
        public void MarketOpened() => Step(9, "market_open");

        /// <summary>
        /// 75 (#6; geliştirici: "Özette tek yükseltme kartı"): Level 1 ilk kez geçildi ve kart görülmedi: özette sunulacak tek
        /// yükseltme (alınabilen; önce Çekirdek canı, yoksa en ucuz genel yükseltme). Yoksa null.
        /// </summary>
        public MetaNodeConfig UpgradeCardNode(RunResult r)
        {
            if (!r.Victory || r.Tier > 0 || r.Endless || r.Challenge || r.Number != 1 || meta == null || Seen(LessonUpgradeCard)) return null;
            if (!RemoteConfig.L1UpgradeCard(true)) return null;   // 75 (1.11): uzak ayarla kapatılabilir
            MetaNodeConfig best = null;
            foreach (var n in meta.Nodes)
            {
                if (n == null || n.perDie || meta.Check(n) != MetaBlock.None) continue;
                if (n.effect == MetaEffect.CastleHp) return n;
                if (best == null || meta.Price(n) < meta.Price(best)) best = n;
            }
            return best;
        }

        /// <summary>
        /// 75 (3.4): yenilgi özetinde tek yükseltme kartı: şimdi alınabilen bir Market yükseltmesi varsa (Çekirdek canı öncelikli,
        /// yoksa en ucuzu). Kayıp → güçlen → tekrar dene döngüsü tek dokunuşla (Habby şablonu; 1.5'teki kartın aynısı).
        /// Kampanya, Level 2+; sonsuz / Meydan Okuma / zafer değil. Uzak ayarla kapatılabilir (defeatCard).
        /// </summary>
        public MetaNodeConfig DefeatCardNode(RunResult r)
        {
            if (r.Victory || r.Tier > 0 || r.Endless || r.Challenge || r.Level == null || r.Number < 2 || meta == null) return null;
            if (!RemoteConfig.DefeatCard(true)) return null;
            MetaNodeConfig best = null;
            foreach (var n in meta.Nodes)
            {
                if (n == null || n.perDie || meta.Check(n) != MetaBlock.None) continue;
                if (n.effect == MetaEffect.CastleHp) return n;
                if (best == null || meta.Price(n) < meta.Price(best)) best = n;
            }
            return best;
        }

        /// <summary>75 (#6): Market ilk kez Level 3'ün özetinde (zaferde); yenilgide ve Market'i görmüş oyuncuda hep.</summary>
        public bool MarketHiddenInSummary(RunResult r) =>
            r.Victory && r.Tier <= 0 && !r.Endless && !r.Challenge && r.Number >= 1 && r.Number <= 2 && !Seen(LessonMarket);

        /// <summary>75 (#6): yükseltme kartı gösterildi (huni 9).</summary>
        public void UpgradeCardShown() => Step(9, "upgrade_card");

        /// <summary>75 (#6): özetteki kart alınıyor (Market dersi sayılmasın).</summary>
        public bool CardBuying { get; set; }

        /// <summary>69 (K5): el dersin "PLAY LEVEL 2"sinde (özetin yeni MARKET düğmesiyle açılan Market'te BACK de ana düğme olur, el çıkmasın).</summary>
        private bool _lessonPlayHand;

        /// <summary>72: ilk Market dersi açıldığı an (gerçek zaman; -1 kapalı).</summary>
        private float _marketLessonSince = -1f;
        /// <summary>72: ilk Market dersinde yükseltme düğmeleri Market açıldıktan bu kadar sn (gerçek zaman) sonra parlar.</summary>
        private const float MarketGlowDelay = 1.5f;

        private void OnMetaBought(MetaNodeConfig node, int die)
        {
            Step(10, "first_buy");
            if (CardBuying) { Mark(LessonUpgradeCard); return; }   // 75 (#6): özetin kartı; Market dersi Market'in ilk açılışında
            if (Seen(LessonMarket) || run == null || run.State == RunState.Playing) return;
            Mark(LessonMarket);
            // özetten açılan Market'te BACK, "PLAY LEVEL 2" olur
            // 69 (K5): yalnız dersin Market'inde (özetin MARKET düğmesi kendi PLAY / RETRY LEVEL n'ini kurar; ilk alım orada olursa ezilmesin)
            if (upgrades != null && upgrades.IsShown && run.HasNextLevel && summary != null && summary.InMarketLesson)
            {
                var next = run.NextTarget();
                var c = run.Campaign;
                upgrades.SetPlayNext(Loc.F("PLAY LEVEL {0}", c != null ? c.Number(next) : 2), () => run.PlayNext());
                _lessonPlayHand = true;
            }
        }

        // ------------------------------------------------------------------ ana ekran (K6, K7)

        private void UpdateMenuHand()
        {
            if (run == null) return;
            if (_lessonPlayHand && (upgrades == null || !upgrades.IsShown)) _lessonPlayHand = false;   // 69 (K5)
            string want = null;
            System.Func<Vector2?> at = null;
            bool menu = run.State == RunState.Menu && home != null && home.IsShown;
            bool window = (dailyScreen != null && dailyScreen.IsShown) || (upgrades != null && upgrades.IsShown)
                          || (SettingsScreen.Main != null && SettingsScreen.Main.IsShown)   // 33
                          || (HowToScreen.Main != null && HowToScreen.Main.IsShown);   // 75 (1.7c)

            // 72: ilk Market dersi: el yok; Market açıldıktan MarketGlowDelay sn sonra alınabilen düğmeler parlar
            bool marketLesson = upgrades != null && upgrades.IsShown && summary != null && summary.IsShown && !Seen(LessonMarket);
            if (marketLesson) { if (_marketLessonSince < 0f) _marketLessonSince = Time.unscaledTime; }
            else _marketLessonSince = -1f;
            if (upgrades != null) upgrades.SetLessonGlow(marketLesson && Time.unscaledTime - _marketLessonSince >= MarketGlowDelay);

            // K6: özetten Market'e. 72: rıza soruları (Level 1'in özetinde) açıkken el yok; cevaplanınca gelir
            if (PrivacyScreen.Showing || PrivacyScreen.Pending) { }
            else if (summary != null && summary.InMarketLesson && (upgrades == null || !upgrades.IsShown))
            {
                var b = summary.PrimaryButton;
                want = "summary-market";
                at = () => overlay.On(b);
            }
            else if (summary != null && summary.CardBuyButton != null && (upgrades == null || !upgrades.IsShown))
            {
                var b = summary.CardBuyButton;   // 75 (#6): Level 1 özetinin yükseltme kartı
                want = "summary-card";
                at = () => overlay.On(b);
            }
            else if (upgrades != null && upgrades.IsShown && summary != null && summary.IsShown)
            {
                if (!Seen(LessonMarket))
                {
                    // 72: el yok (eskiden alınabilen en ucuz yükseltmeyi gösteriyordu: Kontrollü menzil); düğmeler parlar (yukarıda)
                }
                else if (_lessonPlayHand && upgrades.BackButton != null && upgrades.BackButton.ClassListContains("button--primary"))   // 69 (K5): yalnız dersin PLAY LEVEL 2'si
                {
                    var b = upgrades.BackButton;
                    want = "market-play";
                    at = () => overlay.On(b);
                }
            }

            // K7: Daily (Level 2'den sonra), Hangar (boss'tan sonra): NEW rozeti + el
            bool dailyNew = menu && DailyUnlocked && !Seen(OpenedDaily);
            if (home != null && home.DailyButton != null) overlay.SetBadge(home.DailyButton, dailyNew);
            if (dailyScreen != null && dailyScreen.IsShown && DailyUnlocked && !Seen(OpenedDaily))
            {
                Mark(OpenedDaily);
                Step(13, "daily_open");
            }
            bool hangarNew = menu && HangarUnlocked && !Seen(OpenedHangar);
            if (home != null && home.NavHangar != null) overlay.SetBadge(home.NavHangar, hangarNew);
            if (menu && home.CurrentTab == "Hangar" && HangarUnlocked && !Seen(OpenedHangar)) Mark(OpenedHangar);

            // 50 (15.10, geliştirici: "Şu parmak sürekli görünmesin menüde kanka görünüyorsa da daha belli olsun arka taraf kararsın
            // falan bir kere tıklayınca da daha çıkmasın"): Daily / Hangar açılınca menüde bir kez karartma + el + yazı. Hedefe
            // dokununca o ekran açılır; dışarı dokununca kapanır; ikisinde de bir daha çıkmaz (sonra yalnız NEW rozeti). Eskiden el,
            // ekran açılana kadar her menüde sürekli dönüyordu. Başka bir işaret açıkken beklenir.
            // 51 (K11): eskiden burada hayalet el alınabilen ilk yüzü de gösterirdi; artık Hangar'ın ilk açılışında anlatım (aşağıda)
            string spot = null;
            UnityEngine.UIElements.VisualElement spotAt = null;
            string callouts = overlay.CalloutIds;
            bool calm = callouts.Length == 0 || callouts == SpotCallout;
            if (want == null && menu && !window && calm && (briefing == null || !briefing.IsShown))
            {
                if (dailyNew && home.CurrentTab == "Planets" && !Seen(SpotDaily)) { spot = SpotDaily; spotAt = home.DailyButton; }
                else if (hangarNew && !Seen(SpotHangar)) { spot = SpotHangar; spotAt = home.NavHangar; }
            }
            if (spot != null)
            {
                var b = spotAt;
                string id = spot;
                bool top = spot == SpotDaily;   // Daily üst çubukta: yazı altında; Hangar alt çubukta: yazı üstünde
                want = top ? "home-daily" : "home-hangar";
                at = () => overlay.On(b);
                overlay.ShowSpotlight(spot, b, () => Mark(id));
                // yazı elin altında kalmasın: Daily'de el düğmenin altına sarkıyor, yazı biraz aşağıda
                overlay.ShowCallout(SpotCallout, Loc.T(top ? "DAILY REWARDS UNLOCKED" : "HANGAR UNLOCKED"), () =>
                {
                    var p = overlay.On(b, 0.5f, top ? 1f : 0f);
                    return p.HasValue && top ? p.Value + new Vector2(0f, SpotCalloutDrop) : p;
                }, -1f, false, top);
            }
            else if (overlay.SpotKey != null || overlay.HasCallout(SpotCallout))
            {
                overlay.HideSpotlight();
                overlay.HideCallout(SpotCallout);
            }

            // 51 (K11): Hangar'ın ilk açılışında 3 sayfalık anlatım (brifing penceresi); bir kez
            if (menu && !window && home.CurrentTab == "Hangar" && hangarScreen != null && hangarScreen.BodyShown && !Seen(TipHangarIntro)
                && !_hangarIntroOpen && briefing != null && !briefing.IsShown)
                OpenHangarIntro();

            if (want != null) overlay.ShowTap(want, at);
            else if (overlay.HandKey != null && (overlay.HandKey.StartsWith("summary") || overlay.HandKey.StartsWith("market")
                     || overlay.HandKey.StartsWith("home") || overlay.HandKey.StartsWith("hangar")))
                overlay.HideHand();
        }

        // ------------------------------------------------------------------ tek seferlik işaretler (K8)

        private void OnEnemySpawned(Enemy e)
        {
            if (_tipEnemy != null || e == null || e.Config == null || string.IsNullOrEmpty(e.Config.ftueTip)) return;
            if (run == null || run.State != RunState.Playing || Seen(TipEnemyPrefix + e.Config.id)) return;
            _tipEnemy = e;
            _tipEnemyAt = Time.time + enemyTipDelay;
        }

        /// <summary>
        /// Yeni düşman: doğuştan enemyTipDelay sonra (tanıtım kartı kalkmadan değil) üstünde işaret (öldüyse aynı türün sonraki doğuşunda).
        /// </summary>
        private void UpdateEnemyTip()
        {
            if (_tipEnemy == null || !Playing || Time.time < _tipEnemyAt || (_wave1At >= 0f && Time.time < _wave1At + planetTipDelay)) return;
            var e = _tipEnemy;
            _tipEnemy = null;
            var cfg = e.Config;
            if (!e.IsAlive || cfg == null || !Mark(TipEnemyPrefix + cfg.id)) return;
            float up = TopOffset(e);
            overlay.ShowCallout("enemy", Loc.T(cfg.ftueTip),
                () => e != null && e.IsAlive && e.Config == cfg ? overlay.World(e.Position + Vector3.up * up) : null, enemyTipSeconds, true);
        }

        /// <summary>Düşmanın tepesinin pivotundan yüksekliği (görünen gövde; yoksa 1.8 m).</summary>
        private static float TopOffset(Enemy e)
        {
            float top = float.NegativeInfinity;
            foreach (var r in e.GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is ParticleSystemRenderer)) top = Mathf.Max(top, r.bounds.max.y);
            return float.IsInfinity(top) ? 1.8f : Mathf.Clamp(top - e.Position.y + 0.15f, 0.6f, 5f);
        }

        /// <summary>Gezegenin ilk seviyesi: tanıtım kartı kalkınca kuralın üstünde (buz / baca / rüzgâr; yoksa A zarının yanında) işaret.</summary>
        private void UpdatePlanetTip()
        {
            if (!_planetTipPending || !Playing || _wave1At < 0f || Time.time < _wave1At + planetTipDelay) return;
            _planetTipPending = false;
            var pl = run.Planet;
            if (pl == null || string.IsNullOrEmpty(pl.ftueTip) || !Mark(TipPlanetPrefix + pl.id)) return;
            Vector3 at;
            if (!RuleAnchor(out at))
            {
                var die = thrower != null && thrower.Dice.Count > 0 ? thrower.Dice[0] : null;
                at = (die != null ? die.Body.position : thrower != null ? thrower.transform.position : Vector3.zero) + Vector3.up * 0.4f;
            }
            overlay.ShowCallout("planet", Loc.T(pl.ftueTip), () => overlay.World(at), planetTipSeconds, true);
        }

        /// <summary>Kuralın sahadaki nesnesi (buz alanı, lav bacası, rüzgâr koridoru): zarların düştüğü bölgeye en yakın olan.</summary>
        private static bool RuleAnchor(out Vector3 at)
        {
            var target = new Vector3(0f, 0f, 7f);
            float best = float.PositiveInfinity;
            at = Vector3.zero;
            foreach (var z in FindObjectsByType<SurfaceZone>(FindObjectsSortMode.None)) Consider(z.transform.position, target, ref best, ref at);
            foreach (var v in FindObjectsByType<LavaVent>(FindObjectsSortMode.None)) Consider(v.transform.position, target, ref best, ref at);
            foreach (var w in FindObjectsByType<WindLane>(FindObjectsSortMode.None)) Consider(w.transform.position, target, ref best, ref at);
            if (float.IsInfinity(best)) return false;
            at.y = Mathf.Max(at.y, 0f) + 0.2f;
            return true;
        }

        private static void Consider(Vector3 p, Vector3 target, ref float best, ref Vector3 at)
        {
            float d = (new Vector2(p.x, p.z) - new Vector2(target.x, target.z)).sqrMagnitude;
            if (d >= best) return;
            best = d;
            at = p;
        }

        /// <summary>İlk eşya kartı (ders dışı draft): kartın altında "DRAG TO ITEM SLOT" (draft kapanınca kalkar).</summary>
        private void UpdateItemTip()
        {
            bool open = draft != null && draftScreen != null && draft.IsOpen && draftScreen.IsShown && !draft.IsSingle;
            if (!open)
            {
                if (_itemTipCard >= 0) overlay.HideCallout("draft-item");
                _itemTipCard = -1;
                return;
            }
            if (_itemTipCard >= 0 && draftScreen.PlayerActed)
            {
                // 32 (hata turu): ilk dokunuşta işaret kalkar, altındaki ipucu yazısı (bağlama göre) geri gelir
                overlay.HideCallout("draft-item");
                draftScreen.QuietIdleHint = false;
                _itemTipCard = -2;
                return;
            }
            if (_itemTipCard < 0 && draft.Lesson == DraftLesson.None && !Seen(TipItem))
                for (int i = 0; i < draft.Offer.Count; i++)
                    if (draft.Offer[i].Kind == CardKind.Item)
                    {
                        _itemTipCard = i;
                        Mark(TipItem);
                        break;
                    }
            if (_itemTipCard < 0) return;
            var card = draftScreen.CardElement(_itemTipCard);
            overlay.ShowCallout("draft-item", Loc.T("DRAG TO ITEM SLOT"), () => overlay.On(card, 0.5f, 1f), -1f, false, true);
            draftScreen.QuietIdleHint = true;   // 32: işaret genel ipucunun üstüne düşüyordu (16:9 / 3:4)
        }

        private void OnShopOpened(ShopController s)
        {
            if (Seen(TipShop)) return;
            _shopTip = true;
            Mark(TipShop);
        }

        private void OnShopClosed(ShopController s)
        {
            _shopTip = false;
            if (overlay != null) overlay.HideCallout("shop");
        }

        /// <summary>İlk Supply Drop: scrap göstergesinin altında "KILLS EARN SCRAP".</summary>
        private void UpdateShopTip()
        {
            if (!_shopTip || shopScreen == null) return;
            var chip = shopScreen.GoldChip;
            overlay.ShowCallout("shop", Loc.T("KILLS EARN SCRAP: SPEND IT HERE"), () => shopScreen.IsShown ? overlay.On(chip, 0.5f, 1f) : null, -1f, false, true);   // 50 (K6)
        }

        /// <summary>İlk Devam Et: başlığın üstünde "SECOND CHANCE".</summary>
        private void UpdateContinueTip()
        {
            bool shown = continueScreen != null && continueScreen.IsShown;
            if (!shown)
            {
                if (_continueTip) overlay.HideCallout("continue");
                _continueTip = false;
                return;
            }
            if (!_continueTip && !Seen(TipContinue))
            {
                _continueTip = true;
                Mark(TipContinue);
            }
            if (!_continueTip) return;
            var title = continueScreen.TipAnchor;
            overlay.ShowCallout("continue", Loc.T("SECOND CHANCE"), () => overlay.On(title, 0.5f, 0f));
        }

        // ================================================================== 50 (Design Session #50)

        private struct Mission
        {
            public readonly string Id, Text;
            public Mission(string id, string text)
            {
                Id = id;
                Text = text;
            }
        }

        /// <summary>72: kısa çekiş öğüdünün zamanı: normal basamak, Level 2+, en az 6 atış, yarısı ya da fazlası uzun çekiş, daha önce verilmedi.</summary>
        private bool ShortPullAdviceDue => run != null && Normal && !run.IsEndless && run.LevelNumber >= 2 && !Seen(TipShortPull)
                                           && _runThrows >= 6 && _runLongThrows * 2 >= _runThrows;

        /// <summary>K2–K3: Level 1'in görevleri (sıra zorunlu değil; ilk bitmemiş olan panelde).</summary>
        private static readonly Mission[] Level1Missions =
        {
            new Mission(LessonThrow, "Short pull: STEADY throw"),
            // 69 (K3): "Long pull: WILD throw" kalktı (Kontrollü / Serbest kartı anlatıyor; uzağa atış zaten Serbest)
            new Mission(LessonFar, "Start higher, throw far"),
            new Mission(LessonPlace, "Put a new face on your die"),
            // 64 (Design Session #64, K3): birleştirme kalktı → "Match a face to level it up" görevi çıkarıldı
        };
        private static readonly Mission[] Level2Missions = { new Mission(MissionPad, "Roll a die over a pad") };
        private static readonly Mission[] Level3Missions = { new Mission(MissionTank, "Destroy a Shield Tank") };
        /// <summary>53 (F): "TAMAM!" gösterilmiş görevler (sırası dışında bitenler dahil).</summary>
        private readonly HashSet<string> _missionsAcked = new HashSet<string>();
        private Mission[] _ackSet;

        /// <summary>Level 1'in görevleri sürüyor (Normal koşu).</summary>
        private bool InLevel1Missions => false;   // 72: Level 1 görevleri eğitime taşındı (geliştirici: "level1 ise artık tutorial görevi görmesin")

        /// <summary>Test: panelde gösterilen görevin kimliği (yoksa null).</summary>
        public string CurrentMission => _missionShown;
        /// <summary>Test: brifing açık.</summary>
        public bool BriefingOpen => _briefOpen;

        /// <summary>60: ana ekranda FTUE işareti (el, yazı, spot, anlatım) yok; bildirim izni penceresi bunu bekler.</summary>
        public bool Calm => overlay == null || (overlay.SpotKey == null && overlay.HandKey == null && overlay.CalloutIds.Length == 0
                                                && !_briefOpen && !_hangarIntroOpen);

        private Mission[] ActiveMissions()
        {
            if (run == null || run.State != RunState.Playing || !Normal || run.IsEndless) return null;
            int n = run.LevelNumber;
            // 72: Level 1 görevleri yok (eğitim)
            if (n == 2 && !Seen(MissionPad)) return Level2Missions;
            if (n == 3 && !Seen(MissionTank)) return Level3Missions;
            return null;
        }

        /// <summary>Görev satırı: ilk bitmemiş görev; biten görev kısa süre "TAMAM!" ile kalır; hepsi bitince Komuta konuşur.</summary>
        private void UpdateMissions()
        {
            overlay.SetCommandVisible(Playing && !_briefOpen && !UiCover.Covered && Time.timeScale > 0f);
            var set = ActiveMissions();
            if (set != null) _missionSet = set;
            var cur = _missionSet;
            if (cur == null) return;
            int first = -1;
            for (int i = 0; i < cur.Length; i++)
                if (!Seen(cur[i].Id)) { first = i; break; }
            // 53 (F): sırası dışında biten görev de (ör. "uzağa at" panelde dururken draft'ta yeni yüz) "TAMAM!" alır; sayaç biten görev
            // sayısıyla ilerler, numara atlamaz (önce paneldeki görevin sırası yazıyordu: 1/5, 2/5, 4/5)
            if (!ReferenceEquals(cur, _ackSet))
            {
                _ackSet = cur;
                _missionsAcked.Clear();
                foreach (var m in cur) if (Seen(m.Id)) _missionsAcked.Add(m.Id);
            }
            int done = 0;
            foreach (var m in cur)
            {
                if (!Seen(m.Id)) continue;
                done++;
                if (_missionsAcked.Add(m.Id) && m.Id != _missionShown) overlay.CompleteMission(Loc.T(m.Text));
            }
            if (_missionShown != null && (first < 0 || cur[first].Id != _missionShown))
            {
                foreach (var m in cur)
                    if (m.Id == _missionShown) overlay.CompleteMission(Loc.T(m.Text));
                _missionShown = null;
            }
            if (first < 0 || set == null)
            {
                overlay.SetMission(null, null);
                if (!_missionsSaid && cur == Level1Missions && first < 0)
                {
                    _missionsSaid = true;
                    if (Mark(MissionL1)) Step(18, "missions_done");
                    overlay.Say(Loc.T("Missions done. Now protect the Core!"), 4f);
                }
                _missionSet = set;
                return;
            }
            _missionShown = cur[first].Id;
            string head = cur.Length > 1 ? Loc.F("MISSION {0}/{1}", Mathf.Min(done + 1, cur.Length), cur.Length) : Loc.T("MISSION");
            overlay.SetMission(head, Loc.T(cur[first].Text));
        }

        /// <summary>K3: "Serbest at" görevi: el ortadan (48'in yeri) Steady sınırını aşan orta boy bir çekiş gösterir.</summary>
        private void UpdateWildHand()
        {
            bool shown = overlay.HandKey == "wild";
            bool want = _missionShown == LessonWild && Playing && Time.timeScale > 0f && !_awaitThrow && thrower != null && !thrower.InputLocked
                        && !thrower.IsAiming && AnyDieHeld() && (shown || overlay.HandKey == null);
            if (!want)
            {
                if (shown) overlay.HideHand();
                return;
            }
            if (shown) return;
            int held = 0;
            for (int i = 0; i < thrower.Count; i++)
                if (thrower.Dice[i] != null && thrower.Dice[i].State == DieState.Held) { held = i; break; }
            float power = Mathf.Clamp(thrower.SteadyLimitOf(held) + 0.3f, 0.6f, 0.8f);
            float px = PullPx(power);
            overlay.ShowDrag("wild", () => LongPullFrom(), () =>
            {
                var a = LongPullFrom();
                if (!a.HasValue) return null;
                return new Vector2(a.Value.x, Mathf.Min(overlay.Size.y * 0.94f, a.Value.y + px));
            });
        }

        /// <summary>Gücün çekiş uzunluğu (katman pikseli; ThrowConfig'in eğrisiyle).</summary>
        private float PullPx(float power)
        {
            var cfg = thrower != null ? thrower.Config : null;
            if (cfg == null) return 200f;
            float t = Mathf.Pow(Mathf.Clamp01(power), 1f / Mathf.Max(0.05f, cfg.powerExponent));
            return DragPanelPx(cfg.deadZoneCm + t * (cfg.maxDragCm - cfg.deadZoneCm));
        }

        /// <summary>K4: Level 1 başında (brifingden sonra) Çekirdek'in HUD'daki göstergesinde işaret.</summary>
        private void UpdateCoreTip()
        {
            if (!_coreTipPending || !Playing || _briefOpen || UiCover.Covered || hud == null) return;
            // 53 (G): ilk ekran kalabalıktı (el + görev + tanıtım kartı + bu işaret aynı anda): ilk atıştan ve kart kalktıktan sonra
            if (_awaitThrow || hud.IntroShown) return;
            var meter = hud.CoreMeter;
            if (meter == null || !overlay.On(meter).HasValue) return;
            _coreTipPending = false;
            if (!Mark(TipCore)) return;
            // 53 (G): dar kutu (iki-üç satır), göstergenin sol ucunda: ortadaki "Seviye 1 · Dalga 1/3" satırının üstüne binmesin
            overlay.ShowCallout("core", Loc.T("THE CORE: KEEP IT ALIVE"), () => overlay.On(meter, 0.05f, 1f), 5f, false, true, 320f);
        }

        /// <summary>
        /// Zar ele döndü: Level 1'de "ZAR GERİ GELDİ". 71: hemen değil, oyuncu zarı <see cref="DieBackIdleSeconds"/> sn elde
        /// bekletirse (atmayı unuttuysa) bir kez.
        /// </summary>
        private void OnDieHeld(DieBody die)
        {
            if (die == null || !Playing || !Normal || run.LevelNumber != 1 || !Seen(LessonThrow) || Seen(TipDieBack) || overlay == null) return;
            _dieBackDie = die;
            _dieBackAt = Time.time + DieBackIdleSeconds;
        }

        /// <summary>71: elde bekleyen zar için "ZAR GERİ GELDİ" (oyun süresiyle; atılırsa iptal).</summary>
        private void UpdateDieBackTip()
        {
            var die = _dieBackDie;
            if (die == null) return;
            if (!Playing || die.State != DieState.Held || Seen(TipDieBack)) { _dieBackDie = null; return; }
            if (Time.time < _dieBackAt) return;
            _dieBackDie = null;
            if (!Mark(TipDieBack)) return;
            overlay.ShowCallout("die-back", Loc.T("DIE IS BACK: THROW AGAIN"),
                () => die != null ? overlay.World(die.Body.position + Vector3.up * 0.5f) : null, 3.5f, true);
        }

        private const float DieBackIdleSeconds = 4f;
        private DieBody _dieBackDie;
        private float _dieBackAt;

        /// <summary>K2: Level 2'nin görevi (pad).</summary>
        private void OnBuffCollected(DieBody die, BuffConfig b)
        {
            if (run != null && run.State == RunState.Playing && Normal && !run.IsEndless && run.LevelNumber == 2) Mark(MissionPad);
        }

        /// <summary>K4: Çekirdek'e hasar: koşu boyunca kaynağına göre toplanır (yenilgi öğüdü); barikata ilk varışta işaret.</summary>
        private void OnCoreDamaged(Castle c, float amount)
        {
            if (run == null || run.State != RunState.Playing) return;
            var src = c.LastAttacker;
            if (src != null) _coreDamage[src] = (_coreDamage.TryGetValue(src, out var v) ? v : 0f) + amount;
            else _coreDamageOther += amount;
            if (!Normal || run.IsEndless || !Seen(LessonThrow) || Seen(TipBarrier) || overlay == null || Time.timeScale <= 0f) return;
            Vector3 at = new Vector3(0f, 0.6f, c.FrontZ);
            float best = float.PositiveInfinity;
            if (enemies != null)
                foreach (var e in enemies.Active)
                    if (e != null && e.IsAlive && e.State == EnemyState.Sieging)
                    {
                        float d = Mathf.Abs(e.Position.x);
                        if (d < best) { best = d; at = e.Position + Vector3.up * 1.2f; }
                    }
            Mark(TipBarrier);
            // 71: barikat işareti yerine (aynı anda tek işaret, aynı anlam) Çekirdek'in göstergesinde "ÇEKİRDEK: AYAKTA TUT" (bir kez)
            if (!Seen(TipCore)) _coreTipPending = true;
        }

        /// <summary>
        /// K4: yenilgi öğüdü: bu koşuda Çekirdek'e en çok hasar veren düşman türüne göre bir satır (yoksa genel öğüt). Özet ekranı.
        /// </summary>
        public string DefeatAdvice()
        {
            // 72: Level 2 ve sonrasında kaybeden, atışlarının çoğu uzun çekiş olan oyuncuya bir kez: kısa çek
            if (_shortPullChosen) return Loc.T(ShortPullAdvice);
            if (ShortPullAdviceDue && Mark(TipShortPull))
            {
                _shortPullChosen = true;
                return Loc.T(ShortPullAdvice);
            }
            EnemyConfig top = null;
            float most = _coreDamageOther;
            foreach (var kv in _coreDamage)
                if (kv.Key != null && kv.Value > most) { most = kv.Value; top = kv.Key; }
            if (top == null) return Loc.T("Stop them before the barrier. Get stronger in the Market.");
            string name = Loc.T(top.displayName);
            if (top.boss != null || top.isBoss) return Loc.F("{0} broke through: throw onto it and keep hitting.", name);
            switch (top.id)
            {
                case "raider": case "molten_raider": return Loc.F("{0} is fast: throw ahead of it.", name);
                case "shield_tank": case "elite_shield_tank": return Loc.F("{0} blocks from the front: throw onto it.", name);
                case "flying_courier": case "stormcourier": return Loc.F("{0} shoots from range: hit it first.", name);
                case "magma_hound": return Loc.F("{0} explodes at the barrier: stop it early.", name);
                case "shardback": case "shard": return Loc.F("{0} splits when killed: finish the pieces.", name);
                case "prism_warden": return Loc.F("{0} shields the others: break it first.", name);
                case "crystal_infantry": return Loc.F("{0} has a crystal shield: break it first.", name);
                case "galewalker": return Loc.F("{0} walks in the wind: roll low at it.", name);
                case "frost_infantry": return Loc.F("{0} resists freeze: use damage faces.", name);
                case "elite_infantry": return Loc.F("{0} hits hard: take it down first.", name);
                default: return Loc.F("{0} reached the barrier: hit the crowd earlier.", name);
            }
        }

        // ------------------------------------------------------------------ K1: brifing

        private static readonly BriefingScreen.Page[] BriefPages =
        {
            new BriefingScreen.Page("Home Moon", "Our last outpost. The swarm is at the gate."),
            new BriefingScreen.Page("The Core", "The heart of our base. If the Core falls, the base falls."),
            new BriefingScreen.Page("The dice", "Our only weapon. Throw them, crush the swarm, power up their faces."),
        };

        private void OpenBriefing()
        {
            _briefOpen = true;
            if (thrower != null) thrower.InputLocked = true;
            // 69 (K1, K3): 3 sayfalık brifing yerine oynanış videolu kart (brifing kodu kart yoksa yedek)
            if (videoCard != null)
            {
                if (logFtue) Debug.Log("[FTUE] gameplay card open");
                videoCard.Open(VideoCardScreen.Kind.Gameplay, OnBriefDone);
                return;
            }
            if (logFtue) Debug.Log("[FTUE] briefing open");
            briefing.Open(BriefPages, OnBriefPage, OnBriefDone);
        }

        // ------------------------------------------------------------------ 69 (K2): Kontrollü / Serbest kartı

        private bool _steadyCardPending, _steadyCardOpen;

        /// <summary>Test: Kontrollü / Serbest kartı bekliyor ya da açık.</summary>
        public bool SteadyCardPending => _steadyCardPending;
        public bool SteadyCardOpen => _steadyCardOpen;

        /// <summary>
        /// Level 1'in ilk draft'ı kapanınca bir kez: oyun yeniden akmaya başlayınca (draft'ın süresi geri gelince) açılır.
        /// Görülmüş sayılması kartın kapanmasıyla.
        /// </summary>
        private void UpdateSteadyCard()
        {
            if (!_steadyCardPending) return;
            if (videoCard == null || Seen(CardSteady) || run == null || run.State != RunState.Playing || run.LevelNumber != 1 || !Normal)
            {
                _steadyCardPending = false;
                return;
            }
            if (run.IsPaused || Time.timeScale <= 0f || _briefOpen || UiCover.Covered || (draft != null && draft.IsOpen)) return;
            _steadyCardPending = false;
            _steadyCardOpen = true;
            _briefOpen = true;   // görev satırı, işaretler ve Calm bunu bekler
            if (thrower != null) thrower.InputLocked = true;
            if (logFtue) Debug.Log("[FTUE] steady card open");
            videoCard.Open(VideoCardScreen.Kind.SteadyWild, OnSteadyCardDone);
        }

        private void OnSteadyCardDone(bool back)
        {
            _steadyCardOpen = false;
            _briefOpen = false;
            if (thrower != null && run != null && run.State == RunState.Playing) thrower.InputLocked = false;
            Mark(CardSteady);
            Step(19, back ? "steady_card_back" : "steady_card");
        }

        /// <summary>Sayfa 2: Çekirdek; sayfa 3: A zarı (süre durduğu için işaret dünyaya bağlı değil).</summary>
        private void OnBriefPage(int page)
        {
            if (overlay == null) return;
            overlay.HideCallout("brief");
            if (page == 1 && castle != null)
            {
                var at = CoreTop();
                overlay.ShowCallout("brief", Loc.T("THE CORE"), () => overlay.World(at));
            }
            else if (page == 2 && thrower != null && thrower.Dice.Count > 0)
            {
                var die = thrower.Dice[0];
                overlay.ShowCallout("brief", Loc.T("YOUR DICE"), () => die != null ? overlay.World(die.Body.position + Vector3.up * 0.4f) : null);
            }
        }

        /// <summary>Çekirdek'in görünen modelinin tepesi (yoksa barikat hattı).</summary>
        private Vector3 CoreTop()
        {
            if (coreVisual != null)
            {
                bool any = false;
                var b = new Bounds();
                foreach (var r in coreVisual.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    if (!any) { b = r.bounds; any = true; }
                    else b.Encapsulate(r.bounds);
                }
                if (any) return new Vector3(b.center.x, b.max.y, b.center.z);
            }
            return castle.transform.position + Vector3.up * 1.2f;
        }

        /// <summary>46 (Adım 4): yaş / rıza akışı bitti; bekleyen brifing açılır (hâlâ Level 1'deysek).</summary>
        private void OnPrivacyDone()
        {
            if (!_briefAfterPrivacy) return;
            _briefAfterPrivacy = false;
            bool playing = run != null && run.State == RunState.Playing;
            if (playing && run.LevelNumber == 1 && !Seen(BriefSeen) && briefing != null) OpenBriefing();
            else if (playing && thrower != null) thrower.InputLocked = false;
        }

        private void OnBriefDone(bool skipped)
        {
            _briefOpen = false;
            if (thrower != null && run != null && run.State == RunState.Playing) thrower.InputLocked = false;
            if (overlay != null) overlay.HideCallout("brief");
            Mark(BriefSeen);
            Step(15, skipped ? "brief_skipped" : "brief_done");
            if (logFtue) Debug.Log("[FTUE] briefing " + (skipped ? "skipped" : "done"));
        }

        // ------------------------------------------------------------------ K5: draft işaretleri

        /// <summary>
        /// Ders dışı draft'ta ilk görünüşlerde (draft başına bir tane): Upgrade kartı, onarım kartı, II–III seviyeli yüz, SKIP.
        /// Oyuncu dokununca ya da draft kapanınca kalkar.
        /// </summary>
        private void UpdateDraftTip()
        {
            bool open = draft != null && draftScreen != null && draft.IsOpen && draftScreen.IsShown && !draft.IsSingle && draft.Lesson == DraftLesson.None;
            if (!open)
            {
                if (_draftTipId != null) overlay.HideCallout("draft-tip");
                _draftTipId = null;
                _draftTipDone = false;
                return;
            }
            if (_draftTipId != null)
            {
                if (draftScreen.PlayerActed) { overlay.HideCallout("draft-tip"); _draftTipDone = true; }
                return;
            }
            if (_draftTipDone || _itemTipCard >= 0 || overlay.HasCallout("draft-item") || !Normal) return;
            _draftTipDone = true;
            for (int i = 0; i < draft.Offer.Count; i++)
            {
                var k = draft.Offer[i].Kind;
                string id = k == CardKind.Upgrade ? TipUpgradeCard : k == CardKind.Repair ? TipRepairCard : null;
                if (id == null || Seen(id)) continue;
                var card = draftScreen.CardElement(i);
                ShowDraftTip(id, Loc.T(k == CardKind.Upgrade ? "UPGRADE: LEVEL UP ANY FACE" : "REPAIR: HEALS THE CORE"), () => overlay.On(card, 0.5f, 1f), true);
                return;
            }
            if (!Seen(TipFaceLevel))
                for (int d = 0; d < thrower.Count; d++)
                {
                    var f = thrower.FacesAt(d);
                    for (int s = 0; f != null && s < DieFaces.SlotCount; s++)
                    {
                        var sl = f.Slot(s);
                        if (sl.face == null || sl.face is BlankFace || sl.level < 2) continue;
                        var cell = draftScreen.CellElement(d, s);
                        ShowDraftTip(TipFaceLevel, Loc.T("II, III: A STRONGER FACE"), () => overlay.On(cell, 0.5f, 0f), false);
                        return;
                    }
                }
            // 72 (geliştirici: "geç tuşunun üstünde de bu defa kart alma falan yazmasın"): SKIP işareti kaldırıldı
        }

        private void ShowDraftTip(string id, string text, System.Func<Vector2?> anchor, bool below)
        {
            _draftTipId = id;
            Mark(id);
            overlay.ShowCallout("draft-tip", text, anchor, -1f, false, below);
        }

        // ------------------------------------------------------------------ K6: menü

        /// <summary>Ekranların ilk ziyaretinde işaret; SONSUZ sekmesinde NEW.</summary>
        private void UpdateMenuTips()
        {
            if (run == null || home == null) return;
            bool menu = run.State == RunState.Menu && home.IsShown;
            bool window = (dailyScreen != null && dailyScreen.IsShown) || (SettingsScreen.Main != null && SettingsScreen.Main.IsShown)
                          || (HowToScreen.Main != null && HowToScreen.Main.IsShown);   // 75 (1.7c)
            bool cleared = HighestCleared() >= 1;
            // 75 (1.7c; taban ölçümü sonrası bulgu: "YILDIZ TOPLA, SANDIK AÇ" Nasıl Oynanır'ın üstüne biniyordu): Ayarlar ya da Nasıl
            // Oynanır açıkken menünün ipucu kapanır (bir kez gösterilmiş sayılır; pencerenin kendi ipuçları ayrı)
            bool modal = (SettingsScreen.Main != null && SettingsScreen.Main.IsShown) || (HowToScreen.Main != null && HowToScreen.Main.IsShown);
            if (modal && overlay.HasCallout("menu-tip")) overlay.HideCallout("menu-tip");

            // Market: kalıcı güç (özetten açılan pencere ya da ana ekrandaki sekme)
            bool market = (upgrades != null && upgrades.IsShown) || (menu && !window && home.CurrentTab == "Market");
            // 71: Market dersinin eli varken (Level 1 özetinden açılan Market) işaret yok: başlığın üstüne biniyordu; sonraki ziyarette
            if (market && !Seen(TipMarket) && overlay.HandKey == null)
            {
                var chip = upgrades != null && upgrades.IsShown ? upgrades.CrystalChip : home.CrystalChip;
                if (chip != null && overlay.On(chip).HasValue && Mark(TipMarket))
                    overlay.ShowCallout("menu-tip", Loc.T("CRYSTALS BUY PERMANENT POWER"), () => overlay.On(chip, 0.5f, 1f), 6f, false, true);
            }
            // Hangar: kalıcı yüz → 51 (K11): akı çipindeki "AKIYLA KALICI YÜZ AL" işareti kalktı (ilk açılıştaki anlatım kapsıyor; almaya
            // yönlendirmesin)
            // Günlük
            if (dailyScreen != null && dailyScreen.IsShown && !Seen(TipDailyScreen))
            {
                var anchor = dailyScreen.TipAnchor;
                if (anchor != null && overlay.On(anchor).HasValue && Mark(TipDailyScreen))
                    // 53 (G): takvimin 7. gününe (TipAnchor) ve biraz aşağıdan: üstteki "Yeni güne …" yazısına da binmesin; İngilizce kısaldı
                    overlay.ShowCallout("menu-tip", Loc.T("COME DAILY, GET REWARDS"), () => overlay.On(anchor, 0.5f, 0.06f), 6f);
            }
            // yıldız → sandık (Level 1 geçildikten sonra, gezegen panelinde)
            if (menu && !window && cleared && home.CurrentTab == "Planets" && !Seen(TipStars))
            {
                var label = home.ChestLabel;
                if (label != null && !string.IsNullOrEmpty(label.text) && overlay.On(label).HasValue && Mark(TipStars))
                    overlay.ShowCallout("menu-tip", Loc.T("COLLECT STARS, OPEN CHESTS"), () => overlay.On(label, 0.5f, 0f), 6f);
            }
            // SONSUZ: NEW (Level 1'den sonra), sekme açılınca işaret
            bool endlessNew = menu && cleared && run.EndlessAvailable && !Seen(OpenedEndless);
            if (home.NavEndless != null) overlay.SetBadge(home.NavEndless, endlessNew);
            if (menu && home.CurrentTab == "Endless" && run.EndlessAvailable && !Seen(OpenedEndless))
            {
                Mark(OpenedEndless);
                var body = home.EndlessBody;
                var play = body != null ? UnityEngine.UIElements.UQueryExtensions.Q(body, null, "endless-card__play") : null;
                if (play != null)
                    overlay.ShowCallout("menu-tip", Loc.T("PICK A PLANET, BEAT YOUR RECORD"), () => overlay.On(play, 0.5f, 1f), 6f, false, true);
            }
            if (!menu && !market && (dailyScreen == null || !dailyScreen.IsShown)) overlay.HideCallout("menu-tip");
        }

        /// <summary>K6: Kristal / Akı / Hurda çiplerine dokununca açıklama (çipler bir kez bağlanır).</summary>
        private void UpdateChipHooks()
        {
            if (home != null)
            {
                Hook(home.CrystalChip, "CRYSTALS: PERMANENT UPGRADES IN THE MARKET");
                // 56: Flux çipi baştan görünüyor; Hangar açılmadan önce Hangar'ın ne zaman geldiği yazılır
                Hook(home.FluxChip, () => HangarUnlocked
                    ? "FLUX: PERMANENT FACES IN THE HANGAR, CONTINUE"
                    : "FLUX: CONTINUE · PERMANENT FACES IN THE HANGAR AFTER THE FIRST BOSS");
            }
            if (upgrades != null) Hook(upgrades.CrystalChip, "CRYSTALS: PERMANENT UPGRADES IN THE MARKET");
            if (shopScreen != null) Hook(shopScreen.GoldChip, "SCRAP: EARNED BY KILLS, SPENT THIS RUN");
        }

        private void Hook(UnityEngine.UIElements.VisualElement chip, string text) => Hook(chip, () => text);

        /// <summary>56: metin dokunulduğu anda seçilir (Flux çipi: Hangar açık mı).</summary>
        private void Hook(UnityEngine.UIElements.VisualElement chip, System.Func<string> text)
        {
            if (chip == null || _chipHooks.Contains(chip)) return;
            _chipHooks.Add(chip);
            chip.pickingMode = UnityEngine.UIElements.PickingMode.Position;
            chip.RegisterCallback<UnityEngine.UIElements.ClickEvent>(_ => ExplainChip(chip, text()));
        }

        /// <summary>Çipin altında kısa açıklama (3.5 sn).</summary>
        public void ExplainChip(UnityEngine.UIElements.VisualElement chip, string text)
        {
            if (overlay == null || chip == null) return;
            overlay.HideCallout("chip");
            overlay.ShowCallout("chip", Loc.T(text), () => overlay.On(chip, 0.5f, 1f), 3.5f, false, true);
        }

        /// <summary>51 (K11): Hangar'ın ilk açılışındaki anlatım; 120 = EconomyConfig.permanentFacePrice (değişirse metin de).</summary>
        private static readonly BriefingScreen.Page[] HangarPages =
        {
            new BriefingScreen.Page("Permanent face", "A face you buy here is on your dice at the start of every level, in place of a blank face."),
            new BriefingScreen.Page("Flux is rare", "Flux comes from bosses, star chests, Daily and Market ads. A face costs 120; Continue costs Flux too. Pick a face you will use on many levels."),
            new BriefingScreen.Page("Swap any time", "You buy a face once. It sits on one die at a time; move it or remove it any time, for free."),
        };

        private void OpenHangarIntro()
        {
            _hangarIntroOpen = true;
            if (overlay != null) overlay.HideHand();
            if (logFtue) Debug.Log("[FTUE] hangar intro open");
            briefing.Open(HangarPages, null, OnHangarIntroDone, "HANGAR", "GOT IT");
        }

        private void OnHangarIntroDone(bool skipped)
        {
            _hangarIntroOpen = false;
            Mark(TipHangarIntro);
            Mark(LessonHangarBuy);
            if (logFtue) Debug.Log("[FTUE] hangar intro " + (skipped ? "skipped" : "done"));
        }

        private void OnHangarChanged()
        {
            var d = Data;
            if (d != null && d.ownedFaces != null && d.ownedFaces.Count > 0) Mark(LessonHangarBuy);
        }
    }
}
