using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Oyun içi HUD (12, 3b; geliştirici kararı: üst şerit). Kale canı çubuğu + kalkan (üstte ince ek dolgu) + "80/100",
    /// duraklat düğmesi, bölüm bayraklı ilerleme çubuğu (PvZ: bayrak bölüm sonunda; bölüm geçilince altın, büyük dalga /
    /// final sürerken kırmızı), altında "Level 3 · Wave 4/9" (24; 51 K10: bölüm gösterilmez). Ortada: GET READY, WAVE / HUGE WAVE CLEARED,
    /// sıradaki dalga geri sayımı (büyük dalga / final uyarısı kırmızı), dalga başlığı, bitişte VICTORY / CASTLE FELL.
    /// Menüde gizli; tam ekran bir arayüz (draft, duraklatma, özet) açıkken görünmez. IMGUI yazıları debug olarak ayrı
    /// (DebugRunOverlay) ve HUD şeridinin altına kayar (DebugUI.TopInset).
    /// 14: şeritte altın göstergesi; kazanılan altın ölen düşmandan (dalga bonusu ekranın ortasından) sayaca uçan pullarla
    /// gelir. Sayaç "altın − yoldaki pullar"ı gösterir: pul varınca artar, zıplar, "tın" sesi.
    /// 24: boss dalgasında şeridin altında boss'un adı + büyük can çubuğu; "BOSS!" başlığı ve "BOSS INCOMING in 8".
    /// 26: fazlı boss'ta can çubuğunda eşik çentikleri (BossConfig.thresholds) ve sağ üstte darbe göstergesi (üç kutu; inen
    /// darbeler kırmızı dolu, Enemy.BossStrikes).
    /// 35: çubuğun altında durum çipi: kabuk / yutulan zar / çalınan zar, zar eldeki harfiyle (BossSystem.StatusOf; sahadaki
    /// halkanın renginde).
    /// 24 (Adım 5): seviye başında tanıtım kartı (LEVEL 3 · HOME MOON 3/8, özellik adı + açıklaması, ilk oynayışta yeni düşman /
    /// yeni yüz, "Wave 1 in 3"); ilk dalga başladıktan introLinger sn sonra kalkar. Scrap göstergesi Supply Drop açılınca.
    /// 32: tanıtım kartı ilk dalga başlarken kalkıyor (introLinger 2 → 0.4 sn, kısa geçişle; geliştirici: "birazcık geç gidiyor");
    /// iki dalga arasındaki geri sayım artık hazırlık panelinde (PrepPanel), orta yazı o sırada boş.
    /// </summary>
    public class HudScreen : UiScreen
    {
        [SerializeField] private RunController run;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private Castle castle;
        [Tooltip("Dalga başı başlığının süresi (sn).")]
        [SerializeField] private float bannerDuration = 1.5f;
        [Tooltip("İlerleme çubuğunun yumuşak dolma hızı (1/sn, gerçek zaman).")]
        [SerializeField] private float progressLerp = 6f;

        [Header("Altın (14)")]
        [SerializeField] private RunWallet wallet;
        [Tooltip("24: Supply Drop kapalıyken (Level 4'ten önce) scrap göstergesi gizli.")]
        [SerializeField] private ShopController shop;
        [Tooltip("32: iki dalga arasındaki geri sayımı gösteren hazırlık paneli (varsa orta yazı o sırada boş).")]
        [SerializeField] private PrepPanel prep;
        [Header("Tanıtım kartı (24)")]
        [Tooltip("İlk dalga başladıktan sonra kartın kalma süresi (sn). 32: 2 → 0.4 (kısa geçişle kalkar).")]
        [SerializeField] private float introLinger = 0.4f;
        [SerializeField] private Sfx sfx;
        [Tooltip("Pulun sayaca uçuş süresi (sn, gerçek zaman).")]
        [SerializeField] private float coinFlyTime = 0.55f;
        [Tooltip("Aynı anda en çok pul (fazlası beklemeden sayaca eklenir).")]
        [SerializeField, Min(1)] private int maxCoins = 32;

        private VisualElement _strip, _hpFill, _shieldFill, _progressFill, _flags;
        private Label _hpText, _wave, _title, _sub;
        private Button _pause;
        private readonly List<VisualElement> _flagEls = new List<VisualElement>(4);
        private readonly List<int> _flagWaves = new List<int>(4);
        private LevelConfig _flagsFor;
        private float _shownProgress;
        private string _banner;
        private float _bannerUntil;
        private float _bannerFrom;   // 53 (E): 1. dalga yazısı tanıtım kartı kalkınca
        private string _lastHp, _lastWave, _lastTitle, _lastSub;
        // 48: ortadaki başlığın paneli ve sığdırma (başlık panelin genişliğine sığmazsa yazı küçülür)
        private VisualElement _center;
        private const float TitleMaxFont = 96f, TitleMinFont = 48f;
        private float _fitWidth = -1f;
        private string _fitText;
        // 48 (15): seviye tanıtım kartının adı da kartına sığsın (Türkçe adlar uzun: "RÜZGÂR YÜRÜYÜCÜLERİ")
        private const float IntroNameMaxFont = 78f, IntroNameMinFont = 44f;
        private float _introFitWidth = -1f;
        private string _introFitText;
        private bool _covered;
        // 24: boss can çubuğu
        private VisualElement _boss, _bossFill;
        private Label _bossName;
        private Enemy _bossEnemy;
        private float _bossMax;
        // 26: eşik çentikleri ve darbe göstergesi
        private VisualElement _bossMeter, _bossPips;
        private readonly List<VisualElement> _bossNotches = new List<VisualElement>(4);
        private readonly List<VisualElement> _bossPipEls = new List<VisualElement>(4);
        private int _bossPipsShown = -1;
        private static readonly Color PipOn = new Color(0.95f, 0.22f, 0.16f, 1f), PipOff = new Color(0.1f, 0.1f, 0.12f, 0.6f);
        // 35: durum çipi (kabuk / yutulan zar / çalınan zar)
        private VisualElement _bossChip, _bossChipFill;
        private Label _bossChipLabel, _bossChipTime;
        private BossSystem _bossSystem;
        private BossSystem.Status _chipShown = BossSystem.Status.None;
        private Language _chipLang;
        private int _chipSeconds = -1;
        private int _chipDie = -1;
        // 24: seviye tanıtım kartı
        private VisualElement _intro;
        private Label _introKicker, _introName, _introText, _introNew, _introCount;
        private float _introUntil = -1f;
        private bool _introOn;
        private Language _introLang;
        private bool _goldShown = true;

        private class Coin
        {
            public VisualElement El;
            public Vector2 From, Mid;
            public float T, Duration;
            public int Value;
            public bool Active;
        }

        private VisualElement _gold, _goldIcon, _coinLayer;
        private Label _goldText;
        private readonly List<Coin> _coins = new List<Coin>(32);
        private int _inFlight;
        private float _pulseUntil;
        private string _lastGold;
        private readonly System.Random _rng = new System.Random(19);   // oyunun rastgele dizisini tüketmesin

        protected override string ViewName => "hud";

        /// <summary>28: HUD yalnız fade'le gelir / gider.</summary>
        protected override ShowMotion Motion => ShowMotion.Fade;
        protected override bool HidesDebug => false;

        protected override void Bind(VisualElement v)
        {
            if (prep == null) prep = FindFirstObjectByType<PrepPanel>();   // 32
            _strip = v.Q("hud-strip");
            _hpFill = v.Q("hud-hp-fill");
            _shieldFill = v.Q("hud-shield-fill");
            _hpText = v.Q<Label>("hud-hp-text");
            _progressFill = v.Q("hud-progress-fill");
            _flags = v.Q("hud-flags");
            _wave = v.Q<Label>("hud-wave");
            _title = v.Q<Label>("hud-title");
            _sub = v.Q<Label>("hud-sub");
            _center = v.Q("hud-center");   // 48
            _pause = v.Q<Button>("hud-pause");
            _pause.clicked += OnPause;
            ScreenFx.Attach(v);   // 71: kenar parlaması, HUD'un en altında
            _gold = v.Q("hud-gold");
            _goldIcon = v.Q("hud-gold-icon");
            _goldText = v.Q<Label>("hud-gold-text");
            _coinLayer = v.Q("hud-coins");
            _coins.Clear();
            for (int i = 0; i < maxCoins && _coinLayer != null; i++)
            {
                var el = new VisualElement { pickingMode = PickingMode.Ignore };
                el.AddToClassList("icon");
                el.AddToClassList("icon--coin");
                el.AddToClassList("hud__coin");
                el.style.display = DisplayStyle.None;
                _coinLayer.Add(el);
                _coins.Add(new Coin { El = el });
            }
            if (_gold != null) _gold.style.display = wallet != null ? DisplayStyle.Flex : DisplayStyle.None;

            // 24: boss çubuğu (koddan; şeridin altında)
            _boss = new VisualElement { name = "hud-boss", pickingMode = PickingMode.Ignore };
            _boss.AddToClassList("hud__boss");
            _bossName = new Label { pickingMode = PickingMode.Ignore };
            _bossName.AddToClassList("hud__boss-name");
            var meter = new VisualElement { pickingMode = PickingMode.Ignore };
            meter.AddToClassList("hud__meter");
            meter.AddToClassList("hud__boss-meter");
            _bossFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _bossFill.AddToClassList("hud__meter-fill");
            _bossFill.AddToClassList("hud__boss-fill");
            meter.Add(_bossFill);
            _bossMeter = meter;
            _boss.Add(_bossName);
            _boss.Add(meter);
            // 26: darbe göstergesi (sağ üst)
            _bossPips = new VisualElement { pickingMode = PickingMode.Ignore };
            _bossPips.style.position = Position.Absolute;
            _bossPips.style.right = 0f;
            _bossPips.style.top = 0f;
            _bossPips.style.flexDirection = FlexDirection.Row;
            _boss.Add(_bossPips);
            // 35: durum çipi (çubuğun altında ortada; sahadaki halkanın renginde)
            _bossChip = new VisualElement { pickingMode = PickingMode.Ignore };
            _bossChip.AddToClassList("hud__boss-chip");
            _bossChipLabel = new Label { pickingMode = PickingMode.Ignore };
            _bossChipLabel.AddToClassList("hud__boss-chip-label");
            var chipMeter = new VisualElement { pickingMode = PickingMode.Ignore };
            chipMeter.AddToClassList("hud__boss-chip-meter");
            _bossChipFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _bossChipFill.AddToClassList("hud__boss-chip-fill");
            chipMeter.Add(_bossChipFill);
            _bossChipTime = new Label { pickingMode = PickingMode.Ignore };
            _bossChipTime.AddToClassList("hud__boss-chip-time");
            _bossChip.Add(_bossChipLabel);
            _bossChip.Add(chipMeter);
            _bossChip.Add(_bossChipTime);
            _bossChip.style.display = DisplayStyle.None;
            _boss.Add(_bossChip);
            _boss.style.display = DisplayStyle.None;
            if (_strip != null) _strip.Add(_boss);

            // 24: seviye tanıtım kartı (ortada)
            _intro = new VisualElement { name = "hud-intro", pickingMode = PickingMode.Ignore };
            _intro.AddToClassList("panel");
            _intro.AddToClassList("hud__intro");
            _introKicker = IntroLabel("hud__intro-kicker");
            _introName = IntroLabel("hud__intro-name");
            _introText = IntroLabel("hud__intro-text");
            _introNew = IntroLabel("hud__intro-new");
            _introCount = IntroLabel("hud__intro-count");
            _intro.style.display = DisplayStyle.None;
            v.Add(_intro);
        }

        private Label IntroLabel(string cls)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.AddToClassList(cls);
            _intro.Add(l);
            return l;
        }

        /// <summary>24: tanıtım kartını kurulan seviyeye göre doldurur.</summary>
        private void FillIntro()
        {
            if (_intro == null || run == null || run.Level == null) return;
            _introLang = Loc.Current;   // 64: dil değişirse açık kart yeniden doldurulur
            var lv = run.Level;
            var pl = run.Planet;
            var c = run.Campaign;
            if (run.IsEndless)
            {
                // 49: "SONSUZ" / gezegenin adı / açıklama / rekor
                _introKicker.text = Loc.T("ENDLESS");
                _introName.text = pl != null ? Loc.TU(pl.displayName) : "";
                _introText.text = Loc.T(lv.featureText);
                _introText.style.display = DisplayStyle.Flex;   // 71: Level 1'de gizlenmiş olabilir
                int best = run.EndlessBestAtStart;
                _introNew.text = best > 0 ? Loc.F("BEST: WAVE {0}", best) : "";
                _introNew.style.display = best > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                return;
            }
            _introKicker.text = Loc.F("LEVEL {0}", run.LevelNumber) + (pl != null ? "  ·  " + Loc.TU(pl.displayName) + " " + (run.LevelRef.level + 1) + "/" + pl.LevelCount : "")
                                + (run.Tier > 0 ? "  ·  " + Loc.Upper(DiceSiege.Data.TierConfig.LocalName(run.Tier)) : "");
            _introName.text = Loc.TU(lv.featureName);
            var lines = new List<string>(3);
            bool first = !Progression.IsCleared(run.Progress, lv) && run.Tier <= 0;
            // 71 (geliştirici: tutorial yazıları "aşırı kalabalık"): Level 1'in ilk oynanışında kart yalnız başlık + geri sayım
            // (açılıştaki "Nasıl oynanır" videosu ve görev satırı anlatıyor)
            bool lean = first && run.LevelNumber == 1;
            _introText.text = lean ? "" : Loc.T(lv.featureText);
            _introText.style.display = lean ? DisplayStyle.None : DisplayStyle.Flex;
            if (first && !lean && lv.introEnemy != null)
                lines.Add(Loc.F(lv.introEnemy.isBoss ? "BOSS: {0}" : "NEW ENEMY: {0}", Loc.TU(lv.introEnemy.displayName)));
            if (first && c != null)
                foreach (var f in Progression.IntroFaces(c, run.Progress, run.LevelRef)) if (f != null) lines.Add(Loc.F("NEW FACE: {0}", Loc.TU(f.displayName)));
            _introNew.text = string.Join("\n", lines);
            _introNew.style.display = lines.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void UpdateIntro(bool covered)
        {
            if (_intro == null) return;
            bool on = !covered && !IntroHold && run.State == RunState.Playing && (waves.CurrentWave == 0 || Time.time < _introUntil);
            if (on)
            {
                if (_introLang != Loc.Current) FillIntro();
                _introCount.text = waves.CurrentWave == 0 ? Loc.F("Wave 1 in {0}", Mathf.Max(1, Mathf.CeilToInt(waves.Countdown))) : "";   // 32: "in 0" görünmesin
                _introCount.style.display = waves.CurrentWave == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (on == _introOn) return;
            _introOn = on;
            // 32: kart kısa bir geçişle kalkar; başka ekran örterse anında
            if (on) UiMotion.Snap(_intro, true);
            else if (covered || run.State != RunState.Playing) UiMotion.Snap(_intro, false);
            else UiMotion.Hide(_intro, 0.97f, 0f, -20f, UiMotion.ExitMs);
        }

        /// <summary>
        /// 32: HUD şeridinin (seviye satırı ve boss çubuğu dahil) alt kenarı, panel pikseli; HUD görünmüyorsa 0. İlk açılışın
        /// dünyaya bağlı işaretleri bunun altında kalır (FtueOverlay).
        /// </summary>
        public static float StripBottom { get; private set; }

        /// <summary>Test (32): tanıtım kartı görünüyor mu.</summary>
        public bool IntroShown => _introOn;

        /// <summary>72: eğitim sürerken Level 1'in tanıtım kartı (geri sayım) gösterilmez (TrainingSystem).</summary>
        public static bool IntroHold { get; set; }
        /// <summary>72: üst satırın yerine bu yazı ("Eğitim"); null: seviye / dalga.</summary>
        public static string WaveTextOverride { get; set; }
        /// <summary>50: Çekirdek'in can göstergesi (FtueSystem'in işareti).</summary>
        public VisualElement CoreMeter => View != null ? View.Q("hud-hp") : null;

        protected override void Unbind()
        {
            if (_pause != null) _pause.clicked -= OnPause;
            ScreenFx.Detach();   // 71
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (View != null) View.SendToBack();   // draft ve menülerin arkasında
            if (waves != null) waves.WaveStarted += OnWaveStarted;
            if (run != null) run.StateChanged += OnStateChanged;
            if (wallet != null) wallet.Gained += OnGoldGained;
            if (run != null) OnStateChanged(run.State);
        }

        protected override void OnDisable()
        {
            if (waves != null) waves.WaveStarted -= OnWaveStarted;
            if (run != null) run.StateChanged -= OnStateChanged;
            if (wallet != null) wallet.Gained -= OnGoldGained;
            ClearCoins();
            _coins.Clear();
            base.OnDisable();
            _flagsFor = null;
#if UNITY_EDITOR
            DiceSiege.Utils.DebugUI.TopInset = 0f;   // 37: debug yazıları yalnız editörde
#endif
            StripBottom = 0f;
        }

        private void OnPause()
        {
            if (run != null) run.Pause();
        }

        private void OnStateChanged(RunState s)
        {
            if (View == null) return;
            bool show = s != RunState.Menu;
            SetShown(show);
            if (show) View.SendToBack();
            else
            {
#if UNITY_EDITOR
                DiceSiege.Utils.DebugUI.TopInset = 0f;
#endif
                StripBottom = 0f;
            }
            if (s == RunState.Playing)
            {
                _banner = null;
                _shownProgress = 0f;
                BuildFlags();
                FillIntro();   // 24
                _introUntil = -1f;
            }
            ClearCoins();
            Refresh(true);
        }

        private void OnWaveStarted(int wave)
        {
            if (wave == 1) _introUntil = Time.time + introLinger;   // 24: tanıtım kartı ilk dalgadan sonra biraz kalır
            _banner = waves.IsBoss ? Loc.T("BOSS!") : waves.IsFinal ? Loc.T("FINAL ASSAULT") : waves.CurrentKind == WaveKind.Huge ? Loc.T("HUGE WAVE!") : Loc.F("WAVE {0}", wave);
            // 49: sonsuzda rekor geçilince (bir kez) YENİ REKOR!
            if (waves.IsEndless && run.EndlessBestAtStart > 0 && wave == run.EndlessBestAtStart + 1) _banner = Loc.T("NEW RECORD!");
            // 53 (E): tanıtım kartı açıkken "DALGA 1" kartın üstüne biniyordu (~1 sn); yazı kart söndükten sonra çıkar
            _bannerFrom = wave == 1 && _introOn ? Time.time + introLinger + UiMotion.ExitMs / 1000f + 0.1f : Time.time;
            _bannerUntil = _bannerFrom + bannerDuration;
        }

        private void Update()
        {
            ScreenFx.Tick(Time.deltaTime);   // 71: oyun zamanı (duraklatınca durur)
            if (!IsShown) return;
            // tam ekran bir arayüz (draft, duraklatma, özet) açıkken HUD görünmez: arkadan sızıp başlıklarla çakışmasın
            bool covered = UiCover.Covered;
            if (covered != _covered)
            {
                _covered = covered;
                View.style.visibility = covered ? Visibility.Hidden : Visibility.Visible;
                if (covered) { ClearCoins(); StripBottom = 0f; }
            }
            if (!covered)
            {
                TickCoins(Time.unscaledDeltaTime);
                Refresh(false);
            }
            if (run != null && waves != null) UpdateIntro(covered);
        }

        // ------------------------------------------------------------------ altın (14)

        private void OnGoldGained(GoldGain g)
        {
            if (!IsShown || _covered || View == null || View.panel == null || _goldIcon == null || g.Amount <= 0) return;
            Vector2 from;
            if (g.HasPosition && Camera.main != null)
            {
                from = RuntimePanelUtils.CameraTransformWorldToPanel(View.panel, g.Position, Camera.main);
            }
            else
            {
                var r = View.panel.visualTree.layout;   // dalga bonusu: ekranın ortasından (başlık yazısının altı)
                from = new Vector2(r.width * 0.5f, r.height * 0.45f);
            }
            int n = Mathf.Clamp(g.Amount, 1, 3);
            int left = g.Amount;
            for (int i = 0; i < n; i++)
            {
                int value = i == n - 1 ? left : g.Amount / n;
                left -= value;
                var c = FreeCoin();
                if (c == null) break;   // hepsi uçuyor: bu değer beklemeden sayaçta
                c.Active = true;
                c.Value = value;
                c.T = 0f;
                c.Duration = coinFlyTime + (float)_rng.NextDouble() * 0.15f;
                c.From = from + new Vector2(Rand(-18f, 18f), Rand(-18f, 18f));
                c.Mid = c.From + new Vector2(Rand(-90f, 90f), -Rand(70f, 160f));   // önce yukarı fırlar, sonra sayaca
                c.El.style.display = DisplayStyle.Flex;
                PlaceCoin(c, c.From, 1f);
                _inFlight += value;
            }
        }

        private float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        private Coin FreeCoin()
        {
            foreach (var c in _coins) if (!c.Active) return c;
            return null;
        }

        private void TickCoins(float dt)
        {
            if (_inFlight > 0 && _goldIcon != null)
            {
                Vector2 to = _goldIcon.worldBound.center;
                foreach (var c in _coins)
                {
                    if (!c.Active) continue;
                    c.T += dt / Mathf.Max(0.05f, c.Duration);
                    if (c.T >= 1f)
                    {
                        Arrive(c);
                        continue;
                    }
                    float t = c.T * c.T;   // yavaş başlar, sayaca hızlanarak gider
                    Vector2 a = Vector2.Lerp(c.From, c.Mid, t), b = Vector2.Lerp(c.Mid, to, t);
                    PlaceCoin(c, Vector2.Lerp(a, b, t), Mathf.Lerp(1f, 0.7f, t));
                }
            }
            if (_gold != null && _pulseUntil > 0f && Time.unscaledTime >= _pulseUntil)
            {
                _pulseUntil = 0f;
                _gold.RemoveFromClassList("hud__gold--pulse");
            }
        }

        private void PlaceCoin(Coin c, Vector2 p, float scale)
        {
            c.El.style.translate = new Translate(new Length(p.x - 23f), new Length(p.y - 23f));
            c.El.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private void Arrive(Coin c)
        {
            c.Active = false;
            c.El.style.display = DisplayStyle.None;
            _inFlight = Mathf.Max(0, _inFlight - c.Value);
            if (_gold != null)
            {
                _gold.AddToClassList("hud__gold--pulse");
                _pulseUntil = Time.unscaledTime + 0.08f;
            }
            if (sfx != null) sfx.Play(SfxId.Coin, Rand(0.95f, 1.12f), 0.5f);
        }

        /// <summary>Uçan pulları bırakır (değerleri hemen sayaçta).</summary>
        private void ClearCoins()
        {
            foreach (var c in _coins)
            {
                c.Active = false;
                if (c.El != null) c.El.style.display = DisplayStyle.None;
            }
            _inFlight = 0;
        }

        /// <summary>Sayaçta görünen altın (yoldaki pullar henüz eklenmemiş).</summary>
        public int ShownGold => wallet != null ? Mathf.Max(0, wallet.Gold - _inFlight) : 0;

        // ------------------------------------------------------------------ çizim

        private void Refresh(bool snap)
        {
            if (View == null || run == null || waves == null || castle == null) return;
            if (_flagsFor != waves.Level) BuildFlags();
            UpdateTopInset();

            // kale
            float max = Mathf.Max(1f, castle.MaxHp);
            float hp = Mathf.Clamp01(castle.Hp / max);
            _hpFill.style.width = Length.Percent(hp * 100f);
            _hpFill.EnableInClassList("hud__meter-fill--mid", hp <= 0.5f && hp > 0.25f);
            _hpFill.EnableInClassList("hud__meter-fill--low", hp <= 0.25f);
            _shieldFill.style.width = Length.Percent(Mathf.Clamp01(castle.Shield / max) * 100f);
            _shieldFill.style.display = castle.Shield > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            string hpText = string.Format("{0:0}/{1:0}", Mathf.Ceil(castle.Hp), max) + (castle.Shield > 0f ? string.Format("  +{0:0}", castle.Shield) : "");
            if (hpText != _lastHp) { _hpText.text = hpText; _lastHp = hpText; }

            // 24: scrap göstergesi Supply Drop açılınca
            bool goldOn = wallet != null && (shop == null || shop.Available);
            if (_gold != null && goldOn != _goldShown)
            {
                _goldShown = goldOn;
                _gold.style.display = goldOn ? DisplayStyle.Flex : DisplayStyle.None;
            }

            // altın (14)
            if (wallet != null && _goldText != null)
            {
                string goldText = ShownGold.ToString();
                if (goldText != _lastGold) { _goldText.text = goldText; _lastGold = goldText; }
            }

            // ilerleme
            float target = Progress();
            _shownProgress = snap ? target : Mathf.MoveTowards(_shownProgress, target,
                Mathf.Max(0.02f, Mathf.Abs(target - _shownProgress)) * progressLerp * Time.unscaledDeltaTime);
            _progressFill.style.width = Length.Percent(_shownProgress * 100f);
            UpdateFlags();

            string waveText = WaveText();
            if (waveText != _lastWave) { _wave.text = waveText; _lastWave = waveText; }
            UpdateBoss();

            // orta yazılar
            CenterText(out string title, out string sub, out string titleClass, out bool subWarn);
            if (title != _lastTitle)
            {
                _title.text = title ?? "";
                _lastTitle = title;
            }
            if (sub != _lastSub)
            {
                _sub.text = sub ?? "";
                _lastSub = sub;
            }
            _title.style.display = string.IsNullOrEmpty(title) ? DisplayStyle.None : DisplayStyle.Flex;
            _sub.style.display = string.IsNullOrEmpty(sub) ? DisplayStyle.None : DisplayStyle.Flex;
            // 48: yazı yokken panel de görünmez; başlık panele sığsın
            if (_center != null)
                _center.style.display = string.IsNullOrEmpty(title) && string.IsNullOrEmpty(sub) ? DisplayStyle.None : DisplayStyle.Flex;
            FitTitle();
            FitIntroName();   // 48 (15)
            _title.EnableInClassList("hud__title--ok", titleClass == "ok");
            _title.EnableInClassList("hud__title--bad", titleClass == "bad");
            _title.EnableInClassList("hud__title--gold", titleClass == "gold");
            _sub.EnableInClassList("hud__sub--warn", subWarn);
        }

        // 24: boss dalgasında boss'un canı (ilk görüldüğü andaki can = azami)
        private void UpdateBoss()
        {
            if (_boss == null) return;
            bool on = run.State == RunState.Playing && waves.IsBoss && enemies != null;
            if (on && (_bossEnemy == null || !_bossEnemy.IsAlive))
            {
                Enemy found = null;
                foreach (var e in enemies.Active)
                    if (e != null && e.IsAlive && e.Config != null && e.Config.isBoss) { found = e; break; }
                if (found != _bossEnemy)
                {
                    _bossEnemy = found;
                    _bossMax = found != null ? Mathf.Max(1f, found.Hp) : 1f;
                    if (found != null) _bossName.text = Loc.TU(found.Config.displayName);
                    BuildBossMarks(found);
                }
            }
            on = on && _bossEnemy != null && _bossEnemy.IsAlive;
            if (!on) _bossEnemy = null;
            _boss.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on) _bossFill.style.width = Length.Percent(Mathf.Clamp01(_bossEnemy.Hp / _bossMax) * 100f);
            if (on && _bossEnemy.BossStrikes != _bossPipsShown)
            {
                _bossPipsShown = _bossEnemy.BossStrikes;
                for (int i = 0; i < _bossPipEls.Count; i++)
                    _bossPipEls[i].style.backgroundColor = i < _bossPipsShown ? PipOn : PipOff;
            }
            UpdateBossChip(on);
        }

        /// <summary>
        /// 35: boss'un sahadaki durumu çubuğun altında: Prism Titan'ın kabuğu (kalan), Cinder Colossus'un yuttuğu zar (tükürmeye
        /// doğru dolar), The Gambler'ın çaldığı zar (atışa kalan sn ve süre). Renk sahadaki halkanınki (BossSystem.StatusOf).
        /// </summary>
        private void UpdateBossChip(bool on)
        {
            if (_bossChip == null) return;
            var st = BossSystem.Status.None;
            float fill = 0f, sec = 0f;
            Color col = Color.white;
            int die = -1;
            if (on)
            {
                if (_bossSystem == null) _bossSystem = FindFirstObjectByType<BossSystem>();
                if (_bossSystem != null) st = _bossSystem.StatusOf(_bossEnemy, out fill, out sec, out col, out die);
            }
            if (st == BossSystem.Status.None)
            {
                if (_chipShown != BossSystem.Status.None) _bossChip.style.display = DisplayStyle.None;
                _chipShown = BossSystem.Status.None;
                return;
            }
            if (st != _chipShown || _chipLang != Loc.Current || die != _chipDie)
            {
                _chipShown = st;
                _chipLang = Loc.Current;
                _chipDie = die;
                _chipSeconds = -1;
                // zar eldeki harfiyle (A–D, HandSlots ile aynı)
                string letter = die >= 0 ? DieThrower.Label(die) : "?";
                _bossChipLabel.text = st == BossSystem.Status.Shell ? Loc.T("SHELL")
                    : st == BossSystem.Status.Swallowed ? Loc.F("DICE {0} SWALLOWED", letter) : Loc.F("DICE {0} STOLEN", letter);
                _bossChipLabel.style.color = col;
                _bossChipFill.style.backgroundColor = col;
                _bossChip.style.borderTopColor = _bossChip.style.borderBottomColor = _bossChip.style.borderLeftColor = _bossChip.style.borderRightColor = col;
                _bossChipTime.style.display = st == BossSystem.Status.Stolen ? DisplayStyle.Flex : DisplayStyle.None;
                _bossChip.style.display = DisplayStyle.Flex;
            }
            _bossChipFill.style.width = Length.Percent(fill * 100f);
            if (st == BossSystem.Status.Stolen)
            {
                int s = Mathf.CeilToInt(sec);
                if (s != _chipSeconds)
                {
                    _chipSeconds = s;
                    _bossChipTime.text = Loc.F("{0} s", s);
                }
            }
        }

        /// <summary>26: fazlı boss'un eşik çentikleri ve darbe kutuları (boss değişince yeniden kurulur).</summary>
        private void BuildBossMarks(Enemy boss)
        {
            foreach (var n in _bossNotches) n.RemoveFromHierarchy();
            _bossNotches.Clear();
            foreach (var p in _bossPipEls) p.RemoveFromHierarchy();
            _bossPipEls.Clear();
            _bossPipsShown = -1;
            var b = boss != null ? boss.Config.boss : null;
            if (b == null || _bossMeter == null) return;
            if (b.thresholds != null)
                foreach (float t in b.thresholds)
                {
                    var n = new VisualElement { pickingMode = PickingMode.Ignore };
                    n.style.position = Position.Absolute;
                    n.style.left = Length.Percent(Mathf.Clamp01(t) * 100f);
                    n.style.top = 0f;
                    n.style.bottom = 0f;
                    n.style.width = 3f;
                    n.style.marginLeft = -1.5f;
                    n.style.backgroundColor = new Color(1f, 0.92f, 0.8f, 0.9f);
                    _bossMeter.Add(n);
                    _bossNotches.Add(n);
                }
            for (int i = 0; i < Mathf.Max(1, b.strikes); i++)
            {
                var p = new VisualElement { pickingMode = PickingMode.Ignore };
                p.style.width = 24f;
                p.style.height = 24f;
                p.style.marginLeft = 6f;
                p.style.borderTopWidth = p.style.borderBottomWidth = p.style.borderLeftWidth = p.style.borderRightWidth = 3f;
                var bc = new Color(0.95f, 0.3f, 0.22f, 1f);
                p.style.borderTopColor = p.style.borderBottomColor = p.style.borderLeftColor = p.style.borderRightColor = bc;
                p.style.backgroundColor = PipOff;
                _bossPips.Add(p);
                _bossPipEls.Add(p);
            }
        }

        // IMGUI debug yazıları HUD şeridinin altına kaysın (DebugUI.TopInset, ekran pikseli)
        private void UpdateTopInset()
        {
            var panelRoot = View.panel != null ? View.panel.visualTree : null;
            if (_strip == null || panelRoot == null || panelRoot.layout.height <= 0f || float.IsNaN(_strip.worldBound.yMax)) return;
            StripBottom = _covered ? 0f : _strip.worldBound.yMax;   // 32
#if UNITY_EDITOR
            float bottom = _strip.worldBound.yMax * Screen.height / panelRoot.layout.height;
            DiceSiege.Utils.DebugUI.TopInset = Mathf.Max(0f, bottom - (Screen.height - Screen.safeArea.yMax));   // 37: yalnız editörde
#endif
        }

        /// <summary>0..1: biten dalgalar + bu dalganın ilerlemesi (çıkmamış + sahadaki düşmana göre).</summary>
        private float Progress()
        {
            if (waves.IsEndless)
            {
                // 49: sonsuzda çubuk bölümün (5 dalga, sonu büyük dalga) ilerleyişi
                if (waves.CurrentWave <= 0) return 0f;
                int per = Mathf.Max(1, waves.WavesInSection);
                float inner = 1f;
                if (waves.Phase == WavePhase.Spawning || waves.Phase == WavePhase.Clearing)
                {
                    int m = Mathf.Max(1, waves.CurrentWaveTotal);
                    int rest = waves.PendingCount + (enemies != null ? enemies.ActiveCount : 0);
                    inner = Mathf.Clamp01(1f - rest / (float)m);
                }
                return Mathf.Clamp01((Mathf.Max(1, waves.WaveInSection) - 1 + inner) / per);
            }
            int total = waves.TotalWaves;
            if (total <= 0 || waves.CurrentWave <= 0) return 0f;
            if (run.State == RunState.Victory) return 1f;
            float within = 1f;
            if (waves.Phase == WavePhase.Spawning || waves.Phase == WavePhase.Clearing)
            {
                int n = Mathf.Max(1, waves.CurrentWaveTotal);
                int left = waves.PendingCount + (enemies != null ? enemies.ActiveCount : 0);
                within = Mathf.Clamp01(1f - left / (float)n);
            }
            return Mathf.Clamp01((waves.CurrentWave - 1 + within) / total);
        }

        // bayraklar: her bölümün sonunda (bölümün son dalgası = büyük dalga / final)
        private void BuildFlags()
        {
            _flagsFor = waves != null ? waves.Level : null;
            foreach (var f in _flagEls) f.RemoveFromHierarchy();
            _flagEls.Clear();
            _flagWaves.Clear();
            if (_flagsFor == null || _flags == null) return;
            if (waves.IsEndless)
            {
                // 49: tek bayrak çubuğun sonunda (bölümün büyük dalgası); dalgası UpdateFlags'te
                var ef = new VisualElement { pickingMode = PickingMode.Ignore };
                ef.AddToClassList("hud__flag");
                ef.style.left = Length.Percent(100f);
                ef.Add(Icon("flag", "hud__flag-icon"));
                _flags.Add(ef);
                _flagEls.Add(ef);
                _flagWaves.Add(Mathf.Max(1, waves.WavesInSection));
                return;
            }
            int total = _flagsFor.WaveCount;
            int sum = 0;
            for (int s = 1; s <= _flagsFor.SectionCount; s++)
            {
                int n = _flagsFor.WavesInSection(s);
                if (n <= 0) continue;
                sum += n;
                var flag = new VisualElement { pickingMode = PickingMode.Ignore };
                flag.AddToClassList("hud__flag");
                flag.style.left = Length.Percent(100f * sum / Mathf.Max(1, total));
                flag.Add(Icon("flag", "hud__flag-icon"));
                _flags.Add(flag);
                _flagEls.Add(flag);
                _flagWaves.Add(sum);
            }
        }

        private void UpdateFlags()
        {
            int cw = waves.CurrentWave;
            bool fighting = waves.Phase == WavePhase.Spawning || waves.Phase == WavePhase.Clearing;
            if (waves.IsEndless && _flagWaves.Count > 0)   // 49: bayrak bu bölümün büyük dalgası
            {
                int per = Mathf.Max(1, waves.WavesInSection);
                _flagWaves[0] = Mathf.Max(1, waves.CurrentSection) * per;
            }
            for (int i = 0; i < _flagEls.Count; i++)
            {
                int w = _flagWaves[i];
                // bölümün son dalgası temizlendi: sonraki hazırlıkta ya da draft'ta CurrentWave hâlâ w
                bool cleared = cw > w || (cw == w && !fighting) || run.State == RunState.Victory;
                bool danger = !cleared && cw == w && fighting;
                _flagEls[i].EnableInClassList("hud__flag--cleared", cleared);
                _flagEls[i].EnableInClassList("hud__flag--danger", danger);
            }
        }

        private string WaveText()
        {
            // 49: "Sonsuz · Dalga 17 · En iyi 23"
            if (waves.IsEndless)
            {
                if (waves.CurrentWave <= 0) return Loc.T("Endless");
                int best = Mathf.Max(run.EndlessBestAtStart, 0);
                return Loc.F("Endless  ·  Wave {0}", waves.CurrentWave) + (best > 0 ? "  ·  " + Loc.F("Best {0}", best) : "");
            }
            if (WaveTextOverride != null) return WaveTextOverride;   // 72: eğitim
            // 24: "LEVEL 3 · Section 2/3 · Wave 1/3" → 51 (K10): oyuncu yalnız dalgayı görür, "Level 3 · Wave 4/9"
            string arena = run.LevelNumber > 0 ? Loc.F("Level {0}", run.LevelNumber) : "";
            if (run.Tier > 0) arena += " " + Loc.Upper(DiceSiege.Data.TierConfig.LocalName(run.Tier));   // 14; 75 (2.1): yalnız Meydan Okuma (Hard / Very hard / Extreme)
            if (waves.CurrentWave <= 0) return arena;
            if (waves.IsBoss) return Loc.F("{0}  ·  Boss", arena);
            if (waves.IsFinal) return Loc.F("{0}  ·  Final Assault", arena);
            return Loc.F("{0}  ·  Wave {1}/{2}", arena, Mathf.Max(1, waves.CurrentWave), Mathf.Max(1, waves.TotalWaves));
        }

        private void CenterText(out string title, out string sub, out string cls, out bool subWarn)
        {
            title = null;
            sub = null;
            cls = null;
            subWarn = false;
            if (run.State == RunState.Defeated) { title = Loc.T("CORE LOST"); cls = "bad"; return; }
            if (run.State == RunState.Victory) { title = Loc.T("VICTORY"); cls = "ok"; return; }
            if (run.State != RunState.Playing) return;

            if (waves.Phase == WavePhase.Intermission)
            {
                title = Cleared();
                cls = "ok";
                return;
            }
            if (waves.Phase == WavePhase.Countdown)
            {
                int secs = Mathf.CeilToInt(waves.Countdown);
                if (waves.CurrentWave == 0)
                {
                    if (_intro != null) return;   // 24: tanıtım kartı gösteriyor (geri sayım kartta)
                    title = Loc.T("GET READY");
                    sub = (run.Tier > 0 ? DiceSiege.Data.TierConfig.LocalName(run.Tier) + "  ·  " : "") + Loc.F("Wave 1 in {0}", secs);
                    return;
                }
                if (prep != null) return;   // 32: iki dalga arası geri sayım hazırlık panelinde
                var next = waves.NextRecipe;
                bool nextBoss = next != null && next.kind == WaveKind.Boss;   // 24
                bool nextFinal = !nextBoss && !waves.IsEndless && (next == null || next.kind == WaveKind.Final || waves.CurrentWave + 1 >= waves.TotalWaves);   // 49
                bool nextHuge = next != null && next.kind == WaveKind.Huge;
                title = Cleared();
                cls = "ok";
                sub = Loc.F(nextBoss ? "BOSS INCOMING in {0}" : nextFinal ? "FINAL ASSAULT in {0}" : nextHuge ? "HUGE WAVE INCOMING in {0}" : "Next wave in {0}", secs);
                subWarn = nextBoss || nextFinal || nextHuge;
                return;
            }
            if (Time.time >= _bannerFrom && Time.time < _bannerUntil && !string.IsNullOrEmpty(_banner))
            {
                title = _banner;
                cls = waves.IsFinal || waves.CurrentKind == WaveKind.Huge ? "bad" : "gold";
            }
        }

        /// <summary>
        /// 48: başlık panelin iç genişliğine tek satırda sığmazsa yazı boyu küçülür (96 → en az 48 px). Ölçüm o anki yazı boyuyla
        /// yapılır, oranla yeni boy bulunur; yazı ya da genişlik değişince yeniden. Titremesin diye aralıklı: genişliğin %98'ini
        /// aşınca küçülür (%96'ya), %90'ın altına inince büyür (%94'e); arada boy değişmez.
        /// </summary>
        private void FitTitle()
        {
            if (_title == null || _center == null || _title.resolvedStyle.display == DisplayStyle.None) return;
            FitOneLine(_title, _center, TitleMaxFont, TitleMinFont, ref _fitText, ref _fitWidth);
        }

        /// <summary>48 (15): tanıtım kartındaki seviye adı kartın iç genişliğine sığsın (78 → en az 44 px; FitTitle'la aynı kural).</summary>
        private void FitIntroName()
        {
            if (_introName == null || _intro == null || _intro.resolvedStyle.display == DisplayStyle.None) return;
            FitOneLine(_introName, _intro, IntroNameMaxFont, IntroNameMinFont, ref _introFitText, ref _introFitWidth);
        }

        /// <summary>
        /// Tek satırlık yazıyı kutunun iç genişliğine sığdırır: o anki yazı boyuyla ölçer, oranla yeni boyu bulur (en az min, en çok max).
        /// Aralıklı: genişliğin %98'ini aşınca küçülür (%96'ya), %90'ın altına inince büyür (%94'e). Yazı ya da genişlik değişince yeniden.
        /// </summary>
        private static void FitOneLine(Label label, VisualElement box, float maxFont, float minFont, ref string fitText, ref float fitWidth)
        {
            float avail = box.contentRect.width;
            if (float.IsNaN(avail) || avail <= 1f) return;
            string text = label.text;
            if (text == fitText && Mathf.Abs(avail - fitWidth) < 0.5f) return;
            float cur = label.resolvedStyle.fontSize;
            if (float.IsNaN(cur) || cur <= 1f) return;
            float w = label.MeasureTextSize(text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
            if (w <= 0f) return;
            float target = cur;
            if (w > avail * 0.98f) target = Mathf.Max(minFont, Mathf.Floor(cur * avail * 0.96f / w));
            else if (cur < maxFont && w < avail * 0.9f) target = Mathf.Min(maxFont, Mathf.Floor(cur * avail * 0.94f / w));
            if (Mathf.Abs(target - cur) >= 1f) { label.style.fontSize = target; return; }   // bir sonraki karede yeniden ölçülür
            fitText = text;
            fitWidth = avail;
        }

        private string Cleared() => waves.IsSectionEnd && !waves.IsEndless   // 49: sonsuzda dalga numarası; 51 (K10): bölüm yerine büyük dalga
            ? Loc.T("HUGE WAVE CLEARED")
            : Loc.F("WAVE {0} CLEARED", waves.CurrentWave);
    }
}
