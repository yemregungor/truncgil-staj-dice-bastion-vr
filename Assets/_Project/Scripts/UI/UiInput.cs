using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Dokunuş bir arayüz elemanının üstünde mi (07). Oyun girdisi (zar atma) eski Input Manager'ı okuduğu için
    /// arayüze yapılan dokunuşu da görür; bu sınıfla onu yok sayar. Belgeler UiRoot ile kaydolur.
    /// </summary>
    public static class UiInput
    {
        private static readonly List<UIDocument> Docs = new List<UIDocument>(4);

        public static void Register(UIDocument d)
        {
            if (d != null && !Docs.Contains(d)) Docs.Add(d);
        }

        public static void Unregister(UIDocument d) => Docs.Remove(d);

        /// <summary>Ekran noktası (Input.mousePosition: y alttan) dokunulabilir bir arayüz elemanının üstünde mi.</summary>
        public static bool IsPointerOverUI(Vector2 screen)
        {
            for (int i = 0; i < Docs.Count; i++)
            {
                var d = Docs[i];
                if (d == null || !d.isActiveAndEnabled) continue;
                var root = d.rootVisualElement;
                var panel = root != null ? root.panel : null;
                if (panel == null) continue;
                Vector2 p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
                var picked = panel.Pick(p);
                if (picked != null && picked != root && picked != panel.visualTree) return true;
            }
            return false;
        }
    }
}
