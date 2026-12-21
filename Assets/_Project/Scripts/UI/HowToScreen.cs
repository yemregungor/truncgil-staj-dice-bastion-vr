using DiceSiege.Core;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace DiceSiege.UI
{
    /// <summary>
    /// 50 (Design Session #50, K7): "Nasıl oynanır" sayfası. 8 kart (atış, Kontrollü / Serbest, yüzler ve draft, yüz seviyeleri (65; önce birleştirme),
    /// pad'ler, Çekirdek, paralar, gezegenler); her kartta ikon(lar), başlık ve iki kısa cümle. Oklarla, kaydırarak (sağa / sola)
    /// ya da noktalarla gezilir. Duraklatma menüsünden ve Ayarlar'dan açılır; ilk açılışta kendiliğinden açılmaz (araştırma:
    /// yardım düğmesinin etkisi karışık, göze sokmadan dursun). Android geri tuşu kapatır.
    /// 69 (K4): ilk iki kartta (atış, Kontrollü / Serbest) ikon yerine ilk açılışın videoları döngüde (<see cref="CardVideo"/>).
    /// </summary>
    public class HowToScreen : UiScreen
    {
        private struct Card
        {
            public readonly string Head, Text;
            public readonly string[] Icons;
            public Card(string head, string text, params string[] icons)
            {
                Head = head;
                Text = text;
                Icons = icons;
            }
        }

        private static readonly Card[] Cards =
        {
            new Card("THROW", "Drag back from anywhere on the lower screen and let go. The longer the pull, the farther the die flies.", "hand"),
            new Card("STEADY OR WILD", "Short pull: STEADY, the top face comes up. Long pull: WILD, it flies farther but the face is random.", "face-fireball"),
            new Card("FACES AND DRAFT", "After each wave, pick a card and put it on an empty face of a die. That face triggers when it lands on top.", "face-blank", "face-shockwave"),
            // 75 (2.0): Overdrive, Çift ve kombo
            new Card("OVERDRIVE", "Defeat robots to fill the bar on the left. When it is full, your next die calls an orbital strike: all six faces hit from the sky.", "face-blessing"),
            new Card("DOUBLES AND COMBOS", "Two dice showing the same face: DOUBLES, that face strikes twice. Many robots at once: COMBO, and the bar fills faster.", "face-shockwave", "face-shockwave"),
            new Card("FACE LEVELS", "Upgrade your faces in the Market with crystals, from level 1 to 5. Star chests give free levels too. Each boss you beat raises the level cap.", "crystal", "face-fireball"),   // 65: birleştirme 64'te kalktı; 75 (6.1): sandıktan bedava seviye (4.9)
            new Card("PADS", "Roll a die over a pad on the field: ×2 and ×3 power, Sticky stops, Echo repeats, Heavy hits harder.", "buff-double", "buff-sticky", "buff-echo"),
            new Card("THE CORE", "Enemies that reach the barrier hit the Core. If the Core falls, the run is over. Hit them before they arrive.", "castle"),
            new Card("CRYSTALS, FLUX, SCRAP", "Crystals: permanent upgrades in the Market. Flux: permanent faces in the Hangar. Scrap: Supply Drop during a run.", "crystal", "flux", "coin"),
            new Card("PERMANENT FACES", "Buy a face in the Hangar with Flux: it starts on a die at every level. Upgrade the slot with Flux and the face starts at a higher level. Move or remove it any time, for free.", "flux", "face-fireball"),   // 51 (K11); 75 (6.1): yuva seviyesi (4.4)
            new Card("PLANETS", "Each planet has a rule: ice, lava vents, low gravity, wind. Stars open chests; beat the boss to reach the next planet.", "planet", "star"),   // 75 (2.0): Hazard kalktı
        };

        /// <summary>Geri tuşunda Ayarlar'dan önce.</summary>
        private const int BackPriority = 96;

        [Tooltip("69 (K4): atış kartının videosu (VideoCardScreen'in oynanış klibi).")]
        [SerializeField] private VideoClip throwClip;
        [Tooltip("69 (K4): Kontrollü / Serbest kartının videosu.")]
        [SerializeField] private VideoClip steadyClip;
        private CardVideo _player;
        private VisualElement _video;
        private const float SwipePx = 110f;

        public static HowToScreen Main { get; private set; }

        private VisualElement _card, _icons, _pips;
        private Label _head, _text, _count;
        private Button _prev, _next, _close;
        private Button _replay;   // 75 (2.0, Design Session #6): "Eğitimi tekrar oyna" (yalnız menüde)
        private int _index;
        private float _downX = float.NaN;

        protected override string ViewName => "howto";
        protected override ShowMotion Motion => ShowMotion.Window;
        protected override VisualElement MotionCard => View?.Q(null, "menu__panel");

        /// <summary>Test: açık kart, kart sayısı, yazılar.</summary>
        public int CardIndex => _index;
        public int CardCount => Cards.Length;
        public string HeadText => _head != null ? _head.text : null;
        public string BodyText => _text != null ? _text.text : null;

        protected override void Bind(VisualElement v)
        {
            _card = v.Q("howto-card");
            _icons = v.Q("howto-icons");
            _head = v.Q<Label>("howto-head");
            _text = v.Q<Label>("howto-text");
            _pips = v.Q("howto-pips");
            _count = v.Q<Label>("howto-count");
            _prev = v.Q<Button>("howto-prev");
            _next = v.Q<Button>("howto-next");
            _close = v.Q<Button>("howto-close");
            _prev.clicked += Prev;
            _next.clicked += Next;
            _close.clicked += Close;
            _replay = new Button { name = "howto-replay", text = Loc.T("REPLAY TUTORIAL") };
            _replay.AddToClassList("button");
            _replay.AddToClassList("menu__button");
            _replay.AddToClassList("howto__close");
            _replay.style.marginBottom = 16;
            _replay.clicked += OnReplay;
            if (_close.parent != null) _close.parent.Insert(_close.parent.IndexOf(_close), _replay);
            _card.RegisterCallback<PointerDownEvent>(OnDown);
            _card.RegisterCallback<PointerUpEvent>(OnUp);
        }

        protected override void Unbind()
        {
            if (_prev != null) _prev.clicked -= Prev;
            if (_next != null) _next.clicked -= Next;
            if (_close != null) _close.clicked -= Close;
            if (_replay != null) _replay.clicked -= OnReplay;
            if (_card != null)
            {
                _card.UnregisterCallback<PointerDownEvent>(OnDown);
                _card.UnregisterCallback<PointerUpEvent>(OnUp);
            }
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

        /// <summary>Sayfayı ilk kartla açar.</summary>
        public void Show()
        {
            if (View == null) return;
            _index = 0;
            Fill();
            if (_replay != null) _replay.style.display = DiceSiege.Run.TrainingSystem.CanReplay ? DisplayStyle.Flex : DisplayStyle.None;
            SetShown(true);
        }

        /// <summary>Test: "Eğitimi tekrar oyna" düğmesi.</summary>
        public Button ReplayButton => _replay;

        /// <summary>75 (#6): eğitimi yeniden oynatır (kayda yazılmaz); sayfa ve Ayarlar kapanır.</summary>
        private void OnReplay()
        {
            if (!DiceSiege.Run.TrainingSystem.CanReplay) return;
            Close();
            if (SettingsScreen.Main != null && SettingsScreen.Main.IsShown) SettingsScreen.Main.Close();
            DiceSiege.Run.TrainingSystem.Replay();
        }

        public void Close()
        {
            if (_player != null) _player.Stop();
            SetShown(false);
        }

        /// <summary>69 (K4): test: kartta video var / oynuyor.</summary>
        public bool VideoShown => _video != null && _video.parent != null && _video.style.display == DisplayStyle.Flex;
        public bool VideoPlaying => _player != null && _player.IsPlaying;

        public void Next() => Go(_index + 1);

        public void Prev() => Go(_index - 1);

        /// <summary>Karta git (uçlarda durur).</summary>
        public void Go(int index)
        {
            int i = Mathf.Clamp(index, 0, Cards.Length - 1);
            if (i == _index) return;
            _index = i;
            Sfx.Emit(SfxId.UiTab);
            Fill();
        }

        protected override void OnLanguageChanged()
        {
            if (IsShown) Fill();
        }

        private void Fill()
        {
            var c = Cards[_index];
            _icons.Clear();
            // 69 (K4): atış ve Kontrollü / Serbest kartlarında video
            var clip = _index == 0 ? throwClip : _index == 1 ? steadyClip : null;
            if (_video == null)
            {
                _video = new VisualElement { name = "howto-video", pickingMode = PickingMode.Ignore };
                _video.AddToClassList("howto__video");
            }
            if (clip != null)
            {
                _video.style.width = 380f * clip.width / Mathf.Max(1f, clip.height);
                if (_video.parent != _card) _card.Insert(0, _video);
                _video.style.display = DisplayStyle.Flex;
                _icons.style.display = DisplayStyle.None;
                if (_player == null) _player = new CardVideo(transform, "HowToVideo");
                if (_player.Clip != clip) _player.Play(clip, _video);
            }
            else
            {
                _video.style.display = DisplayStyle.None;
                _icons.style.display = DisplayStyle.Flex;
                if (_player != null) _player.Stop();
                foreach (var kind in c.Icons) _icons.Add(Icon(kind, "howto__icon"));
            }
            _head.text = Loc.T(c.Head);
            _text.text = Loc.T(c.Text);
            _count.text = (_index + 1) + " / " + Cards.Length;
            _prev.SetEnabled(_index > 0);
            _next.SetEnabled(_index < Cards.Length - 1);
            _pips.Clear();
            for (int i = 0; i < Cards.Length; i++)
            {
                int to = i;
                var pip = new VisualElement();
                pip.AddToClassList("brief__pip");
                pip.AddToClassList("howto__pip");
                pip.EnableInClassList("brief__pip--on", i == _index);
                pip.RegisterCallback<ClickEvent>(_ => Go(to));
                _pips.Add(pip);
            }
        }

        private void OnDown(PointerDownEvent e) => _downX = e.position.x;

        private void OnUp(PointerUpEvent e)
        {
            if (float.IsNaN(_downX)) return;
            float dx = e.position.x - _downX;
            _downX = float.NaN;
            if (dx <= -SwipePx) Next();
            else if (dx >= SwipePx) Prev();
        }

        private bool OnBack()
        {
            if (!IsShown) return false;
            Close();
            return true;
        }
    }
}
