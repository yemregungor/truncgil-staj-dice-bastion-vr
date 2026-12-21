using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Ana ekran (12, 3b: arena listesi; 21, Design Session #21: A · Engine Console). Menüdeyken görünür.
    /// Üstte sekmenin başlığı + kristal; altta çubuk (K3: Market · Planets).
    /// <para><b>Planets</b> (K2, yıldız haritası): arenalar = gezegenler, aşağıdan yukarı bir rota üstünde; ardından 18'deki sıradaki
    /// gezegenler (henüz arena yok) soluk, "Coming soon". Bir gezegene dokununca alttaki panel onu gösterir: kural (24: PlanetConfig.planetRule),
    /// yıldızlar, en iyi dalga / kazanma ve LAUNCH (75 / 2.1: Hazard kuralları ve basamak seçici silindi). Kilitli gezegende "Win … to unlock". Rota açık gezegenlere kadar kehribar.</para>
    /// <para><b>Market</b>: UpgradesScreen'in gövdesi bu ekranın içeriğine taşınır (kristalle kalıcı geliştirmeler).</para>
    /// <para>28 (Design Session #28, K7–K8): <b>Hangar</b> sekmesi (HangarScreen'in gövdesi; zar başına kalıcı yüz) ve üstte Flux
    /// çipi; ikisi de Flux ilk kez kazanılınca görünür. Çubuk: MARKET · PLANETS · HANGAR. Sandık düğmesinde Flux (24★).</para>
    /// <para>28 (K10): üst çubukta DAILY düğmesi (DailyScreen penceresi) ve alınacak ödül sayısı rozeti.</para>
    /// <para>32: Android geri tuşu (BackKey): Market / Hangar'dan Planets'e; Planets'te "QUIT GAME?" onayı (KEEP PLAYING / QUIT).</para>
    /// <para>49 (sonsuz mod): alt çubukta ENDLESS sekmesi (EndlessConfig açıkken hep görünür, K2): arena listesi (kampanyadaki
    /// gezegenler; ulaşılanlar oynanır, rekorlarıyla; ulaşılmamışlar kilitli). Dört sekme görünürken çubuğun yazıları küçülür.</para>
    /// <para>24 (Design Session #24, Karar 6): gezegenler kampanyadan (CampaignConfig), "Coming soon" listesi de. Panelde gezegenin
    /// yıldız toplamı, sandık (eşiğe ulaşınca OPEN CHEST), <b>seviye şeridi</b> (8 düğüm: global numara, yıldız, elit / boss etiketi, kilit;
    /// dokununca seçilir), seçili seviyenin özelliği ("LEVEL 3 · TANK WALL" + açıklama) ve büyük "LEVEL n" düğmesi (seçili seviye;
    /// yoksa sıradaki).</para>
    /// <para>52: harita yatay: ortada tek büyük gezegen, yanlarda komşuların ucu; sürükleyince (fare ya da dokunma) en yakın gezegen
    /// ortaya oturur ve seçilir; altta gezegen sayısı kadar nokta. Yerler gezegen sayısından (yuva sınırı yok).</para>
    /// </summary>
    public class ArenaListScreen : UiScreen
    {
        [SerializeField] private RunController run;
        [Tooltip("Market (kalıcı geliştirmeler; 14'te Upgrades).")]
        [SerializeField] private UpgradesScreen upgrades;
        [Tooltip("28: Hangar (kalıcı yüzler). Boşsa sekme gizli.")]
        [SerializeField] private HangarScreen hangarScreen;
        [SerializeField] private DiceSiege.Economy.HangarSystem hangar;
        [Tooltip("28 (K10): Daily penceresi. Boşsa düğme gizli.")]
        [SerializeField] private DailyScreen dailyScreen;
        [SerializeField] private DiceSiege.Economy.DailySystem daily;
        [Tooltip("30 (K7): Daily Level 2 geçilince görünür. Boş bırakılabilir (hep görünür).")]
        [SerializeField] private FtueSystem ftue;

        // 52 (geliştirici: "Gezegenler de birazcık küçük duruyorlar buraya yenileri de gelecek"; dikey denendi, sonra "Bunu yatay
        // yapsak nasıl olur ... diğer gezegenin çok az bir kısmı görünse"): yatay harita. Önceki sabit 6 yuva (96–205 px) yerine
        // yerler gezegen sayısından; ortada tek büyük gezegen, kaydırınca en yakını ortaya oturur ve seçilir.
        /// <summary>Gezegen görselinin çapı (px).</summary>
        private const float PlanetSize = 420f;
        /// <summary>Komşu gezegenin haritanın kenarından görünen kısmı (px); aralık harita genişliğinden.</summary>
        private const float PeekPx = 80f;
        /// <summary>Gezegenlerin dikey dalgası (± px; rota hissi).</summary>
        private const float WaveY = 24f;
        /// <summary>Altta noktalar için ayrılan yükseklik (px).</summary>
        private const float DotsArea = 70f;
        /// <summary>Sürükleme sayılan en küçük kayma (px) ve kısa sürüklemeyi bir sonraki gezegene geçiren fiske hızı (px/sn).</summary>
        private const float DragSlop = 12f, FlickSpeed = 900f;
#if UNITY_EDITOR
        /// <summary>52 test: haritanın sonuna geçici "Coming soon" gezegenleri (kampanya varlığına dokunmadan).</summary>
        public static int DebugExtraPlanets;
#endif

        /// <summary>Sıra çubuktaki yerle aynı (geçiş yönü bundan). 49: Endless, Planets ile Hangar arasında.</summary>
        private enum Tab { Market, Planets, Endless, Hangar }

        private class Node
        {
            public VisualElement Root, Ring;
            public int Index;          // gezegenin kampanyadaki sırası; "Coming soon" ise -1
            public string Name, Id;
            public bool Unlocked, Soon;
        }

        private Label _title, _crystals, _flux;
        private VisualElement _fluxChip;
        private Button _navHangar, _daily, _settings;
        // 49: sonsuz sekmesi ve gövdesi (arena listesi)
        private Button _navEndless;
        private VisualElement _endless, _endlessList, _nav;
        private Label _dailyBadge;
        private VisualElement _content, _planets, _map, _sheet, _stars;
        private Label _kicker, _name, _rule, _best;
        private Button _launch, _navMarket, _navPlanets;
        private RouteLine _route;
        // 52: yatay harita: yana kayan içerik (gezegenler + rota), altta noktalar; kendi sürüklemesi ve ortaya oturma
        private VisualElement _track, _dots;
        private float _offset;                 // ortadaki noktanın içerikteki x'i (px); k. gezegen için k × aralık
        private float _target = float.NaN;     // ortaya oturma hedefi (Update'te yumuşak)
        private float _spacing = 650f, _centerY = 300f, _mapW, _mapH;
        private int _lastUnlocked;
        private int _dragId = -1;
        private bool _dragging, _suppressClick;
        private float _dragX0, _dragOffset0, _lastX, _lastT, _velocity;
        private readonly List<Node> _nodes = new List<Node>(8);
        // 24: seviye şeridi
        private VisualElement _strip;
        private Label _feature, _featureText, _starText;
        // 75 (4.7, B): sade panel: sandık ipucu yıldız sayacının altında (sandık simgesi + yıldız), seviye açıklaması "i" ile
        private VisualElement _chestHint, _featureRow, _kickerRow;
        private Label _chestHintText, _infoBtn;
        private bool _showLevelInfo;
        private NextGoalView _sheetGoal;   // 75 (4.1): sıradaki ödül (kampanyanın gezegeninde)
        private Label _tomorrow;           // 75 (4.1): Günlük takviminde yarının ödülü (bugünkü alındıysa)
        private Button _claim;
        private VisualElement _quit, _quitCard;   // 32: Android geri tuşu, Planets'te "QUIT GAME?"
        private readonly Dictionary<int, int> _levelSel = new Dictionary<int, int>();   // anahtar: gezegen
        private int _selected = -1;
        // 48: menüye her girişte seçili gezegen kendiliğinden kurulur (kaldığı yer); oyuncu dokununca o seçim korunur
        private bool _autoSelect = true;
        private Tab _tab = Tab.Planets;

        protected override string ViewName => "arenas";

        // 30 (FTUE): hayalet el ve NEW rozetinin hedefleri
        public Button DailyButton => _daily;
        public Button NavHangar => _navHangar;
        public Button NavMarket => _navMarket;
        public Button NavPlanets => _navPlanets;
        /// <summary>50: kristal ve Akı çipleri (dokununca açıklama), sandık satırı ("Next chest at 6 stars").</summary>
        public VisualElement CrystalChip => View != null ? View.Q("arenas-crystals") : null;
        public VisualElement FluxChip => _fluxChip;
        public Label ChestLabel => _chestHint != null && _chestHint.resolvedStyle.display == DisplayStyle.Flex ? _chestHintText : _best;   // 75 (4.7)
        /// <summary>Açık sekme: "Market", "Planets", "Hangar".</summary>
        public string CurrentTab => _tab.ToString();

        // ------------------------------------------------------------------ kurulum

        protected override void Bind(VisualElement v)
        {
            _title = v.Q<Label>("home-title");
            _title.RegisterCallback<GeometryChangedEvent>(_ => FitTitle());   // 33
            _crystals = v.Q<Label>("arenas-crystal-text");
            _flux = v.Q<Label>("arenas-flux-text");
            _fluxChip = v.Q("arenas-flux");
            _navHangar = v.Q<Button>("nav-hangar");
            _daily = v.Q<Button>("home-daily");
            _settings = v.Q<Button>("home-settings");   // 33
            if (_daily != null) _daily.RegisterCallback<GeometryChangedEvent>(_ => FitTitle());
            // 71 (1.2): kristal 4 haneye çıkınca çipler genişler ama Daily'nin kendi yerleşimi değişmez (olay gelmez) →
            // başlık takvim düğmesine dayanıyordu ("MARKET" + 2000). Çip grubunun boyutu değişince de yeniden sığdır.
            var chips = v.Q(null, "home__chips");
            if (chips != null) chips.RegisterCallback<GeometryChangedEvent>(_ => FitTitle());
            _dailyBadge = v.Q<Label>("home-daily-badge");
            _content = v.Q("home-content");
            _planets = v.Q("planets");
            _map = v.Q("planets-map");
            _sheet = v.Q("planets-sheet");
            _kicker = v.Q<Label>("sheet-kicker");
            _name = v.Q<Label>("sheet-name");
            _stars = v.Q("sheet-stars");
            _rule = v.Q<Label>("sheet-rule");
            _best = v.Q<Label>("sheet-best");
            _launch = v.Q<Button>("sheet-launch");
            _navMarket = v.Q<Button>("nav-market");
            _navPlanets = v.Q<Button>("nav-planets");
            _navEndless = v.Q<Button>("nav-endless");   // 49
            _nav = v.Q("home-nav");
            BuildEndlessBody();

            // 24: yıldız toplamı (başlıkta), sandık düğmesi (bilgi satırında), seviye şeridi ve özellik (bilgi satırının altında)
            _starText = new Label { pickingMode = PickingMode.Ignore };
            _starText.AddToClassList("sheet__star-text");
            _claim = new Button(OnClaim) { text = Loc.T("OPEN CHEST") };
            _claim.AddToClassList("button");
            _claim.AddToClassList("button--primary");
            _claim.AddToClassList("sheet__claim");
            _claim.AddToClassList(UiRoot.CustomSoundClass);   // 31: ChestOpen
            // 31 (panel çakışması): bilgi satırında yalnız gezegen kuralı kalır (ikinci sıraya taşmaz): sandık bilgisi üst satırın
            // sağına (PLANET n'nin karşısı), sandık düğmesi başlık satırına (yıldız sayacının yerine)
            var kickerRow = new VisualElement { pickingMode = PickingMode.Ignore };
            kickerRow.AddToClassList("sheet__kicker-row");
            _sheet.Insert(_sheet.IndexOf(_kicker), kickerRow);
            kickerRow.Add(_kicker);
            kickerRow.Add(_best);
            // 75 (4.7, B): "GEZEGEN n" yazısı kalktı (haritanın noktaları gösteriyor); üst satır yalnız kilit / çok yakında mesajında
            _kickerRow = kickerRow;
            _kicker.style.display = DisplayStyle.None;
            _kickerRow.AddToClassList("sheet__kicker-row--msg");
            var head = _stars.parent;
            var headRight = new VisualElement { pickingMode = PickingMode.Ignore };
            headRight.AddToClassList("sheet__head-right");
            head.Insert(head.IndexOf(_stars), headRight);
            headRight.Add(_stars);
            headRight.Add(_claim);
            // 75 (4.7, B): sandık ipucu: [sandık] 8 [yıldız] ("Sonraki sandık 8 yıldızda" satırının yerine)
            _chestHint = new VisualElement { pickingMode = PickingMode.Ignore };
            _chestHint.AddToClassList("sheet__chest-hint");
            _chestHint.Add(Icon("chest", "sheet__chest-icon"));
            _chestHintText = new Label { pickingMode = PickingMode.Ignore };
            _chestHintText.AddToClassList("sheet__chest-text");
            _chestHint.Add(_chestHintText);
            _chestHint.Add(Icon("star", "star", "star--on", "sheet__chest-star"));
            _chestHint.style.display = DisplayStyle.None;
            headRight.Add(_chestHint);
            _strip = new VisualElement();
            _strip.AddToClassList("lvl-strip");
            _feature = new Label();
            _feature.AddToClassList("sheet__feature");
            _featureText = new Label();
            _featureText.AddToClassList("sheet__feature-text");
            int at = _sheet.IndexOf(_launch.parent);   // 75 (2.1): Hazard satırı silindi; şerit düğmelerin üstünde
            _sheet.Insert(at, _featureText);
            // 75 (4.7, B): seviye adı + "i": dokununca seviyenin açıklaması açılır / kapanır (varsayılan kapalı; gezegen kuralı zaten üstte)
            _featureRow = new VisualElement();
            _featureRow.AddToClassList("sheet__feature-row");
            _featureRow.Add(_feature);
            _infoBtn = new Label("i") { pickingMode = PickingMode.Ignore };
            _infoBtn.AddToClassList("sheet__info-btn");
            _infoBtn.AddToClassList("no-loc");
            _featureRow.Add(_infoBtn);
            _featureRow.RegisterCallback<ClickEvent>(_ =>
            {
                if (string.IsNullOrEmpty(_featureText.text)) return;
                _showLevelInfo = !_showLevelInfo;
                Sfx.Emit(SfxId.Select, 1.05f);
                // paneli yeniden doldur: kapanınca sıradaki ödül satırı geri gelir (açıkken düğmeye binerse gizlenir)
                if (_selected >= 0 && _selected < _nodes.Count) FillSheet(_nodes[_selected], _selected);
                else ApplyLevelInfo();
            });
            _sheet.Insert(at, _featureRow);
            _sheet.Insert(at, _strip);
            // 75 (4.1): Hazard'dan boşalan yer: sıradaki ödül + yarının ödülü (düğmelerin üstünde)
            _sheetGoal = new NextGoalView("sheet-next-goal", true);
            _sheetGoal.Root.AddToClassList("next-goal--sheet");
            _sheet.Insert(_sheet.IndexOf(_launch.parent), _sheetGoal.Root);
            // düğmeler panelin altına sabit (absolute): uzun seviye açıklamasında blok düğmeye binerse gizlenir
            _sheetGoal.Root.RegisterCallback<GeometryChangedEvent>(_ => GuardSheetGoal());
            // yarının ödülü: üst çubukta Günlük düğmesinin hemen altında (panelde yer yok: düğmeler panelin altına sabit)
            _tomorrow = new Label { name = "home-daily-tomorrow", pickingMode = PickingMode.Ignore };
            _tomorrow.AddToClassList("next-goal__tomorrow");
            _tomorrow.style.display = DisplayStyle.None;
            if (_daily != null) _daily.Add(_tomorrow);

            // 52: yatay harita: haritanın kendisi sürüklenir (fare ve dokunma), içerik yana kayar; altta noktalar
            _map.pickingMode = PickingMode.Position;
            _track = new VisualElement { pickingMode = PickingMode.Ignore };
            _track.AddToClassList("planets__track");
            _map.Add(_track);
            _route = new RouteLine();
            _track.Add(_route);
            _dots = new VisualElement { pickingMode = PickingMode.Ignore };
            _dots.AddToClassList("planets__dots");
            _map.Add(_dots);
            _map.RegisterCallback<GeometryChangedEvent>(_ => OnMapResized());
            _map.RegisterCallback<PointerDownEvent>(OnMapPointerDown, TrickleDown.TrickleDown);
            _map.RegisterCallback<PointerMoveEvent>(OnMapPointerMove, TrickleDown.TrickleDown);
            _map.RegisterCallback<PointerUpEvent>(OnMapPointerUp, TrickleDown.TrickleDown);
            _map.RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag());
            _map.RegisterCallback<WheelEvent>(OnMapWheel);

            _launch.clicked += OnLaunch;
            _navMarket.clicked += OnNavMarket;
            _navPlanets.clicked += OnNavPlanets;
            if (_navHangar != null) _navHangar.clicked += OnNavHangar;
            if (_navEndless != null) _navEndless.clicked += OnNavEndless;   // 49
            if (_daily != null) _daily.clicked += OnDaily;
            if (_settings != null) _settings.clicked += OnSettings;
            BuildQuit(v);
        }

        // ------------------------------------------------------------------ 32: geri tuşu ve çıkış onayı

        /// <summary>32: çıkış onayı penceresi (ekranın en üstünde; koddan).</summary>
        private void BuildQuit(VisualElement v)
        {
            _quit = new VisualElement { name = "home-quit" };
            _quit.AddToClassList("quit");
            _quitCard = new VisualElement();
            _quitCard.AddToClassList("menu__panel");
            _quitCard.AddToClassList("quit__panel");
            var title = new Label("QUIT GAME?") { pickingMode = PickingMode.Ignore };
            title.AddToClassList("quit__title");
            var note = new Label("Your progress is saved.") { pickingMode = PickingMode.Ignore };
            note.AddToClassList("quit__note");
            var stay = new Button(HideQuit) { name = "home-quit-stay", text = "KEEP PLAYING" };
            stay.AddToClassList("button");
            stay.AddToClassList("button--primary");
            stay.AddToClassList("quit__button");
            var quit = new Button(OnQuit) { name = "home-quit-yes", text = "QUIT" };
            quit.AddToClassList("button");
            quit.AddToClassList("menu__button");
            quit.AddToClassList("quit__button");
            _quitCard.Add(title);
            _quitCard.Add(note);
            _quitCard.Add(stay);
            _quitCard.Add(quit);
            _quit.Add(_quitCard);
            _quit.style.display = DisplayStyle.None;
            v.Add(_quit);
            Loc.Track(_quit);   // 33: sabit metinler (İngilizce kaynak) dile göre
        }

        public bool QuitShown => _quit != null && _quit.style.display.value == DisplayStyle.Flex && !UiMotion.IsLeaving(_quit);

        private void ShowQuit()
        {
            if (_quit == null) return;
            _quit.BringToFront();
            UiMotion.Show(_quit, 1f, 0f, 0f, UiMotion.WindowMs);
            UiMotion.Enter(_quitCard, 0.92f, 0f, 24f, UiMotion.WindowMs, 1f);
        }

        private void HideQuit()
        {
            if (_quit == null) return;
            UiMotion.Hide(_quit, 1f, 0f, 0f, UiMotion.ExitMs);
        }

        private void OnQuit()
        {
            if (run != null) run.SaveNow();
            Debug.Log("[UI] quit" + (Application.isEditor ? " (editor: ignored)" : ""));
            Application.Quit();
        }

        /// <summary>32: ana ekranda geri tuşu: çıkış onayı açıksa kapanır; Market / Hangar'dan Planets'e; Planets'te çıkış onayı.</summary>
        private bool OnBack()
        {
            if (run == null || run.State != RunState.Menu || !IsShown) return false;
            if (QuitShown) { HideQuit(); return true; }
            if (_tab != Tab.Planets) { SetTab(Tab.Planets); return true; }
            ShowQuit();
            return true;
        }

        protected override void Unbind()
        {
            if (_launch != null) _launch.clicked -= OnLaunch;
            if (_navMarket != null) _navMarket.clicked -= OnNavMarket;
            if (_navPlanets != null) _navPlanets.clicked -= OnNavPlanets;
            if (_navHangar != null) _navHangar.clicked -= OnNavHangar;
            if (_navEndless != null) _navEndless.clicked -= OnNavEndless;   // 49
            if (_daily != null) _daily.clicked -= OnDaily;
            if (_settings != null) _settings.clicked -= OnSettings;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (run == null) return;
            run.StateChanged += OnStateChanged;
            run.CrystalsChanged += OnCrystalsChanged;
            run.FluxChanged += OnFluxChanged;
            if (daily != null) daily.Changed += OnDailyChanged;
            if (dailyScreen != null) dailyScreen.Go += OnDailyGo;
            BackKey.Register(BackKey.HomePriority, OnBack);   // 32
            OnStateChanged(run.State);
        }

        protected override void OnDisable()
        {
            if (run != null)
            {
                run.StateChanged -= OnStateChanged;
                run.CrystalsChanged -= OnCrystalsChanged;
                run.FluxChanged -= OnFluxChanged;
            }
            if (daily != null) daily.Changed -= OnDailyChanged;
            if (dailyScreen != null) dailyScreen.Go -= OnDailyGo;
            BackKey.Unregister(OnBack);
            base.OnDisable();
        }

        // 14: meta alımından sonra kristal değişir
        private void OnCrystalsChanged()
        {
            if (IsShown && _crystals != null && run != null) _crystals.text = run.Crystals.ToString();
        }

        // 28: Flux çipi ve Hangar sekmesi. 56 (geliştirici: "fluxu da ilk seviyelerden itibaren menüde göstermeye başlayalım"):
        // çip baştan görünür (0 da olsa; Market'teki reklamla Flux, Günlük ve Devam Et L1–L8'de de var), Hangar sekmesi
        // eskisi gibi Hangar açılınca (HangarVisible).
        private void OnFluxChanged()
        {
            if (View == null || run == null) return;
            bool on = HangarVisible;
            if (_flux != null) _flux.text = run.Flux.ToString();
            if (_fluxChip != null) _fluxChip.style.display = DisplayStyle.Flex;
            if (_navHangar != null) _navHangar.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateNavCount();   // 49
        }

        // ------------------------------------------------------------------ 49: sonsuz mod

        private bool EndlessVisible => run != null && run.EndlessAvailable && _navEndless != null;

        /// <summary>49: ENDLESS sekmesi (sonsuz açıkken) ve dört sekmede küçük yazı.</summary>
        private void UpdateNavCount()
        {
            if (_navEndless != null) _navEndless.style.display = EndlessVisible ? DisplayStyle.Flex : DisplayStyle.None;
            if (_nav == null) return;
            int n = 2 + (EndlessVisible ? 1 : 0) + (HangarVisible ? 1 : 0);
            _nav.EnableInClassList("nav--four", n >= 4);
        }

        /// <summary>49: sonsuz sekmesinin gövdesi (açıklama + arena listesi); içerik alanında, sekme seçilince görünür.</summary>
        private void BuildEndlessBody()
        {
            if (_content == null) return;
            _endless = new VisualElement { name = "endless" };
            _endless.AddToClassList("endless");
            var intro = new Label("The waves never end. No rewards, only records: how far can you go?") { pickingMode = PickingMode.Ignore };
            intro.AddToClassList("endless__intro");
            _endless.Add(intro);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("endless__list");
            scroll.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _endlessList = scroll.contentContainer;
            _endless.Add(scroll);
            _endless.style.display = DisplayStyle.None;
            _content.Add(_endless);
            Loc.Track(_endless);   // 33: sabit açıklama dile göre
        }

        /// <summary>49: arena kartları (kampanyadaki gezegenler): ulaşılanlar OYNA + rekorlar, ulaşılmamışlar kilitli.</summary>
        private void FillEndless()
        {
            var c = run != null ? run.Campaign : null;
            if (_endlessList == null || c == null) return;
            _endlessList.Clear();
            for (int i = 0; i < c.PlanetCount; i++)
            {
                var pl = c.Planet(i);
                if (pl == null || pl.LevelCount == 0) continue;
                bool open = run.IsEndlessUnlocked(i);
                var card = new VisualElement { name = "endless-card-" + pl.id };
                card.AddToClassList("panel");
                card.AddToClassList("endless-card");
                card.EnableInClassList("endless-card--locked", !open);
                var pic = new VisualElement { pickingMode = PickingMode.Ignore };
                pic.AddToClassList("endless-card__planet");
                pic.AddToClassList("planet--" + pl.id);
                card.Add(pic);
                var info = new VisualElement { pickingMode = PickingMode.Ignore };
                info.AddToClassList("endless-card__info");
                var name = new Label(Loc.TU(pl.displayName)) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("endless-card__name");
                info.Add(name);
                var rule = new Label(string.IsNullOrEmpty(pl.planetRule) ? Loc.T("No planet rule") : Loc.T(pl.planetRule)) { pickingMode = PickingMode.Ignore };   // 65: "No planet rule" öbür kurallar gibi küçük harf
                rule.AddToClassList("endless-card__rule");
                info.Add(rule);
                var rec = open ? run.EndlessRecordFor(i) : null;
                if (!open)
                {
                    var lockRow = new VisualElement { pickingMode = PickingMode.Ignore };
                    lockRow.AddToClassList("endless-card__lock-row");
                    lockRow.Add(Icon("lock", "endless-card__lock"));
                    var need = new Label(Loc.F("Reach {0} in the campaign", Loc.T(pl.displayName))) { pickingMode = PickingMode.Ignore };
                    need.AddToClassList("endless-card__sub");
                    lockRow.Add(need);
                    info.Add(lockRow);
                }
                else if (rec != null && rec.bestWave > 0)
                {
                    var best = new Label(Loc.F("BEST: WAVE {0}", rec.bestWave) + "  ·  " + Loc.F("{0} KILLS", rec.bestKills)) { pickingMode = PickingMode.Ignore };
                    best.AddToClassList("endless-card__best");
                    info.Add(best);
                    var sub = new Label(Loc.F("Best hit {0}  ·  Longest {1}", Mathf.RoundToInt(rec.bestHit), Clock(rec.bestSeconds))) { pickingMode = PickingMode.Ignore };
                    sub.AddToClassList("endless-card__sub");
                    info.Add(sub);
                }
                else
                {
                    var none = new Label(Loc.T("No record yet")) { pickingMode = PickingMode.Ignore };
                    none.AddToClassList("endless-card__sub");
                    info.Add(none);
                }
                card.Add(info);
                if (open)
                {
                    int index = i;
                    var play = new Button(() => OnPlayEndless(index)) { name = "endless-play-" + pl.id, text = Loc.T("PLAY") };
                    play.AddToClassList("button");
                    play.AddToClassList("button--primary");
                    play.AddToClassList("endless-card__play");
                    card.Add(play);
                }
                _endlessList.Add(card);
            }
        }

        private void OnNavEndless() => SetTab(Tab.Endless);

        private void OnPlayEndless(int planet)
        {
            if (run == null || !IsShown || run.State != RunState.Menu) return;
            run.PlayEndless(planet);
        }

        /// <summary>Test (49): sonsuz sekmesi ve arena kartları.</summary>
        public Button NavEndless => _navEndless;
        public VisualElement EndlessBody => _endless;

        private bool HangarVisible => hangarScreen != null && hangar != null && hangar.Visible;

        // 28 (K10): DAILY düğmesi ve rozeti
        private void OnDailyChanged()
        {
            if (View == null || _daily == null) return;
            bool on = dailyScreen != null && daily != null && (ftue == null || ftue.DailyUnlocked);   // 30 (K7)
            _daily.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            int n = on ? daily.Claimable : 0;
            _dailyBadge.text = n.ToString();
            _dailyBadge.style.display = n > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshTomorrow(on);
        }

        /// <summary>75 (4.1): "SIRADAKİ" bloğu düğmelerin üstüne taşarsa gizlenir (bilgi kaybı, üst üste binmekten iyidir).</summary>
        private void GuardSheetGoal()
        {
            if (_sheetGoal == null || !_sheetGoal.Shown || _launch == null || _launch.parent == null) return;
            if (_sheetGoal.Root.layout.yMax > _launch.parent.layout.y + 1f) _sheetGoal.Hide();
        }

        /// <summary>
        /// 75 (4.1): Günlük açık ve bugünün takvim ödülü alındıysa yarının ödülü ("GÜNLÜK · Yarın: +100 kristal"); geri dönmek için
        /// görünür bir neden. Bugünkü alınmadıysa rozet zaten çağırıyor: satır yok.
        /// </summary>
        private void RefreshTomorrow(bool dailyOn)
        {
            if (_tomorrow == null) return;
            DailyReward r = null;
            if (dailyOn && !daily.CanClaimCalendar && daily.Config != null && daily.Config.calendar != null && daily.Config.calendar.Length > 0
                && RemoteConfig.ShowNextGoal(true))
                r = daily.CalendarReward(daily.CalendarClaimedInCycle % daily.Config.calendar.Length);
            string what = r == null ? "" : r.crystals > 0 && r.flux > 0 ? Loc.F("+{0} crystals, +{1} Flux", r.crystals, r.flux)
                : r.crystals > 0 ? Loc.F("+{0} crystals", r.crystals) : r.flux > 0 ? Loc.F("+{0} Flux", r.flux) : "";
            _tomorrow.text = what.Length > 0 ? Loc.F("Tomorrow: {0}", what) : "";
            _tomorrow.style.display = what.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnDaily()
        {
            if (dailyScreen != null && IsShown) dailyScreen.Open();
        }

        /// <summary>33: Ayarlar (ana ekrandan: SHOW TIPS AGAIN görünür).</summary>
        private void OnSettings()
        {
            if (IsShown && SettingsScreen.Main != null) SettingsScreen.Main.Show(false);
        }

        /// <summary>Test: Ayarlar dişlisi.</summary>
        public Button SettingsButton => _settings;

        // 71 (1.2): en az 34 → 26: Rusça "БЕСКОНЕЧНЫЙ" 4 haneli kristalle 34 px'te takvime 12 px, 5 haneliyle 28 px'te 3 px biniyordu.
        private const float TitleSize = 64f, TitleMinSize = 26f;

        /// <summary>33: başlık dişliyle sağdaki çipler (Daily düğmesi) arasına sığsın: Türkçe "GEZEGENLER" 64 px'te Daily'nin
        /// altına giriyordu (İngilizce "MARKET" de dişliyle 10 px). Gerekirse yazı küçülür (en az 34 px; Flux çipi görününce
        /// Türkçede ~37 px).</summary>
        private void FitTitle()
        {
            if (_title == null || _title.panel == null || string.IsNullOrEmpty(_title.text)) return;
            var top = _title.parent != null ? _title.parent.parent : null;
            var chips = top != null ? top.Q(null, "home__chips") : null;
            if (chips == null) return;
            bool daily = _daily != null && _daily.resolvedStyle.display == DisplayStyle.Flex;
            float limit = (daily ? _daily.worldBound.xMin : chips.worldBound.xMin) - 6f;   // Daily'nin dokunma alanının (126 px) da dışında
            // 75 (6.2): bu metin ve bu sınır için karar zaten verildi. Yeniden ölçmek yazı boyunu 44 ↔ 45 arasında her düzen
            // geçişinde değiştiriyordu (yazı küçülünce etiketin genişliği değişiyor, ölçüm doğrusal değil): menüde karede ~22 düzen
            // geçişi ve 2 "Layout update is struggling" uyarısı.
            if (_title.text == _fitText && Mathf.Abs(limit - _fitLimit) < 1f) return;
            float avail = limit - _title.worldBound.xMin;
            float cur = _title.resolvedStyle.fontSize;
            if (avail <= 0f || cur <= 0f) return;
            _fitText = _title.text;
            _fitLimit = limit;
            float w = _title.MeasureTextSize(_title.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            float at64 = w * TitleSize / cur;
            float size = at64 > avail ? Mathf.Max(TitleMinSize, Mathf.Floor(TitleSize * avail / at64)) : TitleSize;
            if (Mathf.Abs(size - cur) < 0.5f) return;
            if (size >= TitleSize) _title.style.fontSize = StyleKeyword.Null;
            else _title.style.fontSize = size;
        }

        private string _fitText;   // 75 (6.2): FitTitle'ın son kararı (metin + sınır)
        private float _fitLimit = -1f;

        /// <summary>Daily'deki bitmemiş görevin GO'su: Market alımı görevi Market'e, diğerleri Planets'e.</summary>
        private void OnDailyGo(bool market) => SetTab(market ? Tab.Market : Tab.Planets);

        private void OnStateChanged(RunState s)
        {
            if (View == null) return;
            bool show = s == RunState.Menu;
            if (_quit != null) UiMotion.Snap(_quit, false);   // 32
            if (show)
            {
                _autoSelect = true;   // 48
                Build();
                SetTab(run.IsEndless ? Tab.Endless : Tab.Planets);   // 49: sonsuz koşusundan dönünce arena listesi
            }
            else
            {
                if (_tab == Tab.Market && upgrades != null) upgrades.ReturnBody();
                if (_tab == Tab.Hangar && hangarScreen != null) hangarScreen.ReturnBody();
            }
            SetShown(show);
        }

        /// <summary>Haritayı ilerlemeye göre yeniden kurar.</summary>
        public void Build()
        {
            var c = run != null ? run.Campaign : null;
            if (_map == null || c == null) return;
            if (_crystals != null) _crystals.text = run.Crystals.ToString();
            OnFluxChanged();
            if (daily != null) daily.Refresh();
            OnDailyChanged();

            foreach (var n in _nodes) n.Root.RemoveFromHierarchy();
            _nodes.Clear();
            int lastUnlocked = 0;
            for (int i = 0; i < c.PlanetCount; i++)
            {
                var pl = c.Planet(i);
                if (pl == null || pl.LevelCount == 0) continue;
                bool unlocked = Progression.IsPlanetUnlocked(c, run.Progress, i);
                if (unlocked) lastUnlocked = _nodes.Count;
                _nodes.Add(MakeNode(_nodes.Count, i, pl.id, Loc.T(pl.displayName), unlocked, false));
            }
            if (c.upcoming != null)
                foreach (var u in c.upcoming)
                    if (u != null) _nodes.Add(MakeNode(_nodes.Count, -1, u.id, Loc.T(u.displayName), false, true));
#if UNITY_EDITOR
            for (int k = 0; k < DebugExtraPlanets; k++) _nodes.Add(MakeNode(_nodes.Count, -1, "swarm", "Test " + (k + 1), false, true));
#endif
            LayoutNodes(lastUnlocked);

            // 48: menüye girişte (ve seçim yokken) oyuncunun kaldığı gezegen. İlerleme okunmadan kurulan harita (ekran
            // RunController'ın Awake'inden önce açılıyor; boş ilerlemede açık son gezegen Home Moon) seçimi kilitlemez
            bool auto = _autoSelect || _selected < 0 || _selected >= _nodes.Count;
            if (auto)
            {
                _selected = AutoSlot(c, lastUnlocked);
                if (run.IsLoaded) _autoSelect = false;
            }
            Select(_selected);
            // 52: seçili gezegen ortada (menüye girişte ve dil değişince animasyonsuz)
            _target = float.NaN;
            SetOffset(SlotX(_selected));
        }

        // ------------------------------------------------------------------ 52: yatay harita

        /// <summary>k. gezegeni ortaya getiren kayma (px).</summary>
        private float SlotX(int slot) => Mathf.Max(0, slot) * _spacing;

        private float MaxOffset => Mathf.Max(0, _nodes.Count - 1) * _spacing;

        /// <summary>Harita boyu değişti (ilk açılış, ekran): aralık ve yerler yeniden; seçili gezegen ortada.</summary>
        private void OnMapResized()
        {
            float w = _map.resolvedStyle.width, h = _map.resolvedStyle.height;
            if (float.IsNaN(w) || w <= 0f || float.IsNaN(h) || h <= 0f) return;
            if (Mathf.Abs(w - _mapW) < 0.5f && Mathf.Abs(h - _mapH) < 0.5f) return;
            _mapW = w;
            _mapH = h;
            LayoutNodes(_lastUnlocked);
            _target = float.NaN;
            SetOffset(SlotX(_selected));
        }

        /// <summary>
        /// Gezegenleri, rota çizgisini ve noktaları yerleştirir. Aralık: komşunun kenardan <see cref="PeekPx"/> görüneceği kadar;
        /// gezegenler haritanın dikey ortasında (altta noktalar), hafif dalgayla.
        /// </summary>
        private void LayoutNodes(int lastUnlocked)
        {
            _lastUnlocked = lastUnlocked;
            int count = _nodes.Count;
            float w = _mapW > 0f ? _mapW : 1040f, h = _mapH > 0f ? _mapH : 686f;
            _spacing = w * 0.5f - PeekPx + PlanetSize * 0.5f;
            float ringHalf = (PlanetSize + 90f) * 0.5f;
            float below = PlanetSize * 0.5f + 60f;   // gezegenin altı + adı
            _centerY = Mathf.Max(ringHalf + WaveY, (h - DotsArea - ringHalf - below) * 0.5f + ringHalf);
            _track.style.width = w + Mathf.Max(0, count - 1) * _spacing;
            _route.Points.Clear();
            _route.Radii.Clear();
            for (int k = 0; k < count; k++)
            {
                var p = new Vector2(w * 0.5f + k * _spacing, _centerY + (k % 2 == 0 ? WaveY : -WaveY));
                var root = _nodes[k].Root;
                root.style.left = p.x;
                root.style.top = p.y;
                _route.Points.Add(p);
                _route.Radii.Add(PlanetSize * RouteClip);   // 34: çizgi gezegenin dairesinde kesilir
            }
            _route.Lit = lastUnlocked;
            _route.MarkDirtyRepaint();

            // altta noktalar: geçilmiş (boss'u yenilmiş), şu an (açık son gezegen), kilitli; ortadaki büyük
            _dots.Clear();
            for (int k = 0; k < count; k++)
            {
                var n = _nodes[k];
                var d = new VisualElement { pickingMode = PickingMode.Ignore };
                d.AddToClassList("planet-dot");
                d.AddToClassList(!n.Unlocked ? "planet-dot--locked" : k < lastUnlocked ? "planet-dot--done" : "planet-dot--current");
                _dots.Add(d);
            }
            MarkDots();
        }

        private void MarkDots()
        {
            if (_dots == null) return;
            for (int k = 0; k < _dots.childCount; k++) _dots[k].EnableInClassList("planet-dot--on", k == _selected);
        }

        private void SetOffset(float o)
        {
            _offset = o;
            if (_track != null) _track.style.translate = new Translate(new Length(-o, LengthUnit.Pixel), new Length(0f, LengthUnit.Pixel));
        }

        /// <summary>Gezegeni ortaya kaydırır ve seçer (panel ona geçer).</summary>
        private void SnapTo(int slot, bool animate)
        {
            if (slot < 0 || slot >= _nodes.Count) return;
            if (slot != _selected)
            {
                Sfx.Emit(SfxId.Select);   // 31
                Select(slot, true);
            }
            if (animate) _target = SlotX(slot);
            else
            {
                _target = float.NaN;
                SetOffset(SlotX(slot));
            }
        }

        private void Update()
        {
            if (float.IsNaN(_target)) return;
            float o = Mathf.Lerp(_offset, _target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            if (Mathf.Abs(o - _target) < 0.5f)
            {
                o = _target;
                _target = float.NaN;
            }
            SetOffset(o);
        }

        private void OnMapPointerDown(PointerDownEvent e)
        {
            if (!e.isPrimary || _nodes.Count == 0) return;
            DragBegin(e.pointerId, e.position.x);
        }

        private void OnMapPointerMove(PointerMoveEvent e)
        {
            if (e.pointerId != _dragId) return;
            if (DragMove(e.position.x) && !_map.HasPointerCapture(e.pointerId)) _map.CapturePointer(e.pointerId);
        }

        private void OnMapPointerUp(PointerUpEvent e)
        {
            if (e.pointerId != _dragId) return;
            if (_map.HasPointerCapture(e.pointerId)) _map.ReleasePointer(e.pointerId);
            EndDrag();
        }

        private void DragBegin(int id, float x)
        {
            _dragId = id;
            _dragging = false;
            _suppressClick = false;
            _dragX0 = _lastX = x;
            _dragOffset0 = _offset;
            _lastT = Time.unscaledTime;
            _velocity = 0f;
        }

        /// <summary>Sürükleme sürüyor; <see cref="DragSlop"/>'tan sonra true (dokunma değil). Uçlarda esner.</summary>
        private bool DragMove(float x)
        {
            if (_dragId < 0) return false;
            float dx = x - _dragX0;
            if (!_dragging)
            {
                if (Mathf.Abs(dx) < DragSlop) return false;
                _dragging = true;
                _suppressClick = true;
                _target = float.NaN;
            }
            float now = Time.unscaledTime, dt = now - _lastT;
            if (dt > 0.0001f)
            {
                _velocity = Mathf.Lerp(_velocity, -(x - _lastX) / dt, 0.5f);
                _lastT = now;
            }
            _lastX = x;
            float o = _dragOffset0 - dx, max = MaxOffset;
            if (o < 0f) o *= 0.35f;
            else if (o > max) o = max + (o - max) * 0.35f;
            SetOffset(o);
            return true;
        }

        /// <summary>Bırakınca en yakın gezegen ortaya; kısa ama hızlı fiskede bir sonraki / önceki.</summary>
        private void EndDrag()
        {
            if (_dragId < 0) return;
            _dragId = -1;
            if (!_dragging) return;
            _dragging = false;
            int idx = Mathf.RoundToInt(_offset / Mathf.Max(1f, _spacing));
            int from = Mathf.RoundToInt(_dragOffset0 / Mathf.Max(1f, _spacing));
            if (idx == from && Mathf.Abs(_velocity) > FlickSpeed) idx += _velocity > 0f ? 1 : -1;
            SnapTo(Mathf.Clamp(idx, 0, _nodes.Count - 1), true);
        }

        /// <summary>Editör / masaüstü: fare tekerleği bir sonraki / önceki gezegene.</summary>
        private void OnMapWheel(WheelEvent e)
        {
            if (_nodes.Count == 0 || Mathf.Abs(e.delta.y) < 0.01f) return;
            SnapTo(Mathf.Clamp(_selected + (e.delta.y > 0f ? 1 : -1), 0, _nodes.Count - 1), true);
            e.StopPropagation();
        }

        /// <summary>Test: haritanın boyu, aralık, kayma, animasyon ve düğümler.</summary>
        public float MapWidth => _mapW;
        public float MapHeight => _mapH;
        public float MapSpacing => _spacing;
        public float MapOffset => _offset;
        public bool MapAnimating => !float.IsNaN(_target);
        public int MapNodeCount => _nodes.Count;
        public int MapSelected => _selected;
        public VisualElement MapNode(int slot) => slot >= 0 && slot < _nodes.Count ? _nodes[slot].Root : null;
        public VisualElement MapDots => _dots;

        /// <summary>
        /// 48: menüye girişte seçilecek gezegen düğümü: oyuncunun sıradaki seviyesinin (<see cref="Progression.NextLevel"/>) gezegeni. Bulunamazsa açık son gezegen.
        /// </summary>
        private int AutoSlot(CampaignConfig c, int fallback)
        {
            if (run == null || !run.IsLoaded) return fallback;
            int planet = -1;
            var next = Progression.NextLevel(c, run.Progress);
            if (next.IsValid) planet = next.planet;
            for (int k = 0; k < _nodes.Count; k++)
                if (_nodes[k].Index == planet && _nodes[k].Unlocked) return k;
            return fallback;
        }

        private Node MakeNode(int slot, int index, string id, string displayName, bool unlocked, bool soon)
        {
            var n = new Node { Index = index, Id = id, Name = displayName, Unlocked = unlocked, Soon = soon, Root = new VisualElement() };
            n.Root.AddToClassList("planet-node");
            n.Root.EnableInClassList("planet-node--locked", !unlocked && !soon);
            n.Root.EnableInClassList("planet-node--soon", soon);
            float ring = PlanetSize + 90f;
            n.Root.style.width = ring + 20f;   // 52: halka ve ad sığsın
            n.Root.style.translate = new Translate(Length.Percent(-50f), new Length(-PlanetSize * 0.5f, LengthUnit.Pixel));   // 52: yer LayoutNodes'ta

            n.Ring = new VisualElement { pickingMode = PickingMode.Ignore };
            n.Ring.AddToClassList("planet-node__ring");
            n.Ring.style.width = ring;
            n.Ring.style.height = ring;
            n.Ring.style.top = -(ring - PlanetSize) * 0.5f;
            n.Ring.style.left = 10f;
            n.Ring.style.display = DisplayStyle.None;
            n.Root.Add(n.Ring);

            var img = new VisualElement { pickingMode = PickingMode.Ignore };
            img.AddToClassList("planet-node__img");
            img.AddToClassList("planet--" + id);
            img.style.width = PlanetSize;
            img.style.height = PlanetSize;
            n.Root.Add(img);

            var label = new VisualElement { pickingMode = PickingMode.Ignore };
            label.AddToClassList("planet-node__label");
            if (!unlocked) label.Add(Icon("lock", "planet-node__lock"));
            var name = new Label(unlocked ? Loc.Upper(displayName) : displayName) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("planet-node__name");
            label.Add(name);
            n.Root.Add(label);

            int pick = slot;
            // 52: yandan görünen uca dokununca o gezegen ortaya (sürükleme dokunma sayılmaz)
            n.Root.RegisterCallback<ClickEvent>(_ =>
            {
                if (_suppressClick || pick == _selected) return;
                SnapTo(pick, true);
            });
            _track.Add(n.Root);
            return n;
        }

        // ------------------------------------------------------------------ seçili gezegen

        /// <param name="animate">28 (K18): oyuncu dokundu: panel aşağıdan kayarak, halka büyüyerek gelir.</param>
        private void Select(int slot, bool animate = false)
        {
            if (slot < 0 || slot >= _nodes.Count) return;
            bool changed = slot != _selected;
            _selected = slot;
            for (int k = 0; k < _nodes.Count; k++)
            {
                bool on = k == slot;
                _nodes[k].Root.EnableInClassList("planet-node--selected", on);
                _nodes[k].Ring.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            }
            MarkDots();   // 52
            FillSheet(_nodes[slot], slot);
            if (animate && changed && IsShown)
            {
                UiMotion.Enter(_sheet, 1f, 0f, 14f, UiMotion.SheetMs, 0.35f);
                UiMotion.Enter(_nodes[slot].Ring, 0.8f, 0f, 0f, UiMotion.SheetMs);
            }
        }

        private void FillSheet(Node n, int slot)
        {
            _kicker.text = Loc.F("PLANET {0}", slot + 1);
            _name.text = Loc.Upper(n.Name);
            _stars.Clear();
            _stars.style.display = DisplayStyle.Flex;
            _strip.Clear();
            _strip.style.display = DisplayStyle.None;
            _feature.text = "";
            _feature.style.display = DisplayStyle.Flex;
            _featureText.text = "";
            _featureText.style.display = DisplayStyle.None;   // 75 (4.7)
            _infoBtn.style.display = DisplayStyle.None;
            _chestHint.style.display = DisplayStyle.None;
            _claim.style.display = DisplayStyle.None;
            _sheetGoal?.Hide();   // 75 (4.1)

            if (n.Soon)
            {
                SetRule(Loc.T("COMING SOON"), true);
                _best.text = "";
                _kickerRow.style.display = DisplayStyle.None;
                SetLaunch(false, Loc.T("SOON"));
                return;
            }

            var c = run.Campaign;
            var pl = c.Planet(n.Index);
            var d = run.Progress;
            SetRule(!string.IsNullOrEmpty(pl.planetRule) ? Loc.TU(pl.planetRule) : Loc.T("NO PLANET RULE"), string.IsNullOrEmpty(pl.planetRule));
            if (string.IsNullOrEmpty(pl.planetRule)) _rule.style.display = DisplayStyle.None;   // 75 (4.7, B): kuralsız gezegende çip yok
            if (!n.Unlocked)
            {
                var prev = n.Index > 0 ? c.Planet(n.Index - 1) : null;
                _best.text = prev != null ? Loc.F("Defeat the {0} boss to unlock", Loc.T(prev.displayName)) : Loc.T("Defeat the previous planet boss to unlock");
                _kickerRow.style.display = DisplayStyle.Flex;   // 75 (4.7): kilit mesajı üst satırda kalır
                SetLaunch(false, Loc.T("LOCKED"));
                return;
            }
            _kickerRow.style.display = DisplayStyle.None;   // 75 (4.7)

            // yıldız toplamı ve sandık
            int stars = Progression.PlanetStars(c, d, n.Index);
            _stars.Add(Icon("star", "star", "star--on", "sheet__star-icon"));
            _starText.text = stars + "/" + pl.MaxStars;
            _stars.Add(_starText);
            int claimable = Progression.ChestsClaimable(c, d, n.Index);
            var rec = d.FindPlanet(pl.id);
            int claimed = rec != null ? rec.chestsClaimed : 0;
            if (claimable > 0 && claimed < c.starChests.Length)
            {
                _best.text = "";
                int chestFlux = Progression.ChestFlux(c, claimed);   // 28 (K7): 24★ sandığında Flux
                _claim.text = chestFlux > 0 ? Loc.F("OPEN CHEST  +{0}  +{1} FLUX", Progression.ChestCrystals(c, n.Index, claimed), chestFlux)
                    : Loc.F("OPEN CHEST  +{0}", Progression.ChestCrystals(c, n.Index, claimed));   // 28: gezegen çarpanı
                _claim.style.display = DisplayStyle.Flex;
                _stars.style.display = DisplayStyle.None;
            }
            else if (c.starChests != null && claimed < c.starChests.Length)
            {
                // 75 (4.7, B): uzun satır yerine sayacın altında [sandık] 8 [yıldız]
                _best.text = "";
                _chestHintText.text = c.starChests[claimed].stars.ToString();
                _chestHint.style.display = DisplayStyle.Flex;
            }
            else _best.text = "";   // 75 (4.7): "All chests opened" satırı kalktı (yer)

            // seviye şeridi: seçili seviye (oyuncunun seçtiği, açıksa) ya da sıradaki
            int sel = SelectedLevel(n.Index);
            _strip.style.display = DisplayStyle.Flex;
            for (int i = 0; i < pl.LevelCount; i++) _strip.Add(MakeLevelNode(c, pl, n.Index, i, sel));

            var target = sel >= 0 ? new LevelRef(n.Index, sel) : LevelRef.None;
            var lv = c.Level(target);
            if (lv != null)
            {
                _feature.text = Loc.F("LEVEL {0}", c.Number(target)) + "  ·  " + Loc.TU(lv.featureName)
                                + (lv.kind == LevelKind.Boss ? "" : lv.kind == LevelKind.Elite ? "  ·  " + Loc.T("ELITE") : "");
                _featureText.text = Loc.T(lv.featureText);
                // 64-C: destek açıksa (4+ kayıp ya da reklamla açıldı) seviye kartında da yazar
                float assistCut = run != null ? run.AssistCutFor(lv) : 0f;
                if (assistCut > 0f) _featureText.text += "\n" + Loc.F("ASSIST ON: ENEMY HP -{0}%", Mathf.RoundToInt(assistCut * 100f));
                _forceLevelInfo = assistCut > 0f;   // destek bilgisi gizlenmez
                ApplyLevelInfo();
                // 75 (4.7, B): düğme "OYNA" (seviye numarası hemen üstteki satırda)
                SetLaunch(true, Loc.T("PLAY"));
            }
            else SetLaunch(false, Loc.T("LOCKED"));
            // 75 (4.1): kampanyanın şu anki gezegeninde sıradaki ödül (Level 1'i geçmemiş yeni oyuncuda yok)
            var frontier = Progression.NextLevel(c, d);
            if (_sheetGoal != null && frontier.IsValid && frontier.planet == n.Index && c.Number(frontier) >= 2 && RemoteConfig.ShowNextGoal(true))
                _sheetGoal.Set(NextGoal.For(c, d, ftue), false);
        }

        /// <summary>Seviye şeridinin bir düğümü: global numara, yıldız, elit / boss etiketi, kilit.</summary>
        private VisualElement MakeLevelNode(CampaignConfig c, PlanetConfig pl, int planet, int i, int sel)
        {
            var r = new LevelRef(planet, i);
            var lv = pl.Level(i);
            bool open = run.IsUnlocked(r);
            var node = new VisualElement();
            node.AddToClassList("lvl");
            node.EnableInClassList("lvl--locked", !open);
            node.EnableInClassList("lvl--selected", i == sel);
            node.EnableInClassList("lvl--boss", lv.kind == LevelKind.Boss);
            node.EnableInClassList("lvl--elite", lv.kind == LevelKind.Elite);
            var num = new Label(c.Number(r).ToString()) { pickingMode = PickingMode.Ignore };
            num.AddToClassList("lvl__num");
            node.Add(num);
            if (!open) node.Add(Icon("lock", "lvl__lock"));
            else
            {
                // 75 (4.7, B): seviye kutusu zar yüzü; kazanılan yıldızlar zarın noktaları (pip)
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.AddToClassList("lvl__pips");
                int st = Progression.Stars(run.Progress, lv);
                for (int k = 0; k < 3; k++)
                {
                    var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                    pip.AddToClassList("lvl__pip");
                    if (k < st) pip.AddToClassList("lvl__pip--on");
                    row.Add(pip);
                }
                node.Add(row);
            }
            if (lv.kind != LevelKind.Normal)
            {
                var tag = new Label(Loc.T(lv.kind == LevelKind.Boss ? "BOSS" : "ELITE")) { pickingMode = PickingMode.Ignore };
                tag.AddToClassList("lvl__tag");
                node.Add(tag);
            }
            if (open) node.RegisterCallback<ClickEvent>(_ => { Sfx.Emit(SfxId.Select, 1.12f); SelectLevel(planet, i); });
            return node;
        }

        /// <summary>Seçili seviye: oyuncunun seçtiği açıksa o, değilse gezegende sıradaki; yoksa −1.</summary>
        private int SelectedLevel(int planet)
        {
            if (_levelSel.TryGetValue(planet, out int i) && run.IsUnlocked(new LevelRef(planet, i))) return i;
            var next = Progression.NextInPlanet(run.Campaign, run.Progress, planet);
            return next.IsValid ? next.level : -1;
        }

        /// <summary>33: dil değişti: başlık ve seçili gezegenin paneli yeniden yazılır. 52: haritadaki gezegen adları da (önceden
        /// menüye dönene kadar eski dilde kalıyordu); seçim ve kaydırma korunur.</summary>
        protected override void OnLanguageChanged()
        {
            _title.text = Loc.T(TabTitle(_tab));
            if (run != null && run.Campaign != null && _nodes.Count > 0) Build();
            else if (_selected >= 0 && _selected < _nodes.Count) FillSheet(_nodes[_selected], _selected);
            if (_tab == Tab.Endless) FillEndless();   // 49
        }

        private void SelectLevel(int planet, int level)
        {
            _levelSel[planet] = level;
            if (_selected >= 0 && _selected < _nodes.Count) FillSheet(_nodes[_selected], _selected);
        }

        private void OnClaim()
        {
            if (_selected < 0 || _selected >= _nodes.Count || _nodes[_selected].Index < 0 || ChestReveal.Busy) return;
            int planet = _nodes[_selected].Index;
            var c = run.Campaign;
            var rec = run.Progress.FindPlanet(c.Planet(planet).id);
            int index = rec != null ? rec.chestsClaimed : 0;
            int flux = Progression.ChestFlux(c, index);
            int crystals = run.ClaimChest(planet);
            if (crystals <= 0) return;
            // 75 (4.9): kristalin yanında bedava yüz seviyesi (kuralla seçilen yüz); uygun yüz yoksa yerine kristal
            var loot = new ChestLoot { Title = Loc.T("STAR CHEST"), Crystals = crystals, Flux = flux };
            var meta = Meta;
            var face = meta != null ? meta.PickChestFace() : null;
            if (face != null)
            {
                loot.FaceFrom = meta.FaceLevel(face);
                if (meta.GrantFaceLevel(face)) { loot.Face = face; loot.FaceTo = meta.FaceLevel(face); }
            }
            if (loot.Face == null && run.Economy != null && run.Economy.chestFaceFallbackCrystals > 0)
            {
                run.Grant(run.Economy.chestFaceFallbackCrystals, 0, "star_chest_face_fallback");
                loot.Crystals += run.Economy.chestFaceFallbackCrystals;
            }
            FillSheet(_nodes[_selected], _selected);
            if (!ChestReveal.Show(_sheet, loot, () => { if (_selected >= 0 && _selected < _nodes.Count) FillSheet(_nodes[_selected], _selected); }))
            {
                Sfx.Emit(SfxId.ChestOpen);   // 31: açılış ekranı açılamazsa eski geri bildirim
                Haptics.Play(HapticKind.Success);
            }
        }

        private Economy.MetaSystem _meta;
        private bool _metaSearched;
        /// <summary>75 (4.9): sandığın yüz seviyesi için (sahneye yeni alan eklememek için ilk kullanımda bulunur).</summary>
        private Economy.MetaSystem Meta
        {
            get
            {
                if (!_metaSearched) { _meta = FindFirstObjectByType<Economy.MetaSystem>(); _metaSearched = true; }
                return _meta;
            }
        }

        private bool _forceLevelInfo;

        /// <summary>75 (4.7, B): seviye açıklaması yalnız "i"ye dokununca (ya da destek açıkken) görünür.</summary>
        private void ApplyLevelInfo()
        {
            bool has = !string.IsNullOrEmpty(_featureText.text);
            bool show = has && (_showLevelInfo || _forceLevelInfo);
            _featureText.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            _infoBtn.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            _infoBtn.EnableInClassList("sheet__info-btn--on", show);
            // açıklama açıkken sıradaki ödül düğmelere binerse kendiliğinden gizlenir (GuardSheetGoal)
        }

        private void SetRule(string text, bool none)
        {
            _rule.text = text;
            _rule.EnableInClassList("sheet__rule--none", none);
            _rule.style.display = DisplayStyle.Flex;
        }

        private void SetLaunch(bool on, string text)
        {
            _launch.text = text;
            _launch.SetEnabled(on);
            _launch.EnableInClassList("button--primary", on);
            _launch.EnableInClassList("button--off", !on);
        }

        private void OnLaunch()
        {
            if (_selected < 0 || _selected >= _nodes.Count) return;
            var n = _nodes[_selected];
            if (!n.Unlocked || n.Index < 0) return;
            int level = SelectedLevel(n.Index);
            if (level >= 0) run.Play(new LevelRef(n.Index, level));
        }

        // ------------------------------------------------------------------ sekmeler

        private void OnNavMarket() => SetTab(Tab.Market);
        private void OnNavPlanets() => SetTab(Tab.Planets);
        private void OnNavHangar() => SetTab(Tab.Hangar);

        /// <summary>Üst çubuğun başlığı (İngilizce anahtar).</summary>
        private static string TabTitle(Tab t) => t == Tab.Market ? "MARKET" : t == Tab.Hangar ? "HANGAR" : t == Tab.Endless ? "ENDLESS" : "PLANETS";

        private void SetTab(Tab tab)
        {
            var next = tab == Tab.Market && upgrades != null ? Tab.Market
                : tab == Tab.Hangar && HangarVisible ? Tab.Hangar
                : tab == Tab.Endless && EndlessVisible ? Tab.Endless   // 49
                : Tab.Planets;
            // 28 (K18): sekme değişince içerik yana kayarak gelir (soldaki sekmeye geçince soldan, sağdakine sağdan)
            if (next != _tab && IsShown) UiMotion.Enter(_content, 1f, next < _tab ? -28f : 28f, 0f, UiMotion.TabMs);
            _tab = next;
            bool market = next == Tab.Market, hang = next == Tab.Hangar, endless = next == Tab.Endless;
            _title.text = Loc.T(TabTitle(next));
            _planets.style.display = next == Tab.Planets ? DisplayStyle.Flex : DisplayStyle.None;
            if (_endless != null)   // 49
            {
                if (endless) FillEndless();
                _endless.style.display = endless ? DisplayStyle.Flex : DisplayStyle.None;
            }
            _navMarket.EnableInClassList("nav__tab--on", market);
            _navPlanets.EnableInClassList("nav__tab--on", next == Tab.Planets);
            if (_navHangar != null) _navHangar.EnableInClassList("nav__tab--on", hang);
            if (_navEndless != null) _navEndless.EnableInClassList("nav__tab--on", endless);
            // gövdeler: önce çıkan geri döner, sonra gelen taşınır
            if (!market && upgrades != null) upgrades.ReturnBody();
            if (!hang && hangarScreen != null) hangarScreen.ReturnBody();
            if (market) upgrades.ShowIn(_content);
            if (hang) hangarScreen.ShowIn(_content);
        }

        // ------------------------------------------------------------------ rota çizgisi

        /// <summary>34 (29'un açığı): rota çizgisi gezegen görselinin bu oranı kadar yarıçapta durur (kilitli gezegenler %35
        /// saydam: çizgi içlerinden görünüyordu). Gezegen gövdesi görselin ~%80'i; 0.42 gövdenin kenarına denk.</summary>
        private const float RouteClip = 0.42f;

        /// <summary>Gezegenleri bağlayan kesik çizgi (Painter2D). Açık gezegenlere kadar kehribar, sonrası soluk.
        /// 52: noktalar px (yatay harita; içerik yana kayıyor).</summary>
        private class RouteLine : VisualElement
        {
            public readonly List<Vector2> Points = new List<Vector2>(8);
            public readonly List<float> Radii = new List<float>(8);   // 34: px; çizgi bu dairelerin dışında
            public int Lit;
            private static readonly Color LitColor = new Color(0.94f, 0.64f, 0.11f, 0.85f);
            private static readonly Color DimColor = new Color(1f, 1f, 1f, 0.18f);
            private const float Dash = 18f, Gap = 14f;

            public RouteLine()
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("route");
                generateVisualContent += Draw;
            }

            private void Draw(MeshGenerationContext ctx)
            {
                var r = contentRect;
                if (Points.Count < 2 || r.width <= 0f) return;
                var p = ctx.painter2D;
                p.lineWidth = 5f;
                p.lineCap = LineCap.Butt;
                for (int i = 0; i < Points.Count - 1; i++)
                {
                    var a = Points[i];
                    var b = Points[i + 1];
                    p.strokeColor = i < Lit ? LitColor : DimColor;
                    float len = Vector2.Distance(a, b);
                    var dir = (b - a) / Mathf.Max(len, 0.001f);
                    float ra = i < Radii.Count ? Radii[i] : 0f, rb = i + 1 < Radii.Count ? Radii[i + 1] : 0f;
                    if (len - ra - rb < 1f) continue;
                    a += dir * ra;
                    len -= ra + rb;
                    p.BeginPath();
                    for (float d = 0f; d < len; d += Dash + Gap)
                    {
                        p.MoveTo(a + dir * d);
                        p.LineTo(a + dir * Mathf.Min(d + Dash, len));
                    }
                    p.Stroke();
                }
            }
        }
    }
}
