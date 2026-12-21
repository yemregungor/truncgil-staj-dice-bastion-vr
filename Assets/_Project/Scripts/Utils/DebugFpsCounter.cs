#if UNITY_EDITOR   // 37: debug katmanı yalnız editörde (yayında yok; sahnedeki nesnesi EditorOnly)
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>
    /// Geçici (IMGUI): sol üstte FPS göstergesi (05). Yayından önce silinecek; kaldırmak için
    /// nesneyi silmek yeterli, başka hiçbir şey buna bağlı değil.
    /// Her yarım saniyede: ortalama FPS, ortalama kare süresi, pencerenin en yavaş karesi.
    /// Güvenli alanın (çentik, kamera deliği) içinde durur.
    /// Göstergeye dokununca / tıklayınca toggleTargets açılıp kapanır; cihazda başta kapalı.
    /// </summary>
    public class DebugFpsCounter : MonoBehaviour
    {
        private static readonly Color Green = new Color(0.55f, 1f, 0.55f);
        private static readonly Color Yellow = new Color(1f, 0.85f, 0.35f);
        private static readonly Color Red = new Color(1f, 0.4f, 0.35f);

        [Tooltip("Ölçüm penceresi (sn).")]
        [SerializeField] private float sampleWindow = 0.5f;
        [Tooltip("Renk eşikleri bu hedefe göre: yeşil ≥ %95, sarı ≥ %75, altı kırmızı.")]
        [SerializeField] private int targetFps = 60;
        [Tooltip("Göstergeye dokununca açılıp kapanan debug bileşenleri.")]
        [SerializeField] private Behaviour[] toggleTargets;
        [Tooltip("Cihazda (editör dışında) toggleTargets başlangıçta kapalı olsun.")]
        [SerializeField] private bool hideTargetsOnDevice = true;

        private float _acc, _worst;
        private int _frames;
        private string _text = "-- FPS";
        private Color _color = Color.white;

        private GUIStyle _style, _shadow;
        private Texture2D _bg;
        private int _size;
        private Rect _rect;

        private void Awake()
        {
            if (!Application.isEditor && hideTargetsOnDevice) SetTargets(false);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _acc += dt;
            _frames++;
            if (dt > _worst) _worst = dt;
            if (_acc >= sampleWindow)
            {
                float fps = _frames / _acc;
                _text = string.Format("{0:0} FPS   {1:0.0} ms   max {2:0} ms", fps, 1000f * _acc / _frames, 1000f * _worst);
                _color = fps >= targetFps * 0.95f ? Green : fps >= targetFps * 0.75f ? Yellow : Red;
                _acc = 0f;
                _frames = 0;
                _worst = 0f;
            }

            if (!DebugUI.Suppressed && Input.GetMouseButtonDown(0))
            {
                Vector2 m = Input.mousePosition;
                if (_rect.Contains(new Vector2(m.x, Screen.height - m.y))) ToggleTargets();
            }
        }

        private void ToggleTargets()
        {
            bool anyOn = false;
            if (toggleTargets != null)
                foreach (var t in toggleTargets) if (t != null && t.enabled) { anyOn = true; break; }
            SetTargets(!anyOn);
        }

        private void SetTargets(bool on)
        {
            if (toggleTargets == null) return;
            foreach (var t in toggleTargets) if (t != null) t.enabled = on;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || DebugUI.Suppressed) return;
            EnsureStyles();

            // güvenli alan: Screen.safeArea'nın y'si alttan, GUI'nin y'si üstten
            Rect safe = Screen.safeArea;
            float pad = _size * 0.4f;
            Vector2 textSize = _style.CalcSize(new GUIContent(_text));
            float w = textSize.x + pad * 2f;
            float h = Mathf.Max(textSize.y + pad, _size * 2.2f);   // dokunma hedefi yeterince büyük olsun
            _rect = new Rect(safe.xMin + pad, Screen.height - safe.yMax + DebugUI.TopInset + pad, w, h);   // 3b: HUD şeridinin altında

            GUI.DrawTexture(_rect, _bg);
            var textRect = new Rect(_rect.x + pad, _rect.y, textSize.x, h);
            GUI.Label(new Rect(textRect.x + 1f, textRect.y + 1f, textRect.width, textRect.height), _text, _shadow);
            _style.normal.textColor = _color;
            GUI.Label(textRect, _text, _style);
        }

        private void EnsureStyles()
        {
            int size = Mathf.Max(12, Mathf.RoundToInt(Screen.width * 0.03f));
            if (_style != null && _size == size) return;
            _size = size;
            _style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            _shadow = new GUIStyle(_style);
            _shadow.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            if (_bg == null)
            {
                _bg = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
                _bg.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.06f, 0.55f));
                _bg.Apply();
            }
        }

        private void OnDestroy()
        {
            if (_bg != null) Destroy(_bg);
        }
    }
}
#endif
