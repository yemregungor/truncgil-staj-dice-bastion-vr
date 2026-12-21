using DiceSiege.Ads;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Economy;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Koşu sonu özeti (12, 3b): VICTORY / CASTLE FELL, yıldızlar (Heroic'te taç), arena adı, ulaşılan bölüm / dalga,
    /// öldürme, en yüksek tek vuruş, süre; yeni en iyi, açılan arena, açılan Heroic notları. Düğmeler: Next arena
    /// (kazanınca ve varsa), Retry, Arenas. Bitişten kısa süre sonra açılır (son an görünsün; HUD'da VICTORY yazısı).
    /// 14: kazanılan kristal ve kırılımı (dalga, zafer, yeni yıldız, Heroic / basamak ilk zaferi, çarpanlar), toplam kristal.
    /// 24: seviye ("LEVEL 3 · Home Moon 3/8 · TANK WALL"), açılanlar (sıradaki seviye / gezegen, yeni yüz / eşya,
    /// Supply Drop), seviyenin ilk geçiş kristali, NEXT LEVEL. Ekranın yeni düzeni Adım 5'te.
    /// 46 (Adım 5): Ganimet ×2: kristal kutusunun başlığında "×2 KRİSTAL +n" (ödüllü reklam; ayrı satır panele sığmadı); koşu payını (dalga + zafer, çarpanlarıyla)
    /// <see cref="EconomyConfig.lootAdMultiplier"/> katına çıkarır (geliştirici: "Dalga + zafer"); ilk geçiş / yıldız / basamak
    /// bonusları katlanmaz. Seviye sonunda bir kez; sonsuz modda ve ilk Market dersinde yok.
    /// 69 (K5): MARKET ana düğme satırında: kazanınca [NEXT LEVEL | MARKET], kaybedince (ya da sıradaki yoksa) [RETRY | MARKET],
    /// altta PLANETS (ve sıradaki varsa RETRY). Alınabilir yükseltme varsa düğmede kırmızı nokta. Market'ten "PLAY / RETRY LEVEL n"
    /// ile dönülür (yanında küçük BACK özete döner). Kristal kutusundaki küçük MARKET (53 G) buraya taşındı. Sonsuz, Meydan Okuma
    /// ve ilk Market dersinde yok (derste ana düğme zaten MARKET).
    /// </summary>
    public class SummaryScreen : UiScreen
    {
        [SerializeField] private RunController run;
        [Tooltip("Meta ağacı ekranı (14): kristal kutusundaki Upgrades düğmesi.")]
        [SerializeField] private UpgradesScreen upgrades;
        [Tooltip("Bitişten sonra özetin açılmasına kadar (sn, gerçek zaman).")]
        [SerializeField] private float delay = 1.2f;
        [Tooltip("30: ilk açılış (Level 1'den sonra ana düğme MARKET; DAILY / HANGAR UNLOCKED satırları). Boş bırakılabilir.")]
        [SerializeField] private FtueSystem ftue;

        private bool _marketLesson;
        // 75 (2.0, Design Session #6): Level 1 özetinde tek yükseltme kartı (Market ilk kez Level 3'ün özetinde)
        private VisualElement _card;
        private Label _cardTitle, _cardValue;
        private Button _cardBuy;
        private Label _cardPrice;
        private MetaNodeConfig _cardNode;
        private bool _cardBought;
        // 75 (4.9, geliştirici: "Kartın yerine İLK SANDIK (Önerilen)"): Level 1'in ilk zaferinde kart = bedava İLK SANDIK
        // (kristal + Plazma +1 seviye; açılış ekranı ChestReveal). Uzak ayar l1UpgradeCard kartla birlikte bunu da kapatır.
        private bool _firstChest;
        private VisualElement _cardChest;
        /// <summary>75 (3.4): kart yenilgi özetinin kartı (Ganimet ×2 teklifi kalır, analiz olayı ayrı).</summary>
        private bool _defeatCard;

        /// <summary>75 (#6): kartın BUY düğmesi (kart görünür ve alınmamışken; FtueSystem eli buraya koyar).</summary>
        public Button CardBuyButton => IsShown && _card != null && _cardNode != null && !_cardBought
                                       && _card.style.display == DisplayStyle.Flex ? _cardBuy : null;
        /// <summary>Test: kartın yükseltmesi ve alındı mı.</summary>
        public MetaNodeConfig CardNode => _cardNode;
        public bool CardBought => _cardBought;

        /// <summary>30 (K6): ilk Market dersi sürüyor (ana düğme MARKET).</summary>
        public bool InMarketLesson => IsShown && _marketLesson;
        /// <summary>30 (FTUE): ana düğme (NEXT LEVEL / MARKET).</summary>
        public VisualElement PrimaryButton => _next;

        private Label _title, _arena, _note, _reached, _kills, _hit, _time, _hint;
        private NextGoalView _nextGoal;   // 75 (4.1)
        private VisualElement _badge, _crystals;
        private Label _crystalTotal;
        private Button _next, _retry, _arenas;
        // 69 (K5): ana satırdaki MARKET
        private Button _market;
        private VisualElement _marketDot, _mainRow, _retryRow;
        private Economy.MetaSystem _meta;
        private bool _metaSearched;

        /// <summary>69 (K5) test: MARKET düğmesi, noktası, ana satır.</summary>
        public Button MarketButton => _market;
        public bool MarketDotShown => _marketDot != null && _marketDot.style.display == DisplayStyle.Flex;
        public VisualElement MainRow => _mainRow;
        private float _showAt = -1f;

        // 46 (Adım 5): Ganimet ×2
        private Button _double;
        private AdButton _doubleBtn;
        // 64-C: destek (2–3 kayıpta reklamla düşman canı −%15)
        private Button _assist;
        private AdButton _assistBtn;
        private bool _assistBusy, _assistOn;
        private bool _doubled, _doubleBusy;
        private int _doubleBonus;
        private CrystalReward _lastCrystals;

        /// <summary>Test: Ganimet ×2 düğmesi ve bu özetteki bonus.</summary>
        public Button DoubleButton => _double;
        public int DoubleBonus => _doubleBonus;
        public bool Doubled => _doubled;

        protected override string ViewName => "summary";

        /// <summary>28: karartma fade'i + panel büyüyerek oturur.</summary>
        protected override ShowMotion Motion => ShowMotion.Window;
        protected override VisualElement MotionCard => View?.Q(null, "menu__panel");

        protected override void Bind(VisualElement v)
        {
            _title = v.Q<Label>("summary-title");
            _arena = v.Q<Label>("summary-arena");
            _badge = v.Q("summary-badge");
            _note = v.Q<Label>("summary-note");
            _reached = v.Q<Label>("summary-reached");
            _kills = v.Q<Label>("summary-kills");
            _hit = v.Q<Label>("summary-hit");
            _time = v.Q<Label>("summary-time");
            _hint = v.Q<Label>("summary-hint");
            // 75 (4.1): "SIRADAKİ" bloğu kristal kutusuyla ipucu arasında (yalnız kampanya zaferinde)
            _nextGoal = new NextGoalView("summary-next-goal");
            if (_hint != null && _hint.parent != null) _hint.parent.Insert(_hint.parent.IndexOf(_hint), _nextGoal.Root);
            _crystals = v.Q("summary-crystals");
            _next = v.Q<Button>("summary-next");
            _retry = v.Q<Button>("summary-retry");
            _arenas = v.Q<Button>("summary-arenas");
            _next.clicked += OnNext;
            _retry.clicked += OnRetry;
            _arenas.clicked += OnArenas;

            // 46 (Adım 5 sonrası): TEKRAR + GEZEGENLER yan yana; özet en kalabalık hâlde (boss ilk geçişi) 1 920 px'e sığsın
            var stack = _retry.parent;
            if (stack != null && stack.Q("summary-row-buttons") == null)
            {
                stack.AddToClassList("summary__buttons");
                var row = new VisualElement { name = "summary-row-buttons" };
                row.AddToClassList("summary__button-row");
                stack.Insert(stack.IndexOf(_retry), row);
                row.Add(_retry);
                row.Add(_arenas);
                _retry.AddToClassList("summary__half");
                _retry.AddToClassList("summary__half--l");
                _arenas.AddToClassList("summary__half");
                _arenas.AddToClassList("summary__half--r");
            }

            // 46 (Adım 5): Ganimet ×2 (kristal kutusunun başlığına FillCrystals koyar)
            _double = new Button { name = "summary-double" };
            _double.AddToClassList("button");
            _double.AddToClassList("summary__double");
            _doubleBtn = new AdButton(_double, AdPlacement.DoubleLoot) { IsOpen = () => IsShown };   // 54
            _double.clicked += OnDouble;

            // 64-C (C4): üst üste kaybedene destek; TEKRAR / GEZEGENLER satırının üstünde, yalnız sunulunca
            _assist = new Button { name = "summary-assist" };
            _assist.AddToClassList("button");
            _assist.AddToClassList("button--primary");
            _assist.AddToClassList("menu__button");
            _assist.AddToClassList("summary__assist");
            _assist.style.display = DisplayStyle.None;
            var buttonRow = _retry.parent;
            if (buttonRow != null && buttonRow.parent != null) buttonRow.parent.Insert(buttonRow.parent.IndexOf(buttonRow), _assist);
            _assistBtn = new AdButton(_assist, AdPlacement.Assist) { IsOpen = () => IsShown };
            _assist.clicked += OnAssist;

            // 69 (K5): ana satır [NEXT LEVEL | MARKET]; destek (gösterilince) en üstte
            _retryRow = v.Q("summary-row-buttons");
            _mainRow = v.Q("summary-row-main");
            if (_mainRow == null && stack != null && _next.parent == stack)
            {
                _mainRow = new VisualElement { name = "summary-row-main" };
                _mainRow.AddToClassList("summary__button-row");
                stack.Insert(stack.IndexOf(_next), _mainRow);
                _mainRow.Add(_next);
                _next.AddToClassList("summary__half");
                _next.AddToClassList("summary__wide");
                _market = new Button { name = "summary-market", text = Loc.T("MARKET") };
                _market.AddToClassList("button");
                _market.AddToClassList("menu__button");
                _market.AddToClassList("summary__half");
                _market.AddToClassList("summary__market");
                _marketDot = new VisualElement { name = "summary-market-dot", pickingMode = PickingMode.Ignore };
                _marketDot.AddToClassList("summary__market-dot");
                _marketDot.style.display = DisplayStyle.None;
                _market.Add(_marketDot);
                _mainRow.Add(_market);
                if (_assist.parent == stack) stack.Insert(stack.IndexOf(_mainRow), _assist);
            }
            else if (_mainRow != null)
            {
                _market = _mainRow.Q<Button>("summary-market");
                _marketDot = _mainRow.Q("summary-market-dot");
            }
            if (_market != null) _market.clicked += OnMarket;
            BuildCard();
        }

        /// <summary>75 (#6): yükseltme kartı (ana düğme satırının üstünde; yalnız Level 1'in ilk zaferinde).</summary>
        private void BuildCard()
        {
            var row = _mainRow != null ? _mainRow : _next;
            var parent = row != null ? row.parent : null;
            if (parent == null) return;
            _card = new VisualElement { name = "summary-upgrade-card" };
            var s = _card.style;
            s.flexDirection = FlexDirection.Row;
            s.alignItems = Align.Center;
            s.marginBottom = 18;
            s.paddingLeft = 26; s.paddingRight = 18; s.paddingTop = 16; s.paddingBottom = 16;
            s.backgroundColor = new Color(0.08f, 0.06f, 0.02f, 0.85f);
            var gold = new Color(1f, 0.74f, 0.2f, 0.9f);
            s.borderLeftWidth = 3; s.borderRightWidth = 3; s.borderTopWidth = 3; s.borderBottomWidth = 3;
            s.borderLeftColor = gold; s.borderRightColor = gold; s.borderTopColor = gold; s.borderBottomColor = gold;
            s.borderTopLeftRadius = 18; s.borderTopRightRadius = 18; s.borderBottomLeftRadius = 18; s.borderBottomRightRadius = 18;
            var texts = new VisualElement { pickingMode = PickingMode.Ignore };
            texts.style.flexGrow = 1f;
            texts.style.flexShrink = 1f;
            _cardTitle = new Label { pickingMode = PickingMode.Ignore };
            _cardTitle.style.fontSize = 32;
            _cardTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            _cardTitle.style.color = gold;
            _cardTitle.style.whiteSpace = WhiteSpace.Normal;
            _cardValue = new Label { pickingMode = PickingMode.Ignore };
            _cardValue.style.fontSize = 40;
            _cardValue.style.unityFontStyleAndWeight = FontStyle.Bold;
            _cardValue.style.color = Color.white;
            _cardValue.style.whiteSpace = WhiteSpace.Normal;
            texts.Add(_cardTitle);
            texts.Add(_cardValue);
            _card.Add(texts);
            _cardBuy = new Button { name = "summary-upgrade-buy", text = "" };
            _cardBuy.AddToClassList("button");
            _cardBuy.AddToClassList("button--primary");
            _cardBuy.style.flexDirection = FlexDirection.Row;
            _cardBuy.style.alignItems = Align.Center;
            _cardBuy.style.paddingLeft = 26; _cardBuy.style.paddingRight = 26;
            _cardBuy.style.marginLeft = 16;
            _cardBuy.Add(Icon("crystal", "summary__crystal-icon"));
            // 75 (4.9): İLK SANDIK'ta kartın solunda küçük sandık (Blender görseli)
            _cardChest = new VisualElement { pickingMode = PickingMode.Ignore };
            _cardChest.AddToClassList("chest-reveal__img");
            _cardChest.style.position = Position.Relative;
            _cardChest.style.width = 130; _cardChest.style.height = 130;
            _cardChest.style.marginRight = 14;
            _cardChest.style.flexShrink = 0;
            _cardChest.style.display = DisplayStyle.None;
            _card.Insert(0, _cardChest);
            _cardPrice = new Label { pickingMode = PickingMode.Ignore };
            _cardPrice.style.fontSize = 44;
            _cardPrice.style.unityFontStyleAndWeight = FontStyle.Bold;
            _cardPrice.style.marginLeft = 8;
            _cardBuy.Add(_cardPrice);
            _cardBuy.clicked += OnCardBuy;
            _card.Add(_cardBuy);
            _card.style.display = DisplayStyle.None;
            parent.Insert(parent.IndexOf(row), _card);
        }

        private void RefreshCard()
        {
            if (_card == null) return;
            var m = Meta;
            if (_cardNode == null || m == null) { _card.style.display = DisplayStyle.None; return; }
            if (_cardChest != null) _cardChest.style.display = _firstChest ? DisplayStyle.Flex : DisplayStyle.None;
            var crystalIcon = _cardBuy.Q(null, "summary__crystal-icon");
            if (crystalIcon != null) crystalIcon.style.display = _firstChest ? DisplayStyle.None : DisplayStyle.Flex;
            if (_firstChest)   // 75 (4.9)
            {
                _cardTitle.text = Loc.T("FIRST CHEST");
                _cardValue.text = Loc.T("CRYSTALS + FACE UPGRADE");
                _cardChest.EnableInClassList("chest-reveal__img--open", _cardBought);
                if (_cardBought)
                {
                    _cardBuy.style.display = DisplayStyle.None;
                    DoneLabel().text = Loc.T("OPENED!");
                }
                else
                {
                    _cardPrice.text = Loc.T("OPEN");
                    _cardBuy.style.display = DisplayStyle.Flex;
                    _cardBuy.SetEnabled(true);
                    var d0 = _card.Q<Label>("summary-upgrade-done");
                    if (d0 != null) d0.text = "";
                }
                _card.style.display = DisplayStyle.Flex;
                return;
            }
            int lv = m.Level(_cardNode);
            _cardTitle.text = Loc.T("UPGRADE") + "  ·  " + Loc.TU(_cardNode.displayName);
            if (_cardBought)
            {
                _cardValue.text = _cardNode.ValueText(lv);
                _cardBuy.style.display = DisplayStyle.None;
                DoneLabel().text = Loc.T("BOUGHT!");
            }
            else
            {
                _cardValue.text = _cardNode.ValueText(lv + 1);
                int price = m.Price(_cardNode);
                _cardPrice.text = price.ToString();
                _cardBuy.style.display = DisplayStyle.Flex;
                _cardBuy.SetEnabled(m.Check(_cardNode) == MetaBlock.None);
            }
            _card.style.display = DisplayStyle.Flex;
        }

        private Label DoneLabel()
        {
            var done = _card.Q<Label>("summary-upgrade-done");
            if (done == null)
            {
                done = new Label { name = "summary-upgrade-done", pickingMode = PickingMode.Ignore };
                done.style.fontSize = 40;
                done.style.unityFontStyleAndWeight = FontStyle.Bold;
                done.style.color = new Color(0.55f, 1f, 0.6f);
                done.style.marginLeft = 16;
                _card.Add(done);
            }
            return done;
        }

        /// <summary>75 (4.9): İLK SANDIK: kristal + Plazma +1 seviye (Plazma verilemezse kuralla seçilen yüz); ödüller önce verilir.</summary>
        private void OnFirstChest()
        {
            var m = Meta;
            if (m == null || _cardBought || ChestReveal.Busy || run == null) return;
            int crystals = run.Economy != null ? run.Economy.firstChestCrystals : 50;
            var loot = new ChestLoot { Title = Loc.T("FIRST CHEST"), Crystals = crystals };
            if (crystals > 0) run.Grant(crystals, 0, "first_chest");
            FaceConfig face = null;
            foreach (var f in m.Faces) if (f != null && f.id == "fireball") face = f;
            if (face == null || !m.CanGrantFace(face)) face = m.PickChestFace();
            if (face != null)
            {
                loot.FaceFrom = m.FaceLevel(face);
                if (m.GrantFaceLevel(face)) { loot.Face = face; loot.FaceTo = m.FaceLevel(face); }
            }
            _cardBought = true;
            Analytics.Event("first_chest", "face", loot.Face != null ? loot.Face.id : "", "crystals", crystals);
            RefreshCard();
            ChestReveal.Show(_card, loot, RefreshCard);
        }

        private void OnCardBuy()
        {
            if (_firstChest) { OnFirstChest(); return; }   // 75 (4.9)
            var m = Meta;
            if (m == null || _cardNode == null || _cardBought) return;
            if (ftue != null) ftue.CardBuying = true;
            bool ok = m.Buy(_cardNode);
            if (ftue != null) ftue.CardBuying = false;
            if (!ok) { RefreshCard(); return; }
            _cardBought = true;
            if (_defeatCard && run != null) Analytics.Event("defeat_card_buy", "level", run.LastResult.Number, "node", _cardNode.name);   // 75 (3.4)
            Sfx.Emit(SfxId.Unlock);
            RefreshCard();
        }

        protected override void Unbind()
        {
            if (_next != null) _next.clicked -= OnNext;
            if (_retry != null) _retry.clicked -= OnRetry;
            if (_arenas != null) _arenas.clicked -= OnArenas;
            if (_double != null) _double.clicked -= OnDouble;
            if (_assist != null) _assist.clicked -= OnAssist;
            if (_market != null) _market.clicked -= OnMarket;
            if (_cardBuy != null) _cardBuy.clicked -= OnCardBuy;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (run == null) return;
            run.StateChanged += OnStateChanged;
            run.CrystalsChanged += OnCrystalsChanged;
            if (upgrades != null) upgrades.Closed += OnMarketClosed;
            if (AdService.Instance != null) AdService.Instance.Changed += OnAdsChanged;
            OnStateChanged(run.State);
        }

        protected override void OnDisable()
        {
            if (run != null)
            {
                run.StateChanged -= OnStateChanged;
                run.CrystalsChanged -= OnCrystalsChanged;
            }
            if (upgrades != null) upgrades.Closed -= OnMarketClosed;
            if (AdService.Instance != null) AdService.Instance.Changed -= OnAdsChanged;
            base.OnDisable();
        }

        private void OnCrystalsChanged()
        {
            if (_crystalTotal != null) _crystalTotal.text = Loc.F("Crystals: {0}", run.Crystals);
            if (IsShown) RefreshMarketDot();   // 69 (K5): Ganimet ×2 sonrası nokta yenilensin
        }

        private void OnStateChanged(RunState s)
        {
            bool ended = s == RunState.Victory || s == RunState.Defeated;
            _showAt = ended ? Time.unscaledTime + delay : -1f;
            if (!ended)
            {
                if (_reveal != null) StopCoroutine(_reveal);
                _reveal = null;
                SetShown(false);
            }
        }

        private void Update()
        {
            if (_showAt < 0f || Time.unscaledTime < _showAt) return;
            _showAt = -1f;
            // 46 (Adım 6): bitiş beklemesi doldu; kurallar izin veriyor ve reklam hazırsa önce geçiş reklamı, kapanınca özet
            if (run != null && InterstitialPolicy.TryShow(run.InEarlyLevelsForAd, Open)) return;
            Open();
        }

        private void Open()
        {
            // reklam sırasında koşu bittiyse (menü / tekrar) özet açılmaz
            if (run == null || (run.State != RunState.Victory && run.State != RunState.Defeated)) return;
            Fill(run.LastResult);
            SetShown(true);
            if (_reveal != null) StopCoroutine(_reveal);
            _reveal = StartCoroutine(Reveal(run.LastResult, _note.text.Length > 0));
        }

        // 31: yıldızlar sırayla (perde yükselir), kristal toplamı, açılan bir şey varsa açılış sesi
        private static readonly float[] StarPitch = { 1f, 1.12f, 1.26f };
        private Coroutine _reveal;
        /// <summary>Test: son açılışta çalınan yıldız sesi.</summary>
        public int RevealStars { get; private set; }

        private System.Collections.IEnumerator Reveal(RunResult r, bool unlocks)
        {
            RevealStars = 0;
            var gap = new WaitForSecondsRealtime(0.22f);
            yield return new WaitForSecondsRealtime(0.35f);
            int stars = r.Victory ? (r.Challenge ? 1 : r.Stars) : 0;   // Meydan Okuma: taç, tek ses
            for (int i = 0; i < stars; i++)
            {
                Sfx.Emit(SfxId.Star, r.Challenge ? StarPitch[2] : StarPitch[Mathf.Min(i, StarPitch.Length - 1)]);
                Haptics.Play(HapticKind.Light);
                RevealStars++;
                yield return gap;
            }
            if (r.Crystals.Total > 0)
            {
                Sfx.Emit(SfxId.CrystalTotal);
                yield return gap;
            }
            if (unlocks && r.Victory) Sfx.Emit(SfxId.Unlock);
            if (r.Endless && r.NewBestWave) Sfx.Emit(SfxId.Unlock);   // 49: yeni rekor
            _reveal = null;
            // 69 (K6): ilk boss zaferinin özeti oturunca Play'in puan penceresi (bir kez)
            if (ReviewMoment(r))
            {
                yield return new WaitForSecondsRealtime(reviewDelay);
                if (IsShown && run != null && run.State == RunState.Victory) AskReview();
            }
        }

        // ------------------------------------------------------------------ 69 (K6): puan isteme

        [Tooltip("69 (K6): ilk boss zaferinin özeti açıldıktan (yıldızlar bittikten) sonra puan penceresine kadar (sn).")]
        [SerializeField] private float reviewDelay = 1.2f;
        private const string ReviewKey = "ds_review_asked";

        /// <summary>
        /// 69 (Design Session #1, K6): Play'in kendi puan penceresi ilk boss zaferinde (Üs Ayı'nın Level 8'i), özet oturunca, bir kez.
        /// Önce "beğendin mi?" sorusu yok (Play politikası); pencerenin çıkıp çıkmayacağına Play'in kotası karar verir. Sonsuz,
        /// Meydan Okuma'da yok. İşaret cihaz ayarında (kayda girmez).
        /// </summary>
        public static bool ReviewMoment(RunResult r) =>
            r.Victory && r.FirstClear && !r.Endless && !r.Challenge && r.Level != null && r.Level.IsBoss && !ReviewAsked;

        public static bool ReviewAsked => PlayerPrefs.GetInt(ReviewPref, 0) > 0;

        private static string ReviewPref
        {
            get
            {
#if UNITY_EDITOR
                if (SaveSystem.ActiveFile != SaveSystem.DefaultFile) return "test_" + ReviewKey;
#endif
                return ReviewKey;
            }
        }

        private static void AskReview()
        {
            PlayerPrefs.SetInt(ReviewPref, 1);
            PlayerPrefs.Save();
            Debug.Log("[REVIEW] first boss cleared: asking Play for the review flow");
            PlayStore.RequestReview();
        }

        /// <summary>Test: gecikmeyi atlayıp hemen aç.</summary>
        public void ShowNow()
        {
            if (_showAt < 0f) return;
            _showAt = Time.unscaledTime;
        }

        /// <summary>
        /// 49: sonsuz koşusunun özeti: başlık ulaşılan dalga, alt satır "SONSUZ · ÜS AYI", kırılan rekorlar (yoksa en iyi dalga),
        /// dalga / öldürme / vuruş / süre. Yıldız, kristal ve NEXT LEVEL yok; ana düğme TEKRAR.
        /// </summary>
        private void FillEndless(RunResult r)
        {
            _title.text = Loc.F("WAVE {0}", Mathf.Max(1, r.Wave));
            _title.EnableInClassList("summary__title--bad", false);
            _title.EnableInClassList("summary__title--long", _title.text.Length > 12);
            _arena.text = Loc.T("ENDLESS") + (r.Planet != null ? "  ·  " + Loc.TU(r.Planet.displayName) : "");
            _badge.Clear();
            var lines = new System.Collections.Generic.List<string>(4);
            if (r.NewBestWave) lines.Add(Loc.F("NEW RECORD: WAVE {0}", r.Wave));
            else if (r.PrevBestWave > 0) lines.Add(Loc.F("BEST: WAVE {0}", r.PrevBestWave));
            if (r.NewBestKills) lines.Add(Loc.F("NEW RECORD: {0} KILLS", r.Kills));
            if (r.NewBestHit) lines.Add(Loc.F("NEW RECORD: BEST HIT {0}", Mathf.RoundToInt(r.BestHit)));
            if (r.NewBestSeconds) lines.Add(Loc.F("NEW RECORD: TIME {0}", Clock(r.Seconds)));
            AddGoalLines(lines);   // 59
            string note = string.Join("\n", lines);
            _note.text = note;
            _note.style.display = note.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _reached.text = Loc.F("Wave {0}", Mathf.Max(1, r.Wave));
            _kills.text = r.Kills.ToString();
            _hit.text = Mathf.RoundToInt(r.BestHit).ToString();
            _time.text = Clock(r.Seconds);
            _hint.text = "";
            _hint.style.display = DisplayStyle.None;
            _hint.EnableInClassList("summary__hint--command", false);   // 50
            if (_crystals != null)
            {
                _crystals.Clear();
                _crystals.style.display = DisplayStyle.None;
            }
            _marketLesson = false;
            _next.style.display = DisplayStyle.None;
            _retry.EnableInClassList("button--primary", true);
        }

        // ------------------------------------------------------------------ 59: Meydan Okuma ve başarımlar

        private Economy.GoalSystem _goals;
        private bool _goalsSearched;
        private Economy.GoalSystem Goals
        {
            get
            {
                if (!_goalsSearched) { _goals = FindFirstObjectByType<Economy.GoalSystem>(); _goalsSearched = true; }
                return _goals;
            }
        }

        /// <summary>59: bu koşuyla tamamlanan başarımlar (özetin açılanlar satırları; 75 / 2.2: stil satırı kalktı).</summary>
        private void AddGoalLines(System.Collections.Generic.List<string> lines)
        {
            var g = Goals;
            if (g == null) return;
            foreach (var t in g.LastNewGoals) lines.Add(Loc.F("ACHIEVEMENT: {0}", Loc.TU(t)));
        }

        /// <summary>59: Günlük Meydan Okuma'nın özeti: kristal, yıldız ilerlemesi, açılma yok; seri ve toplam; ana düğme TEKRAR.</summary>
        private void FillChallenge(RunResult r)
        {
            _title.text = Loc.T(r.Victory ? "COMPLETE!" : "FAILED");   // kısa: "MEYDAN OKUMA TAMAM" 76 px'te panele sığmıyordu; ne olduğu alt satırda
            _title.EnableInClassList("summary__title--bad", !r.Victory);
            _title.EnableInClassList("summary__title--long", _title.text.Length > 12);
            _arena.text = Loc.T("DAILY CHALLENGE");   // seviye ve basamak alttaki satırda (tek satır 804 px'e sığmıyordu: 992 px)
            _badge.Clear();
            if (r.Victory) _badge.Add(Icon("crown", "summary__crown"));
            else _badge.Add(Stars(0, "big"));
            var lines = new System.Collections.Generic.List<string>(4);
            lines.Add(Loc.F("LEVEL {0}", r.Number) + "  ·  " + Loc.Upper(TierConfig.LocalName(r.Tier)));
            var g = Goals;
            if (g != null && g.LastChallengeCounted)
            {
                lines.Add(Loc.F("STREAK: {0} DAYS", g.Streak));
                lines.Add(Loc.F("CHALLENGES COMPLETED: {0}", g.ChallengeTotal));
            }
            else if (r.Victory) lines.Add(Loc.T("ALREADY COMPLETED TODAY"));
            AddGoalLines(lines);
            string note = string.Join("\n", lines);
            _note.text = note;
            _note.style.display = note.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _reached.text = r.Victory ? Loc.F("All {0} waves", r.TotalWaves) : Loc.F("Wave {0}/{1}", Mathf.Max(1, r.Wave), r.TotalWaves);
            _kills.text = r.Kills.ToString();
            _hit.text = Mathf.RoundToInt(r.BestHit).ToString();
            _time.text = Clock(r.Seconds);
            string hint = r.Victory ? Loc.T("New challenge tomorrow.") : Loc.T("Try again. Today's challenge counts once you win.");
            _hint.text = hint;
            _hint.style.display = DisplayStyle.Flex;
            _hint.EnableInClassList("summary__hint--command", false);
            if (_crystals != null)
            {
                _crystals.Clear();
                _crystals.style.display = DisplayStyle.None;
            }
            _marketLesson = false;
            _next.style.display = DisplayStyle.None;
            _retry.EnableInClassList("button--primary", true);
        }

        private void Fill(RunResult r)
        {
            _doubled = false;
            _doubleBusy = false;
            _doubleBonus = 0;
            _lastEndless = r.Endless || r.Challenge;   // 59: Meydan Okuma'da da Ganimet ×2 yok (kristal yok)
            _cardNode = null;   // 75 (#6): önceki özetin kartı kalmasın (aşağıda yeniden seçilir)
            _cardBought = false;
            _defeatCard = false;
            RefreshCard();
            _nextGoal?.Hide();   // 75 (4.1)
            if (r.Endless) { FillEndless(r); return; }   // 49
            if (r.Challenge) { FillChallenge(r); return; }   // 59
            // 24: "LEVEL 3 CLEARED"; yenilgide CORE LOST
            _title.text = !r.Victory ? Loc.T("CORE LOST")
                : r.Level != null ? Loc.F("LEVEL {0} CLEARED", r.Number) : Loc.T("VICTORY");
            _title.EnableInClassList("summary__title--bad", !r.Victory);
            // 32: "LEVEL 1 CLEARED" (15 harf) taşıyordu (882 > 795 px) → 12 harften uzunu küçük
            _title.EnableInClassList("summary__title--long", _title.text.Length > 12);
            _arena.text = r.Level != null
                ? Loc.F("LEVEL {0}", r.Number) + "  ·  " + (r.Planet != null ? Loc.T(r.Planet.displayName) + " " + (r.Ref.level + 1) + "/" + r.Planet.LevelCount + "  ·  " : "")
                  + Loc.TU(r.Level.featureName)
                : "";

            // rozet: yıldızlar; yenilgide boş yıldızlar
            _badge.Clear();
            _badge.Add(Stars(r.Victory ? r.Stars : 0, "big"));

            // 24: açılanlar, alt alta
            var lines = new System.Collections.Generic.List<string>(6);
            if (r.NewBestStars && !r.FirstClear) lines.Add(Loc.T("NEW BEST!"));
            if (r.NewDice > 0) lines.Add(Loc.F("+{0} DICE! {1} DICE IN HAND", r.NewDice, r.DiceInHand));   // 27: boss ödülü; 48: İngilizcede tekil de "dice"
            if (r.NewFaces != null) foreach (var f in r.NewFaces) if (f != null) lines.Add(Loc.F("NEW FACE: {0}", Loc.T(f.displayName)));
            if (r.NewItems != null) foreach (var it in r.NewItems) if (it != null) lines.Add(Loc.F("NEW ITEM: {0}", Loc.T(it.displayName)));
            if (r.ShopUnlocked) lines.Add(Loc.T("SUPPLY DROP UNLOCKED"));
            // 28 (K7): boss'un ilk geçişi; 30 (K7): Hangar Home Moon'un boss'uyla, Daily Level 2 ile açılır
            bool hangarOpened = ftue != null ? r.FirstClear && r.Number == ftue.HangarUnlockLevel : run.Progress.totals.fluxEarned <= r.Flux;
            if (r.Flux > 0) lines.Add(Loc.F(hangarOpened ? "+{0} FLUX  ·  HANGAR UNLOCKED" : "+{0} FLUX", r.Flux));
            else if (hangarOpened && ftue != null) lines.Add(Loc.T("HANGAR UNLOCKED"));
            if (r.HangarSlot > 1) lines.Add(Loc.F("HANGAR SLOT LV {0} UNLOCKED", r.HangarSlot));   // 75 (4.4)
            if (ftue != null && r.FirstClear && r.Number == ftue.DailyUnlockLevel) lines.Add(Loc.T("DAILY UNLOCKED"));
            if (r.UnlockedLevel.IsValid && run.Campaign != null)
            {
                var pl = run.Campaign.Planet(r.UnlockedLevel.planet);
                lines.Add(r.PlanetUnlocked && pl != null ? Loc.F("{0} UNLOCKED!", Loc.TU(pl.displayName)) : Loc.F("LEVEL {0} UNLOCKED", run.Campaign.Number(r.UnlockedLevel)));
            }
            AddGoalLines(lines);   // 59
            // 64-C: sıradaki denemede destek varsa (4+ kayıp ya da reklamla açıldı)
            if (!r.Victory && r.Level != null)
            {
                // 75 (3.4): ne kadar yaklaşıldı (dürüst sayı): boss sahadaysa canı, son dalgadaysa kalan düşman
                if (r.BossAlive) lines.Add(Loc.F("BOSS: {0}% HP LEFT", Mathf.Clamp(Mathf.CeilToInt(r.BossHpLeft * 100f), 1, 100)));
                else if (r.FinalWave && r.WaveLeft > 0) lines.Add(Loc.F("FINAL WAVE · {0} ROBOTS LEFT", r.WaveLeft));
                float cut = run.AssistCutFor(r.Level);
                if (cut > 0f) lines.Add(Loc.F("ASSIST ON: ENEMY HP -{0}%", Mathf.RoundToInt(cut * 100f)));
            }
            string note = string.Join("\n", lines);
            _note.text = note;
            _note.style.display = note.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            _reached.text = r.Victory
                ? Loc.F("All {0} waves", r.TotalWaves)
                : Loc.F("Wave {0}/{1}", Mathf.Max(1, r.Wave), r.TotalWaves);   // 51 (K10): bölüm gösterilmez
            _kills.text = r.Kills.ToString();
            _hit.text = Mathf.RoundToInt(r.BestHit).ToString();
            _time.text = Clock(r.Seconds);

            // 3 yıldızın koşulu (kazanıp 3 alamayınca)
            string hint = "";
            if (r.Victory && r.Stars < 3 && r.Level != null)
                hint = Loc.F("3 stars: finish with {0}%+ core health", Mathf.RoundToInt(r.Level.star3HpFraction * 100f));
            // 50 (K1, K4): Komuta'nın satırı: yenilgide öğüt (koşuda Çekirdek'e en çok hasar verene göre), zaferde (yıldız ipucu yoksa) övgü
            bool command = !r.Victory || hint.Length == 0;
            if (!r.Victory) hint = Loc.F("COMMAND · {0}", ftue != null ? ftue.DefeatAdvice() : Loc.T("Stop them before the barrier. Get stronger in the Market."));
            else if (hint.Length == 0) hint = Loc.T("COMMAND · Well done. The base stands.");
            // 75 (4.1): kampanya zaferinde sıradaki ödül (Level 1'de yükseltme kartı var: orada yok); övgü satırının yerine geçer
            if (_nextGoal != null && r.Victory && r.Tier <= 0 && r.Level != null && r.Number >= 2 && RemoteConfig.ShowNextGoal(true))
            {
                var goal = NextGoal.For(run.Campaign, run.Progress, ftue);
                _nextGoal.Set(goal, true);
                if (goal.Valid && command) hint = "";
            }
            _hint.text = hint;
            _hint.style.display = hint.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _hint.EnableInClassList("summary__hint--command", command);

            _lastCrystals = r.Crystals;
            int mult = run.Economy != null ? Mathf.Max(1, run.Economy.lootAdMultiplier) : 2;
            _doubleBonus = run.Economy != null ? Mathf.Max(0, r.Crystals.RunTotal * (mult - 1)) : 0;
            _marketLesson = ftue != null && upgrades != null && ftue.MarketLessonPending(r);
            // 75 (#6): Level 1'in ilk zaferi: tek yükseltme kartı (görüldü işaretlenir: bir kez)
            _cardNode = ftue != null ? ftue.UpgradeCardNode(r) : null;
            _cardBought = false;
            _firstChest = _cardNode != null;   // 75 (4.9): Level 1'in ilk zaferinin kartı artık İLK SANDIK
            if (_cardNode != null && ftue != null) { ftue.UpgradeCardShown(); ftue.Mark(FtueSystem.LessonUpgradeCard); }
            if (_cardNode == null && ftue != null && !r.Victory)   // 75 (3.4): yenilgide alınabilen tek yükseltme
            {
                _cardNode = ftue.DefeatCardNode(r);
                _defeatCard = _cardNode != null;
                if (_defeatCard) Analytics.Event("defeat_card", "level", r.Number, "node", _cardNode.name);
            }
            RefreshCard();
            FillCrystals(r.Crystals);
            RefreshButtons(r);
        }

        /// <summary>NEXT LEVEL (varsa) ana düğme; 30 (K6): ilk Market dersinde ana düğme MARKET.</summary>
        private void RefreshButtons(RunResult r)
        {
            RefreshDouble(r);
            RefreshAssist(r);
            if (r.Endless || r.Challenge)   // 49: sonsuzda yalnız TEKRAR / ana ekran; 59: Meydan Okuma da
            {
                _next.style.display = DisplayStyle.None;
                _retry.EnableInClassList("button--primary", true);
                PlaceMarket(false, false);
                return;
            }
            if (_marketLesson)
            {
                _next.text = Loc.T("MARKET");
                _next.style.display = DisplayStyle.Flex;
                _retry.EnableInClassList("button--primary", false);
                PlaceMarket(false, false);
                return;
            }
            bool next = r.Victory && run.HasNextLevel;
            _next.text = Loc.T("NEXT LEVEL");
            if (next && _cardNode != null && run.Campaign != null)   // 75 (#6): kartlı özette "PLAY LEVEL 2"
                _next.text = Loc.F("PLAY LEVEL {0}", run.Campaign.Number(run.NextTarget()));
            _next.style.display = next ? DisplayStyle.Flex : DisplayStyle.None;
            _retry.EnableInClassList("button--primary", !next && !_assistOn);   // 64-C: destek sunulunca öne çıkan o
            // 75 (#6): Market ilk kez Level 3'ün özetinde (Level 1–2 zaferinde yok; yenilgide ve Market'i görmüşte var)
            bool marketHidden = ftue != null && ftue.MarketHiddenInSummary(r);
            PlaceMarket(upgrades != null && Meta != null && !marketHidden, !next);
        }

        private Economy.MetaSystem Meta
        {
            get
            {
                if (!_metaSearched) { _meta = FindFirstObjectByType<Economy.MetaSystem>(); _metaSearched = true; }
                return _meta;
            }
        }

        /// <summary>
        /// 69 (K5): MARKET'i gösterir / gizler; sıradaki seviye yoksa (yenilgi, son seviye) TEKRAR ana satıra, MARKET'in soluna geçer,
        /// PLANETS altta tek başına. Nokta: şimdi alınabilen bir şey varsa.
        /// </summary>
        private void PlaceMarket(bool show, bool retryInMain)
        {
            if (_market == null || _mainRow == null || _retryRow == null) return;
            _market.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show) _market.text = Loc.T("MARKET");
            _next.EnableInClassList("summary__half--l", show);
            var wantRow = show && retryInMain ? _mainRow : _retryRow;
            if (_retry.parent != wantRow)
            {
                if (wantRow == _mainRow) _mainRow.Insert(_mainRow.IndexOf(_market), _retry);
                else _retryRow.Insert(0, _retry);
            }
            bool together = _retry.parent == _arenas.parent;
            _arenas.EnableInClassList("summary__half--r", together);
            _retry.EnableInClassList("summary__half--l", true);
            RefreshMarketDot();
        }

        private void RefreshMarketDot()
        {
            if (_marketDot == null) return;
            bool on = _market != null && _market.style.display == DisplayStyle.Flex && Meta != null && Meta.AnyAffordable();
            _marketDot.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>69 (K5): Market tam ekran; BACK "PLAY LEVEL n" (sıradaki varsa) ya da "RETRY LEVEL n" olur.</summary>
        private void OnMarket()
        {
            if (upgrades == null || run == null || _marketLesson) return;
            var r = run.LastResult;
            upgrades.Open();
            if (!upgrades.IsShown) return;
            bool next = r.Victory && run.HasNextLevel;
            string text;
            if (next)
            {
                var c = run.Campaign;
                var n = run.NextTarget();
                text = c == null ? Loc.T("NEXT LEVEL") : Loc.F("PLAY LEVEL {0}", c.Number(n));
                upgrades.SetPlayNext(text, () => run.PlayNext());
            }
            else
            {
                text = r.Level == null ? Loc.T("RETRY") : Loc.F("RETRY LEVEL {0}", r.Number);
                upgrades.SetPlayNext(text, () => run.Retry());
            }
        }

        // ------------------------------------------------------------------ 46 (Adım 5): Ganimet ×2

        private bool _lastEndless;

        /// <summary>Ganimet ×2 sunulur mu: reklam var, bonus var, henüz izlenmedi, sonsuz değil, ilk Market dersi değil.</summary>
        private bool DoubleOffered => run != null && run.AdsAvailable && !_lastEndless && _doubleBonus > 0 && !_doubled && !_marketLesson
                                      && (_cardNode == null || _defeatCard);   // 75 (#6): kartlı ilk özette reklam teklifi yok; 75 (3.4): yenilgi kartında var

        /// <summary>Market dersi bitince (ya da izlenince) kutu yeniden kurulur: düğme başlığa girer / çıkar.</summary>
        private void RefreshDouble(RunResult r)
        {
            if (_double == null || r.Endless || r.Challenge) return;
            bool inBox = _double.parent != null;
            if (inBox != DoubleOffered) FillCrystals(_lastCrystals, _doubled ? _doubleBonus : 0);
        }

        private void OnAdsChanged()
        {
            if (IsShown && _doubleBtn != null && _double.parent != null && !_doubleBusy) _doubleBtn.Refresh();
            if (IsShown && _assistBtn != null && _assist.resolvedStyle.display == DisplayStyle.Flex && !_assistBusy) _assistBtn.Refresh();
        }

        // ------------------------------------------------------------------ 64-C (C4): destek

        /// <summary>Yenilgide, geçilmemiş seviyede 2–3 kayıptan sonra: "DESTEKLE TEKRAR" (ödüllü reklam).</summary>
        private void RefreshAssist(RunResult r)
        {
            if (_assist == null) return;
            bool on = !r.Victory && !r.Endless && !r.Challenge && run.AdsAvailable && run.AssistAdOffer;
            _assistOn = on;
            _assist.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on && !_assistBusy) _assistBtn.SetReady(Loc.F("RETRY WITH ASSIST  -{0}%", Mathf.RoundToInt(AssistRules.AdCut * 100f)));
        }

        private void OnAssist()
        {
            if (_assistBusy || _assistBtn == null || !_assistBtn.CanPress || !run.AssistAdOffer) return;
            _assistBusy = true;
            _assistBtn.Show(res =>
            {
                _assistBusy = false;
                if (res != AdResult.Rewarded) { _assistBtn.Refresh(); return; }
                run.UnlockAssist();
                run.Retry();
            });
        }

        private void OnDouble()
        {
            if (_doubled || _doubleBusy || _doubleBonus <= 0 || _doubleBtn == null || !_doubleBtn.CanPress) return;   // 54: hazır değilse düğme kısa bekler
            _doubleBusy = true;
            int bonus = _doubleBonus;
            _doubleBtn.Show(res =>
            {
                _doubleBusy = false;
                if (res != AdResult.Rewarded || _doubled) { _doubleBtn.Refresh(); return; }
                _doubled = true;
                run.Grant(bonus, 0, "ad: loot x" + (run.Economy != null ? run.Economy.lootAdMultiplier : 2));
                FillCrystals(_lastCrystals, bonus);   // düğme kalkar, "Reklam ×2" satırı ve yeni toplam
                Sfx.Emit(SfxId.CrystalTotal);
                Haptics.Play(HapticKind.Success);
            });
        }

        /// <summary>30 (K2, K6): Market kapandı: ana düğme MARKET yalnız bir kez (alım yapılmadıysa da NEXT LEVEL'e döner).</summary>
        private void OnMarketClosed()
        {
            if (!IsShown) return;
            _marketLesson = false;
            FillCrystals(_lastCrystals, _doubled ? _doubleBonus : 0);   // 53 (G): kutudaki MARKET geri gelir (69: ana satırda)
            RefreshButtons(run.LastResult);   // 69 (K5): nokta da yenilenir (alım yapıldıysa)
        }

        // 14: kristal kırılımı
        /// <param name="adBonus">46 (Adım 5): Ganimet ×2'nin eklediği (izlendiyse; satır + başlıktaki toplam).</param>
        private void FillCrystals(CrystalReward c, int adBonus = 0)
        {
            if (_crystals == null) return;
            _crystals.Clear();
            bool any = run.Economy != null;
            _crystals.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            if (!any) return;

            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.AddToClassList("summary__crystal-head");
            head.Add(Icon("crystal", "summary__crystal-icon"));
            var gain = new Label("+" + (c.Total + Mathf.Max(0, adBonus))) { pickingMode = PickingMode.Ignore };
            gain.AddToClassList("summary__crystal-gain");
            head.Add(gain);
            // 46 (Adım 5): Ganimet ×2 başlığın sağında
            if (_double != null)
            {
                _double.RemoveFromHierarchy();
                if (DoubleOffered)
                {
                    var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
                    spacer.style.flexGrow = 1f;
                    head.Add(spacer);
                    head.Add(_double);
                    if (!_doubleBusy) _doubleBtn.SetReady(Loc.F("×2 CRYSTALS  +{0}", _doubleBonus));
                }
            }
            _crystals.Add(head);

            CrystalRow(Loc.F("Waves reached ({0})", c.WavesReached), c.Waves, true);   // 28: gezegen çarpanıyla, "× 5" yazmıyor
            CrystalRow(Loc.T("Victory"), c.Victory, false);
            CrystalRow(Loc.T("First clear"), c.LevelFirst, false);   // 24
            CrystalRow(c.NewStarCount == 1 ? Loc.T("New star") : Loc.F("New stars ({0})", c.NewStarCount), c.NewStars, false);
            CrystalRow(Loc.F("Upgrades +{0}%", Mathf.RoundToInt((c.MetaMultiplier - 1f) * 100f)), c.MetaBonus, false);
            CrystalRow(Loc.T("Ad ×2"), Mathf.Max(0, adBonus), false);   // 46 (Adım 5)

            var foot = new VisualElement { pickingMode = PickingMode.Ignore };
            foot.AddToClassList("summary__crystal-foot");
            _crystalTotal = new Label(Loc.F("Crystals: {0}", run.Crystals)) { pickingMode = PickingMode.Ignore };
            _crystalTotal.AddToClassList("summary__crystal-total");
            foot.Add(_crystalTotal);
            // 69 (K5): kutudaki küçük MARKET (53 G) ana düğme satırına taşındı (SummaryScreen.PlaceMarket)
            _crystals.Add(foot);
        }

        private void CrystalRow(string key, int value, bool always)
        {
            if (value == 0 && !always) return;
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("summary__crystal-row");
            var k = new Label(key) { pickingMode = PickingMode.Ignore };
            k.AddToClassList("summary__crystal-key");
            var v = new Label((value >= 0 ? "+" : "") + value) { pickingMode = PickingMode.Ignore };
            v.AddToClassList("summary__crystal-value");
            row.Add(k);
            row.Add(v);
            _crystals.Add(row);
        }

        private void OnNext()
        {
            if (_marketLesson && upgrades != null)   // 30 (K6)
            {
                if (ftue != null) ftue.MarketOpened();
                upgrades.OpenForLesson();   // 53 (B): alınabilenin olduğu sekmede
                return;
            }
            run.PlayNext();
        }

        private void OnRetry() => run.Retry();

        private void OnArenas() => run.ToMenu();
    }
}
