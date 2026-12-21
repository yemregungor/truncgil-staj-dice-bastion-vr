using System.Collections.Generic;
using DiceSiege.Data;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Enemies
{
    /// <summary>
    /// 25 (Crystal Rock): kristal kalkanların görünüşü. Kalkanı olan her düşmanın çevresinde yarı saydam, çok yüzlü bir
    /// kristal kabuk (tek birleşik ağ, her kare; M_FxLine), kalkan azaldıkça soluklaşır. Prism Warden kalkan verince
    /// Warden'dan hedefe ışın; kalkan kırılınca kırılma efekti. Levitate ile havaya kalkan düşmanın altında, yerde, yüzün
    /// renginde bir halka (yukarıdan bakan kamerada düşmanın havada olduğu ancak altındaki yerle okunuyor).
    /// 25 (Storm Giant): Gale Walker'ın rüzgâr kalkanı: yerde, kalkanın yarıçapında soluk bir çember ve çevresinde dönen üç
    /// kısa rüzgâr yayı (rüzgâr koridorlarının rengi); donmuş Walker'da çizilmez (kalkanı yok).
    /// Mantık EnemyManager'da (kalkan hasarı emer, aura, rüzgâr kalkanı), burası yalnız görünüş.
    /// </summary>
    public class EnemyShieldView : MonoBehaviour
    {
        [SerializeField] private EnemyManager enemies;
        [Tooltip("Köşe renkli, saydam (M_FxLine).")]
        [SerializeField] private Material material;
        [SerializeField] private Color shellColor = new Color(0.62f, 0.95f, 1f, 1f);
        [Tooltip("Kabuğun alfası (tam kalkanda; azaldıkça bu oranın yarısına iner).")]
        [SerializeField, Range(0f, 1f)] private float shellAlpha = 0.32f;
        [SerializeField] private Color beamColor = new Color(0.55f, 0.95f, 1f, 1f);
        [Tooltip("Kalkan kırılınca (boş: yalnız halka).")]
        [SerializeField] private FxCue breakCue;
        [Tooltip("25 (Storm Giant): Gale Walker'ın rüzgâr kalkanı (rüzgâr koridorlarının rengi).")]
        [SerializeField] private Color windColor = new Color(0.84f, 0.95f, 1f, 1f);

        private static readonly Vector3[] Ico = BuildIco();
        private static readonly int[] IcoTris =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };

        private FxSystem _fx;
        private Mesh _mesh;
        private readonly List<Vector3> _v = new List<Vector3>(1024);
        private readonly List<Color> _c = new List<Color>(1024);
        private readonly List<Vector2> _uv = new List<Vector2>(1024);
        private readonly List<int> _t = new List<int>(2048);

        /// <summary>Test: son karede çizilen kabuk sayısı.</summary>
        public int ShellCount { get; private set; }

        private static Vector3[] BuildIco()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized;
            return v;
        }

        private void Awake()
        {
            if (enemies == null) enemies = FindFirstObjectByType<EnemyManager>();
            _fx = FindFirstObjectByType<FxSystem>();
            _mesh = new Mesh { name = "EnemyShields" };
            _mesh.MarkDynamic();
            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = _mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void OnEnable()
        {
            if (enemies == null) return;
            enemies.ShieldGiven += OnGiven;
            enemies.ShieldBroken += OnBroken;
        }

        private void OnDisable()
        {
            if (enemies == null) return;
            enemies.ShieldGiven -= OnGiven;
            enemies.ShieldBroken -= OnBroken;
        }

        private void OnGiven(Enemy giver, Enemy target)
        {
            if (_fx == null) return;
            var gc = giver.Config;
            _fx.Bolt(giver.Position + Vector3.up * (gc.hoverHeight + gc.height * 0.6f),
                     target.Position + Vector3.up * (target.Config.hoverHeight + target.Config.height * 0.5f), beamColor, 0f);
        }

        private void OnBroken(Enemy e)
        {
            if (_fx == null) return;
            var c = e.Config;
            _fx.Play(breakCue, e.Position + Vector3.up * (c.hoverHeight + c.height * 0.5f), c.radius * 1.6f, shellColor);
        }

        private void Vert(Vector3 c, Quaternion rot, Vector3 p, float rx, float ry, Color col)
        {
            Vector3 q = rot * p;
            _v.Add(c + new Vector3(q.x * rx, q.y * ry, q.z * rx));
            _c.Add(col);
            _uv.Add(new Vector2(0.5f, 0.5f));
        }

        /// <summary>Yerde yay şeridi (derece, +z'den saat yönünde), iç / dış yarıçap.</summary>
        private void Arc(Vector3 g, float r0, float r1, float a0, float a1, int seg, Color col)
        {
            int s0 = _v.Count;
            for (int k = 0; k <= seg; k++)
            {
                float a = Mathf.Lerp(a0, a1, k / (float)seg) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                _v.Add(g + dir * r0); _c.Add(col); _uv.Add(new Vector2(0.5f, 0f));
                _v.Add(g + dir * r1); _c.Add(col); _uv.Add(new Vector2(0.5f, 1f));
            }
            for (int k = 0; k < seg; k++)
            {
                int a = s0 + k * 2;
                _t.Add(a); _t.Add(a + 2); _t.Add(a + 1);
                _t.Add(a + 1); _t.Add(a + 2); _t.Add(a + 3);
            }
        }

        private void LateUpdate()
        {
            if (enemies == null) return;
            _v.Clear(); _c.Clear(); _uv.Clear(); _t.Clear();
            int shells = 0;
            var list = enemies.Active;
            Color baseLin = shellColor;
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) baseLin = baseLin.linear;
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (!e.IsAlive || e.Shield <= 0f) continue;
                var cfg = e.Config;
                float k = e.ShieldMax > 0f ? Mathf.Clamp01(e.Shield / e.ShieldMax) : 1f;
                float alpha = shellAlpha * (0.5f + 0.5f * k);
                float rx = cfg.radius * 1.3f, ry = cfg.height * 0.62f;
                Vector3 c = e.Position + Vector3.up * (cfg.hoverHeight + cfg.height * 0.5f);
                Quaternion rot = Quaternion.Euler(0f, (e.GetInstanceID() % 360) + Time.time * 12f, 0f);
                for (int f = 0; f < IcoTris.Length; f += 3)
                {
                    // düz yüzler: her üçgen kendi köşeleri, yüz yönüne göre biraz açık / koyu (kristal pırıltısı)
                    Vector3 a = Ico[IcoTris[f]], b = Ico[IcoTris[f + 1]], d = Ico[IcoTris[f + 2]];
                    Vector3 n = (a + b + d).normalized;
                    float shade = 0.75f + 0.25f * Mathf.Clamp01(n.y * 0.8f + 0.4f);
                    Color col = new Color(baseLin.r * shade, baseLin.g * shade, baseLin.b * shade, alpha * (0.8f + 0.2f * shade));
                    int s = _v.Count;
                    Vert(c, rot, a, rx, ry, col);
                    Vert(c, rot, b, rx, ry, col);
                    Vert(c, rot, d, rx, ry, col);
                    _t.Add(s); _t.Add(s + 1); _t.Add(s + 2);
                }
                shells++;
            }
            ShellCount = shells;
            // Levitate: havadakinin altında yerde halka
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (!e.IsAlive || !e.IsLevitating) continue;
                Color lc = e.LandColor;
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) lc = lc.linear;
                lc.a = 0.75f;
                Vector3 g = e.Position;
                g.y = 0.03f;
                float r0 = e.Config.radius * 0.95f, r1 = e.Config.radius * 1.3f;
                const int seg = 20;
                int s0 = _v.Count;
                for (int k = 0; k <= seg; k++)
                {
                    float a = k / (float)seg * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    _v.Add(g + dir * r0); _c.Add(lc); _uv.Add(new Vector2(0.5f, 0f));
                    _v.Add(g + dir * r1); _c.Add(lc); _uv.Add(new Vector2(0.5f, 1f));
                }
                for (int k = 0; k < seg; k++)
                {
                    int a0 = s0 + k * 2;
                    _t.Add(a0); _t.Add(a0 + 2); _t.Add(a0 + 1);
                    _t.Add(a0 + 1); _t.Add(a0 + 2); _t.Add(a0 + 3);
                }
            }
            // Storm Giant: Gale Walker'ın rüzgâr kalkanı
            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                float r = e.Config.windShieldRadius;
                if (!e.IsAlive || r <= 0f || e.IsFrozen) continue;
                Color wc = windColor;
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) wc = wc.linear;
                Vector3 g = e.Position;
                g.y = 0.035f;
                wc.a = 0.16f;
                Arc(g, r - 0.03f, r + 0.03f, 0f, 360f, 32, wc);
                wc.a = 0.5f;
                float spin = (e.GetInstanceID() % 360) + Time.time * 220f;
                for (int k = 0; k < 3; k++)
                    Arc(g, r * 0.78f, r * 0.9f, spin + k * 120f, spin + k * 120f + 55f, 8, wc);
            }
            _mesh.Clear();
            if (_v.Count == 0) return;
            _mesh.SetVertices(_v);
            _mesh.SetColors(_c);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_t, 0);
            _mesh.bounds = new Bounds(new Vector3(0f, 1f, 11f), new Vector3(30f, 10f, 40f));
        }
    }
}
