using System;
using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Data.Items;
using DiceSiege.Dice;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Run
{
    public enum DraftState { Closed, WaitingForDice, Open }

    /// <summary>30 (Design Session #30, K5): ilk açılışın draft dersi. FirstPlace: iki yüz kartı, geçilemez; Merge: zarda olan bir yüz
    /// (birleşebilir) + bir yüz. Upgrade / eşya / onarım kartı gelmez.</summary>
    public enum DraftLesson { None, FirstPlace, Merge }

    /// <summary>Kartın bir hedefe bırakılmasının sonucu.</summary>
    public enum PlaceKind
    {
        Invalid,
        /// <summary>Yüz kartı başka yüzün yerine geçer.</summary>
        Replace,
        /// <summary>Yüz kartı aynı yüzü birleştirir (+1 seviye).</summary>
        Merge,
        /// <summary>Yüz en yüksek seviyede (birleştirme / yükseltme olmaz).</summary>
        BlockedMaxLevel,
        /// <summary>Yükseltme kartı yüze +seviye (11).</summary>
        Upgrade,
        /// <summary>Blank yükseltilemez (11).</summary>
        BlockedBlank,
        /// <summary>Eşya boş yuvaya (11).</summary>
        Equip,
        /// <summary>Eşya dolu yuvadakinin yerine (11).</summary>
        EquipReplace,
        /// <summary>Zarda bu eşya zaten var (11).</summary>
        BlockedDuplicate,
        /// <summary>İki yuva dolu: hangi eşyanın yerine geçeceği seçilmeli (11).</summary>
        BlockedFull,
        /// <summary>Kale onarımı (11).</summary>
        Repair,
        /// <summary>64 (Design Session #64, K3): yüz kartı aynı yüzün üstüne (birleştirme kalktı).</summary>
        BlockedSameFace
    }

    /// <summary>Bir kartın yerleşimi (önizleme ya da uygulanan).</summary>
    public struct DraftPlacement
    {
        /// <summary>Teklif listesindeki kart.</summary>
        public int Card;
        /// <summary>Zar (DieThrower sırası: 0 = A). Onarımda -1.</summary>
        public int Die;
        /// <summary>Yüz / yükseltme: yüz slotu 0..5 (DieBody.FaceDirs sırası). Eşya: eşya yuvası 0..1. Onarımda -1.</summary>
        public int Slot;
        public PlaceKind Kind;
        /// <summary>Yüz / yükseltme: yüzün önceki ve sonraki hali.</summary>
        public FaceSlot Before, After;
        /// <summary>Eşya: yuvadaki eski ve yeni eşya.</summary>
        public DieItemConfig ItemBefore, ItemAfter;
        /// <summary>Onarım: kalenin gerçekte kazanacağı can.</summary>
        public float Heal;
        public bool IsValid =>
            Kind == PlaceKind.Replace || Kind == PlaceKind.Merge || Kind == PlaceKind.Upgrade ||
            Kind == PlaceKind.Equip || Kind == PlaceKind.EquipReplace || Kind == PlaceKind.Repair;
        public bool IsBlocked =>
            Kind == PlaceKind.BlockedMaxLevel || Kind == PlaceKind.BlockedBlank ||
            Kind == PlaceKind.BlockedDuplicate || Kind == PlaceKind.BlockedFull || Kind == PlaceKind.BlockedSameFace;
    }

    /// <summary>
    /// Draft akışı (07, Design Session #6): dalga biter → zarlar ele döner → draft açılır, süre durur →
    /// oyuncu bir kartı bir hedefe koyar (önizleme, geri al) ve onaylar ya da geçer → hazırlık (15 sn).
    /// Final Assault'tan sonra draft yok. Arayüzden bağımsız: draft ekranı bu API'yi kullanır.
    /// Yüz kartı: başka yüzün üstüne = yerine geçer (kart seviyesiyle); aynı yüzün üstüne = seviye +1;
    /// en yüksek seviyede engellenir (GDD 3.4).
    /// 11 (paket 2): karışık kartlar. Yükseltme: Blank olmayan bir yüze +1 seviye. Eşya: zarın eşya yuvasına
    /// (boş yuva ya da seçilen eşyanın yerine; aynı eşya iki kez olmaz). Onarım: kaleye can. Çekiliş DraftConfig'te.
    /// 12: bölüm sonunda (büyük dalgadan sonra) büyük draft: yüz kartları Sv2, bir eşya kartı garanti, onarım büyük.
    /// 3b: Heroic kuralı kart sayısını değiştirebilir (CardCountOverride). Duraklatılmışken draft açılmaz (bekler).
    /// 14 (Design Session #12): HoldPrep açıkken draft bitince hazırlık başlamaz, süre durur ve HandedOff çalışır (dükkan
    /// açılır; hazırlığı dükkan ReleaseHold ile başlatır). Dükkandan alınan yüz kartı tek kartlık draft olarak açılır
    /// (OpenSingle: aynı ekran, aynı yerleştirme, geçilemez); bitince SingleFinished. Onarım kartı yalnız büyük draft'ta
    /// (DraftConfig.repairInNormalDraft).
    /// 15 (#4, Design Session #14): başlangıç seçimi. Koşu başında (RunState.Playing) meta'nın fazla zarları (3. / 4.) için
    /// sırayla birer seçim açılır (OpenStarter): yalnız yüz kartları (starterCardCount, üçü farklı, cardLevel), yalnız o zara
    /// konabilir, geçilemez; süre durur, bitince (sıradaki fazla zar yoksa) koşu başındaki geri sayım devam eder.
    /// 24 (Design Session #24): havuzda yalnız açılmış yüz / eşyalar (Progression; Karar 8). Seviyenin tanıttığı yeni yüz (önceki
    /// seviyenin açtığı) seviyenin ilk draft'ında garanti (seviye ilk kez oynanırken). <b>Hedef doluluk eğrisi</b> (Karar 9):
    /// draft, koşu başında Blank olan yuvaların ne kadarının dolduğuna bakar; seviyenin ilerleyişine göre hedefin altındaysa yüz kartı
    /// garanti, üstündeyse yüz kartı gelmez (yükseltme / eşya / onarım). Fazla zarların başlangıç seçimi ve dükkan alımları sayılır.
    /// </summary>
    public class DraftController : MonoBehaviour
    {
        private const int KindCount = 4;

        [SerializeField] private DraftConfig config;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private DieThrower thrower;
        [SerializeField] private RunController run;
        [Tooltip("Onarım kartı için (11). Boşsa onarım gelmez.")]
        [SerializeField] private Castle castle;
        [SerializeField] private bool logDrafts = true;

        private readonly List<DraftCard> _offer = new List<DraftCard>(4);
        private readonly List<FaceConfig> _faceBag = new List<FaceConfig>(16);
        private readonly List<DieItemConfig> _itemBag = new List<DieItemConfig>(8);
        private readonly float[] _weights = new float[KindCount];
        private readonly int[] _kindCount = new int[KindCount];
        private DraftPlacement _pending;
        private float _waitStart, _readyAt;
        private float _timeScaleBefore = 1f;
        private bool _holding;   // 14: draft bitti, dükkan açık; hazırlık ReleaseHold'u bekliyor
        private readonly List<int> _starterQueue = new List<int>(2);   // 15 (#4): başlangıç seçimi bekleyen fazla zarlar
        private FaceConfig[] _intro = Array.Empty<FaceConfig>();      // 24: seviyenin ilk draft'ında garanti yüzler
        private FaceConfig[] _offerIntro = Array.Empty<FaceConfig>(); // 46 (Adım 5): bu teklifin tanıtım yüzleri (yenilemede korunur)
        private int _rerollsUsed;                                      // 46 (Adım 5): Draft Yenile (seviye / sonsuz koşu başına)
        private int _baseFilled, _fillable;                            // 24: koşu başındaki dolu yuva ve doldurulabilir (Blank) yuva
        private int _picksLeft;                                        // 75 (1b): bu draft'ta kalan seçim (büyük draft'ta bigPicks)

        public DraftState State { get; private set; } = DraftState.Closed;
        public bool IsOpen => State == DraftState.Open;
        /// <summary>Bu draft'ın kartları (açıkken). Türe göre sıralı: yüz, yükseltme, eşya, onarım.</summary>
        public IReadOnlyList<DraftCard> Offer => _offer;
        /// <summary>Seçili yerleşim (önizleme). Seçim yoksa IsValid false.</summary>
        public DraftPlacement Pending => _pending;
        public int CardLevel => config != null ? Mathf.Max(1, config.cardLevel) : 1;
        public DieThrower Thrower => thrower;
        public Castle Castle => castle;
        public DraftConfig Config => config;
        /// <summary>Draft'ın ait olduğu dalga.</summary>
        public int Wave { get; private set; }
        /// <summary>Draft'ın ait olduğu bölüm (12).</summary>
        public int Section { get; private set; }
        /// <summary>Bölüm sonu (büyük dalga) draft'ı mı: yüz kartları Sv2, eşya garanti, onarım büyük (12).</summary>
        public bool IsBig { get; private set; }
        /// <summary>Kart sayısı; 0 ya da eksi: DraftConfig'teki (3b: Heroic "Only 2 cards").</summary>
        public int CardCountOverride { get; set; }
        /// <summary>Meta'nın ek kartı (14: "draft'ta 4. kart"). Heroic'in kart sayısı kuralı bunu geçersiz kılar.</summary>
        public int BonusCards { get; set; }
        /// <summary>Bir draft'taki kart sayısı.</summary>
        public int CardCount => CardCountOverride > 0 ? CardCountOverride
            : config != null ? Mathf.Max(1, config.cardCount + Mathf.Max(0, BonusCards)) : 0;

        /// <summary>75 (1b): bu draft'ın toplam seçim hakkı (büyük draft'ta DraftConfig.bigPicks; ders, dükkân, başlangıç: 1).</summary>
        public int PickCount { get; private set; } = 1;
        /// <summary>75 (1b): kaçıncı seçim (1'den).</summary>
        public int PickIndex { get; private set; } = 1;
        /// <summary>75 (1b): ilk kart konuldu, aynı teklifin kalanından bir kart daha alınıyor.</summary>
        public bool IsBonusPick => PickIndex > 1;
        /// <summary>75 (1b): ek seçim açıldı (ekran kartları ve zarları yeniden kurar).</summary>
        public event Action<DraftController> BonusPick;

        /// <summary>Bu draft'taki yüz kartı seviyesi.</summary>
        public int FaceCardLevel => IsBig && config != null ? Mathf.Max(CardLevel, config.bigFaceLevel) : CardLevel;

        /// <summary>14: true iken draft bitince hazırlık başlamaz, süre durur, HandedOff çalışır (dükkan). Hazırlığı
        /// ReleaseHold başlatır. HandedOff'a bağlı kimse yoksa etkisiz.</summary>
        public bool HoldPrep { get; set; }
        /// <summary>Dükkandan alınan tek kartlık draft mı (14).</summary>
        public bool IsSingle { get; private set; }
        /// <summary>15 (#4): koşu başındaki başlangıç seçimi mi (meta'nın fazla zarı için).</summary>
        public bool IsStarter { get; private set; }
        /// <summary>15 (#4): başlangıç seçiminin zarı (kart yalnız buraya konur). Yoksa -1.</summary>
        public int StarterDie { get; private set; } = -1;
        /// <summary>15 (#4): başlangıç seçimi bekleyen fazla zar sayısı (açık olan hariç).</summary>
        public int StarterPending => _starterQueue.Count;
        /// <summary>Kart almadan geçilebilir mi: tek kartlık draft'ta (satın alınmış kart) ve başlangıç seçiminde hayır;
        /// kart hiçbir yere konamıyorsa (neredeyse imkânsız) evet.</summary>
        public bool CanSkip => !(IsSingle || IsStarter) || !AnyValidPlacement();
        /// <summary>48: dükkân kartı yerleştirilmeden kapatılabilir mi (İptal: Scrap iade, kart dükkâna döner; ShopController).</summary>
        public bool CanCancel => IsOpen && IsSingle;
        /// <summary>Hazırlık, dükkanın kapanmasını bekliyor (14).</summary>
        public bool IsHolding => _holding;
        /// <summary>Draft açılmadan önceki zaman ölçeği (dükkan kapanınca geri gelir).</summary>
        public float ResumeTimeScale => _timeScaleBefore > 0f ? _timeScaleBefore : 1f;

        public event Action<DraftController> Opened;
        public event Action<DraftController> PendingChanged;
        /// <summary>(controller, kart uygulandı mı). false: geçildi ya da iptal edildi.</summary>
        public event Action<DraftController, bool> Closed;
        /// <summary>14: normal draft bitti, HoldPrep açık: süre durmuş, hazırlık bekliyor (dükkan açılır).</summary>
        public event Action<DraftController> HandedOff;
        /// <summary>14: tek kartlık draft (dükkan kartı) bitti (kart uygulandı mı). İptalde çalışmaz.</summary>
        public event Action<DraftController, bool> SingleFinished;
        /// <summary>30: bir yerleşim uygulandı (Confirm; draft kapanmadan önce).</summary>
        public event Action<DraftController, DraftPlacement> Applied;

        /// <summary>30 (K5): her draft açılırken sorulur (FtueSystem); null: ders yok.</summary>
        public Func<DraftController, DraftLesson> LessonProvider { get; set; }
        /// <summary>30: bu draft'ın dersi (normal draft açılırken belirlenir; kapanınca None).</summary>
        public DraftLesson Lesson { get; private set; }
        /// <summary>30: son kapanan draft'ın dersi (Closed dinleyicileri için).</summary>
        public DraftLesson LastLesson { get; private set; }

        /// <summary>46 (Adım 5): kartlar yenilendi (ekran kartları yeniden kurar).</summary>
        public event Action<DraftController> Rerolled;

        /// <summary>46 (Adım 5): bu seviyede kalan Draft Yenile hakkı (EconomyConfig.draftRerollsPerLevel).</summary>
        public int RerollsLeft => Mathf.Max(0, (run != null && run.Economy != null ? run.Economy.draftRerollsPerLevel : 0) - _rerollsUsed);

        /// <summary>
        /// 46 (Adım 5): yenilenebilir: açık, kurallı teklif (ders, dükkân kartı, başlangıç seçimi değil), kart konmamış, hak var;
        /// yeni oyuncunun Level 1–3'ünde (henüz geçilmemişse: ilk açılış dersleri) yok.
        /// </summary>
        public bool CanReroll => IsOpen && !IsSingle && !IsStarter && !IsBonusPick && Lesson == DraftLesson.None && !_pending.IsValid
                                 && RerollsLeft > 0 && !InFirstLevels;

        private bool InFirstLevels => run != null && !run.IsEndless && run.Tier == 0 && run.LevelNumber <= 3 && run.Level != null
                                      && run.Progress != null && !Progression.IsCleared(run.Progress, run.Level);

        /// <summary>
        /// 46 (Adım 5): Draft Yenile (VR sürümünde düğmesi yok; reklam düğmesiyle kalktı): aynı kurallarla yeni kartlar (seviyenin tanıtım yüzü korunur; aynı
        /// set gelirse yeniden çekilir). Yenilenemiyorsa false.
        /// </summary>
        public bool Reroll()
        {
            if (!CanReroll) return false;
            string before = OfferText();
            _rerollsUsed++;
            for (int i = 0; i < 8; i++)
            {
                _intro = _offerIntro;
                BuildOffer();
                if (OfferText() != before) break;
            }
            _intro = Array.Empty<FaceConfig>();
            _pending = default;
            if (logDrafts) Debug.Log("[DRAFT w" + Wave + "] reroll (" + _rerollsUsed + "): " + before + " -> " + OfferText());
            Rerolled?.Invoke(this);
            PendingChanged?.Invoke(this);
            return true;
        }

        private void OnEnable()
        {
            if (waves != null)
            {
                waves.HoldAfterClear = true;
                waves.WaveCleared += OnWaveCleared;
            }
            if (run != null) run.StateChanged += OnRunStateChanged;
        }

        private void OnDisable()
        {
            if (waves != null)
            {
                waves.WaveCleared -= OnWaveCleared;
                waves.HoldAfterClear = false;
            }
            if (run != null) run.StateChanged -= OnRunStateChanged;
            Cancel();
        }

        // ------------------------------------------------------------------ akış

        private void OnWaveCleared(int wave)
        {
            if (waves.IsFinal) return;   // Final'den sonra draft yok, zafer
            Wave = wave;
            Section = waves.CurrentSection;
            IsBig = waves.IsSectionEnd;
            State = DraftState.WaitingForDice;
            _waitStart = Time.unscaledTime;
            _readyAt = -1f;
            if (thrower != null) thrower.InputLocked = true;
        }

        private void Update()
        {
            // 15 (#4): koşu başında fazla zarların başlangıç seçimi (olaydan bir kare sonra: tüm sistemler koşuya hazır)
            if (State == DraftState.Closed && _starterQueue.Count > 0 && !_holding)
            {
                if (run != null && (run.IsPaused || run.State != RunState.Playing)) return;
                while (_starterQueue.Count > 0)
                {
                    int d = _starterQueue[0];
                    _starterQueue.RemoveAt(0);
                    if (OpenStarter(d, false)) break;
                }
                return;
            }
            if (State != DraftState.WaitingForDice) return;
            if (run != null && run.IsPaused)
            {
                // 3b: duraklatma süresi beklemeye sayılmaz; draft duraklatma ekranının altında açılmaz
                _waitStart += Time.unscaledDeltaTime;
                if (_readyAt >= 0f) _readyAt += Time.unscaledDeltaTime;
                return;
            }
            if (thrower != null && !thrower.AllInHand)
            {
                if (Time.unscaledTime - _waitStart < config.diceReturnTimeout) return;
                thrower.ResetToHand();   // zaman aşımı: zorla ele al
            }
            if (_readyAt < 0f) _readyAt = Time.unscaledTime + config.openDelay;
            if (Time.unscaledTime >= _readyAt) Open();
        }

        private void Open()
        {
            Lesson = LessonProvider != null ? LessonProvider(this) : DraftLesson.None;   // 30
            _offerIntro = Array.Empty<FaceConfig>();
            BuildOffer();
            if (_offer.Count == 0) { Finish(false); return; }
            _pending = default;
            // 75 (1b): büyük draft'ta birden çok seçim (ders olan draft'ta değil)
            PickIndex = 1;
            PickCount = IsBig && Lesson == DraftLesson.None && config != null ? Mathf.Max(1, config.bigPicks) : 1;
            _picksLeft = PickCount;
            _timeScaleBefore = Time.timeScale;
            Time.timeScale = 0f;   // GDD 5.2: draft açıkken süre akmaz
            State = DraftState.Open;
            if (logDrafts) Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[DRAFT w{0}{1}] offer: {2} | blanks {3}, fill {4}/{5} ({6:0.00} / target {7:0.00})",
                Wave, IsBig ? " BIG" : "", OfferText(), BlankCount(), FilledCount() - _baseFilled, _fillable, FillFraction, FillTargetAfter(Wave)));
            Opened?.Invoke(this);
        }

        // ------------------------------------------------------------------ çekiliş (11)

        /// <summary>Zarlardaki Blank (ya da boş) yüz sayısı.</summary>
        public int BlankCount()
        {
            int n = 0;
            for (int d = 0; thrower != null && d < thrower.Count; d++)
            {
                var f = thrower.FacesAt(d);
                for (int s = 0; f != null && s < DieFaces.SlotCount; s++)
                    if (f.Face(s) == null || f.Face(s) is BlankFace) n++;
            }
            return n;
        }

        /// <summary>Zarlardaki dolu (Blank olmayan) yuva sayısı (24).</summary>
        public int FilledCount()
        {
            int n = 0;
            for (int d = 0; thrower != null && d < thrower.Count; d++)
            {
                var f = thrower.FacesAt(d);
                for (int s = 0; f != null && s < DieFaces.SlotCount; s++)
                    if (f.Face(s) != null && !(f.Face(s) is BlankFace)) n++;
            }
            return n;
        }

        /// <summary>24: koşu başında Blank olan yuvaların doldurulmuş oranı (0–1). Fazla zarın başlangıç seçimi ve dükkan alımları dahil.</summary>
        public float FillFraction => _fillable > 0 ? Mathf.Clamp01((FilledCount() - _baseFilled) / (float)_fillable) : 1f;

        /// <summary>24: koşu başındaki doldurulabilir (Blank) yuva sayısı.</summary>
        public int Fillable => _fillable;

        /// <summary>24: bu dalgadan sonraki draft'ın hedef doluluğu (seviyenin ilerleyişi = dalga / toplam dalga).</summary>
        public float FillTargetAfter(int wave)
        {
            if (config == null) return 1f;
            int total = waves != null ? Mathf.Max(1, waves.FillWaves) : 1;   // 49: sonsuzda EndlessConfig.fillWaves
            return config.FillTargetAt(Mathf.Clamp01(wave / (float)total));
        }

        /// <summary>24: doluluk hedefin altında mı (yüz kartı garanti).</summary>
        public bool BelowFillTarget => FillFraction < FillTargetAfter(Wave) - 0.0001f;

        /// <summary>24: yüz draft havuzunda mı (açılmış ve ağırlığı var).</summary>
        public bool FaceAllowed(FaceConfig f) =>
            f != null && f.draftWeight > 0f && !(f is BlankFace)
            && (run == null || run.Campaign == null || Progression.IsFaceUnlocked(run.Campaign, run.Progress, f));

        /// <summary>24: eşya draft havuzunda mı (açılmış ve ağırlığı var).</summary>
        public bool ItemAllowed(DieItemConfig it) =>
            it != null && it.draftWeight > 0f
            && (run == null || run.Campaign == null || Progression.IsItemUnlocked(run.Campaign, run.Progress, it));

        /// <summary>Yükseltilebilecek (Blank olmayan, en yüksek seviyede olmayan) yüz var mı.</summary>
        public bool HasUpgradableFace()
        {
            for (int d = 0; thrower != null && d < thrower.Count; d++)
            {
                var f = thrower.FacesAt(d);
                for (int s = 0; f != null && s < DieFaces.SlotCount; s++)
                {
                    var slot = f.Slot(s);
                    if (slot.face != null && !(slot.face is BlankFace) && slot.level < slot.face.MaxLevel) return true;
                }
            }
            return false;
        }

        /// <summary>Onarım kartı gelebilir mi: kale eşiğin altında.</summary>
        public bool RepairAvailable() =>
            castle != null && config != null && config.repairAmount > 0f && !castle.IsDestroyed
            && castle.Hp < castle.MaxHp * config.repairBelowHpFraction;

        /// <summary>
        /// Türün şu anki çekiliş ağırlığı (kullanılabilirlik dahil, bu draft'taki sayı hariç). Yüz ve yükseltme
        /// Blank sayısına göre kayar: blanksForFullFaceWeight ve üstü tam, 0 Blank'te "NoBlanks" değerleri.
        /// </summary>
        public float KindWeight(CardKind kind)
        {
            if (config == null) return 0f;
            float t = Mathf.Clamp01(BlankCount() / (float)Mathf.Max(1, config.blanksForFullFaceWeight));
            switch (kind)
            {
                case CardKind.Face: return Mathf.Lerp(config.faceWeightNoBlanks, config.faceWeight, t);
                case CardKind.Upgrade: return 0f;   // 64 (Design Session #64): yükseltme kartı kalktı, seviye Market'te
                case CardKind.Item: return config.itemPool != null && config.itemPool.Length > 0 ? config.itemWeight : 0f;
                default: return (IsBig || config.repairInNormalDraft) && RepairAvailable() ? config.repairWeight : 0f;   // 14
            }
        }

        /// <summary>
        /// Kurallı çekiliş (11): tür ağırlıklı, aynı kart iki kez gelmez, aynı türden en fazla maxSameKind.
        /// Blank varken son kart hâlâ yüz değilse yüz olur. Kartlar türe göre sıralanır.
        /// </summary>
        private void BuildOffer()
        {
            _offer.Clear();
            _faceBag.Clear();
            _itemBag.Clear();
            for (int k = 0; k < KindCount; k++) _kindCount[k] = 0;
            if (config == null) return;

            if (config.pool != null)
                foreach (var f in config.pool)
                    if (FaceAllowed(f) && !_faceBag.Contains(f)) _faceBag.Add(f);
            if (config.itemPool != null)
                foreach (var it in config.itemPool)
                    if (ItemAllowed(it) && !_itemBag.Contains(it) && SomeDieCanTake(it)) _itemBag.Add(it);

            // 30 (K5): ilk açılışın dersi: yalnız yüz kartları
            if (Lesson != DraftLesson.None)
            {
                BuildLessonOffer();
                return;
            }

            for (int k = 0; k < KindCount; k++) _weights[k] = KindWeight((CardKind)k);
            bool needFace;
            if (config.useFillCurve)
            {
                // 24 (Karar 9): hedefin altında yüz kartı garanti, üstünde yüz kartı yok
                bool below = BelowFillTarget && BlankCount() > 0;
                needFace = below;
                if (!below) _weights[(int)CardKind.Face] = 0f;
            }
            else needFace = config.guaranteeFaceWhileBlanks && BlankCount() > 0;
            int cap = Mathf.Max(1, config.maxSameKind);

            // 24: seviyenin tanıttığı yeni yüz ilk draft'ta garanti (eğriden bağımsız)
            if (_intro.Length > 0)
            {
                _offerIntro = _intro;   // 46 (Adım 5): Draft Yenile'de korunur
                foreach (var f in _intro)
                {
                    if (_offer.Count >= CardCount || !FaceAllowed(f)) continue;
                    _faceBag.Remove(f);
                    _offer.Add(new DraftCard { Kind = CardKind.Face, Face = f, Amount = FaceCardLevel });
                    _kindCount[(int)CardKind.Face]++;
                }
                _intro = Array.Empty<FaceConfig>();
            }

            // 12: büyük draft'ta bir eşya kartı garanti (önce çekilir, sonra sıralanır)
            if (IsBig && config.bigGuaranteeItem && CardCount > 1 && Available(CardKind.Item, cap))
            {
                _offer.Add(Draw(CardKind.Item));
                _kindCount[(int)CardKind.Item]++;
            }

            for (int n = _offer.Count; n < CardCount; n++)
            {
                bool last = n == CardCount - 1;
                int kind = -1;
                if (last && needFace && _kindCount[(int)CardKind.Face] == 0 && Available(CardKind.Face, cap))
                    kind = (int)CardKind.Face;
                else
                    kind = PickKind(cap);
                if (kind < 0) break;
                _offer.Add(Draw((CardKind)kind));
                _kindCount[kind]++;
            }
            _offer.Sort((a, b) => a.Kind.CompareTo(b.Kind));
        }

        /// <summary>30 (K5): ders teklifi: Merge'de önce zarda olan (birleşebilir) yüz, sonra havuzdan; toplam iki yüz kartı.</summary>
        private void BuildLessonOffer()
        {
            if (Lesson == DraftLesson.Merge)
            {
                var m = MergeCandidate();
                if (m != null)
                {
                    _faceBag.Remove(m);
                    _offer.Add(new DraftCard { Kind = CardKind.Face, Face = m, Amount = FaceCardLevel });
                }
            }
            while (_offer.Count < Mathf.Min(2, Mathf.Max(1, CardCount)) && _faceBag.Count > 0) _offer.Add(Draw(CardKind.Face));
        }

        /// <summary>30: zarlarda olan, en yüksek seviyede olmayan ve havuzda açık bir yüz (önce Plasma Blast). Yoksa null.</summary>
        public FaceConfig MergeCandidate()
        {
            if (!MergeEnabled) return null;   // 64 (K3): birleştirme yok, ders de gelmez
            FaceConfig any = null;
            for (int d = 0; thrower != null && d < thrower.Count; d++)
            {
                var f = thrower.FacesAt(d);
                for (int s = 0; f != null && s < DieFaces.SlotCount; s++)
                {
                    var slot = f.Slot(s);
                    if (slot.face == null || slot.face is BlankFace || slot.level >= slot.face.MaxLevel || !FaceAllowed(slot.face)) continue;
                    if (slot.face is FireballFace) return slot.face;
                    if (any == null) any = slot.face;
                }
            }
            return any;
        }

        private bool Available(CardKind kind, int cap)
        {
            int k = (int)kind;
            if (_weights[k] <= 0f) return false;
            switch (kind)
            {
                case CardKind.Face: return _kindCount[k] < cap && _faceBag.Count > 0;
                case CardKind.Item: return _kindCount[k] < cap && _itemBag.Count > 0;
                default: return _kindCount[k] < 1;   // yükseltme ve onarım tek çeşit: tekrarsız
            }
        }

        private int PickKind(int cap)
        {
            float total = 0f;
            for (int k = 0; k < KindCount; k++) if (Available((CardKind)k, cap)) total += _weights[k];
            if (total <= 0f) return -1;
            float pick = UnityEngine.Random.value * total;
            int chosen = -1;
            for (int k = 0; k < KindCount; k++)
            {
                if (!Available((CardKind)k, cap)) continue;
                chosen = k;   // kayan nokta hatasında son aday
                pick -= _weights[k];
                if (pick <= 0f) break;
            }
            return chosen;
        }

        private DraftCard Draw(CardKind kind)
        {
            switch (kind)
            {
                case CardKind.Face:
                {
                    int i = PickWeighted(_faceBag.Count, j => _faceBag[j].draftWeight);
                    var f = _faceBag[i];
                    _faceBag.RemoveAt(i);
                    return new DraftCard { Kind = CardKind.Face, Face = f, Amount = FaceCardLevel };
                }
                case CardKind.Item:
                {
                    int i = PickWeighted(_itemBag.Count, j => _itemBag[j].draftWeight);
                    var it = _itemBag[i];
                    _itemBag.RemoveAt(i);
                    return new DraftCard { Kind = CardKind.Item, Item = it, Amount = 1f };
                }
                case CardKind.Upgrade:
                    return new DraftCard { Kind = CardKind.Upgrade, Amount = Mathf.Max(1, config.upgradeLevels) };
                default:
                    return new DraftCard { Kind = CardKind.Repair, Amount = IsBig ? config.bigRepairAmount : config.repairAmount };
            }
        }

        private static int PickWeighted(int count, Func<int, float> weight)
        {
            float total = 0f;
            for (int i = 0; i < count; i++) total += weight(i);
            float pick = UnityEngine.Random.value * total;
            for (int i = 0; i < count; i++)
            {
                pick -= weight(i);
                if (pick <= 0f) return i;
            }
            return count - 1;   // kayan nokta hatasında son aday
        }

        /// <summary>Havuzdan ağırlıklı rastgele yüz (14: dükkanın yüz kartı). Havuz boşsa null.</summary>
        public FaceConfig RollFace()
        {
            if (config == null || config.pool == null) return null;
            _faceBag.Clear();
            foreach (var f in config.pool)
                if (FaceAllowed(f) && !_faceBag.Contains(f)) _faceBag.Add(f);   // 24: yalnız açılmış yüzler
            if (_faceBag.Count == 0) return null;
            var face = _faceBag[PickWeighted(_faceBag.Count, j => _faceBag[j].draftWeight)];
            _faceBag.Clear();
            return face;
        }

        private bool SomeDieCanTake(DieItemConfig item)
        {
            for (int d = 0; thrower != null && d < thrower.Count; d++)
            {
                var items = thrower.ItemsAt(d);
                if (items != null && !items.Has(item)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ kapanış

        private void Finish(bool applied)
        {
            bool wasOpen = State == DraftState.Open;
            State = DraftState.Closed;
            _pending = default;
            ResetPicks();   // 75 (1b)
            var lesson = Lesson;
            Lesson = DraftLesson.None;   // 30: Closed dinleyicileri LastLesson'dan okur
            LastLesson = lesson;

            // 15 (#4): başlangıç seçimi: sıradaki fazla zar varsa onun seçimi açılır (süre durmuş kalır); yoksa koşu sürer
            if (IsStarter)
            {
                IsStarter = false;
                StarterDie = -1;
                Closed?.Invoke(this, applied);
                while (_starterQueue.Count > 0)
                {
                    int next = _starterQueue[0];
                    _starterQueue.RemoveAt(0);
                    if (OpenStarter(next, true)) return;
                }
                if (wasOpen) Time.timeScale = ResumeTimeScale;
                if (thrower != null) thrower.InputLocked = false;
                return;
            }

            // 14: dükkandan alınan kart: süre dükkanda zaten durdu, dükkana dönülür
            if (IsSingle)
            {
                IsSingle = false;
                Closed?.Invoke(this, applied);
                SingleFinished?.Invoke(this, applied);
                return;
            }

            // 14: dükkan açılacak: süre durur, zarlar kilitli, hazırlık ReleaseHold'u bekler
            if (HoldPrep && HandedOff != null)
            {
                if (!wasOpen)
                {
                    _timeScaleBefore = Time.timeScale;   // teklif boştu, draft açılmadı: süre dükkan için durur
                    Time.timeScale = 0f;
                }
                _holding = true;
                Closed?.Invoke(this, applied);
                HandedOff.Invoke(this);
                return;
            }

            if (wasOpen) Time.timeScale = ResumeTimeScale;
            if (thrower != null) thrower.InputLocked = false;
            if (waves != null) waves.BeginPrep();
            Closed?.Invoke(this, applied);
        }

        /// <summary>14: dükkan kapandı: süre akar, zarlar açılır, hazırlık başlar. Bekleyen yoksa bir şey yapmaz.</summary>
        public void ReleaseHold()
        {
            if (!_holding || State != DraftState.Closed) return;
            _holding = false;
            Time.timeScale = ResumeTimeScale;
            if (thrower != null) thrower.InputLocked = false;
            if (waves != null) waves.BeginPrep();
        }

        /// <summary>Draft'ı uygulamadan kapatır, hazırlığa geçmez (koşu yeniden başladı / bitti).</summary>
        private void Cancel()
        {
            _holding = false;
            if (State == DraftState.Closed) return;
            if (State == DraftState.Open) Time.timeScale = ResumeTimeScale;
            State = DraftState.Closed;
            IsSingle = false;
            IsStarter = false;
            StarterDie = -1;
            _pending = default;
            ResetPicks();   // 75 (1b)
            LastLesson = Lesson;   // 30
            Lesson = DraftLesson.None;
            if (thrower != null) thrower.InputLocked = false;
            Closed?.Invoke(this, false);
        }

        private void OnRunStateChanged(RunState s)
        {
            Cancel();
            _starterQueue.Clear();
            if (s == RunState.Playing)
            {
                _rerollsUsed = 0;   // 46 (Adım 5)
                // 24: doluluk eğrisinin tabanı (zarlar başlangıç dizilimine döndü) ve seviyenin tanıtım yüzü
                // 28 (K8, K10): Hangar'ın kalıcı yüzleri ve Günlük Sandık'ın tadım yüzü tabana sayılmaz: draft onları kendi doldurmuş
                // gibi görür (seviyedeki toplam yüz aynı)
                _baseFilled = FilledCount() - (thrower != null ? thrower.BonusFaceCount : 0);
                _fillable = Mathf.Max(0, (thrower != null ? thrower.Count * DieFaces.SlotCount : 0) - _baseFilled);
                _intro = run != null && run.Campaign != null
                    ? Progression.IntroFaces(run.Campaign, run.Progress, run.LevelRef) : Array.Empty<FaceConfig>();
            }
            else _intro = Array.Empty<FaceConfig>();
            // 15 (#4): koşu başladı: meta'nın fazla zarları (Loadout_Extra, 6 × Blank) için başlangıç seçimi sıraya girer
            if (s != RunState.Playing || config == null || !config.starterPickForExtraDice || thrower == null) return;
            for (int d = thrower.BaseCount; d < thrower.Count; d++) _starterQueue.Add(d);
        }

        // ------------------------------------------------------------------ başlangıç seçimi (15, #4)

        /// <summary>
        /// Bu zar için başlangıç seçimini açar: yalnız yüz kartları (havuzdan ağırlıklı, farklı), yalnız bu zara konur,
        /// geçilemez. chained: bir önceki başlangıç seçimi yeni bitti (süre zaten durmuş). Teklif boşsa false.
        /// </summary>
        private bool OpenStarter(int die, bool chained)
        {
            if (config == null || thrower == null || die < 0 || die >= thrower.Count) return false;
            _offer.Clear();
            _faceBag.Clear();
            if (config.pool != null)
                foreach (var f in config.pool)
                    if (FaceAllowed(f) && !_faceBag.Contains(f)) _faceBag.Add(f);   // 24: yalnız açılmış yüzler
            int n = Mathf.Max(1, config.starterCardCount);
            while (_offer.Count < n && _faceBag.Count > 0)
            {
                int i = PickWeighted(_faceBag.Count, j => _faceBag[j].draftWeight);
                _offer.Add(new DraftCard { Kind = CardKind.Face, Face = _faceBag[i], Amount = CardLevel });
                _faceBag.RemoveAt(i);
            }
            _faceBag.Clear();
            if (_offer.Count == 0) return false;

            IsStarter = true;
            StarterDie = die;
            IsBig = false;
            Wave = 0;
            Section = 0;
            _pending = default;
            if (!chained)
            {
                _timeScaleBefore = Time.timeScale;
                Time.timeScale = 0f;
            }
            thrower.InputLocked = true;
            State = DraftState.Open;
            if (logDrafts) Debug.Log("[DRAFT starter " + DieThrower.Label(die) + "] offer: " + OfferText());
            Opened?.Invoke(this);
            return true;
        }

        // ------------------------------------------------------------------ tek kartlık draft (14: dükkan)

        /// <summary>
        /// Dükkandan alınan kartı tek kartlık draft olarak açar (aynı ekran, aynı sürükle-bırak). Süre dükkanda durmuş
        /// olmalı. Continue: uygulanır; Skip yok (CanSkip), 48: İptal var (CancelSingle). Bitince SingleFinished. Draft kapalı değilse false.
        /// </summary>
        public bool OpenSingle(DraftCard card)
        {
            if (State != DraftState.Closed || card.Kind == CardKind.Repair) return false;
            _offer.Clear();
            _offer.Add(card);
            _pending = default;
            IsSingle = true;
            State = DraftState.Open;
            if (logDrafts) Debug.Log("[DRAFT shop] card: " + card.LogText);
            Opened?.Invoke(this);
            return true;
        }

        /// <summary>İlk kart (tek kartlık draft'ta tek kart) bir yere konabilir mi.</summary>
        private bool AnyValidPlacement()
        {
            if (!IsOpen || _offer.Count == 0) return false;
            for (int d = 0; thrower != null && d < thrower.Count; d++)
            {
                bool item = _offer[0].Kind == CardKind.Item;
                for (int s = item ? -1 : 0; s < (item ? DieItems.SlotCount : DieFaces.SlotCount); s++)
                    if (Evaluate(0, d, s).IsValid) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ yerleşim (ekran kullanır)

        public DieFaces FacesAt(int die) => thrower != null ? thrower.FacesAt(die) : null;
        public DieItems ItemsAt(int die) => thrower != null ? thrower.ItemsAt(die) : null;

        /// <summary>
        /// Kart bu hedefe bırakılırsa ne olur. Uygulamaz (önizleme, sürüklerken vurgulama).
        /// Yüz / yükseltme: slot = yüz slotu. Eşya: slot = eşya yuvası; -1 = ilk boş yuva (ikisi doluysa BlockedFull).
        /// Onarım: die ve slot yok sayılır.
        /// </summary>
        public DraftPlacement Evaluate(int card, int die, int slot)
        {
            var p = new DraftPlacement { Card = card, Die = die, Slot = slot, Kind = PlaceKind.Invalid };
            if (!IsOpen || card < 0 || card >= _offer.Count) return p;
            if (IsStarter && die != StarterDie) return p;   // 15 (#4): başlangıç seçimi yalnız yeni zara
            var c = _offer[card];
            switch (c.Kind)
            {
                case CardKind.Face: return EvaluateFace(p, c.Face, Mathf.Max(1, Mathf.RoundToInt(c.Amount)));
                case CardKind.Upgrade: return EvaluateUpgrade(p, Mathf.RoundToInt(c.Amount));
                case CardKind.Item: return EvaluateItem(p, c.Item);
                default:
                    p.Die = -1;
                    p.Slot = -1;
                    if (castle == null || castle.IsDestroyed) return p;
                    p.Heal = Mathf.Min(c.Amount, castle.MaxHp - castle.Hp);
                    p.Kind = PlaceKind.Repair;
                    return p;
            }
        }

        /// <summary>64 (Design Session #64, K3): koşu içinde birleştirme (aynı yüzü üstüne koyup seviye atlatma) kapalı.</summary>
        public static readonly bool MergeEnabled = false;

        private DraftPlacement EvaluateFace(DraftPlacement p, FaceConfig face, int cardLevel)
        {
            var faces = FacesAt(p.Die);
            if (faces == null || face == null || p.Slot < 0 || p.Slot >= DieFaces.SlotCount) return p;
            p.Before = faces.Slot(p.Slot);
            if (p.Before.face == face && !MergeEnabled)
            {
                p.After = p.Before;
                p.Kind = PlaceKind.BlockedSameFace;
                return p;
            }
            if (p.Before.face == face)
            {
                p.After = p.Before;
                if (p.Before.level >= face.MaxLevel) { p.Kind = PlaceKind.BlockedMaxLevel; return p; }
                p.Kind = PlaceKind.Merge;
                // birleştir: +1 seviye; büyük draft'ın Sv2 kartı en az kendi seviyesini verir (12)
                p.After.level = Mathf.Min(face.MaxLevel, Mathf.Max(p.Before.level + 1, cardLevel));
            }
            else
            {
                p.Kind = PlaceKind.Replace;
                // 64: yüz Market seviyesiyle gelir (kart seviyesi kullanılmıyor)
                p.After = new FaceSlot { face = face, level = MergeEnabled ? Mathf.Min(face.MaxLevel, cardLevel) : face.MarketLevel };
            }
            return p;
        }

        private DraftPlacement EvaluateUpgrade(DraftPlacement p, int levels)
        {
            var faces = FacesAt(p.Die);
            if (faces == null || p.Slot < 0 || p.Slot >= DieFaces.SlotCount) return p;
            p.Before = faces.Slot(p.Slot);
            p.After = p.Before;
            if (p.Before.face == null || p.Before.face is BlankFace) { p.Kind = PlaceKind.BlockedBlank; return p; }
            if (p.Before.level >= p.Before.face.MaxLevel) { p.Kind = PlaceKind.BlockedMaxLevel; return p; }
            p.Kind = PlaceKind.Upgrade;
            p.After.level = Mathf.Min(p.Before.face.MaxLevel, p.Before.level + Mathf.Max(1, levels));
            return p;
        }

        private DraftPlacement EvaluateItem(DraftPlacement p, DieItemConfig item)
        {
            var items = ItemsAt(p.Die);
            if (items == null || item == null || p.Slot < -1 || p.Slot >= DieItems.SlotCount) return p;
            if (items.Has(item)) { p.Kind = PlaceKind.BlockedDuplicate; return p; }
            if (p.Slot < 0)
            {
                p.Slot = items.FirstEmpty;
                if (p.Slot < 0) { p.Kind = PlaceKind.BlockedFull; return p; }
            }
            p.ItemBefore = items.Slot(p.Slot);
            p.ItemAfter = item;
            p.Kind = p.ItemBefore == null ? PlaceKind.Equip : PlaceKind.EquipReplace;
            return p;
        }

        /// <summary>Yerleşimi seçer (önizleme; zar henüz değişmez). Geçersiz ya da engelliyse false.</summary>
        public bool SetPending(int card, int die, int slot)
        {
            var p = Evaluate(card, die, slot);
            if (!p.IsValid) return false;
            _pending = p;
            PendingChanged?.Invoke(this);
            return true;
        }

        /// <summary>Seçimi geri alır.</summary>
        public void Undo()
        {
            if (!_pending.IsValid) return;
            _pending = default;
            PendingChanged?.Invoke(this);
        }

        /// <summary>Seçili yerleşimi uygular, draft'ı kapatır ("Continue"). Seçim yoksa false.</summary>
        public bool Confirm()
        {
            if (!IsOpen || !_pending.IsValid) return false;
            var p = _pending;
            var c = _offer[p.Card];
            string log;
            switch (p.Kind)
            {
                case PlaceKind.Replace:
                case PlaceKind.Merge:
                case PlaceKind.Upgrade:
                    FacesAt(p.Die).SetSlot(p.Slot, p.After.face, p.After.level);
                    log = string.Format("{0} -> {1} slot {2}: {3} (was {4})", c.LogText, DieThrower.Label(p.Die), p.Slot,
                        p.Kind == PlaceKind.Replace ? "replace" : p.After.face.displayName + " Sv" + p.After.level, SlotText(p.Before));
                    break;
                case PlaceKind.Equip:
                case PlaceKind.EquipReplace:
                    ItemsAt(p.Die).SetSlot(p.Slot, p.ItemAfter);
                    log = string.Format("{0} -> {1} item slot {2}{3}", c.LogText, DieThrower.Label(p.Die), p.Slot,
                        p.ItemBefore != null ? " (replaces " + p.ItemBefore.displayName + ")" : "");
                    break;
                default:
                    float before = castle.Hp;
                    castle.Heal(c.Amount);
                    log = string.Format("{0}: castle {1:0} -> {2:0}", c.LogText, before, castle.Hp);
                    break;
            }
            if (logDrafts) Debug.Log("[DRAFT w" + Wave + "] " + log);
            Applied?.Invoke(this, p);   // 30
            // 75 (1b): büyük draft'ta seçim hakkı kaldıysa aynı teklifin kalanından bir kart daha (süre durmuş kalır)
            if (!IsSingle && !IsStarter && _picksLeft > 1 && _offer.Count > 1)
            {
                _picksLeft--;
                _offer.RemoveAt(p.Card);
                _pending = default;
                PickIndex++;
                if (logDrafts) Debug.Log("[DRAFT w" + Wave + "] bonus pick " + PickIndex + "/" + PickCount + ": " + OfferText());
                BonusPick?.Invoke(this);
                PendingChanged?.Invoke(this);
                return true;
            }
            Finish(true);
            return true;
        }

        /// <summary>75 (1b): seçim sayaçlarını sıfırlar (draft kapanınca).</summary>
        private void ResetPicks()
        {
            _picksLeft = 0;
            PickIndex = 1;
            PickCount = 1;
        }

        /// <summary>
        /// 48 (testçi: "scraple yüz alınca geri alınamıyor"): dükkân kartını yerleştirmeden kapatır ("Cancel"). SingleFinished(false)
        /// çalışır, dükkân Scrap'i geri verir.
        /// </summary>
        public void CancelSingle()
        {
            if (!CanCancel) return;
            if (logDrafts) Debug.Log("[DRAFT shop] cancelled");
            Finish(false);
        }

        /// <summary>Kart almadan kapatır ("Skip").</summary>
        public void Skip()
        {
            if (!IsOpen || !CanSkip) return;
            bool appliedBefore = IsBonusPick;   // 75 (1b): ilk kart konmuştu, yalnız ek seçim geçildi
            if (logDrafts) Debug.Log("[DRAFT w" + Wave + "] skipped" + (appliedBefore ? " (bonus pick)" : ""));
            Finish(appliedBefore);
        }

        private string OfferText()
        {
            var s = "";
            for (int i = 0; i < _offer.Count; i++) s += (i > 0 ? ", " : "") + _offer[i].LogText;
            return s;
        }

        private static string SlotText(FaceSlot s) => s.face != null ? s.face.displayName + " Sv" + s.level : "empty";
    }
}
