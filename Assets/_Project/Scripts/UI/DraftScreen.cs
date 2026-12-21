using System.Collections.Generic;
using DiceSiege.Ads;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Data.Items;
using DiceSiege.Dice;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Draft ekranı (07, Design Session #6; GDD 11.2): 3 kart üstte, zarların açılımı (net) altta.
    /// Kart bir hedefe sürüklenir ya da karta, sonra hedefe dokunulur (WCAG 2.5.7: sürüklemenin tek dokunuşlu
    /// karşılığı). Önizleme, Undo, Skip, Continue. Mantık DraftController'da; bu sınıf gösterir ve girdiyi iletir.
    /// 11 (paket 2): kart türleri renk bandı ve etiketle ayrışır (FACE / UPGRADE / ITEM / REPAIR).
    /// Yüz: aynı yüzün üstü = birleştir, başka yüzün üstü = yerine geçer. Yükseltme: geçerli yüzler yeşil, Blank ve
    /// en yüksek seviye soluk. Eşya: zarın açılımının tamamı hedef (ilk boş yuva); iki yuva doluysa bir eşyanın
    /// üstüne bırakılır (yerine geçer). Eşya yuvaları her açılımın altında. Onarım: karta dokun, Continue.
    /// 12: bölüm sonunda büyük draft (başlıkta "HUGE WAVE CLEARED · BIG REWARD" (51 K10; eskiden "SECTION n CLEARED"), Sv2 yüz kartları).
    /// 14: dükkandan alınan yüz kartı aynı ekranda tek kartla açılır ("SHOP · Place your card"); Skip yok (48: aynı düğme İptal: Scrap geri, kart dükkâna döner).
    /// 14 (meta): 3–4 zarda açılımlar küçülür ve ikişer sıralanır; 4 kartta kartlar daralır.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class DraftScreen : MonoBehaviour
    {
        // Açılım: satır × sütun → yüz slotu (-1 boş). Yukarıdan bakış: ortada üst yüz, üstünde ileri,
        // altında geri, solunda sol, sağında sağ, en sağda alt. Slotlar DieBody.FaceDirs: 0 sağ, 1 sol, 2 üst, 3 alt, 4 ileri, 5 geri.
        private static readonly int[,] NetLayout = { { -1, 4, -1, -1 }, { 1, 2, 0, 3 }, { -1, 5, -1, -1 } };
        private static readonly string[] KindClass = { "face", "upgrade", "item", "repair" };
        private static readonly string[] KindTitle = { "FACE", "UPGRADE", "ITEM", "REPAIR" };
        private static readonly Color UpgradeGlyph = new Color32(241, 194, 30, 255);   // 21: palet Gold 8 (bant rengi)
        private static readonly Color RepairGlyph = new Color32(240, 162, 28, 255);    // 21: kehribar (çekirdek enerjisi)

        [SerializeField] private VisualTreeAsset layout;
        [SerializeField] private DraftController draft;
        [Tooltip("Basılı kartın sürükleme sayılması için en az hareket (panel pikseli).")]
        [SerializeField] private float dragThreshold = 18f;
        [Tooltip("Uyarı yazısının süresi (sn, gerçek zaman).")]
        [SerializeField] private float warningSeconds = 1.6f;

        /// <summary>Bir bırakma hedefi: zarın bir yüzü ya da bir eşya yuvası (11).</summary>
        private class Cell
        {
            public int Die, Slot;
            public bool IsItem;
            public VisualElement Root, Icon;
            public Label Badge, Text;
        }

        private VisualElement _screen, _cards, _dice, _ghost;
        private Label _wave, _title, _hint, _ghostText;
        private Button _undo, _skip, _continue;
        // 46 (Adım 5): Draft Yenile (ödüllü reklam), ipucu satırının altında
        private Button _reroll;
        private AdButton _rerollBtn;
        private bool _rerollSlot, _rerollBusy;
        private readonly List<VisualElement> _cardEls = new List<VisualElement>(4);
        private readonly List<Label> _cardTags = new List<Label>(4);
        private readonly List<Cell> _cells = new List<Cell>(28);
        private readonly List<VisualElement> _nets = new List<VisualElement>(4);

        private int _selected = -1;     // dokun-dokun: seçili kart
        private int _pressCard = -1;    // basılı kart (sürükleme adayı)
        private int _pressPointer = -1;
        private Vector2 _pressStart;
        private bool _dragging;
        private Cell _hover;
        private string _warning;
        private float _warningUntil;

        public bool IsShown { get; private set; }

        private bool _quietHint;

        /// <summary>32 (hata turu): FTUE işareti kartın altındayken boştaki genel ipucu gizlenir (işaret yazıyı örtmesin).
        /// Oyuncu bir karta dokunur ya da yerleştirirse bağlama göre ipucu yine görünür. Draft her açılışta kapatır.</summary>
        public bool QuietIdleHint
        {
            get => _quietHint;
            set { if (_quietHint == value) return; _quietHint = value; Refresh(); }
        }

        /// <summary>32: oyuncu bu draft'ta bir kart seçti, sürüklüyor ya da yerleştirdi.</summary>
        public bool PlayerActed => _selected >= 0 || _dragging || (draft != null && draft.IsOpen && draft.Pending.IsValid);

        /// <summary>30 (FTUE): teklifin i. kartı (yoksa null).</summary>
        public VisualElement CardElement(int i) => i >= 0 && i < _cardEls.Count ? _cardEls[i] : null;

        /// <summary>30 (FTUE): zarın yüz hücresi (yoksa null).</summary>
        public VisualElement CellElement(int die, int slot)
        {
            foreach (var c in _cells) if (!c.IsItem && c.Die == die && c.Slot == slot) return c.Root;
            return null;
        }

        /// <summary>32 (FTUE): zarın açılımı (harfi, yüzleri, eşya yuvaları); yoksa null.</summary>
        public VisualElement NetElement(int die) => die >= 0 && die < _nets.Count ? _nets[die] : null;

        /// <summary>30 (FTUE): CONTINUE düğmesi.</summary>
        public VisualElement ContinueButton => _continue;
        /// <summary>50: SKIP düğmesi (ilk görünüşte işaret).</summary>
        public Button SkipButton => _skip;
        /// <summary>46 (Adım 5): Draft Yenile düğmesi (test).</summary>
        public Button RerollButton => _reroll;

        // ------------------------------------------------------------------ kurulum

        /// <summary>33: dil değişti (duraklatmadan Ayarlar): sabit düğme yazıları; açık draft bir sonraki açılışta yenilenir.</summary>
        private void OnLanguageChanged()
        {
            if (_screen != null) Loc.Refresh(_screen);
            // 64: açık draft'ın kartları da yeni dille (kart yazıları koddan)
            if (_screen != null && IsShown && draft != null && draft.Offer != null && draft.Offer.Count > 0)
            {
                SetHeader(draft);
                BuildCards();
                Refresh();
            }
        }

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null || layout == null || draft == null) return;
            layout.CloneTree(root);
            _screen = root.Q("draft");
            _cards = root.Q("draft-cards");
            _dice = root.Q("draft-dice");
            _ghost = root.Q("draft-ghost");
            _wave = root.Q<Label>("draft-wave");
            _title = root.Q<Label>("draft-title");
            _hint = root.Q<Label>("draft-hint");
            _undo = root.Q<Button>("draft-undo");
            _skip = root.Q<Button>("draft-skip");
            _continue = root.Q<Button>("draft-continue");
            Loc.Track(_screen);   // 33: UNDO / SKIP / CONTINUE
            Loc.Changed += OnLanguageChanged;
            _ghostText = new Label { pickingMode = PickingMode.Ignore };
            _ghostText.AddToClassList("draft__ghost-text");
            _ghost.Add(_ghostText);
            UiSafeArea.Track(root.Q("draft-safe"));

            _undo.clicked += OnUndo;
            _skip.clicked += OnSkip;
            _continue.clicked += OnContinue;
            // 31: bu düğmelerin kendi sesi var (UiRoot'un genel tıkı çalmaz)
            _undo.AddToClassList(UiRoot.CustomSoundClass);
            _skip.AddToClassList(UiRoot.CustomSoundClass);
            _continue.AddToClassList(UiRoot.CustomSoundClass);
            _reroll = new Button { name = "draft-reroll" };
            _reroll.AddToClassList("button");
            _reroll.AddToClassList("draft__reroll");
            _rerollBtn = new AdButton(_reroll, AdPlacement.DraftReroll) { IsOpen = () => IsShown };   // 54
            _reroll.clicked += OnReroll;
            _reroll.style.display = DisplayStyle.None;
            // ipucu satırının altında (kartların altındaki ilk ziyaret işaretleriyle çakışmasın)
            var anchor = _hint != null && _hint.parent != null ? (VisualElement)_hint : _cards;
            if (anchor.parent != null) anchor.parent.Insert(anchor.parent.IndexOf(anchor) + 1, _reroll);
            draft.Rerolled += OnRerolled;
            draft.BonusPick += OnBonusPick;   // 75 (1b)
            if (AdService.Instance != null) AdService.Instance.Changed += OnAdsChanged;
            draft.Opened += OnOpened;
            draft.PendingChanged += OnPendingChanged;
            draft.Closed += OnClosed;
            Hide();
            if (draft.IsOpen) OnOpened(draft);
        }

        private void OnDisable()
        {
            Loc.Changed -= OnLanguageChanged;
            if (draft != null)
            {
                draft.Opened -= OnOpened;
                draft.Rerolled -= OnRerolled;
                draft.BonusPick -= OnBonusPick;   // 75 (1b)
                draft.PendingChanged -= OnPendingChanged;
                draft.Closed -= OnClosed;
            }
            if (_undo != null) _undo.clicked -= OnUndo;
            if (_skip != null) _skip.clicked -= OnSkip;
            if (_continue != null) _continue.clicked -= OnContinue;
            if (_reroll != null) _reroll.clicked -= OnReroll;
            if (AdService.Instance != null) AdService.Instance.Changed -= OnAdsChanged;
            if (IsShown) UiCover.Set(this, false);
            if (_screen != null)
            {
                UiMotion.Forget(_screen);
                var card = _screen.Q(null, "draft__content");
                if (card != null) UiMotion.Forget(card);
                _screen.RemoveFromHierarchy();
            }
            _screen = null;
            IsShown = false;
        }

        // ------------------------------------------------------------------ draft olayları

        private void OnOpened(DraftController d)
        {
            if (_screen == null) return;
            _selected = -1;
            _warning = null;
            _quietHint = false;
            EndPress();
            SetHeader(d);
            _rerollBusy = false;
            _rerollSlot = AdService.Instance != null && !AdService.Disabled && d.CanReroll;   // 46 (Adım 5): yer bu draft boyunca ayrılı
            BuildCards();
            BuildDice();
            Refresh();
            // 28 (K18): karartma fade'i + içerik büyüyerek oturur
            UiMotion.Show(_screen, 1f, 0f, 0f, UiMotion.WindowMs);
            var card = _screen.Q(null, "draft__content");
            if (card != null) UiMotion.Enter(card, 0.92f, 0f, 24f, UiMotion.WindowMs, 1f);
            _screen.BringToFront();   // 3b: HUD'un üstünde
            IsShown = true;
            UiCover.Set(this, true);
        }

        /// <summary>Üst yazılar (64: dil değişince de yenilenir; Loc.Refresh biçimli metni çeviremiyordu).</summary>
        private void SetHeader(DraftController d)
        {
            // 12: bölüm sonu = büyük draft; 14: dükkandan alınan kart
            // 15 (#4): koşu başında yeni zarın başlangıç seçimi
            _wave.text = d.IsStarter ? Loc.T("NEW DICE") : d.IsSingle ? Loc.T("SHOP")
                : d.IsBig ? Loc.T("HUGE WAVE CLEARED  ·  BIG REWARD") : Loc.F("WAVE {0} CLEARED", d.Wave);   // 51 (K10): bölüm yerine büyük dalga
            _wave.EnableInClassList("draft__wave--big", d.IsBig || d.IsSingle || d.IsStarter);
            if (_title != null)
                _title.text = d.IsStarter ? Loc.F("Pick a face for dice {0}", DieThrower.Label(d.StarterDie))
                    : Loc.T(d.IsSingle ? "Place your card" : "Pick a card")
                      + (d.PickCount > 1 ? "  " + d.PickIndex + "/" + d.PickCount : "");   // 75 (1b): büyük draft'ta 2 kart
        }

        private void OnPendingChanged(DraftController d) => Refresh();

        // ------------------------------------------------------------------ 46 (Adım 5): Draft Yenile

        private void OnReroll()
        {
            if (_rerollBusy || _rerollBtn == null || !draft.CanReroll || !_rerollBtn.CanPress) return;   // 54: hazır değilse düğme kısa bekler
            _rerollBusy = true;
            _rerollBtn.Show(r =>
            {
                _rerollBusy = false;
                if (r == AdResult.Rewarded && draft.IsOpen && draft.Reroll()) return;   // OnRerolled kartları kurar
                Refresh();
            });
        }

        private void OnRerolled(DraftController d)
        {
            if (_screen == null) return;
            _selected = -1;
            _warning = null;
            EndPress();
            BuildCards();
            Refresh();
            UiMotion.Enter(_cards, 1f, 0f, 10f, UiMotion.SheetMs, 0.4f);
            Sfx.Emit(SfxId.DraftOpen);
        }

        /// <summary>75 (1b): büyük draft'ta ilk kart kondu: kalan kartlar ve güncel zarlarla ikinci seçim.</summary>
        private void OnBonusPick(DraftController d)
        {
            if (_screen == null) return;
            _selected = -1;
            _warning = null;
            EndPress();
            SetHeader(d);
            BuildCards();
            BuildDice();
            Refresh();
            UiMotion.Enter(_cards, 1f, 0f, 10f, UiMotion.SheetMs, 0.4f);
            Sfx.Emit(SfxId.DraftOpen);
        }

        private void OnAdsChanged()
        {
            if (IsShown && _rerollSlot && !_rerollBusy) Refresh();
        }

        private void OnClosed(DraftController d, bool applied) => Hide();

        private void Hide()
        {
            EndPress();
            if (_screen != null)
            {
                // 28: kapanış yumuşak (açık değilse anında)
                if (IsShown)
                {
                    UiMotion.Hide(_screen, 1f, 0f, 0f, UiMotion.ExitMs);
                    var card = _screen.Q(null, "draft__content");
                    if (card != null) UiMotion.Exit(card, 0.96f, 0f, 12f, UiMotion.ExitMs, false);
                }
                else UiMotion.Snap(_screen, false);
            }
            if (IsShown) UiCover.Set(this, false);
            IsShown = false;
        }

        private void OnUndo()
        {
            Sfx.Emit(SfxId.Undo);
            draft.Undo();
            _selected = -1;
            _warning = null;
            Refresh();
        }

        private void OnSkip()
        {
            Sfx.Emit(SfxId.Skip);
            if (draft.CanCancel) draft.CancelSingle();   // 48: dükkân kartında aynı düğme İptal
            else draft.Skip();
        }

        private void OnContinue() => draft.Confirm();

        // ------------------------------------------------------------------ kartlar

        // 59: yüz ustalığı (sahnedeki StyleSystem; yoksa 0)
        private Economy.StyleSystem _style;
        private bool _styleSearched;
        private int MasteryOf(Data.Faces.FaceConfig f)
        {
            if (!_styleSearched) { _style = FindFirstObjectByType<Economy.StyleSystem>(); _styleSearched = true; }
            return _style != null && _style.Enabled ? _style.MasteryOf(f) : 0;
        }

        private void BuildCards()
        {
            _cards.Clear();
            _cardEls.Clear();
            _cardTags.Clear();
            _cardDescs.Clear();
            _terse = false;
            var offer = draft.Offer;
            _cards.EnableInClassList("draft__cards--four", offer.Count >= 4);   // 14: meta 4. kart
            for (int i = 0; i < offer.Count; i++)
            {
                var c = offer[i];
                int k = (int)c.Kind;
                var card = new VisualElement();
                card.AddToClassList("card");
                card.AddToClassList("card--" + KindClass[k]);

                var band = new Label(Loc.T(KindTitle[k])) { pickingMode = PickingMode.Ignore };
                band.AddToClassList("card__band");
                band.AddToClassList("card__band--" + KindClass[k]);
                card.Add(band);

                var body = new VisualElement { pickingMode = PickingMode.Ignore };
                body.AddToClassList("card__body");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("card__icon");
                var image = IconOf(c);
                if (image != null) icon.style.backgroundImage = new StyleBackground(image);
                else
                {
                    var glyph = new Label(GlyphOf(c)) { pickingMode = PickingMode.Ignore };
                    glyph.AddToClassList("card__glyph");
                    glyph.style.color = GlyphColor(c);
                    icon.Add(glyph);
                }
                // 64: yüz kartı yüzün Market seviyesiyle gelir (Sv2+ adın yanında)
                string title = c.Kind == CardKind.Face && c.Face != null && c.Face.MarketLevel >= 2 ? c.DisplayTitle + " " + Roman(c.Face.MarketLevel) : c.DisplayTitle;
                var name = new Label(title) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("card__name");
                var tag = new Label { pickingMode = PickingMode.Ignore };
                tag.AddToClassList("card__tag");
                var desc = new Label(UiText.KeepUnits(Describe(c))) { pickingMode = PickingMode.Ignore };   // 32: "2 s" bölünmez
                desc.AddToClassList("card__desc");
                _cardDescs.Add(desc);
                body.Add(icon);
                body.Add(name);
                body.Add(tag);
                body.Add(desc);
                card.Add(body);

                // 59: yüz ustalığı rozeti (yalnız görünüş; StyleSystem)
                int mastery = c.Kind == CardKind.Face && c.Face != null ? MasteryOf(c.Face) : 0;
                if (mastery > 0)
                {
                    var badge = new Label(new string('\u2605', mastery)) { pickingMode = PickingMode.Ignore };
                    badge.AddToClassList("card__mastery");
                    card.Add(badge);
                }

                int index = i;
                card.RegisterCallback<PointerDownEvent>(e => OnCardDown(e, index));
                card.RegisterCallback<PointerMoveEvent>(OnCardMove);
                card.RegisterCallback<PointerUpEvent>(OnCardUp);
                card.RegisterCallback<PointerCaptureOutEvent>(_ => { if (_pressCard == index) { EndPress(); Refresh(); } });

                card.RegisterCallback<GeometryChangedEvent>(_ => OnCardGeometry());   // 32; 64: gerçek yerleşimden ölçülür
                _cards.Add(card);
                _cardEls.Add(card);
                _cardTags.Add(tag);
            }
            ResetFit();
        }

        // ------------------------------------------------------------------ kart içeriğinin sığması (32; 64'te yeniden)

        /// <summary>32: ikonun inebileceği en küçük boy ve önce inilen rahat boy (panel pikseli).</summary>
        private const float IconMin = 84f, IconComfort = 104f;
        /// <summary>32: kartlar uzarken ekranda bırakılan en az boşluk (panel pikseli).</summary>
        private const float SlackKeep = 24f;
        /// <summary>64: bir teklifte en çok kaç ölçüm (güvenlik; adımlar yalnız küçülttüğü için 6–8'de biter).</summary>
        private const int FitCheckLimit = 24;

        private float _cardGrow;
        private int _fitChecks;
        private bool _fitWaiting;   // bir adım uygulandı, yerleşim bekleniyor
        private bool _relaxText, _relaxIcon;   // yer arttıysa bir kez geri açma denendi mi (tanıtım cümlesi, ikon)
        private int _fitToken;

        /// <summary>Test (32): kartlardaki ikonun boyu, kartın uzaması, sıkı düzen (küçük açıklama yazısı), ekrana sığmayan kalan.</summary>
        public float CardIconSize { get; private set; }
        public float CardGrow => _cardGrow;
        public bool CardsDense { get; private set; }
        public float CardOverflow { get; private set; }

        /// <summary>64: kart yazılarının taşmasını (Püskürme) önlemek için:
        /// kartın boyu artık içeriğine göre (en az taban boy 460, 4 kartta 420); satırdaki kartlar en uzununa eşitlenir, yazı kartın
        /// dışına çıkamaz. Eski yöntem yazının boyunu önceden tahmin ediyordu (MeasureTextSize bölünmez boşluğu kırılabilir sayıyor,
        /// etiketler büzülüyordu) ve kart sabit boyda kalınca yazı alttan taşıyordu. Şimdi her adım gerçek yerleşimden ölçülür:
        /// kart taban boyu aşıyorsa önce ikon rahat boya (IconComfort) iner; ekranda yer kalmıyorsa sırayla açıklama yazısı küçülür
        /// (card--dense) → ikon en çok IconMin'e iner → yüzün tanıtım cümlesi düşer (sayılar kalır). Adımlar yalnız küçültür, döngü biter.
        /// </summary>
        private void ResetFit()
        {
            bool four = _cards.ClassListContains("draft__cards--four");
            _cardGrow = 0f;
            CardOverflow = 0f;
            CardsDense = false;
            _fitChecks = 0;
            _fitWaiting = false;
            _relaxText = _relaxIcon = false;
            _fitToken++;
            _cards.style.flexShrink = 0f;   // kart satırı ekranda sıkışıp kartları kesmesin; boşluk FreeSpace'ten okunur
            SetCardIcons(four ? 112f : 140f);
            SetCardHeights(four ? 420f : 460f);
            QueueFitCheck(120);
            int token = _fitToken;
            _cards.schedule.Execute(() => { if (token == _fitToken) FitCheck(); }).StartingIn(700);   // güvenlik
        }

        private void OnCardGeometry()
        {
            if (_cardEls.Count == 0) return;
            _fitWaiting = false;
            QueueFitCheck(16);   // yazının da yerleşmesi için bir kare sonra
        }

        private bool _fitQueued;
        private void QueueFitCheck(long ms)
        {
            if (_fitQueued) return;
            _fitQueued = true;
            int token = _fitToken;
            _cards.schedule.Execute(() => { _fitQueued = false; if (token == _fitToken) FitCheck(); }).StartingIn(ms);
        }

        /// <summary>Bir adım uygulandıktan sonra: yerleşim değişirse OnCardGeometry ölçer; değişmezse 300 ms sonra yine ölçülür.</summary>
        private void AfterFitStep()
        {
            _fitWaiting = true;
            int token = _fitToken;
            _cards.schedule.Execute(() => { if (token == _fitToken && _fitWaiting) { _fitWaiting = false; FitCheck(); } }).StartingIn(300);
        }

        private void FitCheck()
        {
            if (_cardEls.Count == 0 || _fitWaiting || _fitChecks >= FitCheckLimit) return;
            bool four = _cards.ClassListContains("draft__cards--four");
            float baseHeight = four ? 420f : 460f;
            float tallest = 0f;
            foreach (var card in _cardEls)
            {
                float h = card.layout.height;
                if (float.IsNaN(h) || h < 1f) { _fitChecks++; QueueFitCheck(50); return; }   // henüz yerleşmedi (ekran kapalıysa sınırda durur)
                tallest = Mathf.Max(tallest, h);
            }
            _fitChecks++;
            _cardGrow = Mathf.Max(0f, tallest - baseHeight);
            float free = FreeSpace();
            float lack = SlackKeep - free;   // > 0: ekranda yer yok
            CardOverflow = Mathf.Max(0f, lack);

            // 1) kart taban boyu aşıyor: önce ikon rahat boya (32'deki sıra)
            if (_cardGrow > 0.5f && CardIconSize > IconComfort + 0.5f)
            {
                SetCardIcons(Mathf.Max(IconComfort, CardIconSize - _cardGrow));
                AfterFitStep();
                return;
            }
            // ekranda yer var: küçültme gerekmiyor; fazla küçüldüyse bir kez geri açılır (önce tanıtım cümlesi, sonra ikon)
            if (lack <= 0.5f)
            {
                float spare = -lack;
                if (_terse && !_relaxText && spare > 30f)
                {
                    _relaxText = true;
                    _terse = false;
                    var offer = draft.Offer;
                    for (int i = 0; i < _cardDescs.Count && i < offer.Count; i++) _cardDescs[i].text = UiText.KeepUnits(Describe(offer[i]));
                    AfterFitStep();
                    return;
                }
                if (!_relaxIcon && _cardGrow > 0.5f && CardIconSize < IconComfort - 0.5f && spare > 4f)
                {
                    _relaxIcon = true;
                    SetCardIcons(Mathf.Min(IconComfort, CardIconSize + spare));
                    AfterFitStep();
                }
                return;
            }
            if (_cardGrow <= 0.5f) return;   // kartlar zaten taban boyda: küçültmenin faydası yok
            // 2) açıklama yazısı küçülür
            if (!CardsDense)
            {
                CardsDense = true;
                foreach (var card in _cardEls) card.AddToClassList("card--dense");
                AfterFitStep();
                return;
            }
            // 3) ikon en çok IconMin'e
            if (CardIconSize > IconMin + 0.5f)
            {
                SetCardIcons(Mathf.Max(IconMin, CardIconSize - Mathf.Min(lack, _cardGrow)));
                AfterFitStep();
                return;
            }
            // 4) yüzün tanıtım cümlesi düşer, sayılar kalır
            if (!_terse)
            {
                _terse = true;
                var offer = draft.Offer;
                for (int i = 0; i < _cardDescs.Count && i < offer.Count; i++) _cardDescs[i].text = UiText.KeepUnits(Describe(offer[i]));
                AfterFitStep();
            }
        }

        /// <summary>64: kart açıklamaları (sığmazsa tanıtım cümlesi düşer).</summary>
        private readonly List<Label> _cardDescs = new List<Label>(4);
        private bool _terse;
        /// <summary>Test (64): kartlarda tanıtım cümlesi düşürüldü mü.</summary>
        public bool CardsTerse => _terse;

        /// <summary>Test (64): kartların içeriği kartın içinde mi — her kartta son öğenin altı ile kart gövdesinin içi arasındaki en büyük
        /// taşma (panel pikseli; 0 ya da eksi: sığıyor). Yerleşmediyse NaN.</summary>
        public float CardContentOverflow()
        {
            float worst = float.NegativeInfinity;
            foreach (var card in _cardEls)
            {
                var body = card.Q(className: "card__body");
                if (body == null || float.IsNaN(body.layout.height)) return float.NaN;
                float bottom = body.worldBound.yMax - body.resolvedStyle.paddingBottom;
                foreach (var child in body.Children())
                {
                    if (child.resolvedStyle.display == DisplayStyle.None) continue;
                    worst = Mathf.Max(worst, child.worldBound.yMax - bottom);
                }
                worst = Mathf.Max(worst, body.worldBound.yMax - card.worldBound.yMax);
            }
            return worst;
        }

        /// <summary>Draft ekranında kartlar, ipucu, zarlar ve düğmeler dışında kalan dikey boşluk (panel pikseli).</summary>
        private float FreeSpace()
        {
            var content = _cards.parent;
            if (content == null) return 0f;
            float used = 0f;
            foreach (var child in content.Children())
            {
                var rs = child.resolvedStyle;
                if (rs.display == DisplayStyle.None) continue;
                used += child.layout.height + rs.marginTop + rs.marginBottom;
            }
            float free = content.contentRect.height - used;
            return float.IsNaN(free) ? 0f : free;
        }

        /// <summary>64: kartın en az boyu; asıl boy içeriğe göre (yazı kartın dışına taşmaz).</summary>
        private void SetCardHeights(float minHeight)
        {
            foreach (var card in _cardEls)
            {
                card.style.height = StyleKeyword.Auto;
                card.style.minHeight = minHeight;
            }
        }

        private void SetCardIcons(float size)
        {
            CardIconSize = size;
            foreach (var card in _cardEls)
            {
                var ic = card.Q(className: "card__icon");
                if (ic == null) continue;
                ic.style.width = size;
                ic.style.height = size;
            }
        }

        private static Texture2D IconOf(DraftCard c) =>
            c.Kind == CardKind.Face && c.Face != null ? c.Face.icon :
            c.Kind == CardKind.Item && c.Item != null ? c.Item.icon : null;

        private static string GlyphOf(DraftCard c)
        {
            switch (c.Kind)
            {
                case CardKind.Upgrade: return "+" + c.Amount.ToString("0");
                case CardKind.Repair: return "+" + c.Amount.ToString("0");
                case CardKind.Item: return c.Item != null && !string.IsNullOrEmpty(c.Item.shortLabel) ? c.Item.shortLabel : "?";
                default: return c.Face != null ? Loc.T(c.Face.displayName).Substring(0, 1) : "?";
            }
        }

        private static Color GlyphColor(DraftCard c)
        {
            switch (c.Kind)
            {
                case CardKind.Upgrade: return UpgradeGlyph;
                case CardKind.Repair: return RepairGlyph;
                case CardKind.Item: return c.Item != null ? c.Item.color : Color.white;
                default: return c.Face != null ? c.Face.color : Color.white;
            }
        }

        private string Describe(DraftCard c)
        {
            switch (c.Kind)
            {
                case CardKind.Face:
                    if (c.Face == null) return "";
                    string d = c.Face.Describe(c.Face.MarketLevel);   // 64: Market seviyesi
                    return string.IsNullOrEmpty(c.Face.blurb) || _terse ? d : Loc.T(c.Face.blurb) + "\n" + d;   // 50 (K5): ne işe yarar; 64: sığmazsa düşer
                case CardKind.Upgrade: return Loc.F("+{0} level to a face\nUp to level III", c.Amount.ToString("0"));
                case CardKind.Item: return c.Item != null ? c.Item.Describe() : "";
                default: return Loc.F("+{0} core HP", c.Amount.ToString("0"));
            }
        }

        private void OnCardDown(PointerDownEvent e, int card)
        {
            if (_pressCard >= 0) return;
            _pressCard = card;
            _pressPointer = e.pointerId;
            _pressStart = e.position;
            _dragging = false;
            _cardEls[card].CapturePointer(e.pointerId);
            e.StopPropagation();
            Sfx.Emit(SfxId.CardPick);
        }

        private void OnCardMove(PointerMoveEvent e)
        {
            if (_pressCard < 0 || e.pointerId != _pressPointer) return;
            if (draft.Offer[_pressCard].Kind == CardKind.Repair) return;   // onarım sürüklenmez: dokun
            Vector2 p = e.position;
            if (!_dragging && (p - _pressStart).magnitude >= dragThreshold)
            {
                _dragging = true;
                var c = draft.Offer[_pressCard];
                var icon = IconOf(c);
                _ghost.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground();
                _ghost.EnableInClassList("draft__ghost--glyph", icon == null);
                _ghostText.text = icon == null ? GlyphOf(c) : "";
                _ghostText.style.color = GlyphColor(c);
                _ghost.style.display = DisplayStyle.Flex;
                Refresh();
            }
            if (!_dragging) return;
            MoveGhost(p);
            var cell = CellAt(p);
            if (cell != _hover)
            {
                _hover = cell;
                Refresh();
            }
        }

        private void OnCardUp(PointerUpEvent e)
        {
            if (_pressCard < 0 || e.pointerId != _pressPointer) return;
            int card = _pressCard;
            bool dragged = _dragging;
            var target = dragged ? CellAt(e.position) : null;
            EndPress();
            if (!dragged)
            {
                if (draft.Offer[card].Kind == CardKind.Repair) ToggleRepair(card);
                else _selected = _selected == card ? -1 : card;   // dokun: seç / bırak
            }
            else if (target != null) Place(card, target);
            Refresh();
        }

        // onarım: dokun = yerleştir, yeniden dokun = geri al
        private void ToggleRepair(int card)
        {
            _selected = -1;
            var pending = draft.Pending;
            _warning = null;
            if (pending.IsValid && pending.Card == card)
            {
                Sfx.Emit(SfxId.Undo);
                draft.Undo();
            }
            else
            {
                draft.SetPending(card, -1, -1);
                Sfx.Emit(SfxId.CardPlace);
                Haptics.Play(HapticKind.Light);
            }
        }

        private void EndPress()
        {
            if (_pressCard >= 0 && _pressCard < _cardEls.Count && _cardEls[_pressCard].HasPointerCapture(_pressPointer))
                _cardEls[_pressCard].ReleasePointer(_pressPointer);
            _pressCard = -1;
            _pressPointer = -1;
            _dragging = false;
            _hover = null;
            if (_ghost != null) _ghost.style.display = DisplayStyle.None;
        }

        private void MoveGhost(Vector2 panelPos)
        {
            Vector2 local = _screen.WorldToLocal(panelPos);
            float w = _ghost.resolvedStyle.width, h = _ghost.resolvedStyle.height;
            if (float.IsNaN(w) || w <= 0f) w = h = 150f;
            _ghost.style.left = local.x - w * 0.5f;
            _ghost.style.top = local.y - h * 0.5f;
        }

        // ------------------------------------------------------------------ zar açılımları

        private void BuildDice()
        {
            _dice.Clear();
            _cells.Clear();
            _nets.Clear();
            var thrower = draft.Thrower;
            int count = thrower != null ? thrower.Count : 0;
            _dice.EnableInClassList("draft__dice--compact", count > 2);   // 14: meta 3. / 4. zar
            for (int d = 0; d < count; d++)
            {
                var net = new VisualElement();
                net.AddToClassList("net");
                var label = new Label(DieThrower.Label(d)) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("net__label");
                net.Add(label);
                for (int r = 0; r < NetLayout.GetLength(0); r++)
                {
                    var row = new VisualElement { pickingMode = PickingMode.Ignore };
                    row.AddToClassList("net__row");
                    for (int c = 0; c < NetLayout.GetLength(1); c++)
                    {
                        int slot = NetLayout[r, c];
                        if (slot < 0)
                        {
                            var gap = new VisualElement { pickingMode = PickingMode.Ignore };
                            gap.AddToClassList("net__gap");
                            row.Add(gap);
                            continue;
                        }
                        row.Add(CreateCell(d, slot).Root);
                    }
                    net.Add(row);
                }
                var items = new VisualElement { pickingMode = PickingMode.Ignore };
                items.AddToClassList("net__items");
                for (int s = 0; s < DieItems.SlotCount; s++) items.Add(CreateItemCell(d, s).Root);
                items.style.display = AnyItemUnlocked() ? DisplayStyle.Flex : DisplayStyle.None;   // 30 (K5): eşyalar açılmadan yuvalar gizli
                net.Add(items);
                _dice.Add(net);
                _nets.Add(net);
            }
        }

        /// <summary>30: draft havuzunda açılmış bir eşya var mı (yoksa eşya yuvaları gösterilmez).</summary>
        private bool AnyItemUnlocked()
        {
            var cfg = draft.Config;
            if (cfg == null || cfg.itemPool == null) return false;
            foreach (var it in cfg.itemPool) if (draft.ItemAllowed(it)) return true;
            return false;
        }

        private Cell CreateCell(int die, int slot)
        {
            var cell = new Cell { Die = die, Slot = slot, Root = new VisualElement() };
            cell.Root.AddToClassList("cell");
            cell.Root.userData = cell;
            cell.Icon = new VisualElement { pickingMode = PickingMode.Ignore };
            cell.Icon.AddToClassList("cell__icon");
            cell.Badge = new Label { pickingMode = PickingMode.Ignore };
            cell.Badge.AddToClassList("cell__badge");
            cell.Root.Add(cell.Icon);
            cell.Root.Add(cell.Badge);
            cell.Root.RegisterCallback<ClickEvent>(_ => OnCellTap(cell));
            _cells.Add(cell);
            return cell;
        }

        private Cell CreateItemCell(int die, int slot)
        {
            var cell = new Cell { Die = die, Slot = slot, IsItem = true, Root = new VisualElement() };
            cell.Root.AddToClassList("item-slot");
            cell.Root.userData = cell;
            cell.Icon = new VisualElement { pickingMode = PickingMode.Ignore };
            cell.Icon.AddToClassList("item-slot__dot");
            cell.Text = new Label { pickingMode = PickingMode.Ignore };
            cell.Text.AddToClassList("item-slot__name");
            cell.Root.Add(cell.Icon);
            cell.Root.Add(cell.Text);
            cell.Root.RegisterCallback<ClickEvent>(_ => OnCellTap(cell));
            _cells.Add(cell);
            return cell;
        }

        private void OnCellTap(Cell cell)
        {
            var pending = draft.Pending;
            if (_selected >= 0) Place(_selected, cell);
            else if (pending.IsValid && pending.Kind != PlaceKind.Repair) Place(pending.Card, cell);   // yerleşmiş kartı başka hedefe taşı
            else Warn(Loc.T("Tap a card first"));
            Refresh();
        }

        /// <summary>Panel noktasındaki hedef (yoksa null).</summary>
        private Cell CellAt(Vector2 panelPos)
        {
            var picked = _screen.panel != null ? _screen.panel.Pick(panelPos) : null;
            for (var e = picked; e != null; e = e.parent)
                if (e.userData is Cell c) return c;
            return null;
        }

        /// <summary>Kartın bu hedefteki yerleşimi. Eşya kartı bir yüze bırakılırsa zarın ilk boş yuvası.</summary>
        private DraftPlacement EvaluateAt(int card, Cell cell)
        {
            var kind = draft.Offer[card].Kind;
            if (kind == CardKind.Repair) return default;
            if (kind == CardKind.Item) return draft.Evaluate(card, cell.Die, cell.IsItem ? cell.Slot : -1);
            if (cell.IsItem) return default;   // yüz / yükseltme eşya yuvasına olmaz
            return draft.Evaluate(card, cell.Die, cell.Slot);
        }

        private void Place(int card, Cell cell)
        {
            var c = draft.Offer[card];
            if (c.Kind == CardKind.Repair) return;
            if (cell.IsItem && c.Kind != CardKind.Item)
            {
                Warn(Loc.T(c.Kind == CardKind.Upgrade ? "Upgrade goes on a face" : "Faces go on a dice face"));
                return;
            }
            var p = EvaluateAt(card, cell);
            if (p.IsBlocked)
            {
                Warn(BlockedText(p, c));
                return;
            }
            if (!p.IsValid) return;
            _warning = null;   // eski uyarı yeni yerleşimin açıklamasını örtmesin
            draft.SetPending(card, p.Die, p.Slot);
            Sfx.Emit(SfxId.CardPlace, p.Kind == PlaceKind.Merge || p.Kind == PlaceKind.Upgrade ? 1.08f : 1f);
            Haptics.Play(HapticKind.Light);
            _selected = -1;
        }

        private string BlockedText(DraftPlacement p, DraftCard c)
        {
            switch (p.Kind)
            {
                case PlaceKind.BlockedMaxLevel:
                    return Loc.F("{0} is already max level", p.Before.face != null ? Loc.T(p.Before.face.displayName) : c.DisplayTitle);
                case PlaceKind.BlockedBlank: return Loc.T("Blank can't be upgraded");
                case PlaceKind.BlockedSameFace:   // 64 (K3)
                    return Loc.F("{0} is already on this face", p.Before.face != null ? Loc.T(p.Before.face.displayName) : c.DisplayTitle);
                case PlaceKind.BlockedDuplicate: return Loc.F("Dice {0} already has {1}", DieThrower.Label(p.Die), c.DisplayTitle);
                case PlaceKind.BlockedFull: return Loc.T("Both item slots are full. Drop on an item to replace it.");
                default: return null;
            }
        }

        /// <summary>64: yüz seviyesi rozeti (Sv1..Sv5: I..V).</summary>
        private static string Roman(int level)
        {
            switch (level)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                case 4: return "IV";
                case 5: return "V";
                default: return level > 5 ? level.ToString() : "";
            }
        }

        private void Warn(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Sfx.Emit(SfxId.Invalid);
            _warning = text;
            _warningUntil = Time.unscaledTime + warningSeconds;
            _screen.schedule.Execute(Refresh).ExecuteLater((long)(warningSeconds * 1000f) + 50);
        }

        // ------------------------------------------------------------------ görünüm

        private void Refresh()
        {
            if (_screen == null || !draft.IsOpen) return;
            var pending = draft.Pending;
            int active = _pressCard >= 0 && _dragging ? _pressCard : _selected;
            CardKind activeKind = active >= 0 ? draft.Offer[active].Kind : CardKind.Repair;
            bool facePending = pending.Kind == PlaceKind.Replace || pending.Kind == PlaceKind.Merge || pending.Kind == PlaceKind.Upgrade;
            bool itemPending = pending.Kind == PlaceKind.Equip || pending.Kind == PlaceKind.EquipReplace;

            for (int i = 0; i < _cardEls.Count; i++)
            {
                var card = _cardEls[i];
                bool placed = pending.IsValid && pending.Card == i;
                card.EnableInClassList("card--selected", i == _selected);
                card.EnableInClassList("card--placed", placed);
                card.EnableInClassList("card--dragging", _dragging && i == _pressCard);
                card.EnableInClassList("card--faded", pending.IsValid && !placed && i != _selected);
                string tag = TagOf(draft.Offer[i], out bool good);
                _cardTags[i].text = placed ? Loc.T("PLACED") : tag;
                _cardTags[i].EnableInClassList("card__tag--owned", good || placed);
            }

            foreach (var c in _cells)
            {
                if (c.IsItem) RefreshItemCell(c, pending, itemPending, active, activeKind);
                else RefreshFaceCell(c, pending, facePending, active, activeKind);
            }

            for (int d = 0; d < _nets.Count; d++)
            {
                var kind = active >= 0 && activeKind == CardKind.Item ? draft.Evaluate(active, d, -1).Kind : PlaceKind.Invalid;
                bool hover = _dragging && _hover != null && !_hover.IsItem && _hover.Die == d && activeKind == CardKind.Item;
                _nets[d].EnableInClassList("net--target", kind == PlaceKind.Equip);
                _nets[d].EnableInClassList("net--full", kind == PlaceKind.BlockedFull);
                _nets[d].EnableInClassList("net--blocked", kind == PlaceKind.BlockedDuplicate);
                _nets[d].EnableInClassList("net--hover", hover && kind == PlaceKind.Equip);
            }

            bool warn = _warning != null && Time.unscaledTime < _warningUntil;
            _hint.text = warn ? _warning : _quietHint && active < 0 && !pending.IsValid ? "" : HintText(pending, active);
            _hint.EnableInClassList("draft__hint--bad", warn);
            _undo.SetEnabled(pending.IsValid);
            _continue.SetEnabled(pending.IsValid);
            // 14: satın alınan kart geçilmez; 30 (K5): ilk açılışın ilk draft'ı geçilmez
            // 48: satın alınan kartta aynı düğme İptal (Scrap geri, kart dükkâna döner)
            _skip.text = Loc.T(draft.CanCancel ? "CANCEL" : "SKIP");
            _skip.style.display = draft.CanCancel || (draft.CanSkip && draft.Lesson != DraftLesson.FirstPlace) ? DisplayStyle.Flex : DisplayStyle.None;
            // 46 (Adım 5): Draft Yenile: yer draft boyunca ayrılı; kart konunca / hak bitince görünmez
            if (_reroll != null)
            {
                _reroll.style.display = _rerollSlot ? DisplayStyle.Flex : DisplayStyle.None;
                bool can = _rerollSlot && draft.CanReroll;
                _reroll.style.visibility = can ? Visibility.Visible : Visibility.Hidden;
                if (can && !_rerollBusy) _rerollBtn.SetReady(Loc.T("NEW CARDS"));
            }
        }

        private void RefreshFaceCell(Cell c, DraftPlacement pending, bool facePending, int active, CardKind activeKind)
        {
            bool isPending = facePending && pending.Die == c.Die && pending.Slot == c.Slot;
            var faces = draft.FacesAt(c.Die);
            FaceSlot s = isPending ? pending.After : faces.Slot(c.Slot);
            bool blank = s.face == null || s.face is BlankFace;
            c.Icon.style.backgroundImage = s.face != null && s.face.icon != null ? new StyleBackground(s.face.icon) : new StyleBackground();
            c.Root.EnableInClassList("cell--blank", blank);
            c.Root.EnableInClassList("cell--lv2", !blank && s.level == 2);
            c.Root.EnableInClassList("cell--lv3", !blank && s.level >= 3);
            c.Badge.text = blank ? "" : Roman(s.level);   // 64: Sv1..Sv5 (Market seviyesi)
            c.Badge.style.display = s.level >= 2 ? DisplayStyle.Flex : DisplayStyle.None;
            c.Badge.EnableInClassList("cell__badge--lv3", s.level >= 3);

            bool targeting = active >= 0 && (activeKind == CardKind.Face || activeKind == CardKind.Upgrade);
            var kind = targeting ? draft.Evaluate(active, c.Die, c.Slot).Kind : PlaceKind.Invalid;
            c.Root.EnableInClassList("cell--target-replace", kind == PlaceKind.Replace);
            c.Root.EnableInClassList("cell--target-merge", kind == PlaceKind.Merge || kind == PlaceKind.Upgrade);
            c.Root.EnableInClassList("cell--target-blocked", kind == PlaceKind.BlockedMaxLevel || kind == PlaceKind.BlockedBlank
                                                              || kind == PlaceKind.BlockedSameFace);
            c.Root.EnableInClassList("cell--hover", _dragging && c == _hover && targeting);
            c.Root.EnableInClassList("cell--pending", isPending);
        }

        private void RefreshItemCell(Cell c, DraftPlacement pending, bool itemPending, int active, CardKind activeKind)
        {
            bool isPending = itemPending && pending.Die == c.Die && pending.Slot == c.Slot;
            var items = draft.ItemsAt(c.Die);
            DieItemConfig item = isPending ? pending.ItemAfter : items != null ? items.Slot(c.Slot) : null;
            c.Text.text = item != null ? Loc.T(item.displayName) : Loc.T("empty");
            // 22 (K3): eşyanın ikon karosu (camgöbeği); ikonsuz eşya ya da boş yuva: küçük baklava
            bool hasIcon = item != null && item.icon != null;
            c.Icon.style.backgroundImage = hasIcon ? new StyleBackground(item.icon) : new StyleBackground(StyleKeyword.None);
            c.Icon.style.backgroundColor = hasIcon ? Color.clear : item != null ? item.color : new Color(1f, 1f, 1f, 0.12f);
            c.Icon.EnableInClassList("item-slot__dot--icon", hasIcon);
            c.Root.EnableInClassList("item-slot--empty", item == null);

            var kind = active >= 0 && activeKind == CardKind.Item ? draft.Evaluate(active, c.Die, c.Slot).Kind : PlaceKind.Invalid;
            c.Root.EnableInClassList("item-slot--target-equip", kind == PlaceKind.Equip);
            c.Root.EnableInClassList("item-slot--target-replace", kind == PlaceKind.EquipReplace);
            c.Root.EnableInClassList("item-slot--target-blocked", kind == PlaceKind.BlockedDuplicate);
            c.Root.EnableInClassList("item-slot--hover", _dragging && c == _hover && activeKind == CardKind.Item);
            c.Root.EnableInClassList("item-slot--pending", isPending);
        }

        private string TagOf(DraftCard c, out bool good)
        {
            good = false;
            switch (c.Kind)
            {
                case CardKind.Face:
                {
                    int owned = CountOnDice(c.Face);
                    good = owned > 0;
                    return owned > 0 ? Loc.F("ON DICE x{0}", owned) : Loc.T("NEW");
                }
                case CardKind.Item:
                {
                    int owned = CountItem(c.Item);
                    good = owned > 0;
                    return owned > 0 ? Loc.F("ON DICE x{0}", owned) : Loc.T("NEW");
                }
                case CardKind.Repair:
                {
                    var castle = draft.Castle;
                    return castle != null ? Loc.F("CORE {0:0}/{1:0}", castle.Hp, castle.MaxHp) : "";
                }
                default: return "";
            }
        }

        private string HintText(DraftPlacement pending, int active)
        {
            if (active >= 0)
            {
                var c = draft.Offer[active];
                switch (c.Kind)
                {
                    case CardKind.Upgrade:
                        return Loc.T(_dragging ? "Drop Upgrade on a face. Amber = can level up." : "Tap a face to upgrade. Amber = can level up.");   // 21: hedef rengi kehribar
                    case CardKind.Item:
                        return Loc.F(_dragging ? "Drop {0} on a dice. Both slots full? Pick an item to replace." : "Tap a dice for {0}. Both slots full? Pick an item to replace.", c.DisplayTitle);
                    default:
                        return Loc.F(_dragging ? "Drop {0} on a face. Amber = level up." : "Tap a face for {0}. Amber = level up.", c.DisplayTitle);
                }
            }
            if (pending.IsValid)
            {
                string die = DieThrower.Label(pending.Die);
                switch (pending.Kind)
                {
                    case PlaceKind.Merge:
                    case PlaceKind.Upgrade:
                        return Loc.F("{0} levels up to {1} on dice {2}.", Loc.T(pending.After.face.displayName), Roman(pending.After.level), die);
                    case PlaceKind.Replace:
                    {
                        string old = pending.Before.face != null ? Loc.T(pending.Before.face.displayName) : Loc.T("empty");
                        if (pending.Before.level >= 2) old += " " + Roman(pending.Before.level);
                        return Loc.F("{0} replaces {1} on dice {2}.", Loc.T(pending.After.face.displayName), old, die);
                    }
                    case PlaceKind.Equip:
                        return Loc.F("{0} goes on dice {1}.", Loc.T(pending.ItemAfter.displayName), die);
                    case PlaceKind.EquipReplace:
                        return Loc.F("{0} replaces {1} on dice {2}.", Loc.T(pending.ItemAfter.displayName), Loc.T(pending.ItemBefore.displayName), die);
                    case PlaceKind.Repair:
                    {
                        var castle = draft.Castle;
                        float hp = castle != null ? castle.Hp : 0f;
                        return Loc.F("Core heals {0:0} HP, to {1:0}/{2:0}.", pending.Heal, hp + pending.Heal,
                            castle != null ? castle.MaxHp : 0f);
                    }
                }
            }
            if (draft.IsStarter)
                return Loc.F("Drag a card onto dice {0}, or tap a card, then a face.", DieThrower.Label(draft.StarterDie));
            return Loc.T(draft.IsSingle ? "Drag the card onto a dice, or tap it, then a face."
                : "Drag a card onto a dice, or tap a card, then a target.");
        }

        private int CountOnDice(FaceConfig face)
        {
            int n = 0;
            var thrower = draft.Thrower;
            for (int d = 0; thrower != null && d < thrower.Count; d++)
            {
                var f = thrower.FacesAt(d);
                for (int s = 0; f != null && s < DieFaces.SlotCount; s++)
                    if (f.Face(s) == face) n++;
            }
            return n;
        }

        private int CountItem(DieItemConfig item)
        {
            int n = 0;
            var thrower = draft.Thrower;
            for (int d = 0; thrower != null && d < thrower.Count; d++)
            {
                var it = thrower.ItemsAt(d);
                if (it != null && it.Has(item)) n++;
            }
            return n;
        }

    }
}
