using DiceSiege.Core;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Economy;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Dükkan ekranı (14, Design Session #12, karar 3–4; GDD 6.2): draft'tan sonra, süre durmuşken. Üstte altın, 3 kart
    /// (REPAIR / FACE / POWER), her kartın altında fiyat düğmesi (pul + fiyat). Altın yetmeyen kart soluk, dokununca
    /// "Not enough gold"; kale tam canlıyken onarım kapalı ("FULL"). Face kartı alınınca draft ekranı tek kartla açılır,
    /// yerleştirince dükkana dönülür. Continue: hazırlık. Mantık ShopController'da; bu sınıf gösterir ve girdiyi iletir.
    /// Kart gövdesi draft kartıyla aynı stil (Draft.uss: .card), dükkana özgü kısımlar Shop.uss.
    /// 21 (Design Session #21): başlık "Supply Drop" (geliştirici); REPAIR / POWER kartında renkli karo + ikon (USS) ve altında büyük
    /// değer (+30, +10%), FACE kartında yüz ikonu.
    /// </summary>
    public class ShopScreen : UiScreen
    {
        private static readonly string[] KindClass = { "repair", "face", "power" };
        private static readonly string[] KindTitle = { "REPAIR", "FACE", "POWER" };

        [SerializeField] private ShopController shop;
        [Tooltip("Uyarı yazısının süresi (sn, gerçek zaman).")]
        [SerializeField] private float warningSeconds = 1.6f;
        [Tooltip("Alınan kartın ve altın göstergesinin zıplama süresi (sn, gerçek zaman).")]
        [SerializeField] private float pulseSeconds = 0.14f;

        private class Card
        {
            public VisualElement Root, Icon;
            public Label Band, Glyph, Name, Tag, Desc, Price;
            public Button Buy;
        }

        private Label _wave, _gold, _hint;
        private VisualElement _goldChip, _cards;
        private Button _continue;
        private readonly Card[] _cardEls = new Card[ShopController.ItemCount];
        private string _warning;
        private float _warningUntil;

        protected override string ViewName => "shop";

        /// <summary>30 (ilk açılış): scrap göstergesi (ilk dükkanda işaret).</summary>
        public VisualElement GoldChip => _goldChip;

        /// <summary>28: karartma fade'i + içerik büyüyerek oturur.</summary>
        protected override ShowMotion Motion => ShowMotion.Window;
        protected override VisualElement MotionCard => View?.Q(null, "shop__content");

        // ------------------------------------------------------------------ kurulum

        protected override void Bind(VisualElement v)
        {
            _wave = v.Q<Label>("shop-wave");
            _gold = v.Q<Label>("shop-gold");
            _goldChip = v.Q("shop-gold-chip");
            _hint = v.Q<Label>("shop-hint");
            _cards = v.Q("shop-cards");
            _continue = v.Q<Button>("shop-continue");
            _continue.clicked += OnContinue;
            BuildCards();
        }

        protected override void Unbind()
        {
            if (_continue != null) _continue.clicked -= OnContinue;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (shop == null) return;
            shop.Opened += OnShopChanged;
            shop.Changed += OnShopChanged;
            shop.Closed += OnShopChanged;
            shop.Bought += OnBought;
            Sync();
        }

        protected override void OnDisable()
        {
            if (shop != null)
            {
                shop.Opened -= OnShopChanged;
                shop.Changed -= OnShopChanged;
                shop.Closed -= OnShopChanged;
                shop.Bought -= OnBought;
            }
            base.OnDisable();
        }

        private void BuildCards()
        {
            _cards.Clear();
            for (int i = 0; i < ShopController.ItemCount; i++)
            {
                var c = new Card { Root = new VisualElement() };
                c.Root.AddToClassList("card");
                c.Root.AddToClassList("shop-card");
                c.Root.AddToClassList("shop-card--" + KindClass[i]);

                var band = new Label(Loc.T(KindTitle[i])) { pickingMode = PickingMode.Ignore };
                band.AddToClassList("card__band");
                band.AddToClassList("shop-band--" + KindClass[i]);
                c.Root.Add(band);
                c.Band = band;

                var body = new VisualElement { pickingMode = PickingMode.Ignore };
                body.AddToClassList("card__body");
                var tile = new VisualElement { pickingMode = PickingMode.Ignore };
                tile.AddToClassList("shop-card__tile");
                c.Icon = new VisualElement { pickingMode = PickingMode.Ignore };
                c.Icon.AddToClassList("card__icon");
                tile.Add(c.Icon);
                c.Glyph = new Label { pickingMode = PickingMode.Ignore };
                c.Glyph.AddToClassList("shop-card__big");
                c.Name = new Label { pickingMode = PickingMode.Ignore };
                c.Name.AddToClassList("card__name");
                c.Tag = new Label { pickingMode = PickingMode.Ignore };
                c.Tag.AddToClassList("card__tag");
                c.Desc = new Label { pickingMode = PickingMode.Ignore };
                c.Desc.AddToClassList("card__desc");
                body.Add(tile);
                body.Add(c.Glyph);
                body.Add(c.Name);
                body.Add(c.Tag);
                body.Add(c.Desc);
                c.Root.Add(body);

                // fiyat düğmesi: pul + fiyat
                c.Buy = new Button { text = "" };
                c.Buy.AddToClassList("button");
                c.Buy.AddToClassList("button--primary");
                c.Buy.AddToClassList("shop-card__buy");
                c.Buy.AddToClassList(UiRoot.CustomSoundClass);   // 31: alım (ShopController) / uyarı sesi
                c.Buy.Add(Icon("coin", "shop-card__coin"));
                c.Price = new Label { pickingMode = PickingMode.Ignore };
                c.Price.AddToClassList("shop-card__price");
                c.Buy.Add(c.Price);
                var item = (ShopItem)i;
                c.Buy.clicked += () => OnBuy(item);
                c.Root.Add(c.Buy);

                _cards.Add(c.Root);
                _cardEls[i] = c;
            }
        }

        // ------------------------------------------------------------------ olaylar

        private void OnShopChanged(ShopController s) => Sync();

        private void Sync()
        {
            if (View == null || shop == null) return;
            bool show = shop.IsShowing;
            if (show) Refresh();
            else _warning = null;
            SetShown(show);
        }

        private void OnBought(ShopController s, ShopItem item)
        {
            _warning = null;
            Pulse(_cardEls[(int)item].Root, "shop-card--bought");
            Pulse(_goldChip, "shop__gold--pulse");
        }

        private void OnBuy(ShopItem item)
        {
            switch (shop.Check(item))
            {
                case ShopBlock.None: shop.Buy(item); break;
                case ShopBlock.NotEnoughGold: Warn(Loc.T("Not enough scrap")); break;
                case ShopBlock.FullHealth: Warn(Loc.T("Core is at full health")); break;
            }
            Refresh();
        }

        private void OnContinue() => shop.Continue();

        private void Pulse(VisualElement e, string cls)
        {
            if (e == null) return;
            e.AddToClassList(cls);
            e.schedule.Execute(() => e.RemoveFromClassList(cls)).ExecuteLater((long)(pulseSeconds * 1000f));
        }

        private void Warn(string text)
        {
            Sfx.Emit(SfxId.NotEnough);   // 31
            _warning = text;
            _warningUntil = Time.unscaledTime + warningSeconds;
            View.schedule.Execute(Refresh).ExecuteLater((long)(warningSeconds * 1000f) + 50);
        }

        // ------------------------------------------------------------------ görünüm

        private void Refresh()
        {
            if (View == null || shop == null || !shop.IsShowing) return;
            var wallet = shop.Wallet;
            _wave.text = Loc.F("WAVE {0} CLEARED", shop.Wave);
            _gold.text = wallet != null ? wallet.Gold.ToString() : "0";

            for (int i = 0; i < ShopController.ItemCount; i++)
            {
                // 53 (D): kart başlığı bir kez kuruluyordu; oyun içinde dil değişince eski dilde kalıyordu
                if (_cardEls[i].Band != null) _cardEls[i].Band.text = Loc.T(KindTitle[i]);
                RefreshCard(_cardEls[i], (ShopItem)i);
            }

            bool warn = _warning != null && Time.unscaledTime < _warningUntil;
            _hint.text = warn ? _warning : Loc.T("Tap a price to buy. Prices rise with each purchase.");
            _hint.EnableInClassList("shop__hint--bad", warn);
        }

        private void RefreshCard(Card c, ShopItem item)
        {
            var cfg = shop.Config;
            var block = shop.Check(item);
            c.Price.text = block == ShopBlock.FullHealth ? Loc.T("FULL")
                : item == ShopItem.FaceCard && shop.FreeFaceCardsLeft > 0 ? Loc.T("FREE")   // 14: meta
                : shop.Price(item).ToString();
            c.Root.EnableInClassList("shop-card--poor", block == ShopBlock.NotEnoughGold);
            c.Root.EnableInClassList("shop-card--off", block == ShopBlock.FullHealth || block == ShopBlock.NoCard);
            c.Buy.SetEnabled(block == ShopBlock.None || block == ShopBlock.NotEnoughGold || block == ShopBlock.FullHealth);

            switch (item)
            {
                case ShopItem.Repair:
                {
                    var castle = shop.Castle;
                    SetGlyph(c, "+" + cfg.repairAmount.ToString("0"));
                    c.Name.text = Loc.T("Repair");
                    c.Tag.text = castle != null ? Loc.F("CORE {0:0}/{1:0}", castle.Hp, castle.MaxHp) : "";
                    c.Tag.EnableInClassList("card__tag--owned", false);
                    c.Desc.text = Loc.F("+{0} core HP", cfg.repairAmount.ToString("0"));
                    break;
                }
                case ShopItem.FaceCard:
                {
                    var face = shop.OfferedFace;
                    int level = face != null ? face.MarketLevel : 1;   // 64: yüz Market seviyesiyle gelir
                    c.Icon.style.backgroundImage = face != null && face.icon != null ? new StyleBackground(face.icon) : new StyleBackground();
                    c.Glyph.text = face != null && face.icon != null ? "" : face != null ? Loc.T(face.displayName).Substring(0, 1) : "?";
                    c.Glyph.style.color = face != null ? face.color : Color.white;
                    c.Glyph.style.display = c.Glyph.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                    c.Name.text = face != null ? Loc.T(face.displayName) : Loc.T("Face");
                    int owned = CountOnDice(face);
                    c.Tag.text = owned > 0 ? Loc.F("ON DICE x{0}", owned) : Loc.T("NEW");
                    c.Tag.EnableInClassList("card__tag--owned", owned > 0);
                    c.Desc.text = face != null ? UiText.KeepUnits(face.Describe(level)) : "";   // 32: "2 s" bölünmez
                    break;
                }
                default:
                {
                    float power = shop.Boosts != null ? shop.Boosts.DicePower : 1f;
                    int step = Mathf.RoundToInt(cfg.powerStep * 100f);
                    int now = Mathf.RoundToInt((power - 1f) * 100f);
                    SetGlyph(c, Loc.F("+{0}%", step));
                    c.Name.text = Loc.T("Dice power");
                    c.Tag.text = now > 0 ? Loc.F("NOW +{0}%", now) : Loc.T("THIS RUN");
                    c.Tag.EnableInClassList("card__tag--owned", now > 0);
                    c.Desc.text = Loc.F("+{0}% damage\nImpact and faces", step);
                    break;
                }
            }
        }

        /// <summary>REPAIR / POWER: ikon USS'ten (satır içi stil temizlenir), altında büyük değer (rengi USS'te).</summary>
        private static void SetGlyph(Card c, string text)
        {
            c.Icon.style.backgroundImage = StyleKeyword.Null;
            c.Glyph.text = text;
            c.Glyph.style.color = StyleKeyword.Null;
            c.Glyph.style.display = DisplayStyle.Flex;
        }

        private int CountOnDice(FaceConfig face)
        {
            int n = 0;
            var thrower = shop.Draft != null ? shop.Draft.Thrower : null;
            for (int d = 0; face != null && thrower != null && d < thrower.Count; d++)
            {
                var f = thrower.FacesAt(d);
                for (int s = 0; f != null && s < DieFaces.SlotCount; s++)
                    if (f.Face(s) == face) n++;
            }
            return n;
        }
    }
}
