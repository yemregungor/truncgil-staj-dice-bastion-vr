using System;
using DiceSiege.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 50 (Design Session #50, K1): ilk açılışın brifingi. Boş kayıtla Level 1 başlarken, tanıtım kartından önce 3 kısa ekran
    /// (Komuta'nın sesi): üs, Çekirdek, zarlar. Oyun sahnesinin üstünde, hafif karartmayla; süre durur (timeScale 0), zar atılmaz.
    /// Ekrana ya da İLERİ'ye dokununca sıradaki sayfa; ATLA ve Android geri tuşu bitirir. Sayfa değişince FtueSystem haberdar
    /// edilir (FtueOverlay'in işareti Çekirdek'i ve A zarını gösterir). Bitince süre geri gelir, FtueSystem'e haber verilir.
    /// 51 (K11): aynı pencere Hangar'ın ilk açılışındaki kalıcı yüz anlatımında da kullanılır (üst yazı ve son düğme parametre).
    /// </summary>
    public class BriefingScreen : UiScreen
    {
        /// <summary>Bir sayfa: başlık ve iki kısa cümle (İngilizce; Loc'tan geçer).</summary>
        public struct Page
        {
            public string Title, Text;
            public Page(string title, string text)
            {
                Title = title;
                Text = text;
            }
        }

        /// <summary>Geri tuşunda her pencereden önce (BackKey).</summary>
        private const int BackPriority = 99;

        private Label _kicker, _title, _text;
        private VisualElement _pips;
        private Button _skip, _next;
        private Page[] _pages;
        private int _index;
        private Action<int> _pageChanged;
        private Action<bool> _done;
        private float _scaleBefore = 1f;
        private string _kickerKey = "COMMAND", _lastKey = "DEFEND!";   // 51 (K11)

        protected override string ViewName => "brief";
        protected override ShowMotion Motion => ShowMotion.Fade;

        /// <summary>Test: açık sayfa, sayfa sayısı, yazılar, düğmeler.</summary>
        public int PageIndex => _index;
        public int PageCount => _pages != null ? _pages.Length : 0;
        public string TitleText => _title != null ? _title.text : null;
        public string BodyText => _text != null ? _text.text : null;
        public Button NextButton => _next;
        public Button SkipButton => _skip;
        public VisualElement Panel => View != null ? View.Q("brief-panel") : null;

        protected override void Bind(VisualElement v)
        {
            _kicker = v.Q<Label>("brief-kicker");
            _title = v.Q<Label>("brief-title");
            _text = v.Q<Label>("brief-text");
            _pips = v.Q("brief-pips");
            _skip = v.Q<Button>("brief-skip");
            _next = v.Q<Button>("brief-next");
            _skip.clicked += OnSkip;
            _next.clicked += Next;
            v.RegisterCallback<ClickEvent>(OnTap);
        }

        protected override void Unbind()
        {
            if (_skip != null) _skip.clicked -= OnSkip;
            if (_next != null) _next.clicked -= Next;
            if (View != null) View.UnregisterCallback<ClickEvent>(OnTap);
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

        /// <summary>
        /// Brifingi açar: süre durur. <paramref name="pageChanged"/> her sayfada (0'dan), <paramref name="done"/> bitince (atlandı mı).
        /// <paramref name="kicker"/> üst yazı, <paramref name="lastButton"/> son sayfanın düğmesi (İngilizce; Loc'tan geçer; 51 K11).
        /// </summary>
        public void Open(Page[] pages, Action<int> pageChanged, Action<bool> done, string kicker = "COMMAND", string lastButton = "DEFEND!")
        {
            if (View == null || pages == null || pages.Length == 0)
            {
                done?.Invoke(false);
                return;
            }
            _pages = pages;
            _kickerKey = string.IsNullOrEmpty(kicker) ? "COMMAND" : kicker;
            _lastKey = string.IsNullOrEmpty(lastButton) ? "DEFEND!" : lastButton;
            _pageChanged = pageChanged;
            _done = done;
            _index = 0;
            if (!IsShown) _scaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            Fill();
            SetShown(true);
            Sfx.Emit(SfxId.IntroCard);
        }

        /// <summary>Sıradaki sayfa; sonuncudaysa biter.</summary>
        public void Next()
        {
            if (!IsShown || _pages == null) return;
            if (_index >= _pages.Length - 1)
            {
                Finish(false);
                return;
            }
            _index++;
            Sfx.Emit(SfxId.UiClick);
            Fill();
        }

        /// <summary>Koşu bitti / menüye dönüldü: geri çağırmadan kapanır (süreye dokunmaz; EnterMenu / BeginRun yazar).</summary>
        public void Cancel()
        {
            if (!IsShown) return;
            _done = null;
            _pageChanged = null;
            SetShown(false, true);
        }

        protected override void OnLanguageChanged()
        {
            if (IsShown) Fill();
        }

        private void Fill()
        {
            var p = _pages[_index];
            _kicker.text = Loc.T(_kickerKey);
            _title.text = Loc.TU(p.Title);
            _text.text = Loc.T(p.Text);
            bool last = _index >= _pages.Length - 1;
            _next.text = Loc.T(last ? _lastKey : "NEXT");
            _skip.text = Loc.T("SKIP");
            _skip.style.display = last ? DisplayStyle.None : DisplayStyle.Flex;
            _pips.Clear();
            for (int i = 0; i < _pages.Length; i++)
            {
                var pip = new VisualElement { pickingMode = PickingMode.Ignore };
                pip.AddToClassList("brief__pip");
                pip.EnableInClassList("brief__pip--on", i == _index);
                _pips.Add(pip);
            }
            _pageChanged?.Invoke(_index);
        }

        private void OnSkip() => Finish(true);

        private void Finish(bool skipped)
        {
            if (!IsShown) return;
            SetShown(false);
            if (Time.timeScale <= 0f) Time.timeScale = _scaleBefore;
            var d = _done;
            _done = null;
            _pageChanged = null;
            d?.Invoke(skipped);
        }

        /// <summary>Ekranın boş bir yerine dokunmak da ilerletir (düğmeler kendi işini yapar).</summary>
        private void OnTap(ClickEvent e)
        {
            for (var el = e.target as VisualElement; el != null; el = el.parent)
                if (el is Button) return;
            Next();
        }

        private bool OnBack()
        {
            if (!IsShown) return false;
            Finish(true);
            return true;
        }
    }
}
