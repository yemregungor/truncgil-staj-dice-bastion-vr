using System;
using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Economy;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 59 (Design Session #59, K1): Hangar'ın ikinci sekmesi. 75 (2.2): STYLE (kaplama / iz / nişan rengi) kaldırıldı; sekme
    /// yalnız FACE MASTERY (kullanım + kristal) kartlarını gösterir ("MASTERY"). Kartlar Hangar'ın yüz kartlarıyla aynı görünüşte
    /// (hface). Mantık StyleSystem'de; bu sınıf yalnız kurar ve yeniler (HangarScreen çağırır).
    /// </summary>
    public class StylePanel
    {
        private class Card
        {
            public FaceConfig Face;      // ustalık kartı
            public VisualElement Root, PriceIcon;
            public Label Tag, Price;
            public Button Button;
        }

        private readonly StyleSystem _style;
        private readonly HangarSystem _hangar;
        private readonly Sfx _sfx;
        private readonly Action<string, SfxId> _warn;
        private readonly Action _clearWarning;

        private readonly List<Card> _cards = new List<Card>(16);

        public StylePanel(StyleSystem style, HangarSystem hangar, Sfx sfx, Action<string, SfxId> warn, Action clearWarning)
        {
            _style = style;
            _hangar = hangar;
            _sfx = sfx;
            _warn = warn;
            _clearWarning = clearWarning;
        }

        /// <summary>Ustalık kartının düğmesi (test).</summary>
        public Button MasteryButtonOf(FaceConfig f)
        {
            foreach (var c in _cards) if (c.Face == f) return c.Button;
            return null;
        }

        public void Build(VisualElement page)
        {
            page.Clear();
            _cards.Clear();
            var scroll = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden
            };
            scroll.AddToClassList("market__scroll");
            scroll.AddToClassList("hangar__scroll");
            page.Add(scroll);

            if (_style.MasteryTiers > 0 && _hangar != null)
            {
                scroll.Add(Header("FACE MASTERY", "Use a face in runs, then master it with crystals. Looks only."));
                var grid = Grid();
                foreach (var f in _hangar.Catalog) if (f != null) grid.Add(MakeMasteryCard(f));
                scroll.Add(grid);
            }
        }

        private static VisualElement Header(string title, string sub)
        {
            var h = new VisualElement { pickingMode = PickingMode.Ignore };
            h.AddToClassList("hstyle__section");
            var t = new Label(title) { pickingMode = PickingMode.Ignore };   // Loc.Track sabit metinleri UXML'den izler; koddan Loc.T
            t.text = Loc.T(title);
            t.userData = title;
            t.AddToClassList("hstyle__section-title");
            h.Add(t);
            if (!string.IsNullOrEmpty(sub))
            {
                var s = new Label(Loc.T(sub)) { pickingMode = PickingMode.Ignore, userData = sub };
                s.AddToClassList("hstyle__section-sub");
                h.Add(s);
            }
            return h;
        }

        private static VisualElement Grid()
        {
            var g = new VisualElement();
            g.AddToClassList("hangar__grid");
            return g;
        }

        private VisualElement MakeMasteryCard(FaceConfig f)
        {
            var c = new Card { Face = f, Root = new VisualElement() };
            c.Root.AddToClassList("hface");
            c.Root.AddToClassList("hstyle");
            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.AddToClassList("hface__tile");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("hface__icon");
            if (f.icon != null) icon.style.backgroundImage = new StyleBackground(f.icon);
            tile.Add(icon);
            c.Root.Add(tile);
            c.Tag = new Label { pickingMode = PickingMode.Ignore };
            c.Tag.AddToClassList("hface__tag");
            c.Tag.AddToClassList("hstyle__tier");
            c.Root.Add(c.Tag);
            var name = new Label(Loc.TU(f.displayName)) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("hface__name");
            c.Root.Add(name);
            c.Button = MakeButton(c, "crystal");
            c.Button.clicked += () => OnMastery(c);
            c.Root.Add(c.Button);
            _cards.Add(c);
            return c.Root;
        }

        private static Button MakeButton(Card c, string currency)
        {
            var b = new Button { text = "" };
            b.AddToClassList("button");
            b.AddToClassList("hface__button");
            b.AddToClassList(UiRoot.CustomSoundClass);
            c.PriceIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            c.PriceIcon.AddToClassList("icon");
            c.PriceIcon.AddToClassList("icon--" + currency);
            c.PriceIcon.AddToClassList("hface__price-icon");
            b.Add(c.PriceIcon);
            c.Price = new Label { pickingMode = PickingMode.Ignore };
            c.Price.AddToClassList("hface__price");
            b.Add(c.Price);
            return b;
        }

        // ------------------------------------------------------------------ girdi

        private void OnMastery(Card c)
        {
            var f = c.Face;
            if (_hangar != null && !_hangar.IsUnlocked(f))
            {
                int lv = _hangar.UnlockLevel(f);
                _warn(lv > 0 ? Loc.F("Clear LEVEL {0} to unlock {1}", lv, Loc.T(f.displayName)) : Loc.F("{0} is locked", Loc.T(f.displayName)), SfxId.Locked);
                return;
            }
            if (!_style.NextMastery(f, out int uses, out int crystals))
            {
                _warn(Loc.F("{0} is fully mastered", Loc.T(f.displayName)), SfxId.Locked);
                return;
            }
            int have = _style.UsesOf(f);
            if (have < uses)
            {
                _warn(Loc.F("Use {0} {1} more times in runs", Loc.T(f.displayName), uses - have), SfxId.Locked);
                return;
            }
            if (_style.Crystals < crystals)
            {
                _warn(Loc.T("Not enough crystals"), SfxId.NotEnough);
                return;
            }
            if (_style.Master(f))
            {
                _clearWarning();
                if (_sfx != null) _sfx.Play(SfxId.HangarBuy);
                Haptics.Play(HapticKind.Success);
                Pulse(c.Root);
            }
            Refresh();
        }

        private static void Pulse(VisualElement e)
        {
            if (e == null) return;
            e.AddToClassList("hface--bought");
            e.schedule.Execute(() => e.RemoveFromClassList("hface--bought")).ExecuteLater(140);
        }

        // ------------------------------------------------------------------ görünüm

        public void Refresh()
        {
            foreach (var c in _cards) RefreshMastery(c);
        }

        private void RefreshMastery(Card c)
        {
            var f = c.Face;
            int tier = _style.MasteryOf(f);
            bool unlocked = _hangar == null || _hangar.IsUnlocked(f);
            string tag = tier > 0 ? new string('\u2605', tier) : "";   // ustalık: mor rozette yıldız (kart seviyesi Roma rakamıyla karışmasın)
            if (!unlocked)
            {
                int lv = _hangar.UnlockLevel(f);
                Set(c, true, false, false, false, false, lv > 0 ? Loc.F("LV {0}", lv) : Loc.T("LOCKED"), tag);
                return;
            }
            if (!_style.NextMastery(f, out int uses, out int crystals))
            {
                Set(c, false, true, true, false, false, Loc.T("MASTERED"), tag);
                return;
            }
            int have = _style.UsesOf(f);
            if (have < uses)
            {
                Set(c, false, true, false, false, false, have + "/" + uses, tag);
                c.Root.AddToClassList("hstyle--progress");
                return;
            }
            c.Root.RemoveFromClassList("hstyle--progress");
            Set(c, false, false, false, _style.Crystals < crystals, true, crystals.ToString(), tag);
        }

        private static void Set(Card c, bool locked, bool owned, bool on, bool poor, bool showIcon, string price, string tag)
        {
            c.Root.EnableInClassList("hface--locked", locked);
            c.Root.EnableInClassList("hface--owned", owned && !on);
            c.Root.EnableInClassList("hface--on", on);
            c.Root.EnableInClassList("hface--poor", poor);
            c.PriceIcon.style.display = showIcon ? DisplayStyle.Flex : DisplayStyle.None;
            c.Price.text = price;
            c.Tag.text = tag;
            c.Tag.style.display = string.IsNullOrEmpty(tag) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>Dil değişince bölüm başlıkları (koddan yazıldıkları için Loc.Track izlemez).</summary>
        public void Relabel(VisualElement page)
        {
            page.Query<Label>(null, "hstyle__section-title").ForEach(l => { if (l.userData is string s) l.text = Loc.T(s); });
            page.Query<Label>(null, "hstyle__section-sub").ForEach(l => { if (l.userData is string s) l.text = Loc.T(s); });
        }
    }
}
