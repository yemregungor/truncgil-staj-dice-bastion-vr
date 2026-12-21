using System.Collections.Generic;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>Rüzgâr koridorunun ritmi (25, Storm Giant). Sabit koridorda hep Steady.</summary>
    public enum WindPhase { Steady, Calm, Warning, Gust }

    /// <summary>
    /// Rüzgâr koridoru (25, Storm Giant'ın kuralı; Design Session #25 K1 / K2: alanın parçası, yönü ve gücü görünür, kılavuz
    /// hesaba katar). Dikdörtgen bir bant: yerel Z rüzgârın yönü (transform.forward), yerel X koridorun genişliği. Fizik
    /// collider'ı yok: zar, kılavuz ve düşmanlar konumla sorar.
    /// - Zar: koridordaki, sonucu henüz kesinleşmemiş zar rüzgâr yönünde ivmelenir (havada tam, yere yakın groundFactor;
    ///   DieBody). Kılavuz aynı ivmeyle hesaplar (ThrowGuide.Predict): halka rüzgârla kayar, kuyruk zarın inerken gittiği
    ///   yöne döner.
    /// - Düşman: yürüyenler etkilenmez (K3); koridorda savrulan düşman rüzgâr yönünde knockDrift kadar fazladan kayar
    ///   (EnemyManager.Knockback). enemyPush > 0 (Gale yüzünün koridoru, Adım 4): içindeki düşmanlar ilerleyemez, rüzgâr
    ///   yönünde itilir.
    /// - Ani hamle (gusting; plan: yalnız L39): sakin → uyarı (çizgiler titrer, oklar parlar) → hamle (güç × gustFactor).
    ///   Zaman oyun zamanı (draft / duraklatmada durur).
    /// Görünüm: koridorda rüzgâr yönünde akan soluk çizgiler (hız = güç), kenarlarda ince çizgi, ortada yön okları
    /// (FxMesh, M_FxLine); editörde de çizilir (kaydedilmez). Sayılar ilk değerler (Zorluk + Denge Design Session'ı).
    /// </summary>
    [ExecuteAlways]
    public class WindLane : MonoBehaviour
    {
        [Tooltip("Yerel X: koridorun genişliği (rüzgâra dik), yerel Z: uzunluğu (rüzgâr yönünde) (m).")]
        [SerializeField] private Vector2 size = new Vector2(4f, 10f);

        [Header("Zar")]
        [Tooltip("Havadaki zara ivme (m/sn²; yerçekimi 29.4). Sabit koridorda bu; ani hamleli koridorda × sakin / hamle çarpanı.")]
        [SerializeField, Min(0f)] private float strength = 12f;
        [Tooltip("Yere yakın (yuvarlanan / kayan) zarda ivmenin bu kadarı.")]
        [SerializeField, Range(0f, 1f)] private float groundFactor = 0.3f;

        [Header("Düşman")]
        [Tooltip("Koridorda savrulan düşman rüzgâr yönünde bu kadar fazladan kayar (m; güçle ölçeklenir).")]
        [SerializeField, Min(0f)] private float knockDrift = 1.2f;
        [Tooltip("> 0 (Gale yüzü): koridordaki düşmanlar ilerleyemez, rüzgâr yönünde bu hızla itilir (m/sn).")]
        [SerializeField, Min(0f)] private float enemyPush;

        [Header("Ani hamle (L39)")]
        [SerializeField] private bool gusting;
        [SerializeField, Min(0.1f)] private float calmSeconds = 3f;
        [SerializeField, Min(0.1f)] private float warnSeconds = 1f;
        [SerializeField, Min(0.1f)] private float gustSeconds = 2f;
        [Tooltip("Döngünün kaydırması (sn).")]
        [SerializeField] private float phaseOffset;
        [Tooltip("Sakin / uyarı evresinde güç × bu.")]
        [SerializeField, Range(0f, 1f)] private float calmFactor = 0.3f;
        [Tooltip("Hamlede güç × bu.")]
        [SerializeField, Min(1f)] private float gustFactor = 1.6f;
        [Tooltip("Güç değişiminin yumuşaması (sn): zar ani sıçrama yapmasın.")]
        [SerializeField, Min(0.01f)] private float ramp = 0.25f;

        [Header("Görünüm")]
        [SerializeField] private Material material;
        [SerializeField] private Color streakColor = new Color(0.84f, 0.95f, 1f, 0.34f);
        [SerializeField] private Color edgeColor = new Color(0.84f, 0.95f, 1f, 0.14f);
        [SerializeField] private Color arrowColor = new Color(0.84f, 0.95f, 1f, 0.22f);
        [Tooltip("m² başına çizgi.")]
        [SerializeField, Min(0.05f)] private float streakDensity = 0.55f;
        [SerializeField, Min(0.01f)] private float streakWidth = 0.05f;
        [Tooltip("Çizgilerin akış hızı: m/sn, ivmenin (m/sn²) bu katı.")]
        [SerializeField, Min(0f)] private float streakSpeedPerAccel = 0.4f;
        [Tooltip("Yön okları arası (m).")]
        [SerializeField, Min(0.5f)] private float arrowSpacing = 3f;
        [Tooltip("Zeminin üstünde (m).")]
        [SerializeField] private float lift = 0.02f;
        [Tooltip("> 0: bu kadar sn sonra söner ve yok olur (Gale yüzünün koridoru).")]
        [SerializeField, Min(0f)] private float lifetime;
        [SerializeField, Min(0.01f)] private float fadeSeconds = 0.4f;

        private static readonly List<WindLane> Active = new List<WindLane>(8);

        private readonly FxMesh _fx = new FxMesh();
        private readonly List<Vector3> _line = new List<Vector3>(4);
        private Mesh _mesh;
        private GameObject _view;
        private float _age, _flow, _factor = 1f;

        /// <summary>
        /// Oyundaki etkin rüzgâr kaynağı sayısı (sorgulardan önce hızlı çıkış için): koridorlar + düşmana bağlı rüzgârlar
        /// (Gale Walker; ExtraCount).
        /// </summary>
        public static int Count => Active.Count + ExtraCount;

        /// <summary>Adım 3 (Gale Walker): düşmana bağlı, hareket eden rüzgâr (konum, yere yakın mı → ivme). Yoksa null.</summary>
        public static System.Func<Vector3, bool, Vector3> Extra;
        /// <summary>Extra'nın şu anki kaynak sayısı (EnemyManager her fizik adımında yazar).</summary>
        public static int ExtraCount;

        /// <summary>Yalnız koridorların sayısı (düşmana bağlı rüzgârlar hariç).</summary>
        public static int LaneCount => Active.Count;

        /// <summary>Noktadaki toplam rüzgâr ivmesi (m/sn²; koridorlar toplanır). low: zar yere yakın (groundFactor).</summary>
        public static Vector3 AccelAt(Vector3 world, bool low)
        {
            Vector3 a = Vector3.zero;
            for (int i = 0; i < Active.Count; i++)
            {
                var w = Active[i];
                if (w == null || !w.Contains(world)) continue;
                a += w.Dir * (w.CurrentStrength * w.Fade * (low ? w.groundFactor : 1f));
            }
            if (Extra != null && ExtraCount > 0) a += Extra(world, low);
            return a;
        }

        /// <summary>Koridorda savrulan düşmanın rüzgâr yönündeki fazladan kayması (m).</summary>
        public static Vector3 DriftAt(Vector3 world)
        {
            Vector3 d = Vector3.zero;
            for (int i = 0; i < Active.Count; i++)
            {
                var w = Active[i];
                if (w == null || w.knockDrift <= 0f || !w.Contains(world)) continue;
                d += w.Dir * (w.knockDrift * w.Factor * w.Fade);
            }
            return d;
        }

        /// <summary>Gale: noktadaki düşman itişi (m/sn, rüzgâr yönünde). Yoksa sıfır.</summary>
        public static Vector3 EnemyPushAt(Vector3 world)
        {
            Vector3 d = Vector3.zero;
            for (int i = 0; i < Active.Count; i++)
            {
                var w = Active[i];
                if (w == null || w.enemyPush <= 0f || !w.Contains(world)) continue;
                d += w.Dir * (w.enemyPush * w.Fade);
            }
            return d;
        }

        /// <summary>Nokta herhangi bir koridorun içinde mi (Storm Courier, Adım 3).</summary>
        public static bool AnyAt(Vector3 world)
        {
            for (int i = 0; i < Active.Count; i++)
                if (Active[i] != null && Active[i].Contains(world)) return true;
            return false;
        }

        /// <summary>Rüzgârın yönü (XZ, birim).</summary>
        public Vector3 Dir
        {
            get
            {
                Vector3 f = transform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
            }
        }

        public Vector2 Size => size;
        public float Strength => strength;
        public bool Gusting => gusting;
        public float EnemyPush => enemyPush;
        /// <summary>Güç çarpanı (sabit koridorda 1; ani hamlede sakin / hamle, yumuşatılmış).</summary>
        public float Factor => gusting ? _factor : 1f;
        public float CurrentStrength => strength * Factor;
        public WindPhase Phase => gusting ? PhaseAt(Clock, out _) : WindPhase.Steady;
        private float Fade => lifetime > 0f ? Mathf.Clamp01((lifetime - _age) / fadeSeconds) : 1f;
        private float Clock => (Application.isPlaying ? Time.time : 0f) + phaseOffset;

        /// <summary>Koddan kurulan koridor için (test, yüz). Görünümü yeniden kurar.</summary>
        public void Configure(Vector2 sz, float accel, Material mat, float life = 0f, float push = 0f, float drift = 1.2f)
        {
            size = sz;
            strength = Mathf.Max(0f, accel);
            if (mat != null) material = mat;
            lifetime = life;
            enemyPush = Mathf.Max(0f, push);
            knockDrift = Mathf.Max(0f, drift);
            _age = 0f;
            Rebuild();
        }

        /// <summary>Ani hamle ritmi (sn).</summary>
        public void SetGust(bool on, float calm = 3f, float warn = 1f, float gust = 2f, float offset = 0f, float calmK = 0.3f, float gustK = 1.6f)
        {
            gusting = on;
            calmSeconds = Mathf.Max(0.1f, calm);
            warnSeconds = Mathf.Max(0.1f, warn);
            gustSeconds = Mathf.Max(0.1f, gust);
            phaseOffset = offset;
            calmFactor = Mathf.Clamp01(calmK);
            gustFactor = Mathf.Max(1f, gustK);
            _factor = TargetFactor(Clock);
        }

        // 35: kenarın koyu alt çizgisi ve kalınlığı (yalnız koddan, Gale yüzü; serileşmez: düzenlerdeki koridorlar aynı kalır)
        private Color _edgeShadow = new Color(0f, 0f, 0f, 0f);
        private float _edgeWidthScale = 1.2f;

        /// <summary>35: kenarın altına koyu, geniş bir çizgi (açık zeminde de seçilsin) ve kenar kalınlığı (streakWidth × bu).</summary>
        public void SetOutline(Color shadow, float widthScale)
        {
            _edgeShadow = shadow;
            _edgeWidthScale = Mathf.Max(0.5f, widthScale);
            Rebuild();
        }

        public void SetLook(Color streak, Color edge, Color arrow)
        {
            streakColor = streak;
            edgeColor = edge;
            arrowColor = arrow;
            Rebuild();
        }

        /// <summary>Nokta (dünya) koridorun içinde mi (XZ; yükseklik önemsiz).</summary>
        public bool Contains(Vector3 world)
        {
            Vector3 l = transform.InverseTransformPoint(world);
            return Mathf.Abs(l.x) <= size.x * 0.5f && Mathf.Abs(l.z) <= size.y * 0.5f;
        }

        private WindPhase PhaseAt(float t, out float into)
        {
            float cycle = calmSeconds + warnSeconds + gustSeconds;
            float c = t - Mathf.Floor(t / cycle) * cycle;
            if (c < calmSeconds) { into = c; return WindPhase.Calm; }
            c -= calmSeconds;
            if (c < warnSeconds) { into = c; return WindPhase.Warning; }
            into = c - warnSeconds;
            return WindPhase.Gust;
        }

        private float TargetFactor(float t) => PhaseAt(t, out _) == WindPhase.Gust ? gustFactor : calmFactor;

        private void OnEnable()
        {
            if (Application.isPlaying && !Active.Contains(this)) Active.Add(this);
            _age = 0f;
            _factor = gusting ? TargetFactor(Clock) : 1f;
            Rebuild();
        }

        private void OnDisable() => Active.Remove(this);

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
            if (isActiveAndEnabled) UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(); };
        }
#endif

        /// <summary>Güç çarpanı fizik adımında yumuşatılır (zar ve kılavuz aynı değeri okur).</summary>
        private void FixedUpdate()
        {
            if (!Application.isPlaying || !gusting) return;
            _factor = Mathf.MoveTowards(_factor, TargetFactor(Clock), (gustFactor - calmFactor) / ramp * Time.fixedDeltaTime);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Time.deltaTime;
            if (lifetime > 0f)
            {
                _age += dt;
                if (_age >= lifetime)
                {
                    Active.Remove(this);
                    Destroy(gameObject);
                    return;
                }
            }
            _flow += CurrentStrength * streakSpeedPerAccel * dt;
            Rebuild();
        }

        private void Rebuild()
        {
            EnsureView();
            if (_mesh == null) return;
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            float fade = Fade;
            float pulse = 1f;
            var phase = gusting ? PhaseAt(Clock, out _) : WindPhase.Steady;
            if (phase == WindPhase.Warning) pulse = 1.2f + 0.5f * Mathf.Sin(Clock * 6f * Mathf.PI * 2f);
            else if (phase == WindPhase.Gust) pulse = 1.5f;
            else if (phase == WindPhase.Calm) pulse = 0.7f;
            _fx.Clear();

            // kenarlar (rüzgâr yönünde iki ince çizgi); 35: istenirse altında koyu geniş çizgi
            if (_edgeShadow.a > 0f)
            {
                var shadow = FxMesh.Lin(_edgeShadow, _edgeShadow.a * fade);
                for (int s = -1; s <= 1; s += 2)
                {
                    _line.Clear();
                    _line.Add(new Vector3(s * hx, lift - 0.001f, -hz));
                    _line.Add(new Vector3(s * hx, lift - 0.001f, hz));
                    _fx.Strip(_line, streakWidth * _edgeWidthScale * 2.6f, shadow, false);
                }
            }
            var edge = FxMesh.Lin(edgeColor, edgeColor.a * fade);
            for (int s = -1; s <= 1; s += 2)
            {
                _line.Clear();
                _line.Add(new Vector3(s * hx, lift, -hz));
                _line.Add(new Vector3(s * hx, lift, hz));
                _fx.Strip(_line, streakWidth * _edgeWidthScale, edge, false);
            }

            // akan çizgiler: yerleri dizinden (aynı koridor aynı desen), akış _flow ile; uçlarda söner
            int n = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y * streakDensity), 3, 160);
            float lenK = 0.6f + 0.4f * Mathf.Clamp01(Factor);
            for (int i = 0; i < n; i++)
            {
                float u = Hash(i * 2 + 1), v = Hash(i * 2 + 2), l = Hash(i * 7 + 3);
                float len = Mathf.Lerp(0.5f, 1.1f, l) * lenK;
                float span = size.y + len;
                float z = -hz - len + Mathf.Repeat(v * span + _flow * Mathf.Lerp(0.8f, 1.2f, l), span);
                float x = Mathf.Lerp(-hx * 0.9f, hx * 0.9f, u);
                float z0 = Mathf.Max(-hz, z), z1 = Mathf.Min(hz, z + len);
                if (z1 - z0 < 0.05f) continue;
                float mid = (z0 + z1) * 0.5f / Mathf.Max(0.01f, hz);
                float endFade = Mathf.Clamp01((1f - Mathf.Abs(mid)) * 4f);
                var c = FxMesh.Lin(streakColor, Mathf.Clamp01(streakColor.a * pulse * endFade * fade));
                _line.Clear();
                _line.Add(new Vector3(x, lift + 0.002f, z0));
                _line.Add(new Vector3(x, lift + 0.002f, z1));
                _fx.Strip(_line, streakWidth, c, false);
            }

            // yön okları (ortada, aralıklı)
            var ac = FxMesh.Lin(arrowColor, Mathf.Clamp01(arrowColor.a * (phase == WindPhase.Warning ? pulse * 1.4f : pulse) * fade));
            int arrows = Mathf.Max(1, Mathf.FloorToInt(size.y / arrowSpacing));
            float aw = Mathf.Min(0.45f, hx * 0.5f);
            for (int k = 0; k < arrows; k++)
            {
                float z = -hz + size.y * (k + 0.5f) / arrows;
                _line.Clear();
                _line.Add(new Vector3(-aw, lift + 0.004f, z - aw * 0.8f));
                _line.Add(new Vector3(0f, lift + 0.004f, z + aw * 0.4f));
                _line.Add(new Vector3(aw, lift + 0.004f, z - aw * 0.8f));
                _fx.Strip(_line, streakWidth * 1.6f, ac, false);
            }
            _fx.Apply(_mesh, new Bounds(new Vector3(0f, lift, 0f), new Vector3(size.x + 0.5f, 0.2f, size.y + 2.5f)));
        }

        private static float Hash(int i)
        {
            uint h = (uint)i * 2654435761u;
            h ^= h >> 13;
            h *= 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }

        private void EnsureView()
        {
            if (_view == null)
            {
                // editörde derleme sonrası alan sıfırlanır, kaydedilmeyen görünüm sahnede kalır: önce onu bul
                var old = transform.Find("WindView");
                if (old != null)
                {
                    if (Application.isPlaying) Destroy(old.gameObject);
                    else DestroyImmediate(old.gameObject);
                }
                _view = new GameObject("WindView") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
                _view.transform.SetParent(transform, false);
                _view.layer = gameObject.layer;
                _mesh = new Mesh { name = "WindLane", hideFlags = HideFlags.DontSave };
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
