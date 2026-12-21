using DiceSiege.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Oyunun ana arayüz belgesi (07, UI Toolkit; [UI]/MainUI). Kök dokunuşu engellemez: sadece görünen,
    /// dokunulabilir elemanlar yakalar. UiInput'a kaydolur, oyun girdisi arayüzün altındaki dokunuşu yok sayar.
    /// Ekranlar (DraftScreen, PrepPanel) kendi UXML'lerini bu belgenin köküne ekler. Stiller PanelSettings'in
    /// temasından gelir (Theme_Main.tss → Common/Draft/Prep.uss).
    /// 31: düğmelerin genel sesi buradan: her düğme tıkı UiClick; adında "back" / "close" geçen UiBack; alt menü sekmesi
    /// (nav__tab) UiTab. Kendi sesini çalan düğmeler <see cref="CustomSoundClass"/> sınıfını alır, burası çalmaz.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(-50)]   // UIDocument'tan (-100) sonra, ekranlardan önce
    public class UiRoot : MonoBehaviour
    {
        /// <summary>31: bu sınıftaki düğmeye genel tık sesi çalınmaz.</summary>
        public const string CustomSoundClass = "sfx-custom";

        private UIDocument _doc;
        private VisualElement _root;

        /// <summary>Test: çalınan genel düğme sesleri.</summary>
        public static int Clicks;

        private void OnEnable()
        {
            _doc = GetComponent<UIDocument>();
            _root = _doc.rootVisualElement;
            if (_root != null)
            {
                _root.pickingMode = PickingMode.Ignore;
                _root.RegisterCallback<ClickEvent>(OnClick);
            }
            UiInput.Register(_doc);
        }

        private void OnDisable()
        {
            if (_root != null) _root.UnregisterCallback<ClickEvent>(OnClick);
            UiInput.Unregister(_doc);
        }

        private static void OnClick(ClickEvent e) => PlayFor(e.target as VisualElement);

        /// <summary>Tıklanan elemanın düğmesine göre genel sesi çalar (test de çağırır). Çaldıysa true.</summary>
        public static bool PlayFor(VisualElement target)
        {
            Button button = null;
            for (var el = target; el != null; el = el.parent)
                if (el is Button b) { button = b; break; }
            if (button == null || !button.enabledInHierarchy || button.ClassListContains(CustomSoundClass)) return false;
            string n = button.name != null ? button.name.ToLowerInvariant() : "";
            SfxId id = button.ClassListContains("nav__tab") ? SfxId.UiTab
                     : n.Contains("back") || n.Contains("close") ? SfxId.UiBack
                     : SfxId.UiClick;
            Clicks++;
            Sfx.Emit(id);
            return true;
        }
    }
}
