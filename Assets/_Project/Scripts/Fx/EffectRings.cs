using System.Collections.Generic;
using UnityEngine;

namespace DiceSiege.Fx
{
    /// <summary>
    /// Efekt halkası ve çizgisi: yüzün etki yarıçapını gösteren, genişleyip sönen halka; ve iki nokta arasında
    /// sönen zikzak çizgi (07: Chain Lightning sıçraması, Shield). 13: FxSystem'in parçası (tarifin "zemin halkası"
    /// ve Bolt); parçacıklar FxSystem'de. Okunurluk için (etkinin yarıçapı). Halkalar ve çizgiler [Runtime]/VFX altında havuzlanır.
    /// 22 (Design Session #22, K1 "A · Engine projeksiyonu"; eski adı DebugEffectRings): halka = 12 parçalı kalın dış çizgi +
    /// ince iç halka + kısa dolgu flaşı (FxMesh, M_FxLine; renk blokla); çizgi = iki katman: renkli dış + beyaz çekirdek,
    /// köşeleri sert. Geliştirici: "kalsın ama onları da oyuna uyumlu hale getirelim".
    /// </summary>
    public class EffectRings : MonoBehaviour
    {
        private const int Arcs = 12;
        private const float ArcGapDeg = 7f;
        private const int CircleSegments = 48;
        private const float InnerScale = 0.86f;
        private const float InnerWidth = 0.045f;
        private const float FillAlpha = 0.2f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private class Ring
        {
            public GameObject Go;
            public MeshRenderer Lines, Fill;
            public Mesh LinesMesh, FillMesh;
            public Vector3 Center;
            public float Radius, Born;
            public Color Color;
            public bool Active;
        }

        [SerializeField] private Transform vfxParent;
        [Tooltip("22: M_FxLine (köşe renkli, T_Fx_Line dokulu, saydam).")]
        [SerializeField] private Material material;
        [SerializeField] private int poolSize = 8;
        [SerializeField] private float growTime = 0.18f;
        [SerializeField] private float lifetime = 0.6f;
        [Tooltip("22: dış parçalı çizginin kalınlığı (m).")]
        [SerializeField] private float width = 0.13f;

        private const int BoltSegments = 8;

        private class Bolt
        {
            public LineRenderer Line, Core;
            public float Born;
            public Color Color;
            public bool Active;
        }

        [Header("Çizgi (07)")]
        [SerializeField] private int boltPoolSize = 8;
        [SerializeField] private float boltLifetime = 0.35f;
        [Tooltip("22: renkli dış katmanın kalınlığı (m); beyaz çekirdek bunun %40'ı.")]
        [SerializeField] private float boltWidth = 0.16f;
        [Tooltip("Zikzak sapması (m).")]
        [SerializeField] private float boltJitter = 0.25f;

        private readonly List<Ring> _rings = new List<Ring>();
        private readonly List<Bolt> _bolts = new List<Bolt>();
        private readonly Vector3[] _boltPoints = new Vector3[BoltSegments + 1];
        private readonly FxMesh _fx = new FxMesh();
        private MaterialPropertyBlock _block;
        // oyunun rastgele dizisini (UnityEngine.Random) tüketmesin: testler tekrarlanabilir kalsın
        private readonly System.Random _rng = new System.Random(7);

        /// <summary>Test: şu an görünen halka sayısı.</summary>
        public int ActiveRings { get { int n = 0; foreach (var r in _rings) if (r.Active) n++; return n; } }

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            for (int i = 0; i < poolSize; i++) _rings.Add(CreateRing());
            for (int i = 0; i < boltPoolSize; i++)
            {
                var b = new Bolt
                {
                    Line = CreateLine("FxBolt", BoltSegments + 1, boltWidth),
                    Core = CreateLine("FxBoltCore", BoltSegments + 1, boltWidth * 0.4f)
                };
                _bolts.Add(b);
            }
        }

        private Ring CreateRing()
        {
            var r = new Ring { Go = new GameObject("FxRing") };
            r.Go.transform.SetParent(vfxParent != null ? vfxParent : transform, false);
            r.FillMesh = NewMesh(r.Go, "Fill", out r.Fill);
            r.LinesMesh = NewMesh(r.Go, "Lines", out r.Lines);
            r.Go.SetActive(false);
            return r;
        }

        private Mesh NewMesh(GameObject parent, string name, out MeshRenderer mr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var m = new Mesh { name = "FxRing" + name };
            m.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return m;
        }

        private LineRenderer CreateLine(string name, int count, float w)
        {
            var go = new GameObject(name);
            go.transform.SetParent(vfxParent != null ? vfxParent : transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = count;
            lr.sharedMaterial = material;
            lr.widthMultiplier = w;
            lr.textureMode = LineTextureMode.Stretch;   // doku genişlik boyunca kenarı yumuşatır
            lr.numCornerVertices = 0;                   // sert köşe
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.loop = false;
            lr.enabled = false;
            return lr;
        }

        /// <summary>İki nokta arasında zikzak çizgi. Boş çizgi yoksa en eskisi kullanılır.
        /// jitter: sapma çarpanı (0: düz çizgi, 4b: taretin oku).</summary>
        public void ShowLine(Vector3 from, Vector3 to, Color color, float jitter = 1f)
        {
            Bolt pick = null;
            foreach (var b in _bolts)
            {
                if (!b.Active) { pick = b; break; }
                if (pick == null || b.Born < pick.Born) pick = b;
            }
            if (pick == null) return;

            Vector3 dir = to - from;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.right;   // dikey çizgi
            side.Normalize();
            Vector3 up = Vector3.Cross(side, dir).normalized;
            for (int i = 0; i <= BoltSegments; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, (float)i / BoltSegments);
                if (i > 0 && i < BoltSegments)
                    p += (side * Jitter() + up * (Jitter() * 0.5f)) * jitter;
                _boltPoints[i] = p;
            }
            pick.Line.SetPositions(_boltPoints);
            pick.Core.SetPositions(_boltPoints);
            pick.Color = color;
            pick.Born = Time.time;
            pick.Active = true;
            pick.Line.enabled = true;
            pick.Core.enabled = true;
            SetBoltColor(pick, 1f);
        }

        private float Jitter() => ((float)_rng.NextDouble() * 2f - 1f) * boltJitter;

        private static void SetBoltColor(Bolt b, float alpha)
        {
            var c = b.Color; c.a = alpha;
            b.Line.startColor = c;
            b.Line.endColor = c;
            var w = new Color(1f, 1f, 1f, alpha);
            b.Core.startColor = w;
            b.Core.endColor = w;
        }

        /// <summary>Merkez, yarıçap, renk. Boş halka yoksa en eskisi kullanılır.</summary>
        public void Show(Vector3 center, float radius, Color color)
        {
            Ring pick = null;
            foreach (var r in _rings)
            {
                if (!r.Active) { pick = r; break; }
                if (pick == null || r.Born < pick.Born) pick = r;
            }
            if (pick == null) return;
            pick.Center = new Vector3(center.x, 0.06f, center.z);
            pick.Radius = Mathf.Max(0.1f, radius);
            pick.Color = color;
            pick.Born = Time.time;
            pick.Active = true;
            Build(pick);
            pick.Go.SetActive(true);
            Draw(pick, 0f);
        }

        // ağ yarıçapla bir kez kurulur (çizgi kalınlığı metre olarak sabit kalsın); büyüme ölçekle
        private void Build(Ring r)
        {
            float rad = r.Radius;
            var white = Color.white;

            _fx.Clear();
            var circle = new Vector3[CircleSegments];
            for (int i = 0; i < CircleSegments; i++)
            {
                float a = i * Mathf.PI * 2f / CircleSegments;
                circle[i] = new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
            }
            _fx.Fill(circle, white);
            _fx.Apply(r.FillMesh, new Bounds(Vector3.zero, new Vector3(rad * 2.2f, 0.2f, rad * 2.2f)));

            _fx.Clear();
            var arc = new Vector3[6];
            float step = 360f / Arcs;
            for (int s = 0; s < Arcs; s++)
            {
                float a0 = 90f - s * step - ArcGapDeg * 0.5f, a1 = a0 - (step - ArcGapDeg);
                for (int k = 0; k < arc.Length; k++)
                {
                    float a = Mathf.Lerp(a0, a1, k / (float)(arc.Length - 1)) * Mathf.Deg2Rad;
                    arc[k] = new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                }
                _fx.Strip(arc, width, white, false);
            }
            var inner = new Vector3[CircleSegments];
            for (int i = 0; i < CircleSegments; i++) inner[i] = circle[i] * InnerScale;
            _fx.Strip(inner, InnerWidth, new Color(1f, 1f, 1f, 0.75f), true);
            _fx.Apply(r.LinesMesh, new Bounds(Vector3.zero, new Vector3(rad * 2.2f, 0.2f, rad * 2.2f)));
        }

        private void Update()
        {
            foreach (var r in _rings)
            {
                if (!r.Active) continue;
                float age = Time.time - r.Born;
                if (age >= lifetime) { r.Active = false; r.Go.SetActive(false); continue; }
                Draw(r, age);
            }
            foreach (var b in _bolts)
            {
                if (!b.Active) continue;
                float age = Time.time - b.Born;
                if (age >= boltLifetime) { b.Active = false; b.Line.enabled = false; b.Core.enabled = false; continue; }
                SetBoltColor(b, 1f - age / boltLifetime);
            }
        }

        // hızlı büyüyüp oturur (hafif taşma), dolgu kısa flaş, çizgiler büyüme bitince söner
        private void Draw(Ring r, float age)
        {
            float k = Mathf.Clamp01(age / growTime);
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            float s = 0.35f + 0.65f * e + 0.06f * Mathf.Sin(k * Mathf.PI);
            r.Go.transform.SetPositionAndRotation(r.Center, Quaternion.identity);
            r.Go.transform.localScale = new Vector3(s, 1f, s);
            float alpha = 1f - Mathf.Clamp01((age - growTime) / Mathf.Max(0.01f, lifetime - growTime));
            var c = r.Color;
            c.a = alpha;
            _block.SetColor(ColorId, c);
            r.Lines.SetPropertyBlock(_block);
            var f = r.Color;
            f.a = FillAlpha * (1f - Mathf.Clamp01(age / (growTime * 1.6f)));
            _block.SetColor(ColorId, f);
            r.Fill.SetPropertyBlock(_block);
        }
    }
}
