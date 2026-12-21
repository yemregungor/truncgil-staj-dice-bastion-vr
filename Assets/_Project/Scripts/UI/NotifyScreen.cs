using DiceSiege.Core;
using DiceSiege.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 60 (Design Session #60, K4): bildirim izni için kendi kısa penceremiz. Android'in penceresinden önce neden sorulduğunu söyler:
    /// "Günlük ödüllerin hazır olunca haber verelim mi?" EVET → Android'in izin penceresi (<see cref="NotificationSystem.TurnOn"/>);
    /// ŞİMDİ DEĞİL → kapanır. Anı <see cref="NotificationSystem.PendingMoment"/> verir (Günlük penceresi bir ödül alınıp kapanınca;
    /// Üs Ayı boss'undan sonra); burada yalnız ana ekran sakinken açılır: başka pencere, FTUE işareti yok ve bu durum en az
    /// <see cref="calmSeconds"/> sürdü. En çok 2 kez (sayaç NotificationSystem'de). Android geri tuşu = ŞİMDİ DEĞİL.
    /// </summary>
    public class NotifyScreen : UiScreen
    {
        [SerializeField] private RunController run;
        [SerializeField] private FtueSystem ftue;
        [Tooltip("Ana ekran bu kadar sakin kalınca açılır (sn, gerçek zaman).")]
        [SerializeField] private float calmSeconds = 1f;

        public const int BackPriority = BackKey.SettingsPriority + 2;

        private Button _yes, _no;
        private UiScreen[] _screens;
        private float _calm;
        private NotificationSystem.Moment _moment;

        protected override string ViewName => "notify";
        protected override ShowMotion Motion => ShowMotion.Window;
        protected override VisualElement MotionCard => View?.Q(null, "menu__panel");

        // test
        public Button YesButton => _yes;
        public Button NoButton => _no;
        public NotificationSystem.Moment CurrentMoment => _moment;

        protected override void Bind(VisualElement v)
        {
            _yes = v.Q<Button>("notify-yes");
            _no = v.Q<Button>("notify-no");
            _yes.clicked += OnYes;
            _no.clicked += OnNo;
        }

        protected override void Unbind()
        {
            if (_yes != null) _yes.clicked -= OnYes;
            if (_no != null) _no.clicked -= OnNo;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            BackKey.Register(BackPriority, OnBack);
        }

        protected override void OnDisable()
        {
            BackKey.Unregister(OnBack);
            base.OnDisable();
        }

        private bool OnBack()
        {
            if (!IsShown) return false;
            OnNo();
            return true;
        }

        private void Update()
        {
            var n = NotificationSystem.Main;
            if (IsShown || View == null || n == null) return;
            if (!Calm())
            {
                _calm = 0f;
                return;
            }
            _calm += Time.unscaledDeltaTime;
            if (_calm < calmSeconds) return;
            var m = n.PendingMoment;
            if (m != NotificationSystem.Moment.None) Open(m);
        }

        /// <summary>Ana ekran sakin mi: menüde, başka pencere ve FTUE işareti yok.</summary>
        public bool Calm()
        {
            if (run == null || run.State != RunState.Menu) return false;
            if (ftue != null && !ftue.Calm) return false;
            if (_screens == null) _screens = GetComponents<UiScreen>();
            foreach (var s in _screens)
            {
                if (s == null || s == this || !s.IsShown) continue;
                if (s is ArenaListScreen || s is HudScreen) continue;
                return false;
            }
            return true;
        }

        /// <summary>Pencereyi açar (test de çağırır); an kullanılmış sayılır.</summary>
        public void Open(NotificationSystem.Moment m)
        {
            var n = NotificationSystem.Main;
            if (View == null || n == null || IsShown) return;
            _moment = m;
            n.MarkAsked(m);
            SetShown(true);
        }

        private void OnYes()
        {
            if (!IsShown) return;
            SetShown(false);
            _calm = 0f;
            if (NotificationSystem.Main != null) NotificationSystem.Main.TurnOn(_moment);
        }

        private void OnNo()
        {
            if (!IsShown) return;
            SetShown(false);
            _calm = 0f;
            if (NotificationSystem.Main != null) NotificationSystem.Main.Decline(_moment);
        }
    }
}
