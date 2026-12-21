using System;
using System.Collections.Generic;
using DiceSiege.Ads;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Market (21, Design Session #21; 14'te "Upgrades", Design Session #12 karar 7): kristalle kalıcı geliştirmeler.
    /// 28 (Design Session #28, K1–K3): iki sekme. <b>DICE</b>: zar seçici (A / B / C / D; elde olmayan zar kilitli, hangi boss'un
    /// verdiği yazar), seçili zarın Impact / Recharge / Power / Steady kartları (her zarın kendi seviyesi). <b>CORE</b>: ortak
    /// geliştirmeler + tek seferlik kilitler. Üstte katman şeridi ("TIER 2 / 5 · Next: defeat Frost Moon's boss"). Kartta seviye
    /// çizgileri: alınmış / açık / sıradaki katmanda (soluk); fiyat düğmesi kristal + fiyat, en üstte "MAX", katman tavanında
    /// "TIER n". Dokun → satın al (ses, zıplama); yetmiyorsa "Not enough crystals", katman kilidinde hangi boss'un açacağı.
    /// Mantık MetaSystem'de.
    /// <para>İki kullanım: ana ekranın Market sekmesi (<see cref="ShowIn"/>: gövde ana ekranın içeriğine taşınır, bu görünüm
    /// gizli kalır) ve koşu özetinden tam ekran (<see cref="Open"/>: kendi başlığı, kristali, BACK).</para>
    /// <para>46 (Adım 5; geliştirici: "Markette olsun direkt"): katman şeridinin altında reklamla Flux satırı vardı. 75 (4.8):
    /// Flux Hangar'da harcandığı için satır Hangar'ın YÜZLER sayfasına taşındı (<see cref="FluxAdRow"/>).</para>
    /// <para>75 (4.8, geliştirici: "market arayüzünü de düzenleyip daha anlaşılır hale getirebiliriz" · "O aşağıda mesela elinde
    /// 400 flux var falan yazmasına gerek yok"): alttaki ipucu satırı kalktı (uyarılar kısa bildirim, <c>market__toast</c>);
    /// katman şeridi ince tek satır; kartta etki tek satır "+6 → +9 çarpma hasarı" ve çizgilerin yanında "SV 2/5"; üçüncü
    /// sekmenin adı FACE LEVELS (Hangar'daki kalıcı YÜZLER'le karışmasın).</para>
    /// <para>64 (Design Session #64): üçüncü sekme <b>YÜZLER</b>: her yüzün Market seviyesi (Sv1–Sv5, kristalle; koşu içinde
    /// değişmez). Açılmamış yüz kilitli ("SEVİYE n geçilince açılır"); tavan katmana bağlı (K2). Mantık MetaSystem'de.</para>
    /// </summary>
    public class UpgradesScreen : UiScreen
    {
        private static readonly string[] SectionTitle = { "DICE", "CORE", "FACE LEVELS" };
        private const int FacesSection = 2;
        private const int MaxDiceShown = 4;

        [SerializeField] private MetaSystem meta;
        [SerializeField] private RunController run;
        [Tooltip("Satın alma sesi. Boş bırakılabilir.")]
        [SerializeField] private Sfx sfx;
        [SerializeField] private float warningSeconds = 1.6f;
        [SerializeField] private float pulseSeconds = 0.14f;

        private class NodeCard
        {
            public MetaNodeConfig Node;
            public VisualElement Root, Pips;
            public Label Name, Effect, Price, Level;
            public VisualElement PriceIcon;
            public Button Buy;
        }

        /// <summary>64: YÜZLER sekmesinde bir yüzün satırı.</summary>
        private class FaceCard
        {
            public FaceConfig Face;
            public VisualElement Root, Pips, Icon;
            public Label Name, Effect, Price, Level;
            public VisualElement PriceIcon;
            public Button Buy;
        }

        private class DieTab
        {
            public Button Root;
            public Label Letter, Caption;
        }

        private Label _crystals, _hint, _tierText, _tierNext;
        private VisualElement _crystalChip, _tabsRow, _columns, _body, _host, _dieRow;
        // 1.2 (71): DICE sekmesi kaydırma alanının dışında, sabit alanda (telefonda 1–2 px taşınca kayıyordu)
        private VisualElement _fixed;
        private ScrollView _scroll;
        private Button _back;
        private readonly List<NodeCard> _cards = new List<NodeCard>(16);
        private readonly Button[] _tabs = new Button[3];
        private readonly VisualElement[] _lists = new VisualElement[3];
        private readonly List<FaceCard> _faceCards = new List<FaceCard>(16);

        /// <summary>Test: YÜZLER sekmesinin satır sayısı ve bir yüzün satın alma düğmesi.</summary>
        public int FaceCardCount => _faceCards.Count;
        public Button FaceBuyButton(FaceConfig f)
        {
            foreach (var c in _faceCards) if (c.Face == f) return c.Buy;
            return null;
        }
        /// <summary>Test: sekmeyi seçer (0 ZARLAR, 1 ÇEKİRDEK, 2 YÜZLER).</summary>
        public void SelectSection(int section) => SetSection(section);
        private readonly List<DieTab> _dieTabs = new List<DieTab>(MaxDiceShown);
        private int _section;
        private int _die;
        private string _warning;
        private float _warningUntil;

        /// <summary>Tam ekran kapandı (BACK).</summary>
        public event Action Closed;

        private Action _playNext;   // 30 (K6): ilk Market dersi: BACK, "PLAY LEVEL 2" olur
        private Button _return;     // 69 (K5): PLAY / RETRY LEVEL n görünürken solunda küçük BACK (özete döner)
        private VisualElement _backRow;

        /// <summary>30 (FTUE): BACK düğmesi (tam ekranda).</summary>
        public Button BackButton => _back;
        /// <summary>50: kristal çipi (FtueSystem: ilk ziyaret işareti, dokununca açıklama).</summary>
        public VisualElement CrystalChip => _crystalChip;

        /// <summary>
        /// 30 (K6): görünen sekmede alınabilen en ucuz yükseltmenin satın alma düğmesi (yoksa null). Hayalet el bunu gösterir.
        /// </summary>
        public VisualElement LessonBuyTarget()
        {
            if (meta == null || _lists[_section] == null) return null;
            var best = CheapestIn(_section);
            return best != null ? best.Buy : null;
        }

        // 72 (geliştirici: "ilk market yükseltmesinde de kontrollü yükseltmesini göstermesin sadece yükseltme butonları parlasın
        // 1-2 sn sonra oyuncu karar versin"): ilk Market dersinde el yerine alınabilen bütün yükseltme düğmeleri nabız gibi parlar.
        private bool _lessonGlow, _glowPhase;
        private IVisualElementScheduledItem _glowTick;

        /// <summary>72: ders parıltısı açık mı (test).</summary>
        public bool LessonGlow => _lessonGlow;

        /// <summary>72: ilk Market dersi: alınabilen bütün yükseltme düğmeleri (görünen sekmede ve diğerlerinde) parlasın / sönsün.</summary>
        public void SetLessonGlow(bool on)
        {
            if (on == _lessonGlow) return;
            _lessonGlow = on;
            _glowPhase = on;
            if (on && _glowTick == null && _body != null) _glowTick = _body.schedule.Execute(GlowTick).Every(550);
            if (!on && _glowTick != null) { _glowTick.Pause(); _glowTick = null; }
            ApplyGlow();
        }

        private void GlowTick()
        {
            _glowPhase = !_glowPhase;
            ApplyGlow();
        }

        /// <summary>72: parıltı sınıfları; yalnız şimdi alınabilenlerde (kristal yeter, kilitli / dolu değil).</summary>
        private void ApplyGlow()
        {
            if (meta == null) return;
            foreach (var c in _cards)
            {
                bool can = _lessonGlow && meta.Check(c.Node, DieOf(c)) == MetaBlock.None;
                c.Buy.EnableInClassList("node__buy--lesson", can);
                c.Buy.EnableInClassList("node__buy--lesson-hi", can && _glowPhase);
            }
            foreach (var c in _faceCards)
            {
                bool can = _lessonGlow && meta.CheckFace(c.Face) == MetaBlock.None;
                c.Buy.EnableInClassList("node__buy--lesson", can);
                c.Buy.EnableInClassList("node__buy--lesson-hi", can && _glowPhase);
            }
        }

        /// <summary>Sekmede (0: zarlar, 1: çekirdek) şimdi alınabilen en ucuz yükseltme (yoksa null).</summary>
        private NodeCard CheapestIn(int section)
        {
            NodeCard best = null;
            int bestPrice = int.MaxValue;
            foreach (var c in _cards)
            {
                if ((c.Node.perDie ? 0 : 1) != section) continue;
                int die = DieOf(c);
                if (meta.Check(c.Node, die) != MetaBlock.None) continue;
                int price = meta.Price(c.Node, die);
                if (price < bestPrice) { best = c; bestPrice = price; }
            }
            return best;
        }

        /// <summary>
        /// 53 (B): ilk Market dersi (özetin MARKET düğmesi). Görünen sekmede alınabilen yoksa alınabilenin olduğu sekmeye geçer:
        /// L1'i 2 yıldızla bitiren (115 kristal) ZARLAR'da hiçbir şey alamıyordu, el çıkmıyordu (alınabilenler ÇEKİRDEK'te).
        /// </summary>
        public void OpenForLesson()
        {
            Open();
            if (!IsShown || meta == null || CheapestIn(_section) != null) return;
            for (int s = 0; s < _lists.Length; s++)
                if (s != _section && _lists[s] != null && CheapestIn(s) != null) { SetSection(s); break; }
        }

        /// <summary>30 (K6): BACK düğmesi bir kez "PLAY LEVEL n" olur (ana düğme); basınca kapanır ve action çalışır. null: geri al.
        /// 69 (K5): o sırada solunda küçük BACK görünür (özete döner, seviye başlamaz). Özetin MARKET düğmesi de bunu kullanır.</summary>
        public void SetPlayNext(string text, Action action)
        {
            _playNext = action;
            if (_back == null) return;
            _back.text = action != null ? text : Loc.T("BACK");
            _back.EnableInClassList("button--primary", action != null);
            if (_return != null)
            {
                _return.text = Loc.T("BACK");
                _return.style.display = action != null ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>69 (K5): test: PLAY / RETRY LEVEL n'in yanındaki BACK.</summary>
        public Button ReturnButton => _return;

        /// <summary>69 (K5): küçük BACK: seviye başlatmadan özete döner (geri tuşuyla aynı).</summary>
        private void OnReturn()
        {
            if (!IsShown) return;
            SetPlayNext(null, null);
            Close();
        }

        protected override string ViewName => "upgrades";

        protected override void Bind(VisualElement v)
        {
            _crystals = v.Q<Label>("upgrades-crystal-text");
            _crystalChip = v.Q("upgrades-crystals");
            _hint = v.Q<Label>("upgrades-hint");
            if (_hint != null) { _hint.AddToClassList("market__toast"); _hint.pickingMode = PickingMode.Ignore; }   // 75 (4.8)
            _tabsRow = v.Q("upgrades-tabs");
            _columns = v.Q("upgrades-columns");
            _scroll = v.Q<ScrollView>(null, "market__scroll");
            _body = v.Q("upgrades-body");
            _host = v.Q("upgrades-host");
            _back = v.Q<Button>("upgrades-back");
            _back.clicked += Close;

            // 69 (K5): BACK satırı: [BACK] [PLAY / RETRY LEVEL n]; küçük BACK yalnız SetPlayNext varken
            var parent = _back.parent;
            _backRow = parent != null ? parent.Q("upgrades-back-row") : null;
            if (_backRow == null && parent != null)
            {
                _backRow = new VisualElement { name = "upgrades-back-row" };
                _backRow.AddToClassList("market__back-row");
                parent.Insert(parent.IndexOf(_back), _backRow);
                _return = new Button { name = "upgrades-return", text = Loc.T("BACK") };
                _return.AddToClassList("button");
                _return.AddToClassList("market__return");
                _backRow.Add(_return);
                _backRow.Add(_back);
            }
            else if (_backRow != null) _return = _backRow.Q<Button>("upgrades-return");
            if (_return != null)
            {
                _return.style.display = _playNext != null ? DisplayStyle.Flex : DisplayStyle.None;
                _return.clicked += OnReturn;
            }
        }

        protected override void Unbind()
        {
            if (_back != null) _back.clicked -= Close;
            if (_return != null) _return.clicked -= OnReturn;
            ReturnBody();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (run != null) run.StateChanged += OnStateChanged;
            BackKey.Register(BackKey.MarketPriority, OnBack);   // 32: Android geri tuşu
        }

        protected override void OnDisable()
        {
            if (run != null) run.StateChanged -= OnStateChanged;
            BackKey.Unregister(OnBack);
            base.OnDisable();
        }

        /// <summary>32: geri tuşu tam ekran Market'i (koşu özetinden) kapatır. İlk Market dersinin "PLAY LEVEL 2"si geri tuşuyla
        /// çalışmaz (geri = geri dön; seviyeyi başlatmaz): özet ana düğmesiyle devam eder.</summary>
        private bool OnBack()
        {
            if (!IsShown) return false;
            SetPlayNext(null, null);
            Close();
            return true;
        }

        private void OnStateChanged(RunState s)
        {
            if (s == RunState.Playing && IsShown) Close();   // koşu başladıysa (güvenlik)
        }

        /// <summary>Tam ekran açar (koşu özeti).</summary>
        public void Open()
        {
            if (View == null || meta == null) return;
            ReturnBody();
            Prepare();
            SetShown(true);
        }

        /// <summary>Ana ekranın Market sekmesi: gövdeyi verilen elemanın içine taşır (bu görünüm gizli kalır).</summary>
        public void ShowIn(VisualElement parent)
        {
            if (View == null || meta == null || _body == null || parent == null) return;
            if (_body.parent != parent) parent.Add(_body);
            Prepare();
        }

        /// <summary>Gövdeyi kendi görünümüne geri koyar (Market sekmesinden çıkınca).</summary>
        public void ReturnBody()
        {
            if (_body != null && _host != null && _body.parent != _host) _host.Add(_body);
        }

        public void Close()
        {
            if (!IsShown) return;
            SetShown(false);
            var next = _playNext;
            SetPlayNext(null, null);   // 30: tek seferlik
            Closed?.Invoke();
            next?.Invoke();
        }

        private void Prepare()
        {
            _warning = null;
            if (_cards.Count == 0) Build();
            SetSection(_section);
            SetDie(Mathf.Min(_die, Mathf.Max(0, meta.DiceCount - 1)));
        }

        // ------------------------------------------------------------------ kurulum

        private void Build()
        {
            _columns.Clear();
            _tabsRow.Clear();
            // 1.2 (71): DICE için kaydırmasız alan, ScrollView'in hemen önünde
            if (_fixed == null)
            {
                _fixed = new VisualElement { name = "market-fixed" };
                _fixed.AddToClassList("market__fixed");
                if (_scroll != null && _scroll.parent == _body) _body.Insert(_body.IndexOf(_scroll), _fixed);
                else _body.Add(_fixed);
            }
            _fixed.Clear();
            _cards.Clear();
            _faceCards.Clear();
            _dieTabs.Clear();

            // katman şeridi (gövdenin başlığı)
            var heading = _body.Q(null, "market__heading");
            if (heading != null) heading.style.display = DisplayStyle.None;
            var banner = _body.Q("market-tier");
            if (banner == null)
            {
                banner = new VisualElement { name = "market-tier", pickingMode = PickingMode.Ignore };
                banner.AddToClassList("market__tier");
                _tierText = new Label { pickingMode = PickingMode.Ignore };
                _tierText.AddToClassList("market__tier-text");
                _tierNext = new Label { pickingMode = PickingMode.Ignore };
                _tierNext.AddToClassList("market__tier-next");
                banner.Add(_tierText);
                banner.Add(_tierNext);
                _body.Insert(Mathf.Max(0, _body.IndexOf(_tabsRow)), banner);
            }

            for (int b = 0; b < SectionTitle.Length; b++)
            {
                int section = b;
                var tab = new Button(() => SetSection(section, true)) { text = Loc.T(SectionTitle[b]) };
                tab.AddToClassList("market__tab");
                _tabsRow.Add(tab);
                _tabs[b] = tab;

                var list = new VisualElement { pickingMode = PickingMode.Ignore };
                list.AddToClassList("market__branch");
                (b == 0 ? _fixed : _columns).Add(list);   // 1.2 (71): DICE sabit, CORE / FACES kaydırılır
                _lists[b] = list;
            }

            // DICE: zar seçici + zar başına kartlar
            _dieRow = new VisualElement();
            _dieRow.AddToClassList("die-tabs");
            _lists[0].Add(_dieRow);
            for (int i = 0; i < MaxDiceShown; i++)
            {
                int die = i;
                var t = new DieTab { Root = new Button(() => SetDie(die, true)) { text = "" } };
                t.Root.AddToClassList("die-tab");
                t.Letter = new Label(DieThrower.Label(i)) { pickingMode = PickingMode.Ignore };
                t.Letter.AddToClassList("die-tab__letter");
                t.Caption = new Label { pickingMode = PickingMode.Ignore };
                t.Caption.AddToClassList("die-tab__caption");
                t.Root.Add(t.Letter);
                t.Root.Add(t.Caption);
                _dieRow.Add(t.Root);
                _dieTabs.Add(t);
            }
            var dieCards = new VisualElement { name = "die-cards", pickingMode = PickingMode.Ignore };
            _lists[0].Add(dieCards);
            foreach (var n in meta.Nodes)
                (n.perDie ? dieCards : _lists[1]).Add(MakeCard(n));
            // 64: YÜZLER
            foreach (var f in meta.Faces) _lists[FacesSection].Add(MakeFaceCard(f));
        }

        private VisualElement MakeFaceCard(FaceConfig f)
        {
            var c = new FaceCard { Face = f, Root = new VisualElement() };
            c.Root.AddToClassList("node");
            c.Root.AddToClassList("node--face");
            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.AddToClassList("node__tile");
            c.Icon = new VisualElement { pickingMode = PickingMode.Ignore };
            c.Icon.AddToClassList("node__icon");
            if (f.icon != null) c.Icon.style.backgroundImage = new StyleBackground(f.icon);
            tile.Add(c.Icon);
            c.Root.Add(tile);

            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("node__text");
            c.Name = new Label { pickingMode = PickingMode.Ignore };
            c.Name.AddToClassList("node__name");
            c.Name.AddToClassList("no-loc");
            text.Add(c.Name);
            c.Pips = new VisualElement { pickingMode = PickingMode.Ignore };
            c.Pips.AddToClassList("node__pips");
            for (int i = 0; i < f.MaxLevel; i++)
            {
                var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                pip.AddToClassList("node__pip");
                c.Pips.Add(pip);
            }
            c.Level = new Label { pickingMode = PickingMode.Ignore };   // 75 (4.8): "SV 2/5"
            c.Level.AddToClassList("node__lv");
            c.Level.AddToClassList("no-loc");
            c.Pips.Add(c.Level);
            text.Add(c.Pips);
            c.Effect = new Label { pickingMode = PickingMode.Ignore };
            c.Effect.AddToClassList("node__effect");
            c.Effect.AddToClassList("no-loc");
            text.Add(c.Effect);
            c.Root.Add(text);

            c.Buy = new Button { text = "" };
            c.Buy.AddToClassList("button");
            c.Buy.AddToClassList("button--primary");
            c.Buy.AddToClassList("node__buy");
            c.Buy.AddToClassList(UiRoot.CustomSoundClass);
            c.PriceIcon = Icon("crystal", "node__buy-icon");
            c.Buy.Add(c.PriceIcon);
            c.Price = new Label { pickingMode = PickingMode.Ignore };
            c.Price.AddToClassList("node__price");
            c.Price.AddToClassList("no-loc");
            c.Buy.Add(c.Price);
            c.Buy.clicked += () => OnBuyFace(c);
            c.Root.Add(c.Buy);
            _faceCards.Add(c);
            return c.Root;
        }

        /// <summary>64: yüzü açan seviyenin numarası (yoksa 0).</summary>
        private int UnlockNumber(FaceConfig f)
        {
            var c = run != null ? run.Campaign : null;
            var r = Progression.UnlockLevelOf(c, f);
            return c != null && r.IsValid ? c.Number(r) : 0;
        }

        /// <summary>64 (K2): bu seviyenin üstüne çıkmak için gereken katman (yoksa 0).</summary>
        private int TierForFaceLevel(int level)
        {
            var e = run != null ? run.Economy : null;
            if (e == null) return 0;
            for (int t = 1; t <= Mathf.Max(1, meta.MaxTier); t++)
                if (e.FaceLevelCap(t) > level) return t;
            return 0;
        }

        /// <summary>75 (4.8): "SV 2/5".</summary>
        private static string LevelText(int level, int max) => Loc.F("LV {0}", level) + "/" + max;

        /// <summary>75 (4.8): şimdiki ve sıradaki değer tek satırda: ortak baş ve son kelimeler bir kez, değişen kısım
        /// "eski → yeni" (yeni kehribar): "+6 çarpma hasarı" / "+9 çarpma hasarı" → "+6 → +9 çarpma hasarı". Değişen kısım
        /// uzunsa (3 kelimeden çok) ya da metin çok satırlıysa eski iki satırlık biçim.</summary>
        private static string Arrow(string now, string next)
        {
            now = now ?? ""; next = next ?? "";
            if (now == next || now.IndexOf('\n') >= 0 || next.IndexOf('\n') >= 0) return Loc.F("{0}\nNext: {1}", now, next);
            var a = now.Split(' ');
            var b = next.Split(' ');
            int pre = 0;
            while (pre < a.Length && pre < b.Length && a[pre] == b[pre]) pre++;
            int suf = 0;
            while (suf < a.Length - pre && suf < b.Length - pre && a[a.Length - 1 - suf] == b[b.Length - 1 - suf]) suf++;
            int na = a.Length - pre - suf, nb = b.Length - pre - suf;
            if (na < 1 || nb < 1 || na > 3 || nb > 3) return Loc.F("{0}\nNext: {1}", now, next);
            string head = string.Join(" ", a, 0, pre);
            string mida = string.Join(" ", a, pre, na);
            string midb = string.Join(" ", b, pre, nb);
            string tail = string.Join(" ", a, a.Length - suf, suf);
            return (head.Length > 0 ? head + " " : "") + mida + " \u2192 <color=#FFC34D>" + midb + "</color>" + (tail.Length > 0 ? " " + tail : "");
        }

        /// <summary>Açıklamanın seviyeyle değişen ilk satırı (yoksa ilk satır): Buz Dalgası'nda süre değil hasar satırı.</summary>
        private static string ChangingLine(string a, string b)
        {
            if (string.IsNullOrEmpty(a)) return "";
            var la = a.Split('\n');
            var lb = (b ?? "").Split('\n');
            for (int i = 0; i < la.Length; i++)
                if (i >= lb.Length || la[i] != lb[i]) return la[i];
            return la[0];
        }

        private void SetSection(int b, bool animate = false)
        {
            int prev = _section;
            _section = Mathf.Clamp(b, 0, _lists.Length - 1);
            for (int i = 0; i < _lists.Length; i++)
            {
                if (_lists[i] != null) _lists[i].style.display = i == _section ? DisplayStyle.Flex : DisplayStyle.None;
                if (_tabs[i] != null) _tabs[i].EnableInClassList("market__tab--on", i == _section);
            }
            // 1.2 (71): DICE sabit alanda; diğer sekmeler kaydırılır ve sekme değişince başa döner
            bool fixedTab = _section == 0 && _fixed != null;
            if (_fixed != null) _fixed.style.display = fixedTab ? DisplayStyle.Flex : DisplayStyle.None;
            if (_scroll != null)
            {
                _scroll.style.display = fixedTab ? DisplayStyle.None : DisplayStyle.Flex;
                if (prev != _section) _scroll.scrollOffset = Vector2.zero;
            }
            // 28 (K18): sekme değişince liste yana kayarak gelir
            if (animate && prev != _section && _lists[_section] != null)
                UiMotion.Enter(_lists[_section], 1f, _section > prev ? 28f : -28f, 0f, UiMotion.TabMs);
            Refresh();
        }

        private void SetDie(int die, bool animate = false)
        {
            int count = meta != null ? meta.DiceCount : 2;
            if (die >= count)
            {
                Warn(DieLockText(die));
                Refresh();
                return;
            }
            int prev = _die;
            _die = Mathf.Clamp(die, 0, Mathf.Max(0, count - 1));
            var cards = _lists[0] != null ? _lists[0].Q("die-cards") : null;
            if (animate && prev != _die && cards != null) UiMotion.Enter(cards, 1f, 0f, 10f, UiMotion.SheetMs, 0.4f);
            Refresh();
        }

        /// <summary>Elde olmayan zar: hangi boss'un vereceği.</summary>
        private string DieLockText(int die)
        {
            var c = run != null ? run.Campaign : null;
            int k = die - (meta != null ? meta.DiceCount : 2), given = 0;
            if (c != null && c.planets != null)
                foreach (var pl in c.planets)
                {
                    if (pl == null || pl.bossDiceReward <= 0 || pl.LevelCount == 0) continue;
                    if (Progression.IsCleared(run.Progress, pl.BossLevel)) continue;
                    given += pl.bossDiceReward;
                    if (k < given) return Loc.F("Defeat {0}'s boss to get dice {1}", Loc.T(pl.displayName), DieThrower.Label(die));
                }
            return Loc.F("Dice {0} is not in your hand yet", DieThrower.Label(die));
        }

        private VisualElement MakeCard(MetaNodeConfig n)
        {
            var c = new NodeCard { Node = n, Root = new VisualElement() };
            c.Root.AddToClassList("node");
            if (!string.IsNullOrEmpty(n.id)) c.Root.AddToClassList("node--" + n.id);

            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.AddToClassList("node__tile");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("node__icon");
            tile.Add(icon);
            c.Root.Add(tile);

            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("node__text");
            var name = new Label(Loc.TU(n.displayName)) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("node__name");
            c.Name = name;
            text.Add(name);
            c.Pips = new VisualElement { pickingMode = PickingMode.Ignore };
            c.Pips.AddToClassList("node__pips");
            for (int i = 0; i < n.MaxLevel; i++)
            {
                var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                pip.AddToClassList("node__pip");
                c.Pips.Add(pip);
            }
            c.Level = new Label { pickingMode = PickingMode.Ignore };   // 75 (4.8): "SV 2/5"
            c.Level.AddToClassList("node__lv");
            c.Level.AddToClassList("no-loc");
            c.Pips.Add(c.Level);
            text.Add(c.Pips);
            c.Effect = new Label { pickingMode = PickingMode.Ignore };
            c.Effect.AddToClassList("node__effect");
            c.Effect.AddToClassList("no-loc");
            text.Add(c.Effect);
            c.Root.Add(text);

            c.Buy = new Button { text = "" };
            c.Buy.AddToClassList("button");
            c.Buy.AddToClassList("button--primary");
            c.Buy.AddToClassList("node__buy");
            c.Buy.AddToClassList(UiRoot.CustomSoundClass);   // 31: alım / uyarı sesi OnBuy'da
            c.PriceIcon = Icon("crystal", "node__buy-icon");
            c.Buy.Add(c.PriceIcon);
            c.Price = new Label { pickingMode = PickingMode.Ignore };
            c.Price.AddToClassList("node__price");
            c.Buy.Add(c.Price);
            c.Buy.clicked += () => OnBuy(c);
            c.Root.Add(c.Buy);

            _cards.Add(c);
            return c.Root;
        }

        private int DieOf(NodeCard c) => c.Node.perDie ? _die : -1;

        /// <summary>Katmanı açacak boss: "Defeat Frost Moon's boss".</summary>
        private string NextTierText()
        {
            var pl = meta != null ? meta.NextTierPlanet : null;
            return pl != null ? Loc.F("Defeat {0}'s boss", Loc.T(pl.displayName)) : "";
        }

        // ------------------------------------------------------------------ girdi

        private void OnBuy(NodeCard c)
        {
            int die = DieOf(c);
            switch (meta.Check(c.Node, die))
            {
                case MetaBlock.None:
                    if (meta.Buy(c.Node, die))
                    {
                        _warning = null;
                        if (sfx != null) sfx.Play(SfxId.MarketBuy);
                        Pulse(c.Root, "node--bought");
                        Pulse(_crystalChip, "market__crystals--pulse");
                    }
                    break;
                case MetaBlock.NotEnoughCrystals: Warn(Loc.T("Not enough crystals"), SfxId.NotEnough); break;
                case MetaBlock.TierLocked:
                {
                    string next = NextTierText();
                    Warn(next.Length > 0 ? Loc.F("{0} to unlock tier {1}", next, meta.Tier + 1) : Loc.T("Highest tier reached"));
                    break;
                }
                case MetaBlock.NoDie: Warn(DieLockText(die)); break;
                case MetaBlock.Locked:
                    Warn(Loc.F("Needs {0} first", c.Node.requires != null ? Loc.T(c.Node.requires.displayName) : Loc.T("another upgrade")));
                    break;
            }
            Refresh();
        }

        private void Pulse(VisualElement e, string cls)
        {
            if (e == null) return;
            e.AddToClassList(cls);
            e.schedule.Execute(() => e.RemoveFromClassList(cls)).ExecuteLater((long)(pulseSeconds * 1000f));
        }

        private void OnBuyFace(FaceCard c)
        {
            var f = c.Face;
            switch (meta.CheckFace(f))
            {
                case MetaBlock.None:
                    if (meta.BuyFace(f))
                    {
                        _warning = null;
                        if (sfx != null) sfx.Play(SfxId.MarketBuy);
                        Pulse(c.Root, "node--bought");
                        Pulse(_crystalChip, "market__crystals--pulse");
                    }
                    break;
                case MetaBlock.NotEnoughCrystals: Warn(Loc.T("Not enough crystals"), SfxId.NotEnough); break;
                case MetaBlock.TierLocked:
                {
                    string next = NextTierText();
                    Warn(next.Length > 0 ? Loc.F("{0} to raise the level cap", next) : Loc.T("Highest level cap reached"));
                    break;
                }
                case MetaBlock.Locked:
                    Warn(Loc.F("Clear LEVEL {0} to unlock {1}", UnlockNumber(f), Loc.T(f.displayName)));
                    break;
            }
            Refresh();
        }

        private void Warn(string text, SfxId sound = SfxId.Locked)
        {
            if (sfx != null) sfx.Play(sound);   // 31
            _warning = text;
            _warningUntil = Time.unscaledTime + warningSeconds;
            _body.schedule.Execute(Refresh).ExecuteLater((long)(warningSeconds * 1000f) + 50);
        }

        // ------------------------------------------------------------------ görünüm

        private void Refresh()
        {
            if (View == null || run == null || meta == null) return;
            _crystals.text = run.Crystals.ToString();
            int tier = meta.Tier, max = meta.MaxTier, dice = meta.DiceCount;
            if (_die >= dice) _die = Mathf.Max(0, dice - 1);
            if (_tierText != null) _tierText.text = Loc.F("TIER {0} / {1}", tier, max);
            if (_tierNext != null)
            {
                string next = NextTierText();
                _tierNext.text = tier < max && next.Length > 0 ? Loc.F("Next tier: {0}", next) : Loc.T("All tiers open");
            }
            for (int i = 0; i < _dieTabs.Count; i++)
            {
                var t = _dieTabs[i];
                bool owned = i < dice;
                t.Root.EnableInClassList("die-tab--on", owned && i == _die);
                t.Root.EnableInClassList("die-tab--locked", !owned);
                t.Caption.text = owned ? (Loc.Current != Language.English ? Loc.T("DIE") : "DICE") : Loc.T("LOCKED");   // 48: İngilizcede "dice"; "DICE" anahtarı Türkçede bölüm adı (ZARLAR), zarın sekmesi ZAR kalır
            }
            foreach (var c in _cards) RefreshCard(c, tier);
            foreach (var c in _faceCards) RefreshFaceCard(c);
            // 75 (4.8): alttaki ipucu satırı yok; yalnız uyarı kısa bildirim olarak listenin üstünde
            bool warn = _warning != null && Time.unscaledTime < _warningUntil;
            _hint.text = warn ? _warning : "";
            _hint.style.display = warn ? DisplayStyle.Flex : DisplayStyle.None;
            _hint.EnableInClassList("market__hint--bad", warn);
            if (_lessonGlow) ApplyGlow();   // 72: alımdan sonra kristal azaldı: parlayanlar güncellenir
        }

        /// <summary>33: dil değişti: sekme ve kart adları, sonra her şey.</summary>
        protected override void OnLanguageChanged()
        {
            for (int b = 0; b < SectionTitle.Length; b++) if (_tabs[b] != null) _tabs[b].text = Loc.T(SectionTitle[b]);
            foreach (var c in _cards) if (c.Name != null) c.Name.text = Loc.TU(c.Node.displayName);
            // 64: yüz satırları Refresh'te (ad + seviye)
            if (_playNext == null && _back != null) _back.text = Loc.T("BACK");
            if (_return != null) _return.text = Loc.T("BACK");   // 69 (K5); PLAY LEVEL n'i açan yazar (dil değişince eski dilde kalabilir, Market açıkken dil değişmez)
            Refresh();
        }

        /// <summary>64: yüz satırı: ad + seviye, çizgiler (alınmış / tavan üstü soluk), bu ve sıradaki seviyenin ilk satırı, fiyat.</summary>
        private void RefreshFaceCard(FaceCard c)
        {
            var f = c.Face;
            int level = meta.FaceLevel(f);
            int cap = meta.FaceCap(f);
            bool unlocked = meta.FaceUnlocked(f);
            var block = meta.CheckFace(f);
            bool maxed = block == MetaBlock.Maxed;
            bool tierLocked = block == MetaBlock.TierLocked;

            c.Name.text = Loc.TU(f.displayName);   // seviye çizgilerde (adın yanına sığmıyordu)
            for (int i = 0; i < f.MaxLevel && i < c.Pips.childCount; i++)
            {
                c.Pips[i].EnableInClassList("node__pip--on", unlocked && i < level);
                c.Pips[i].EnableInClassList("node__pip--closed", i >= cap);
            }
            c.Level.text = unlocked ? LevelText(level, f.MaxLevel) : "";
            if (!unlocked)
                c.Effect.text = Loc.F("Clear LEVEL {0} to unlock {1}", UnlockNumber(f), Loc.T(f.displayName));
            else if (maxed)
                c.Effect.text = UiText.KeepUnits(ChangingLine(f.Describe(level), f.Describe(level)));
            else
                c.Effect.text = UiText.KeepUnits(Arrow(ChangingLine(f.Describe(level), f.Describe(level + 1)),
                    ChangingLine(f.Describe(level + 1), f.Describe(level))));

            c.Root.EnableInClassList("node--owned", unlocked && level > 1);
            c.Root.EnableInClassList("node--maxed", maxed);
            c.Root.EnableInClassList("node--locked", !unlocked);
            c.Root.EnableInClassList("node--capped", tierLocked);
            c.Root.EnableInClassList("node--poor", block == MetaBlock.NotEnoughCrystals);

            bool noPrice = maxed || !unlocked || tierLocked;
            c.PriceIcon.style.display = noPrice ? DisplayStyle.None : DisplayStyle.Flex;
            int needTier = TierForFaceLevel(level);
            c.Price.text = maxed ? Loc.T("MAX") : !unlocked ? Loc.T("LOCKED")
                : tierLocked ? (needTier > 0 ? Loc.F("TIER {0}", needTier) : Loc.T("MAX")) : meta.FacePrice(f).ToString();
            c.Buy.SetEnabled(!maxed);
        }

        private void RefreshCard(NodeCard c, int tier)
        {
            var n = c.Node;
            int die = DieOf(c);
            int level = meta.Level(n, die);
            int cap = n.CapAt(tier);
            var block = meta.Check(n, die);
            bool maxed = block == MetaBlock.Maxed;
            bool tierLocked = block == MetaBlock.TierLocked;
            bool locked = block == MetaBlock.Locked || block == MetaBlock.NoDie;

            for (int i = 0; i < n.MaxLevel && i < c.Pips.childCount; i++)
            {
                c.Pips[i].EnableInClassList("node__pip--on", i < level);
                c.Pips[i].EnableInClassList("node__pip--closed", i >= cap);   // sıradaki katmanlarda
            }
            c.Pips.style.display = n.MaxLevel > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            c.Level.text = LevelText(level, n.MaxLevel);

            if (level == 0) c.Effect.text = n.ValueText(1);
            else if (maxed) c.Effect.text = n.ValueText(level);
            else c.Effect.text = Arrow(n.ValueText(level), n.ValueText(level + 1));   // 75 (4.8): tek satır "şimdi → sonraki"

            c.Root.EnableInClassList("node--owned", level > 0);
            c.Root.EnableInClassList("node--maxed", maxed);
            c.Root.EnableInClassList("node--locked", locked || (tierLocked && level == 0));
            c.Root.EnableInClassList("node--capped", tierLocked);
            c.Root.EnableInClassList("node--poor", block == MetaBlock.NotEnoughCrystals);

            bool noPrice = maxed || locked || tierLocked;
            c.PriceIcon.style.display = noPrice ? DisplayStyle.None : DisplayStyle.Flex;
            c.Price.text = maxed ? Loc.T("MAX") : locked ? Loc.T("LOCKED") : tierLocked ? Loc.F("TIER {0}", level + n.unlockTier) : meta.Price(n, die).ToString();
            c.Buy.SetEnabled(!maxed);
        }
    }
}
