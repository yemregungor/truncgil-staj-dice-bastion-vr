using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Economy;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Hangar (28, Design Session #28, K8): zar başına 1 kalıcı yüz. Ana ekranın HANGAR sekmesi (<see cref="ShowIn"/>: gövde ana
    /// ekranın içeriğine taşınır; bu görünüm gizli kalır). Üstte zar seçici (A–D; sekmede takılı yüzün ikonu, elde olmayan zar
    /// kilitli), seçili zarın yuvası (yüz, Sv1 açıklaması, REMOVE), altta yüz ızgarası: kilitli "LV n", alınmamış "◆ 120",
    /// alınmış EQUIP (başka zardaysa "ON B" etiketi; takınca oradan çıkar), seçili zarda takılı EQUIPPED (dokununca çıkar).
    /// Mantık HangarSystem'de.
    /// <para>59 (Design Session #59): üstte alt sekmeler FACES · MASTERY · GOALS. FACES bugünkü kalıcı yüz sayfası; MASTERY
    /// yüz ustalığı (StylePanel, StyleSystem; 75 / 2.2: eskiden STYLE, kozmetikler kalktı); GOALS başarımlar (GoalsPanel, GoalSystem). Alt satırdaki
    /// ipucu üç sayfada ortak.</para>
    /// </summary>
    public class HangarScreen : UiScreen
    {
        private const int MaxDiceShown = 4;

        [SerializeField] private HangarSystem hangar;
        [Tooltip("59: yüz ustalığı (MASTERY sekmesi; eskiden STYLE). Boşsa ya da kapalıysa sekme görünmez.")]
        [SerializeField] private StyleSystem style;
        [Tooltip("59: başarımlar (GOALS sekmesi). Boşsa ya da kapalıysa sekme görünmez.")]
        [SerializeField] private GoalSystem goals;
        [SerializeField] private RunController run;
        [Tooltip("Satın alma sesi. Boş bırakılabilir.")]
        [SerializeField] private Sfx sfx;
        [SerializeField] private float warningSeconds = 1.6f;
        [SerializeField] private float pulseSeconds = 0.14f;

        private class FaceCard
        {
            public FaceConfig Face;
            public VisualElement Root, PriceIcon;
            public Label Tag, Price;
            public Button Button;
            public Label Name;
        }

        private class DieTab
        {
            public Button Root;
            public Label Letter, Caption;
            public VisualElement Face;
        }

        private VisualElement _body, _host, _diceRow, _grid, _slot, _slotIcon;
        private Label _slotName, _slotDesc, _hint;
        private Button _remove;
        // 75 (4.4): yuva seviyesi satırı (seçili zarın yuvasının altında)
        private VisualElement _slotRow, _slotUpIcon;
        private Label _slotLvText, _slotUpText;
        private Button _slotUp;
        private readonly List<FaceCard> _cards = new List<FaceCard>(16);
        private readonly List<DieTab> _tabs = new List<DieTab>(MaxDiceShown);
        private int _die;
        private string _warning;
        // 59: alt sekmeler
        public enum Page { Faces, Style, Goals }
        private Button _tabFaces, _tabStyle, _tabGoals;
        private VisualElement _pageFaces, _pageStyle, _pageGoals;
        private FluxAdRow _flux;   // 75 (4.8): reklamla Flux satırı Market'ten buraya (Flux burada harcanıyor)

        /// <summary>Test: reklamla Flux satırı ve düğmesi.</summary>
        public VisualElement FluxRow => _flux != null ? _flux.Root : null;
        private Page _page = Page.Faces;
        private StylePanel _stylePanel;
        private bool _styleBuilt;
        private float _warningUntil;

        protected override string ViewName => "hangar";

        protected override void Bind(VisualElement v)
        {
            _body = v.Q("hangar-body");
            _host = v.Q("hangar-host");
            _diceRow = v.Q("hangar-dice");
            _grid = v.Q("hangar-grid");
            _slot = v.Q("hangar-slot");
            _slotIcon = v.Q("hangar-slot-icon");
            _slotName = v.Q<Label>("hangar-slot-name");
            _slotDesc = v.Q<Label>("hangar-slot-desc");
            _hint = v.Q<Label>("hangar-hint");
            if (_hint != null) { _hint.AddToClassList("market__toast"); _hint.pickingMode = PickingMode.Ignore; }   // 75 (4.8)
            _remove = v.Q<Button>("hangar-remove");
            _remove.clicked += OnRemove;
            // 75 (4.4): yuva seviyesi satırı
            _slotRow = new VisualElement { name = "hangar-slot-level" };
            _slotRow.AddToClassList("hangar__slotlv");
            _slotLvText = new Label { pickingMode = PickingMode.Ignore };
            _slotLvText.AddToClassList("hangar__slotlv-text");
            _slotRow.Add(_slotLvText);
            _slotUp = new Button(OnSlotUp) { text = "" };
            _slotUp.AddToClassList("button");
            _slotUp.AddToClassList("hangar__slotlv-up");
            _slotUp.AddToClassList(UiRoot.CustomSoundClass);
            _slotUpIcon = Icon("flux", "hangar__slotlv-icon");
            _slotUp.Add(_slotUpIcon);
            _slotUpText = new Label { pickingMode = PickingMode.Ignore };
            _slotUpText.AddToClassList("hangar__slotlv-price");
            _slotUp.Add(_slotUpText);
            _slotRow.Add(_slotUp);
            if (_slot != null && _slot.parent != null) _slot.parent.Insert(_slot.parent.IndexOf(_slot) + 1, _slotRow);
            // 59
            _tabFaces = v.Q<Button>("hangar-tab-faces");
            _tabStyle = v.Q<Button>("hangar-tab-style");
            _tabGoals = v.Q<Button>("hangar-tab-goals");
            _pageFaces = v.Q("hangar-page-faces");
            _pageStyle = v.Q("hangar-page-style");
            _pageGoals = v.Q("hangar-page-goals");
            // 75 (4.8): YÜZLER sayfasının başında reklamla Flux
            if (_pageFaces != null)
            {
                _flux = new FluxAdRow(run, sfx, () => BodyShown);
                _flux.Granted += Refresh;
                _pageFaces.Insert(0, _flux.Root);
                if (isActiveAndEnabled) _flux.Attach();
            }
            if (_tabFaces != null) _tabFaces.clicked += OnTabFaces;
            if (_tabStyle != null) _tabStyle.clicked += OnTabStyle;
            if (_tabGoals != null) _tabGoals.clicked += OnTabGoals;
            _styleBuilt = false;
        }

        protected override void Unbind()
        {
            if (_remove != null) _remove.clicked -= OnRemove;
            if (_tabFaces != null) _tabFaces.clicked -= OnTabFaces;
            if (_tabStyle != null) _tabStyle.clicked -= OnTabStyle;
            if (_tabGoals != null) _tabGoals.clicked -= OnTabGoals;
            ReturnBody();
            _cards.Clear();
            _tabs.Clear();
            if (_flux != null) { _flux.Detach(); _flux = null; }   // 75 (4.8)
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (run != null) run.FluxChanged += Refresh;
            if (run != null) run.CrystalsChanged += Refresh;   // 59: ustalık kristalle
            if (style != null) style.Changed += Refresh;
            if (goals != null) goals.Changed += Refresh;
            if (_flux != null) _flux.Attach();   // 75 (4.8)
        }

        protected override void OnDisable()
        {
            if (run != null) run.FluxChanged -= Refresh;
            if (run != null) run.CrystalsChanged -= Refresh;
            if (style != null) style.Changed -= Refresh;
            if (goals != null) goals.Changed -= Refresh;
            if (_flux != null) _flux.Detach();
            base.OnDisable();
        }

        /// <summary>30 (FTUE): gövde ana ekranın sekmesinde görünüyor mu.</summary>
        public bool BodyShown => _body != null && _host != null && _body.parent != null && _body.parent != _host && _body.panel != null;

        /// <summary>30 (K7): alınabilen ilk yüzün düğmesi (yoksa null). Hayalet el bunu gösterir.</summary>
        public VisualElement LessonBuyTarget()
        {
            if (hangar == null) return null;
            foreach (var c in _cards) if (hangar.Check(c.Face) == HangarBlock.None) return c.Button;
            return null;
        }

        /// <summary>Ana ekranın Hangar sekmesi: gövdeyi verilen elemanın içine taşır.</summary>
        public void ShowIn(VisualElement parent)
        {
            if (View == null || hangar == null || _body == null || parent == null) return;
            if (_body.parent != parent) parent.Add(_body);
            _warning = null;
            if (_flux != null) _flux.Request();   // 75 (4.8; 53 C): sayfa açılınca reklam yüklensin
            if (_cards.Count == 0) Build();
            SetPage(_page);
            SetDie(Mathf.Min(_die, Mathf.Max(0, hangar.DiceCount - 1)));
        }

        // ------------------------------------------------------------------ 59: alt sekmeler

        public Page CurrentPage => _page;
        public StylePanel Style => _stylePanel;
        private bool StyleOn => style != null && style.Enabled && _pageStyle != null;

        private void OnTabFaces() => SetPage(Page.Faces, true);
        private void OnTabStyle() => SetPage(Page.Style, true);
        private void OnTabGoals() => SetPage(Page.Goals, true);

        /// <summary>Alt sekmeyi açar (FACES / MASTERY / GOALS).</summary>
        public void SetPage(Page page, bool animate = false)
        {
            if (page == Page.Style && !StyleOn) page = Page.Faces;
            if (page == Page.Goals && !GoalsOn) page = Page.Faces;
            bool changed = page != _page;
            _page = page;
            _warning = null;
            if (page == Page.Style && !_styleBuilt && StyleOn)
            {
                _stylePanel = new StylePanel(style, hangar, sfx, (t, snd) => Warn(t, snd), () => _warning = null);
                _stylePanel.Build(_pageStyle);
                _styleBuilt = true;
            }
            Show(_pageFaces, page == Page.Faces);
            Show(_pageStyle, page == Page.Style);
            Show(_pageGoals, page == Page.Goals);
            if (_tabFaces != null) _tabFaces.EnableInClassList("hangar__tab--on", page == Page.Faces);
            if (_tabStyle != null)
            {
                _tabStyle.style.display = StyleOn ? DisplayStyle.Flex : DisplayStyle.None;
                _tabStyle.EnableInClassList("hangar__tab--on", page == Page.Style);
            }
            if (_tabGoals != null)
            {
                _tabGoals.style.display = GoalsOn ? DisplayStyle.Flex : DisplayStyle.None;
                _tabGoals.EnableInClassList("hangar__tab--on", page == Page.Goals);
            }
            var shown = page == Page.Style ? _pageStyle : page == Page.Goals ? _pageGoals : _pageFaces;
            if (animate && changed && shown != null) UiMotion.Enter(shown, 1f, 0f, 10f, UiMotion.SheetMs, 0.4f);
            Refresh();
        }

        private static void Show(VisualElement e, bool on)
        {
            if (e != null) e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Gövdeyi kendi görünümüne geri koyar (sekmeden çıkınca).</summary>
        public void ReturnBody()
        {
            if (_body != null && _host != null && _body.parent != _host) _host.Add(_body);
        }

        // ------------------------------------------------------------------ kurulum

        private void Build()
        {
            _diceRow.Clear();
            _grid.Clear();
            _tabs.Clear();
            _cards.Clear();
            for (int i = 0; i < MaxDiceShown; i++)
            {
                int die = i;
                var t = new DieTab { Root = new Button(() => SetDie(die, true)) { text = "" } };
                t.Root.AddToClassList("die-tab");
                t.Root.AddToClassList("hangar__die");
                t.Letter = new Label(DieThrower.Label(i)) { pickingMode = PickingMode.Ignore };
                t.Letter.AddToClassList("die-tab__letter");
                t.Caption = new Label { pickingMode = PickingMode.Ignore };
                t.Caption.AddToClassList("die-tab__caption");
                t.Face = new VisualElement { pickingMode = PickingMode.Ignore };
                t.Face.AddToClassList("hangar__die-face");
                t.Root.Add(t.Face);
                t.Root.Add(t.Letter);
                t.Root.Add(t.Caption);
                _diceRow.Add(t.Root);
                _tabs.Add(t);
            }
            foreach (var f in hangar.Catalog) _grid.Add(MakeCard(f));
        }

        private VisualElement MakeCard(FaceConfig f)
        {
            var c = new FaceCard { Face = f, Root = new VisualElement() };
            c.Root.AddToClassList("hface");
            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.AddToClassList("hface__tile");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("hface__icon");
            if (f.icon != null) icon.style.backgroundImage = new StyleBackground(f.icon);
            tile.Add(icon);
            c.Root.Add(tile);
            c.Tag = new Label { pickingMode = PickingMode.Ignore };
            c.Tag.AddToClassList("hface__tag");
            c.Root.Add(c.Tag);
            var name = new Label(Loc.TU(f.displayName)) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("hface__name");
            c.Root.Add(name);
            c.Name = name;   // 64: dil değişince yeniden yazılır
            c.Button = new Button { text = "" };
            c.Button.AddToClassList("button");
            c.Button.AddToClassList("hface__button");
            c.Button.AddToClassList(UiRoot.CustomSoundClass);   // 31: alım / takma / uyarı sesi OnCard'da
            c.PriceIcon = Icon("flux", "hface__price-icon");
            c.Button.Add(c.PriceIcon);
            c.Price = new Label { pickingMode = PickingMode.Ignore };
            c.Price.AddToClassList("hface__price");
            c.Button.Add(c.Price);
            c.Button.clicked += () => OnCard(c);
            c.Root.Add(c.Button);
            _cards.Add(c);
            return c.Root;
        }

        private void SetDie(int die, bool animate = false)
        {
            int count = hangar != null ? hangar.DiceCount : 2;
            if (die >= count)
            {
                Warn(DieLockText(die));
                Refresh();
                return;
            }
            int prev = _die;
            _die = Mathf.Clamp(die, 0, Mathf.Max(0, count - 1));
            if (animate && prev != _die && _slot != null) UiMotion.Enter(_slot, 1f, 0f, 10f, UiMotion.SheetMs, 0.4f);
            Refresh();
        }

        /// <summary>Elde olmayan zar: hangi boss'un vereceği (Market'teki gibi).</summary>
        private string DieLockText(int die)
        {
            var c = run != null ? run.Campaign : null;
            int k = die - (hangar != null ? hangar.DiceCount : 2), given = 0;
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

        // ------------------------------------------------------------------ girdi

        private void OnCard(FaceCard c)
        {
            var f = c.Face;
            switch (hangar.Check(f))
            {
                case HangarBlock.Locked:
                {
                    int lv = hangar.UnlockLevel(f);
                    Warn(lv > 0 ? Loc.F("Clear LEVEL {0} to unlock {1}", lv, Loc.T(f.displayName)) : Loc.F("{0} is locked", Loc.T(f.displayName)));
                    break;
                }
                case HangarBlock.NotEnoughFlux:
                    Warn(Loc.T("Not enough Flux"), SfxId.NotEnough);
                    break;
                case HangarBlock.None:
                    if (hangar.Buy(f))
                    {
                        _warning = null;
                        if (sfx != null) sfx.Play(SfxId.HangarBuy);
                        Haptics.Play(HapticKind.Success);
                        Pulse(c.Root, "hface--bought");
                        if (hangar.Equipped(_die) == null) hangar.Equip(_die, f);   // boş yuvaya hemen takılır
                    }
                    break;
                case HangarBlock.Owned:
                    _warning = null;
                    if (hangar.Equipped(_die) == f)
                    {
                        hangar.Equip(_die, null);
                        if (sfx != null) sfx.Play(SfxId.Equip, 0.85f);
                    }
                    else
                    {
                        hangar.Equip(_die, f);
                        if (sfx != null) sfx.Play(SfxId.Equip);
                        Haptics.Play(HapticKind.Light);
                        Pulse(c.Root, "hface--bought");
                        if (_slot != null) UiMotion.Enter(_slot, 1.04f, 0f, 0f, UiMotion.SheetMs, 0.6f);
                    }
                    break;
            }
            Refresh();
        }

        /// <summary>75 (4.4): seçili zarın yuvasını yükselt.</summary>
        private void OnSlotUp()
        {
            if (hangar == null) return;
            switch (hangar.CheckSlot(_die))
            {
                case SlotBlock.Locked:
                    Warn(Loc.F("Clear LEVEL {0} to unlock slot level {1}", hangar.SlotUnlockLevel(hangar.SlotLevel(_die) + 1), hangar.SlotLevel(_die) + 1));
                    break;
                case SlotBlock.NotEnoughFlux:
                    Warn(Loc.T("Not enough Flux"), SfxId.NotEnough);
                    break;
                case SlotBlock.None:
                    if (hangar.UpgradeSlot(_die))
                    {
                        _warning = null;
                        if (sfx != null) sfx.Play(SfxId.HangarBuy);
                        Haptics.Play(HapticKind.Success);
                        Pulse(_slotRow, "hangar__slotlv--up");
                        if (_slot != null) UiMotion.Enter(_slot, 1.04f, 0f, 0f, UiMotion.SheetMs, 0.6f);
                    }
                    break;
            }
            Refresh();
        }

        private void OnRemove()
        {
            if (hangar == null || hangar.Equipped(_die) == null) return;
            hangar.Equip(_die, null);
            if (sfx != null) sfx.Play(SfxId.Equip, 0.85f);
            Refresh();
        }

        private void Pulse(VisualElement e, string cls)
        {
            if (e == null) return;
            e.AddToClassList(cls);
            e.schedule.Execute(() => e.RemoveFromClassList(cls)).ExecuteLater((long)(pulseSeconds * 1000f));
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
            if (View == null || hangar == null || run == null || _cards.Count == 0) return;
            int dice = hangar.DiceCount;
            if (_die >= dice) _die = Mathf.Max(0, dice - 1);
            for (int i = 0; i < _tabs.Count; i++)
            {
                var t = _tabs[i];
                bool owned = i < dice;
                var eq = owned ? hangar.Equipped(i) : null;
                t.Root.EnableInClassList("die-tab--on", owned && i == _die);
                t.Root.EnableInClassList("die-tab--locked", !owned);
                t.Caption.text = !owned ? Loc.T("LOCKED") : eq != null ? "" : Loc.T("EMPTY");
                t.Face.style.backgroundImage = eq != null && eq.icon != null ? new StyleBackground(eq.icon) : new StyleBackground(StyleKeyword.None);
                t.Face.style.display = eq != null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            var on = hangar.Equipped(_die);
            _slot.EnableInClassList("hangar__slot--empty", on == null);
            _slotIcon.style.backgroundImage = on != null && on.icon != null ? new StyleBackground(on.icon) : new StyleBackground(StyleKeyword.None);
            _slotName.text = on != null ? Loc.F("DICE {0}  ·  {1}", DieThrower.Label(_die), Loc.TU(on.displayName)) : Loc.F("DICE {0}  ·  EMPTY SLOT", DieThrower.Label(_die));
            // 75 (4.4): yuva seviyesi kalıcı yüzün başlangıç seviyesine eklenir (yüzün tavanını aşmaz)
            int bonus = hangar.SlotBonus(_die);
            int startLv = on != null ? Mathf.Min(on.MaxLevel, on.MarketLevel + bonus) : 0;
            _slotDesc.text = on != null ? UiText.KeepUnits(on.Describe(startLv)) + "\n"
                    + (bonus > 0 ? Loc.F("Starts on the dice at level {0} (Market {1} + slot {2}).", startLv, on.MarketLevel, bonus)
                                 : Loc.F("Starts on the dice at level {0} (Market).", on.MarketLevel))
                : Loc.F("Pick a face below. It replaces a Blank on dice {0} at the start of every level.", DieThrower.Label(_die));
            RefreshSlotLevel();
            _remove.style.display = on != null ? DisplayStyle.Flex : DisplayStyle.None;

            foreach (var c in _cards) RefreshCard(c, on);
            if (_page == Page.Style && _stylePanel != null) _stylePanel.Refresh();   // 59
            RefreshGoals();

            if (_flux != null && _page == Page.Faces) _flux.Refresh();
            // 75 (4.8, geliştirici: "O aşağıda mesela elinde 400 flux var falan yazmasına gerek yok"): alttaki ipucu satırı yok;
            // Flux / kristal üst çubukta görünüyor. Yalnız uyarı kısa bildirim olarak.
            bool warn = _warning != null && Time.unscaledTime < _warningUntil;
            _hint.text = warn ? _warning : "";
            _hint.style.display = warn ? DisplayStyle.Flex : DisplayStyle.None;
            _hint.EnableInClassList("market__hint--bad", warn);
        }

        protected override void OnLanguageChanged()
        {
            if (_styleBuilt && _stylePanel != null && _pageStyle != null) _stylePanel.Build(_pageStyle);   // 59: kart adları koddan
            RelabelGoals();
            foreach (var c in _cards) if (c.Name != null) c.Name.text = Loc.TU(c.Face.displayName);   // 64: yüz adları dil değişince
            if (BodyShown) Refresh();
        }

        // 59: GOALS
        private GoalsPanel _goalsPanel;
        private bool GoalsOn => goals != null && goals.GoalsEnabled && _pageGoals != null;
        public GoalsPanel Goals => _goalsPanel;

        private void RefreshGoals()
        {
            if (_page != Page.Goals || !GoalsOn) return;
            if (_goalsPanel == null)
            {
                _goalsPanel = new GoalsPanel(goals);
                _goalsPanel.Build(_pageGoals);
            }
            _goalsPanel.Refresh();
        }

        private void RelabelGoals()
        {
            if (_goalsPanel != null && _pageGoals != null) _goalsPanel.Build(_pageGoals);
        }


        /// <summary>75 (4.4): yuva seviyesi satırı: "YUVA SV 1/3 · SIRADAKİ: YÜZ +1 SEVİYE" + fiyat / kilit; en üstte düğme yok.</summary>
        private void RefreshSlotLevel()
        {
            if (_slotRow == null || hangar == null) return;
            int lv = hangar.SlotLevel(_die), max = HangarSystem.MaxSlotLevel;
            var block = hangar.CheckSlot(_die);
            _slotLvText.text = Loc.F("SLOT LV {0}/{1}", lv, max) + "  ·  "
                               + (block == SlotBlock.Max ? Loc.F("FACE +{0} LEVEL", lv - 1) : Loc.F("NEXT: FACE +{0} LEVEL", lv));
            _slotUp.style.display = block == SlotBlock.Max ? DisplayStyle.None : DisplayStyle.Flex;
            bool locked = block == SlotBlock.Locked;
            // kilitliyken kilit simgesi + açan seviyenin numarası ("SV 22" yuva seviyesiyle karışıyordu)
            _slotUpIcon.EnableInClassList("icon--flux", !locked);
            _slotUpIcon.EnableInClassList("icon--lock", locked);
            _slotUpText.text = locked ? hangar.SlotUnlockLevel(lv + 1).ToString() : hangar.SlotPrice(_die).ToString();
            _slotUp.EnableInClassList("button--primary", block == SlotBlock.None);
            _slotUp.EnableInClassList("hangar__slotlv-up--locked", locked);
            _slotUp.EnableInClassList("hangar__slotlv-up--poor", block == SlotBlock.NotEnoughFlux);
            _slotRow.EnableInClassList("hangar__slotlv--max", block == SlotBlock.Max);
        }

        private void RefreshCard(FaceCard c, FaceConfig onSelected)
        {
            var block = hangar.Check(c.Face);
            bool owned = block == HangarBlock.Owned;
            bool here = owned && onSelected == c.Face;
            int at = owned ? hangar.DieOf(c.Face) : -1;
            c.Root.EnableInClassList("hface--locked", block == HangarBlock.Locked);
            c.Root.EnableInClassList("hface--owned", owned);
            c.Root.EnableInClassList("hface--on", here);
            c.Root.EnableInClassList("hface--poor", block == HangarBlock.NotEnoughFlux);
            c.Tag.text = at >= 0 && !here ? Loc.F("ON {0}", DieThrower.Label(at)) : "";
            c.Tag.style.display = at >= 0 && !here ? DisplayStyle.Flex : DisplayStyle.None;
            bool price = block == HangarBlock.None || block == HangarBlock.NotEnoughFlux;
            c.PriceIcon.style.display = price ? DisplayStyle.Flex : DisplayStyle.None;
            if (block == HangarBlock.Locked)
            {
                int lv = hangar.UnlockLevel(c.Face);
                c.Price.text = lv > 0 ? Loc.F("LV {0}", lv) : Loc.T("LOCKED");
            }
            else if (price) c.Price.text = hangar.Price.ToString();
            else c.Price.text = Loc.T(here ? "EQUIPPED" : "EQUIP");
        }
    }
}
