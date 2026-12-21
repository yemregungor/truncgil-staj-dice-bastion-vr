using System.Collections.Generic;
using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>
    /// Sahnedeki bir buff (09). 22 (Design Session #22, K1 "A · Engine projeksiyonu", K2 renk aileleri): Olasılık Motoru'nun
    /// zemine düşürdüğü ışık pad'i. Güç buff'ı (×2 / ×3) altıgen, davranış buff'ı (Echo / Heavy / Sticky) yuvarlak; saydam dolgu,
    /// kalın dış çizgi, ince iç çizgi, dışta kalan süreyi gösteren 12 parçalı halka (saat yönünde söner), ortada kameraya
    /// bakan ikon (<see cref="BuffConfig.icon"/>). Ağ kodla kurulur, çizgiler T_Fx_Line dokusuyla (kenar 1–2 piksel yumuşak).
    /// BuffManager havuzlar; bir kez parent'lanır, havuza dönerken sadece kapanır.
    /// 10: nişan geri bildirimi: kılavuz üstünden geçiyorsa büyür, çizgiler beyaza kayar, nabız gibi atar.
    /// </summary>
    public class BuffView : MonoBehaviour
    {
        private const int CircleSegments = 48;
        private const int TimerSegments = 12;
        private const int TimerSubdiv = 4;
        private const float Lift = 0.02f;
        private const float OuterWidth = 0.09f;
        private const float InnerWidth = 0.028f;
        private const float InnerScale = 0.78f;
        private const float TimerScale = 1.2f;
        private const float TimerWidth = 0.08f;
        private const float TimerGapDeg = 6f;
        private const float IconSize = 0.95f;
        private const float IconHeight = 0.38f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private MeshFilter _filter;
        private MeshRenderer _pad;
        private Mesh _mesh;
        private MeshRenderer _icon;
        private Transform _iconT;
        private MaterialPropertyBlock _block, _iconBlock;
        private Camera _cam;

        private readonly List<Vector3> _v = new List<Vector3>(512);
        private readonly List<Color> _c = new List<Color>(512);
        private readonly List<Vector2> _uv = new List<Vector2>(512);
        private readonly List<int> _t = new List<int>(1536);
        private Color[] _colors;
        private int _outerStart, _outerCount, _innerStart, _innerCount, _timerStart;
        private int _lastLit = -1;
        private bool _lastTargeted;

        private BuffConfig _builtFor;
        private bool _targeted;

        public BuffConfig Config { get; private set; }
        public Vector3 Center { get; private set; }
        public float Age { get; private set; }
        /// <summary>Kılavuz şu an bu buff'ın üstünden geçiyor mu (10).</summary>
        public bool Targeted => _targeted;
        public float Remaining01 => Config != null ? Mathf.Clamp01(1f - Age / Mathf.Max(0.01f, Config.lifetime)) : 0f;
        /// <summary>Test: yanan süre parçası sayısı (0–12).</summary>
        public int LitSegments => _lastLit;
        internal int Index = -1;

        /// <summary>Havuz için bir kez kurulur. Pad ve ikon aynı malzemeyi paylaşır (ikon dokusu blokla verilir).</summary>
        internal void Build(Material padMaterial)
        {
            _filter = gameObject.AddComponent<MeshFilter>();
            _pad = gameObject.AddComponent<MeshRenderer>();
            _pad.sharedMaterial = padMaterial;
            _pad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _pad.receiveShadows = false;
            _mesh = new Mesh { name = "BuffPad" };
            _mesh.MarkDynamic();
            _filter.sharedMesh = _mesh;

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(transform, false);
            iconGo.transform.localPosition = new Vector3(0f, IconHeight, 0f);
            _iconT = iconGo.transform;
            iconGo.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            _icon = iconGo.AddComponent<MeshRenderer>();
            _icon.sharedMaterial = padMaterial;
            _icon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _icon.receiveShadows = false;

            _block = new MaterialPropertyBlock();
            _iconBlock = new MaterialPropertyBlock();
            gameObject.SetActive(false);
        }

        internal void Activate(BuffConfig config, Vector3 center)
        {
            Config = config;
            Center = new Vector3(center.x, 0f, center.z);
            Age = 0f;
            transform.position = Center;
            if (_builtFor != config) BuildPad(config);
            _iconBlock.Clear();
            if (config.icon != null) _iconBlock.SetTexture(MainTexId, config.icon);
            _icon.enabled = config.icon != null;
            _targeted = false;
            _lastLit = -1;
            gameObject.SetActive(true);
            Refresh();
        }

        internal void Deactivate()
        {
            Config = null;
            _targeted = false;
            Index = -1;
            gameObject.SetActive(false);
        }

        /// <summary>Yaşı ilerletir. Süre bittiyse true.</summary>
        internal bool Tick(float dt)
        {
            Age += dt;
            if (Config == null || Age >= Config.lifetime) return true;
            Refresh();
            return false;
        }

        /// <summary>Nişan geri bildirimi (10). Değişince görünüm hemen güncellenir.</summary>
        internal void SetTargeted(bool on)
        {
            if (_targeted == on) return;
            _targeted = on;
            if (Config != null) Refresh();
        }

        private void LateUpdate()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam != null && _iconT != null) _iconT.rotation = _cam.transform.rotation;   // ikon kameraya bakar
        }

        private void Refresh()
        {
            // doğarken büyüyüp oturur, son 1.2 sn'de yanıp söner (pinball "hurry-up")
            float grow = Mathf.Clamp01(Age / 0.22f);
            float s = 0.55f + 0.45f * (1f - (1f - grow) * (1f - grow) * (1f - grow));
            if (grow < 1f) s += 0.12f * Mathf.Sin(grow * Mathf.PI);   // hafif taşma
            float left = Config.lifetime - Age;
            float blink = left < 1.2f ? 0.55f + 0.45f * Mathf.Cos(left * 20f) : 1f;
            float aim = _targeted ? 1.15f + 0.05f * Mathf.Sin(Time.unscaledTime * 14f) : 1f;
            transform.localScale = new Vector3(s * aim, s * aim, s * aim);

            _block.SetColor(ColorId, new Color(1f, 1f, 1f, blink));
            _pad.SetPropertyBlock(_block);
            _iconBlock.SetColor(ColorId, new Color(1f, 1f, 1f, blink));
            _icon.SetPropertyBlock(_iconBlock);

            int lit = Mathf.CeilToInt(Remaining01 * TimerSegments - 0.001f);
            if (lit != _lastLit || _targeted != _lastTargeted) Recolor(lit);
        }

        // süre parçaları ve nişan rengi: yalnız değişince köşe renkleri yeniden yazılır
        private void Recolor(int lit)
        {
            _lastLit = lit;
            _lastTargeted = _targeted;
            var c = Config.color;
            var line = _targeted ? Color.Lerp(c, Color.white, 0.45f) : c;
            for (int i = 0; i < _outerCount; i++) _colors[_outerStart + i] = WithA(line, 1f);
            for (int i = 0; i < _innerCount; i++) _colors[_innerStart + i] = WithA(line, 0.7f);
            int per = (TimerSubdiv + 1) * 2;
            for (int sgm = 0; sgm < TimerSegments; sgm++)
            {
                var col = sgm < lit ? WithA(line, 0.95f) : WithA(c, 0.16f);
                for (int k = 0; k < per; k++) _colors[_timerStart + sgm * per + k] = col;
            }
            _mesh.colors = _colors;
        }

        // Mesh.colors renk uzayı dönüşümünden geçmez: Linear projede sRGB renk doğrudan verilirse açık / soluk görünür (22)
        private static Color WithA(Color c, float a)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
            c.a = a;
            return c;
        }

        // ------------------------------------------------------------------ ağ

        private void BuildPad(BuffConfig cfg)
        {
            _builtFor = cfg;
            _v.Clear(); _c.Clear(); _uv.Clear(); _t.Clear();
            float r = cfg.radius;
            var shape = Shape(cfg.IsPower, r);
            var fill = WithA(cfg.color, 0.3f);

            // dolgu: merkez + dış çizginin ortasına kadar
            int center = _v.Count;
            Add(Vector3.zero, fill, 0.5f);
            int ring0 = _v.Count;
            foreach (var p in shape) Add(p * ((r - OuterWidth * 0.5f) / r), fill, 0.5f);
            for (int i = 0; i < shape.Length; i++) Tri(center, ring0 + (i + 1) % shape.Length, ring0 + i);

            _outerStart = _v.Count;
            Strip(shape, OuterWidth, true);
            _outerCount = _v.Count - _outerStart;

            _innerStart = _v.Count;
            var inner = new Vector3[shape.Length];
            for (int i = 0; i < shape.Length; i++) inner[i] = shape[i] * InnerScale;
            Strip(inner, InnerWidth, true);
            _innerCount = _v.Count - _innerStart;

            // süre halkası: 12 yay, tepeden (+z) saat yönünde
            _timerStart = _v.Count;
            float rt = r * TimerScale;
            float step = 360f / TimerSegments;
            for (int sgm = 0; sgm < TimerSegments; sgm++)
            {
                float a0 = 90f - sgm * step - TimerGapDeg * 0.5f;
                float a1 = a0 - (step - TimerGapDeg);
                var arc = new Vector3[TimerSubdiv + 1];
                for (int k = 0; k <= TimerSubdiv; k++)
                {
                    float a = Mathf.Lerp(a0, a1, k / (float)TimerSubdiv) * Mathf.Deg2Rad;
                    arc[k] = new Vector3(Mathf.Cos(a) * rt, 0f, Mathf.Sin(a) * rt);
                }
                Strip(arc, TimerWidth, false);
            }

            _mesh.Clear();
            _mesh.SetVertices(_v);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_t, 0);
            _colors = _c.ToArray();
            _mesh.colors = _colors;
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(rt * 2.4f, 0.5f, rt * 2.4f));
            _lastLit = -1;
        }

        /// <summary>Zemin şekli: güç altıgen (köşe yukarıda), davranış daire. Yerel XZ, y = Lift.</summary>
        private static Vector3[] Shape(bool hex, float r)
        {
            int n = hex ? 6 : CircleSegments;
            var pts = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = (hex ? 90f + 60f * i : 360f * i / n) * Mathf.Deg2Rad;
                pts[i] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }
            return pts;
        }

        /// <summary>
        /// Çizgi şeridi: noktaların iki yanına yarım genişlik (köşelerde gönye). uv.y 0 / 1 kenar: doku kenarı yumuşatır.
        /// </summary>
        private void Strip(Vector3[] pts, float width, bool closed)
        {
            int n = pts.Length;
            int start = _v.Count;
            float h = width * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = closed ? pts[(i - 1 + n) % n] : pts[Mathf.Max(0, i - 1)];
                Vector3 next = closed ? pts[(i + 1) % n] : pts[Mathf.Min(n - 1, i + 1)];
                Vector3 d0 = (pts[i] - prev); d0.y = 0f;
                Vector3 d1 = (next - pts[i]); d1.y = 0f;
                if (d0.sqrMagnitude < 1e-8f) d0 = d1;
                if (d1.sqrMagnitude < 1e-8f) d1 = d0;
                d0.Normalize(); d1.Normalize();
                Vector3 n0 = new Vector3(d0.z, 0f, -d0.x), n1 = new Vector3(d1.z, 0f, -d1.x);
                Vector3 m = (n0 + n1);
                if (m.sqrMagnitude < 1e-6f) m = n1;
                m.Normalize();
                float scale = h / Mathf.Max(0.3f, Mathf.Abs(Vector3.Dot(m, n1)));
                // dışa doğru olsun: merkezden uzaklaşan yön
                if (Vector3.Dot(m, pts[i]) < 0f) m = -m;
                Add(pts[i] - m * scale, Color.white, 0f);
                Add(pts[i] + m * scale, Color.white, 1f);
            }
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int a = start + i * 2, b = start + ((i + 1) % n) * 2;
                Tri(a, b, a + 1);
                Tri(a + 1, b, b + 1);
            }
        }

        private void Add(Vector3 p, Color c, float v)
        {
            p.y = Lift;
            _v.Add(p); _c.Add(c); _uv.Add(new Vector2(0.5f, v));
        }

        private void Tri(int a, int b, int c) { _t.Add(a); _t.Add(b); _t.Add(c); }

        private static Mesh _quad;

        private static Mesh QuadMesh()
        {
            if (_quad != null) return _quad;
            float h = IconSize * 0.5f;
            _quad = new Mesh { name = "BuffIconQuad" };
            _quad.vertices = new[] { new Vector3(-h, -h, 0f), new Vector3(h, -h, 0f), new Vector3(-h, h, 0f), new Vector3(h, h, 0f) };
            _quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            _quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            _quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            _quad.RecalculateBounds();
            return _quad;
        }
    }
}
