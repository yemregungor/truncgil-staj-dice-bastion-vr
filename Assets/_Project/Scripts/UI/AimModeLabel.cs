using DiceSiege.Core;
using DiceSiege.Dice;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 75 (2.0, Design Session #6; geliştirici: "Steady/Wild eşiğinde etiket + titreşim"; Golf Clash'in güç çemberi dersi): nişan
    /// alırken Steady ↔ Wild eşiği geçildiği an nişan halkasının üstünde kısa yazı (KONTROLLÜ · BU YÜZ / SERBEST · RASTGELE YÜZ) ve
    /// hafif titreşim (Titreşim ayarına uyar). Yazı yalnız eşik geçilince ~0,8 sn görünür, nişan başlarken ve sürekli görünmez
    /// (LOG 74: geliştirici sürekli görünen etiketi "çok fazla çıkıyor" diye kaldırtmıştı). ThrowGuide kendine ekler; sahne değeri yok.
    /// </summary>
    public class AimModeLabel : MonoBehaviour
    {
        private const float ShowSeconds = 0.8f;
        private const float FadeSeconds = 0.25f;
        private static readonly Color SteadyColor = new Color(1f, 0.82f, 0.3f);
        private static readonly Color WildColor = new Color(0.78f, 0.66f, 1f);

        private ThrowGuide _guide;
        private FtueOverlay _overlay;
        private VisualElement _layer;
        private Label _label;
        private bool _wasAiming, _lastSteady;
        private float _shownAt = -1f;

        /// <summary>Test: eşik geçişi sayısı ve son yazı.</summary>
        public int Flashes { get; private set; }
        public string LastText { get; private set; }
        public bool Visible => _label != null && _label.style.display == DisplayStyle.Flex;

        private void Awake()
        {
            _guide = GetComponent<ThrowGuide>();
        }

        private void OnDisable()
        {
            if (_label != null) _label.RemoveFromHierarchy();
            _label = null;
            _layer = null;
            _wasAiming = false;
        }

        private void LateUpdate()
        {
            if (_guide == null) return;
            if (!_guide.IsShowing)
            {
                _wasAiming = false;
                Hide();
                return;
            }
            bool steady = _guide.LastSteady;
            if (!_wasAiming)
            {
                _wasAiming = true;   // nişan başı: yazı yok, yalnız eşik geçilince
                _lastSteady = steady;
            }
            else if (steady != _lastSteady)
            {
                _lastSteady = steady;
                Flash(steady);
            }
            Tick();
        }

        private void Flash(bool steady)
        {
            if (!EnsureLabel()) return;
            LastText = Loc.T(steady ? "STEADY  ·  THIS FACE" : "WILD  ·  RANDOM FACE");
            _label.text = LastText;
            _label.style.color = steady ? SteadyColor : WildColor;
            _label.style.display = DisplayStyle.Flex;
            _shownAt = Time.unscaledTime;
            Flashes++;
            Haptics.Play(HapticKind.Light);
        }

        private void Tick()
        {
            if (_label == null || _shownAt < 0f) return;
            float t = Time.unscaledTime - _shownAt;
            if (t >= ShowSeconds) { Hide(); return; }
            var p = _overlay != null ? _overlay.World(_guide.LastContact) : null;
            if (!p.HasValue) { _label.style.opacity = 0f; return; }
            _label.style.left = p.Value.x;
            _label.style.top = p.Value.y - 150f;   // halkanın üstünde (parmak altta kalır)
            float pop = Mathf.Clamp01(t / 0.12f);
            float scale = Mathf.Lerp(1.25f, 1f, pop);
            _label.style.scale = new Scale(new Vector3(scale, scale, 1f));
            _label.style.opacity = t > ShowSeconds - FadeSeconds ? Mathf.Clamp01((ShowSeconds - t) / FadeSeconds) : 1f;
        }

        private void Hide()
        {
            _shownAt = -1f;
            if (_label != null) _label.style.display = DisplayStyle.None;
        }

        private bool EnsureLabel()
        {
            if (_label != null && _label.panel != null) return true;
            if (_overlay == null) _overlay = FindFirstObjectByType<FtueOverlay>();
            var doc = _overlay != null ? _overlay.GetComponent<UIDocument>() : null;
            var root = doc != null ? doc.rootVisualElement : null;
            if (root == null) return false;
            _layer = root.Q("ftue-layer") ?? root;
            _label = new Label { name = "aim-mode-label", pickingMode = PickingMode.Ignore };
            var s = _label.style;
            s.position = Position.Absolute;
            s.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
            s.fontSize = 40;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.unityTextAlign = TextAnchor.MiddleCenter;
            s.whiteSpace = WhiteSpace.NoWrap;
            s.paddingLeft = 22; s.paddingRight = 22; s.paddingTop = 8; s.paddingBottom = 8;
            s.backgroundColor = new Color(0.03f, 0.04f, 0.09f, 0.78f);
            s.borderTopLeftRadius = 18; s.borderTopRightRadius = 18; s.borderBottomLeftRadius = 18; s.borderBottomRightRadius = 18;
            s.display = DisplayStyle.None;
            _layer.Add(_label);
            return true;
        }
    }
}
