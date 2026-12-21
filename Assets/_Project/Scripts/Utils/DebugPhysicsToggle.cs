#if UNITY_EDITOR   // 37: debug katmanı yalnız editörde (yayında yok; sahnedeki nesnesi EditorOnly)
using DiceSiege.Data;
using DiceSiege.Dice;
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>
    /// Geçici (10): atış fiziği ayarlarını oyun içinde karşılaştırmak için. P tuşu ya da sağ üstteki yazıya dokunmak
    /// ayarlar arasında döner: Mid (varlıklardaki değer) → Tumble → Strong → Old. Her ayar kendi kılavuz kuyruğuyla gelir
    /// (ölçümle, %88–93 kapsama). Varlıklara dokunmaz, çalışma anı kopyası kullanır.
    /// Karar verilince nesne silinir; başka hiçbir şey buna bağlı değil.
    /// </summary>
    public class DebugPhysicsToggle : MonoBehaviour
    {
        private struct Preset
        {
            public string Name;
            public float Linear, Angular, MaxSpeed, NoiseFloor;
            public float[] Length, HalfWidth;   // güç 0, .25, .5, .75, 1
        }

        private static readonly float[] Powers = { 0f, 0.25f, 0.5f, 0.75f, 1f };

        // Mid: varlıklardaki değer (Design Session #9 devamı). Diğerleri ölçüm tablosundan (10-his-iyilestirme.md).
        private static readonly Preset[] Extra =
        {
            new Preset { Name = "TUMBLE", Linear = 1.2f, Angular = 0.2f, MaxSpeed = 21f, NoiseFloor = 8f,
                Length = new[] { 1.6f, 3.3f, 5.2f, 8.2f, 9f }, HalfWidth = new[] { 0.5f, 0.8f, 1.4f, 2.6f, 3.4f } },
            new Preset { Name = "STRONG", Linear = 3f, Angular = 3f, MaxSpeed = 24f, NoiseFloor = 8f,
                Length = new[] { 0.9f, 1.8f, 2.7f, 3.8f, 5f }, HalfWidth = new[] { 0.4f, 0.55f, 1f, 1.8f, 2.4f } },
            new Preset { Name = "OLD", Linear = 0f, Angular = 0f, MaxSpeed = 17f, NoiseFloor = 0f,
                Length = new[] { 1.7f, 3.6f, 8.4f, 11.5f, 11.5f }, HalfWidth = new[] { 0.35f, 1.1f, 1.6f, 2.5f, 3.2f } },
        };

        [SerializeField] private DieThrower thrower;
        [SerializeField] private KeyCode key = KeyCode.P;

        private ThrowConfig _throwBase;
        private DieConfig _dieBase;
        private ThrowConfig[] _throw;
        private DieConfig[] _die;
        private int _index;
        private GUIStyle _style, _shadow;
        private int _size;
        private Rect _rect;

        /// <summary>0: varlıklardaki ayar (Mid).</summary>
        public int Index => _index;
        /// <summary>Geriye uyum (testler): eski fizik açık mı.</summary>
        public bool Legacy => _index == Extra.Length;

        private void Start()
        {
            if (thrower == null || thrower.Config == null || thrower.Count == 0) { enabled = false; return; }
            _throwBase = thrower.Config;
            _dieBase = thrower.Dice[0].Config;
            _throw = new ThrowConfig[Extra.Length];
            _die = new DieConfig[Extra.Length];
            for (int i = 0; i < Extra.Length; i++)
            {
                var p = Extra[i];
                var t = Instantiate(_throwBase);
                t.name = _throwBase.name + " (" + p.Name + ")";
                t.hideFlags = HideFlags.DontSave;
                t.maxSpeed = p.MaxSpeed;
                t.spinNoiseFloor = p.NoiseFloor;
                t.guideTailLength = Curve(p.Length);
                t.guideTailHalfWidth = Curve(p.HalfWidth);
                _throw[i] = t;
                var d = Instantiate(_dieBase);
                d.name = _dieBase.name + " (" + p.Name + ")";
                d.hideFlags = HideFlags.DontSave;
                d.groundLinearDamping = p.Linear;
                d.groundAngularDamping = p.Angular;
                _die[i] = d;
            }
        }

        private static AnimationCurve Curve(float[] v)
        {
            var c = new AnimationCurve();
            for (int i = 0; i < Powers.Length && i < v.Length; i++) c.AddKey(Powers[i], v[i]);
            return c;
        }

        private void Update()
        {
            if (Input.GetKeyDown(key)) Next();
            if (!DebugUI.Suppressed && Input.GetMouseButtonDown(0))
            {
                Vector2 m = Input.mousePosition;
                if (_rect.Contains(new Vector2(m.x, Screen.height - m.y))) Next();
            }
        }

        public void Next() => Select((_index + 1) % (Extra.Length + 1));

        /// <summary>0: Mid (varlıklar), 1..: Tumble, Strong, Old.</summary>
        public void Select(int index)
        {
            if (_throw == null) return;
            _index = Mathf.Clamp(index, 0, Extra.Length);
            var t = _index == 0 ? _throwBase : _throw[_index - 1];
            var d = _index == 0 ? _dieBase : _die[_index - 1];
            thrower.SetConfig(t);
            foreach (var die in thrower.Dice) if (die != null) die.SetConfig(d);
        }

        /// <summary>Geriye uyum (testler): true = Old, false = Mid.</summary>
        public void Apply(bool legacy) => Select(legacy ? Extra.Length : 0);

        private void OnDestroy()
        {
            if (_throw == null) return;
            foreach (var t in _throw) if (t != null) Destroy(t);
            foreach (var d in _die) if (d != null) Destroy(d);
        }

        private void OnGUI()
        {
            if (DebugUI.Suppressed || _throw == null) return;
            if (Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout) return;
            int size = Mathf.Max(12, Mathf.RoundToInt(Screen.width * 0.03f));
            if (_style == null || _size != size)
            {
                _size = size;
                _style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
                _shadow = new GUIStyle(_style);
                _shadow.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            }
            var safe = Screen.safeArea;
            float w = size * 12f, h = size * 1.6f, pad = size * 0.5f;
            _rect = new Rect(safe.xMax - w - pad, Screen.height - safe.yMax + DebugUI.TopInset + pad, w, h);   // 3b: HUD şeridinin altında
            string text = "Physics: " + (_index == 0 ? "MID" : Extra[_index - 1].Name) + " (P)";
            GUI.Label(new Rect(_rect.x + 1f, _rect.y + 1f, _rect.width, _rect.height), text, _shadow);
            _style.normal.textColor = _index == 0 ? new Color(0.55f, 1f, 0.55f) : new Color(1f, 0.75f, 0.35f);
            GUI.Label(_rect, text, _style);
        }
    }
}
#endif
