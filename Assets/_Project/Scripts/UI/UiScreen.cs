using DiceSiege.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Ana arayüz belgesine (MainUI) eklenen bir ekranın ortak kısmı (12, 3b): UXML'i kökün altına kopyalar, güvenli alanı
    /// ("&lt;ad&gt;-safe") izler, gösterir / gizler. Gösterilen ekran öne gelir ve (tam ekransa) IMGUI debug yazılarını gizler.
    /// Alt sınıf elemanlarını Bind'de bulur, olaylarını OnEnable / OnDisable'da bağlar.
    /// <para>28 (K18): açılış / kapanış <see cref="UiMotion"/> ile yumuşak (<see cref="Motion"/>: tam ekran, pencere, yalnız fade).
    /// <see cref="IsShown"/> hemen değişir; görünüm kapanış bitince gizlenir.</para>
    /// <para>33 (K6): UXML'deki sabit metinler <see cref="Loc.Track"/> ile izlenir; dil değişince yenilenir ve
    /// <see cref="OnLanguageChanged"/> çağrılır (kodun yazdığı metinleri alt sınıf yeniler).</para>
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public abstract class UiScreen : MonoBehaviour
    {
        [SerializeField] private VisualTreeAsset layout;

        private VisualElement _view;

        /// <summary>Ekranın kök elemanı (UXML'deki "ViewName").</summary>
        protected VisualElement View => _view;
        public bool IsShown { get; private set; }

        /// <summary>UXML'deki kök elemanın adı (ör. "summary"); güvenli alan elemanı "summary-safe".</summary>
        protected abstract string ViewName { get; }
        /// <summary>Tam ekran: açıkken IMGUI debug yazıları gizli (HUD değil).</summary>
        protected virtual bool HidesDebug => true;

        /// <summary>28: açılış / kapanış hareketinin türü.</summary>
        protected enum ShowMotion { Screen, Window, Fade, None }

        /// <summary>28: Screen = fade + hafif büyüme (tam ekranlar); Window = karartma fade + içteki kart büyüyerek oturur;
        /// Fade = yalnız opaklık (HUD); None = anında.</summary>
        protected virtual ShowMotion Motion => ShowMotion.Screen;

        /// <summary>28: Window'da büyüyerek oturan kart (null ise yalnız karartma fade'i).</summary>
        protected virtual VisualElement MotionCard => null;

        protected virtual void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null || layout == null) return;
            layout.CloneTree(root);
            _view = root.Q(ViewName);
            if (_view == null)
            {
                Debug.LogError("[UI] " + name + ": '" + ViewName + "' not found in " + layout.name);
                return;
            }
            var safe = _view.Q(ViewName + "-safe");
            if (safe != null) UiSafeArea.Track(safe);
            Loc.Track(_view);   // 33
            Loc.Changed += OnLocChanged;
            Bind(_view);
            IsShown = false;
            UiMotion.Snap(_view, false);
        }

        protected virtual void OnDisable()
        {
            if (_view == null) return;
            Loc.Changed -= OnLocChanged;
            Unbind();
            UiCover.Set(this, false);
            UiMotion.Forget(_view);
            var card = MotionCard;
            if (card != null) UiMotion.Forget(card);
            _view.RemoveFromHierarchy();
            _view = null;
            IsShown = false;
        }

        /// <summary>Elemanları bul, düğmelere bağlan.</summary>
        protected abstract void Bind(VisualElement view);

        /// <summary>Düğme bağlarını çöz.</summary>
        protected virtual void Unbind() { }

        /// <summary>33: dil değişti; UXML metinleri yenilendi, koddan yazılanları alt sınıf yeniler.</summary>
        protected virtual void OnLanguageChanged() { }

        private void OnLocChanged()
        {
            if (_view == null) return;
            Loc.Refresh(_view);
            OnLanguageChanged();
        }

        /// <param name="instant">28: geçişsiz (ör. sahne kurulurken).</param>
        protected void SetShown(bool on, bool instant = false)
        {
            if (_view == null || on == IsShown) return;
            IsShown = on;
            if (on) _view.BringToFront();
            if (HidesDebug) UiCover.Set(this, on);
            var motion = instant ? ShowMotion.None : Motion;
            var card = motion == ShowMotion.Window ? MotionCard : null;
            switch (motion)
            {
                case ShowMotion.Screen:
                    if (on) UiMotion.Show(_view, 0.97f, 0f, 0f, UiMotion.EnterMs);
                    else UiMotion.Hide(_view, 0.985f, 0f, 0f, UiMotion.ExitMs);
                    break;
                case ShowMotion.Window:
                    if (on)
                    {
                        UiMotion.Show(_view, 1f, 0f, 0f, UiMotion.WindowMs);
                        if (card != null) UiMotion.Enter(card, 0.92f, 0f, 24f, UiMotion.WindowMs, 1f);
                    }
                    else
                    {
                        UiMotion.Hide(_view, 1f, 0f, 0f, UiMotion.ExitMs);
                        if (card != null) UiMotion.Exit(card, 0.96f, 0f, 12f, UiMotion.ExitMs, false);
                    }
                    break;
                case ShowMotion.Fade:
                    if (on) UiMotion.Show(_view, 1f, 0f, 0f, UiMotion.FadeMs);
                    else UiMotion.Hide(_view, 1f, 0f, 0f, UiMotion.ExitMs);
                    break;
                default:
                    UiMotion.Snap(_view, on);
                    var c = MotionCard;
                    if (c != null) UiMotion.Snap(c, true);
                    break;
            }
        }

        /// <summary>Yazılı bir elemana ikon (USS sınıfıyla boyanır: "icon icon--star").</summary>
        protected static VisualElement Icon(string kind, params string[] classes)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList("icon");
            e.AddToClassList("icon--" + kind);
            foreach (var c in classes) e.AddToClassList(c);
            return e;
        }

        /// <summary>3 yıldız (dolu / boş) satırı.</summary>
        protected static VisualElement Stars(int filled, string size)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("stars");
            if (!string.IsNullOrEmpty(size)) row.AddToClassList("stars--" + size);
            for (int i = 0; i < 3; i++) row.Add(Icon("star", "star", i < filled ? "star--on" : "star--off"));
            return row;
        }

        /// <summary>"m:ss".</summary>
        protected static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}
