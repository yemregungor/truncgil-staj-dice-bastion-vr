using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Güvenli alan (çentik, yuvarlak köşe, hareket çubuğu, 07): Screen.safeArea panel birimine çevrilip
    /// verilen elemana iç boşluk olarak uygulanır. Boyut ya da güvenli alan değişince yenilenir.
    /// Elemanın kendi tasarım boşluğu bir iç elemanda olmalı (bu değerin üstüne yazılır).
    /// </summary>
    public static class UiSafeArea
    {
        public static void Track(VisualElement e)
        {
            if (e == null) return;
            e.RegisterCallback<GeometryChangedEvent>(_ => Apply(e));
            e.schedule.Execute(() => Apply(e)).Every(500);   // yön değişimi, bölünmüş ekran
        }

        public static void Apply(VisualElement e)
        {
            var panel = e.panel;
            if (panel == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = Screen.safeArea;
            // Screen: y alttan; panel: y üstten
            Vector2 min = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(safe.xMin, Screen.height - safe.yMax));
            Vector2 max = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(safe.xMax, Screen.height - safe.yMin));
            Vector2 full = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(Screen.width, Screen.height));
            Set(e, min.x, min.y, full.x - max.x, full.y - max.y);
        }

        private static void Set(VisualElement e, float left, float top, float right, float bottom)
        {
            // aynı değeri yeniden yazmak yeni yerleşim ve yeni GeometryChanged doğurmasın
            var s = e.style;
            if (!Same(s.paddingLeft, left)) s.paddingLeft = left;
            if (!Same(s.paddingTop, top)) s.paddingTop = top;
            if (!Same(s.paddingRight, right)) s.paddingRight = right;
            if (!Same(s.paddingBottom, bottom)) s.paddingBottom = bottom;
        }

        private static bool Same(StyleLength current, float v) =>
            current.keyword == StyleKeyword.Undefined && Mathf.Abs(current.value.value - v) < 0.5f;
    }
}
