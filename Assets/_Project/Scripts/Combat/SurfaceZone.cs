using System.Collections.Generic;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>Zemin yüzeyinin türü (25). Sonraki gezegenler buraya ekler (lav bacası, rüzgâr …).</summary>
    public enum SurfaceKind { Ice }

    /// <summary>
    /// Zeminde görünür bir yüzey alanı (25, Design Session #25, K2 "kural alanın parçası"; ilki Frost Moon'un buz yaması).
    /// Fizik collider'ı yok: zar, kılavuz ve düşmanlar konumla sorar (At). Zar alanın üstündeyken yer sönümü ve sürtünmesi
    /// düşer (uzağa kayar; DieBody), kılavuzun yerdeki kuyruğu alanda uzar (ThrowGuide), buzdaki düşman savrulunca daha
    /// uzağa kayar (EnemyManager.Knockback). Görünüm: kendi ağı (dolgu + parlak kenar; FxMesh, M_FxLine), zeminin hemen
    /// üstünde; editörde de çizilir (kaydedilmez). Düzen prefab'ında durur; bir yüz geçici olarak da kurabilir (lifetime).
    /// Sayılar ilk değerler (Zorluk + Denge Design Session'ı).
    /// </summary>
    [ExecuteAlways]
    public class SurfaceZone : MonoBehaviour
    {
        public enum Shape { Ellipse, Rect }

        [SerializeField] private SurfaceKind kind = SurfaceKind.Ice;
        [SerializeField] private Shape shape = Shape.Ellipse;
        [Tooltip("Yerel X / Z boyu (m).")]
        [SerializeField] private Vector2 size = new Vector2(3f, 4f);

        [Header("Zar")]
        [Tooltip("Zar alanın üstündeyken yer doğrusal sönümü × bu (DieConfig.groundLinearDamping).")]
        [SerializeField, Range(0f, 1f)] private float dieDamping = 0.5f;
        [Tooltip("Yer açısal sönümü × bu.")]
        [SerializeField, Range(0f, 1f)] private float dieAngularDamping = 0.5f;
        [Tooltip("Zarın bu alandaki sürtünmesi (Minimum birleşimle: zeminin sürtünmesinden küçükse bu).")]
        [SerializeField, Range(0f, 1f)] private float dieFriction = 0.12f;
        [Tooltip("Kılavuzun yerdeki kuyruğu (Wild) bu alanın üstünde bu kadar uzar. Ölçüm (25, Adım 1): Wild kayma ×1.5–2.2.")]
        [SerializeField, Min(1f)] private float tailMultiplier = 1.8f;
        [Tooltip("Steady kuyruğu bu alanın üstünde bu kadar uzar. Ölçüm (25, Adım 1): Steady kayma 0.8 → 2.5 m (×3).")]
        [SerializeField, Min(1f)] private float steadyTailMultiplier = 3f;

        [Header("Düşman")]
        [Tooltip("Alanın üstündeki düşmanın savrulma mesafesi × bu.")]
        [SerializeField, Min(1f)] private float knockbackMultiplier = 1.6f;
        [Tooltip("25 (Glacier): alanın üstündeki düşmanın yavaşlaması (0: yok, 0.5: yarı hız). Soğuk direnciyle azalır " +
                 "(EnemyConfig.freezeResistance). Düzenlerdeki buz yamalarında 0.")]
        [SerializeField, Range(0f, 1f)] private float enemySlow;

        [Header("Görünüm")]
        [SerializeField] private Material material;
        [SerializeField] private Color fillColor = new Color(0.55f, 0.82f, 0.97f, 0.10f);
        [SerializeField] private Color rimColor = new Color(0.78f, 0.94f, 1f, 0.85f);
        [SerializeField] private float rimWidth = 0.1f;
        [Tooltip("Zeminin üstünde (m).")]
        [SerializeField] private float lift = 0.015f;
        [Tooltip("> 0: bu kadar sn sonra söner ve yok olur (bir yüzün bıraktığı geçici alan).")]
        [SerializeField, Min(0f)] private float lifetime;
        [Tooltip("Geçici alanın sönme süresi (sn).")]
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.5f;
        [Tooltip("25 (Adım 5): açık: içteki çatlak ve parıltı çizgileri çizilmez (yalnız dolgu + kenar).")]
        [SerializeField] private bool noCracks;
        [Tooltip("Çatlak / parıltı yerleşiminin tohumu (aynı tohum aynı desen).")]
        [SerializeField] private int crackSeed = 25;

        private const int EllipseSegments = 40;
        private static readonly Color GlintColor = new Color(1f, 1f, 1f, 0.32f);

        private static readonly List<SurfaceZone> Active = new List<SurfaceZone>(8);

        private readonly FxMesh _fx = new FxMesh();
        private readonly List<Vector3> _poly = new List<Vector3>(EllipseSegments);
        private readonly List<Vector3> _line = new List<Vector3>(8);
        private Mesh _mesh;
        private GameObject _view;
        private float _age, _shownAlpha = -1f;

        /// <summary>Oyundaki etkin alan sayısı (sorgulardan önce hızlı çıkış için).</summary>
        public static int Count => Active.Count;

        /// <summary>Noktayı (XZ) içeren alan; üst üste binerse en son etkinleşen. Yoksa null.</summary>
        public static SurfaceZone At(Vector3 world)
        {
            for (int i = Active.Count - 1; i >= 0; i--)
                if (Active[i] != null && Active[i].Contains(world)) return Active[i];
            return null;
        }

        /// <summary>Kılavuz kuyruğunun bu noktadaki uzama çarpanı (alan yoksa 1); steady: Steady atışın kuyruğu.</summary>
        public static float TailMultiplierAt(Vector3 world, bool steady)
        {
            if (Active.Count == 0) return 1f;
            var z = At(world);
            return z == null ? 1f : steady ? z.steadyTailMultiplier : z.tailMultiplier;
        }

        /// <summary>25: noktadaki düşman yavaşlaması (alan yoksa 0; üst üste binerse en son etkinleşen).</summary>
        public static float EnemySlowAt(Vector3 world)
        {
            if (Active.Count == 0) return 0f;
            var z = At(world);
            return z == null ? 0f : z.enemySlow;
        }

        public SurfaceKind Kind => kind;
        public float EnemySlow => enemySlow;
        public float DieDamping => dieDamping;
        public float DieAngularDamping => dieAngularDamping;
        public float DieFriction => dieFriction;
        public float TailMultiplier => tailMultiplier;
        public float KnockbackMultiplier => knockbackMultiplier;
        public Vector2 Size => size;

        /// <summary>Koddan kurulan alan için (yüzün bıraktığı geçici alan, test). Görünümü yeniden kurar.</summary>
        public void Configure(Shape s, Vector2 sz, Material mat, float life, float slow = 0f)
        {
            enemySlow = Mathf.Clamp01(slow);
            shape = s;
            size = sz;
            if (mat != null) material = mat;
            lifetime = life;
            _age = 0f;
            Rebuild(1f);
        }

        /// <summary>25: görünüşün renkleri (Glacier yüzün rengiyle: düzenlerdeki yamalardan ayrılsın). Görünümü yeniden kurar.</summary>
        public void SetLook(Color fill, Color rim)
        {
            fillColor = fill;
            rimColor = rim;
            Rebuild(_shownAlpha < 0f ? 1f : _shownAlpha);
        }

        /// <summary>Nokta (dünya) alanın içinde mi (XZ; yükseklik önemsiz).</summary>
        public bool Contains(Vector3 world)
        {
            Vector3 l = transform.InverseTransformPoint(world);
            float hx = Mathf.Max(0.01f, size.x * 0.5f), hz = Mathf.Max(0.01f, size.y * 0.5f);
            if (shape == Shape.Rect) return Mathf.Abs(l.x) <= hx && Mathf.Abs(l.z) <= hz;
            float nx = l.x / hx, nz = l.z / hz;
            return nx * nx + nz * nz <= 1f;
        }

        private void OnEnable()
        {
            if (Application.isPlaying && !Active.Contains(this)) Active.Add(this);
            _age = 0f;
            Rebuild(1f);
        }

        private void OnDisable()
        {
            Active.Remove(this);
        }

        private void OnDestroy()
        {
            Active.Remove(this);
            if (_view != null)
            {
                if (Application.isPlaying) Destroy(_view);
                else DestroyImmediate(_view);
            }
            if (_mesh != null)
            {
                if (Application.isPlaying) Destroy(_mesh);
                else DestroyImmediate(_mesh);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (isActiveAndEnabled) UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(1f); };
        }
#endif

        private void Update()
        {
            if (!Application.isPlaying || lifetime <= 0f) return;
            _age += Time.deltaTime;
            if (_age >= lifetime)
            {
                Active.Remove(this);
                Destroy(gameObject);
                return;
            }
            float a = Mathf.Clamp01((lifetime - _age) / fadeSeconds);
            if (!Mathf.Approximately(a, _shownAlpha)) Rebuild(a);
        }

        private void Rebuild(float alpha)
        {
            _shownAlpha = alpha;
            EnsureView();
            if (_mesh == null) return;
            _poly.Clear();
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            if (shape == Shape.Rect)
            {
                _poly.Add(new Vector3(-hx, lift, hz));
                _poly.Add(new Vector3(hx, lift, hz));
                _poly.Add(new Vector3(hx, lift, -hz));
                _poly.Add(new Vector3(-hx, lift, -hz));
            }
            else
            {
                // +z'den başlar, üstten bakınca saat yönünde
                for (int i = 0; i < EllipseSegments; i++)
                {
                    float t = i / (float)EllipseSegments * Mathf.PI * 2f;
                    _poly.Add(new Vector3(Mathf.Sin(t) * hx, lift, Mathf.Cos(t) * hz));
                }
            }
            _fx.Clear();
            _fx.Fill(_poly, FxMesh.Lin(fillColor, fillColor.a * alpha));
            _fx.Strip(_poly, rimWidth, FxMesh.Lin(rimColor, rimColor.a * alpha), true);
            if (!noCracks) Cracks(hx, hz, alpha);
            float r = Mathf.Max(hx, hz) + rimWidth;
            _fx.Apply(_mesh, new Bounds(new Vector3(0f, lift, 0f), new Vector3(r * 2f, 0.1f, r * 2f)));
        }

        /// <summary>
        /// 25 (Adım 5): buz okunsun diye içte birkaç ince çatlak (kenar renginde, soluk) ve iki kısa parıltı çizgisi
        /// (beyaz, sol üstte). Desen tohumdan, boyuta göre; çizgiler alanın %80'inin içinde kalır.
        /// </summary>
        private void Cracks(float hx, float hz, float alpha)
        {
            Vector3 lp = transform.localPosition;   // aynı boyuttaki yamalar farklı desen alsın
            var rng = new System.Random(crackSeed + Mathf.RoundToInt(lp.x * 10f) * 31 + Mathf.RoundToInt(lp.z * 10f) * 17);
            float y = lift + 0.002f;
            int n = 2 + Mathf.Clamp(Mathf.RoundToInt(hx * hz * 0.5f), 1, 4);
            var crack = FxMesh.Lin(rimColor, rimColor.a * 0.38f * alpha);
            for (int c = 0; c < n; c++)
            {
                _line.Clear();
                float px = (float)(rng.NextDouble() * 1.2 - 0.6) * hx, pz = (float)(rng.NextDouble() * 1.2 - 0.6) * hz;
                float a = (float)(rng.NextDouble() * Mathf.PI * 2f);
                _line.Add(Inside(px, pz, hx, hz, y));
                int segs = 2 + rng.Next(3);
                for (int k = 0; k < segs; k++)
                {
                    float len = Mathf.Min(hx, hz) * (0.25f + (float)rng.NextDouble() * 0.3f);
                    a += (float)(rng.NextDouble() - 0.5) * 1.4f;
                    px += Mathf.Cos(a) * len;
                    pz += Mathf.Sin(a) * len;
                    _line.Add(Inside(px, pz, hx, hz, y));
                }
                _fx.Strip(_line, rimWidth * 0.32f, crack, false);
            }
            var glint = FxMesh.Lin(GlintColor, GlintColor.a * alpha);
            for (int g = 0; g < 2; g++)
            {
                _line.Clear();
                float cx = -hx * (0.35f - g * 0.12f), cz = hz * (0.30f - g * 0.14f), half = Mathf.Min(hx, hz) * (0.22f - g * 0.07f);
                _line.Add(Inside(cx - half * 0.7f, cz - half * 0.7f, hx, hz, y));
                _line.Add(Inside(cx + half * 0.7f, cz + half * 0.7f, hx, hz, y));
                _fx.Strip(_line, rimWidth * (0.9f - g * 0.3f), glint, false);
            }
        }

        /// <summary>Noktayı alanın %80'inin içine çeker.</summary>
        private Vector3 Inside(float x, float z, float hx, float hz, float y)
        {
            const float k = 0.8f;
            if (shape == Shape.Rect) return new Vector3(Mathf.Clamp(x, -hx * k, hx * k), y, Mathf.Clamp(z, -hz * k, hz * k));
            float nx = x / hx, nz = z / hz, r = Mathf.Sqrt(nx * nx + nz * nz);
            if (r > k) { x *= k / r; z *= k / r; }
            return new Vector3(x, y, z);
        }

        private void EnsureView()
        {
            if (_view == null)
            {
                // editörde derleme sonrası alan sıfırlanır, kaydedilmeyen görünüm sahnede kalır: önce onu bul
                var old = transform.Find("SurfaceView");
                if (old != null)
                {
                    if (Application.isPlaying) Destroy(old.gameObject);
                    else DestroyImmediate(old.gameObject);
                }
                _view = new GameObject("SurfaceView") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
                _view.transform.SetParent(transform, false);
                _view.layer = gameObject.layer;
                _mesh = new Mesh { name = "SurfaceZone", hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
                _view.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var mr = _view.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            var rend = _view.GetComponent<MeshRenderer>();
            if (rend != null && rend.sharedMaterial != material) rend.sharedMaterial = material;
        }
    }
}
