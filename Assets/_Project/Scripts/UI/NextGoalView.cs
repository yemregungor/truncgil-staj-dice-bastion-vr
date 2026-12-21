using DiceSiege.Core;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 75 (4.1): \"SIRADAKİ\" bloğu (seviye sonu özeti ve menüdeki gezegen paneli): üstte küçük satır \"SIRADAKİ · SEVİYE 9 ·
    /// KALAN SEVİYE: 2\", altında ödül (kehribar), en altta önceki ödülden bu ödüle ilerleme çubuğu. Çubuk, animate açıksa bir
    /// önceki seviyenin yerinden yeni yerine dolar. Stiller Menu.uss → .next-goal*.
    /// </summary>
    public class NextGoalView
    {
        public readonly VisualElement Root;
        private readonly Label _caption, _reward;
        private readonly VisualElement _fill;
        private IVisualElementScheduledItem _anim;

        /// <summary>Kısa biçim (gezegen paneli): üst satır yok, ödül tek satırda "SIRADAKİ: …"; panelde yer az.</summary>
        public readonly bool Compact;

        public NextGoalView(string name, bool compact = false)
        {
            Compact = compact;
            Root = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            Root.AddToClassList("next-goal");
            _caption = new Label { pickingMode = PickingMode.Ignore };
            _caption.AddToClassList("next-goal__caption");
            _reward = new Label { pickingMode = PickingMode.Ignore };
            _reward.AddToClassList("next-goal__reward");
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("next-goal__track");
            _fill = new VisualElement { pickingMode = PickingMode.Ignore };
            _fill.AddToClassList("next-goal__fill");
            track.Add(_fill);
            Root.Add(_caption);
            Root.Add(_reward);
            Root.Add(track);
            Root.style.display = DisplayStyle.None;
            if (compact)
            {
                Root.AddToClassList("next-goal--compact");
                _caption.style.display = DisplayStyle.None;
            }
        }

        public bool Shown => Root.style.display == DisplayStyle.Flex;

        public void Hide() => Root.style.display = DisplayStyle.None;

        /// <summary>Bloğu doldurur; geçersizse gizler. animate: çubuk FillBefore'dan Fill'e (0,25 sn sonra, USS geçişiyle).</summary>
        public void Set(NextGoalInfo g, bool animate)
        {
            _anim?.Pause();
            if (!g.Valid) { Hide(); return; }
            _caption.text = Loc.F("NEXT · LEVEL {0}", g.TargetNumber) + "  ·  " + Loc.F("LEVELS LEFT: {0}", g.LevelsLeft);
            _reward.text = Compact ? Loc.F("NEXT: {0}", g.Reward) : g.Reward;
            Root.style.display = DisplayStyle.Flex;
            if (!animate)
            {
                _fill.EnableInClassList("next-goal__fill--anim", false);
                _fill.style.width = Length.Percent(g.Fill * 100f);
                return;
            }
            _fill.EnableInClassList("next-goal__fill--anim", false);
            _fill.style.width = Length.Percent(g.FillBefore * 100f);
            float to = g.Fill;
            _anim = Root.schedule.Execute(() =>
            {
                _fill.EnableInClassList("next-goal__fill--anim", true);
                _fill.style.width = Length.Percent(to * 100f);
            });
            _anim.ExecuteLater(250);
        }
    }
}
