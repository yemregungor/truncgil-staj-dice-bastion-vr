using System;
using DiceSiege.Core;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace DiceSiege.UI
{
    /// <summary>
    /// 69 (Design Session #1, K1–K3; geliştirici: "direkt oyunun içinde nasıl oynandığını gösteren bir mini kart ama zarı falan
    /// atacak", "Şu anki tutorial biraz fazla metin içeriyor gibi"): oyunun kendi görüntüsünden kısa döngü videolu kart.
    /// <list type="bullet">
    /// <item><b>Oynanış</b> (Level 1 başında, yeni oyuncu; 3 sayfalık brifingin yerine): parmak zarı geri çeker, bırakır, zar
    /// sürüye düşer, robotlar patlar. Metin yok; yalnız NASIL OYNANIR başlığı (video oyunun kendisiyle karışmasın) ve OYNA.</item>
    /// <item><b>Kontrollü / Serbest</b> (Level 1'in ilk draft'ından sonra): aynı zar önce kısa çekişle (yüz korunur, Plasma Blast
    /// patlar), sonra uzun çekişle (yüz rastgele). Altındaki satır videonun zamanına göre değişir.</item>
    /// </list>
    /// Açıkken süre durur (video gerçek zamanla akar), zar atılmaz. Düğme, ekrana dokunmak (en az <see cref="MinShowSeconds"/>
    /// sonra) ya da Android geri tuşu kapatır. Videolar <c>Assets/_Project/Video/</c>'da (600 px, H.264, sessiz, ~250 KB).
    /// </summary>
    public class VideoCardScreen : UiScreen
    {
        public enum Kind { Gameplay, SteadyWild }

        [SerializeField] private VideoClip gameplayClip;
        [SerializeField] private VideoClip steadyWildClip;
        [Tooltip("Kontrollü / Serbest videosunda Serbest kısmının başladığı an (sn).")]
        [SerializeField] private float wildFrom = 2.2f;

        /// <summary>72: oynanış videosunda üst yüzün patladığı an (sn); öncesinde "zar çarptığına vurur", sonra "üst yüz gücünü
        /// patlatır" yazar (geliştirici: "sadece yüzün etkisini göstermişiz zar çarpınca da vuruyor o yok").</summary>
        public const float GameplayPowerFrom = 2.3f;

        /// <summary>Kapatmadan önce en az bu kadar açık kalır (yanlışlıkla dokunma).</summary>
        public const float MinShowSeconds = 0.6f;
        private const int BackPriority = 99;

        private Label _title, _caption;
        private VisualElement _video;
        private Button _go;
        private CardVideo _player;
        private Kind _kind;
        private Action<bool> _done;
        private float _scaleBefore = 1f, _openedAt;
        private bool _wildShown;

        protected override string ViewName => "vcard";
        protected override ShowMotion Motion => ShowMotion.Fade;

        public static VideoCardScreen Main { get; private set; }

        // test
        public Kind Current => _kind;
        public string TitleText => _title != null ? _title.text : "";
        public string CaptionText => _caption != null ? _caption.text : "";
        public Button GoButton => _go;
        public VisualElement VideoElement => _video;
        public bool VideoPlaying => _player != null && _player.IsPlaying;
        public double VideoTime => _player != null ? _player.Time : 0d;
        public VideoClip ClipOf(Kind k) => k == Kind.Gameplay ? gameplayClip : steadyWildClip;

        protected override void Bind(VisualElement v)
        {
            _title = v.Q<Label>("vcard-title");
            _caption = v.Q<Label>("vcard-caption");
            _video = v.Q("vcard-video");
            _go = v.Q<Button>("vcard-go");
            _go.clicked += OnGo;
            v.RegisterCallback<ClickEvent>(OnTap);
        }

        protected override void Unbind()
        {
            if (_go != null) _go.clicked -= OnGo;
            if (View != null) View.UnregisterCallback<ClickEvent>(OnTap);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Main = this;
            BackKey.Register(BackPriority, OnBack);
        }

        protected override void OnDisable()
        {
            BackKey.Unregister(OnBack);
            if (Main == this) Main = null;
            if (_player != null) { _player.Dispose(); _player = null; }
            base.OnDisable();
        }

        /// <summary>Kartı açar: süre durur, video döngüde. <paramref name="done"/> kapanınca (geri tuşuyla mı).</summary>
        public void Open(Kind kind, Action<bool> done)
        {
            if (View == null)
            {
                done?.Invoke(false);
                return;
            }
            _kind = kind;
            _done = done;
            _wildShown = false;
            if (!IsShown) _scaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            Fill();
            var clip = ClipOf(kind);
            if (clip != null)
            {
                // kutunun boyu klibin oranına göre (genişlik USS'te)
                _video.style.height = StyleKeyword.Null;
                _video.userData = (float)clip.height / Mathf.Max(1f, clip.width);
                if (_player == null) _player = new CardVideo(transform, "CardVideo");
                _player.Play(clip, _video);
            }
            _video.style.display = clip != null ? DisplayStyle.Flex : DisplayStyle.None;
            _openedAt = Time.unscaledTime;
            SetShown(true);
            Sfx.Emit(SfxId.IntroCard);
            Debug.Log("[UI] video card " + kind + (clip != null ? " (" + clip.name + ")" : " (no clip)"));
        }

        /// <summary>Koşu bitti / menüye dönüldü: geri çağırmadan kapanır (süreye dokunmaz).</summary>
        public void Cancel()
        {
            if (!IsShown) return;
            _done = null;
            if (_player != null) _player.Stop();
            SetShown(false, true);
        }

        private void Update()
        {
            if (!IsShown || _video == null) return;
            if (_player != null) _player.Resume();   // arka plandan dönünce durmuş kalmasın
            // kutunun yüksekliği genişliğe göre (oran userData'da)
            if (_video.userData is float ratio)
            {
                float w = _video.resolvedStyle.width;
                if (w > 1f && Mathf.Abs(_video.resolvedStyle.height - w * ratio) > 1f) _video.style.height = w * ratio;
            }
            if (_player != null)
            {
                bool wild = _player.Time >= (_kind == Kind.SteadyWild ? wildFrom : GameplayPowerFrom);   // 72: oynanışta da iki aşama
                if (wild != _wildShown) { _wildShown = wild; FillCaption(); }
            }
        }

        protected override void OnLanguageChanged()
        {
            if (IsShown) Fill();
        }

        private void Fill()
        {
            bool steady = _kind == Kind.SteadyWild;
            _title.text = Loc.T(steady ? "STEADY OR WILD" : "HOW TO PLAY");   // oynanış kartında başlık: video oyunun kendisiyle karışmasın
            _go.text = Loc.T(steady ? "GOT IT" : "PLAY");
            FillCaption();
        }

        private void FillCaption()
        {
            bool steady = _kind == Kind.SteadyWild;
            _caption.style.display = DisplayStyle.Flex;   // 72: oynanış kartında da (önce yalnız Kontrollü / Serbest)
            _caption.text = steady
                ? Loc.T(_wildShown ? "LONG PULL: WILD  ·  RANDOM FACE" : "SHORT PULL: STEADY  ·  THIS FACE")
                : Loc.T(_wildShown ? "THE TOP FACE FIRES ITS POWER" : "THE DIE HITS ALL IN ITS PATH");
            _caption.EnableInClassList("vcard__caption--wild", _wildShown);
        }

        private void OnGo() => Finish(false);

        private void Finish(bool back)
        {
            if (!IsShown) return;
            SetShown(false);
            if (_player != null) _player.Stop();
            if (Time.timeScale <= 0f) Time.timeScale = _scaleBefore;
            var d = _done;
            _done = null;
            d?.Invoke(back);
        }

        /// <summary>Ekranın boş bir yerine dokunmak da kapatır (en az <see cref="MinShowSeconds"/> sonra).</summary>
        private void OnTap(ClickEvent e)
        {
            for (var el = e.target as VisualElement; el != null; el = el.parent)
                if (el is Button) return;
            if (Time.unscaledTime - _openedAt < MinShowSeconds) return;
            Finish(false);
        }

        private bool OnBack()
        {
            if (!IsShown) return false;
            Finish(true);
            return true;
        }
    }
}
