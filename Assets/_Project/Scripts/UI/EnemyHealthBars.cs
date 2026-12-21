using System.Collections.Generic;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.UI
{
    /// <summary>
    /// Düşman can çubukları (24, geliştirici: "Akıllı gösterimi deneyebiliriz"): EnemyConfig.alwaysShowHpBar olanlarda (Shield
    /// Tank, elitler) hep; diğerlerinde yalnız hasar alıp hayatta kalınca, son vuruştan sonra showSeconds kadar (sonunda söner).
    /// Boss'ta yok (HUD'da büyük çubuk). Hepsi tek bir dünya ağında (FxMesh + M_FxLine, tek çizim): her çubuk kameraya bakan iki
    /// dörtgen (koyu zemin + dolgu), gövdenin üstünde. Tam ekran arayüz açıkken ve menüde gizli.
    /// </summary>
    public class EnemyHealthBars : MonoBehaviour
    {
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private RunController run;
        [SerializeField] private Camera cam;
        [Tooltip("Köşe renkli, sert kenarlı şekiller (M_FxLine).")]
        [SerializeField] private Material material;
        [Tooltip("Hasar alan düşmanın çubuğu bu kadar görünür (sn); sonda söner.")]
        [SerializeField] private float showSeconds = 2f;
        [SerializeField] private float fadeSeconds = 0.35f;
        [Tooltip("Çubuk genişliği = düşman yarıçapı × bu, sınırlar arasında (m).")]
        [SerializeField] private float widthPerRadius = 2.2f;
        [SerializeField] private Vector2 widthRange = new Vector2(0.8f, 1.9f);
        [SerializeField] private float height = 0.16f;
        [Tooltip("Zemin çerçevesi kalınlığı (m).")]
        [SerializeField] private float border = 0.035f;
        [Tooltip("Gövdenin üstünden yukarı (m).")]
        [SerializeField] private float lift = 0.35f;
        [SerializeField] private Color backColor = new Color(0.03f, 0.04f, 0.08f, 0.85f);
        [SerializeField] private Color fillColor = new Color(0.91f, 0.30f, 0.26f, 1f);
        [SerializeField] private Color eliteFillColor = new Color(1f, 0.78f, 0.24f, 1f);

        private readonly Dictionary<Enemy, float> _lastHit = new Dictionary<Enemy, float>(64);
        private readonly List<Enemy> _drop = new List<Enemy>(16);
        private readonly FxMesh _fx = new FxMesh();
        private Mesh _mesh;
        private MeshRenderer _renderer;

        /// <summary>Test: son karede çizilen çubuk sayısı.</summary>
        public int VisibleCount { get; private set; }

        private void Awake()
        {
            if (cam == null) cam = Camera.main;
            var go = new GameObject("EnemyHealthBarsMesh");
            go.transform.SetParent(transform, false);
            _mesh = new Mesh { name = "EnemyHealthBars" };
            _mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
        }

        private void OnEnable()
        {
            if (enemies != null) enemies.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (enemies != null) enemies.Damaged -= OnDamaged;
            _lastHit.Clear();
            if (_mesh != null) _mesh.Clear();
            VisibleCount = 0;
        }

        private void OnDamaged(Enemy e, float amount)
        {
            if (e != null) _lastHit[e] = Time.time;
        }

        private void LateUpdate()
        {
            _fx.Clear();
            VisibleCount = 0;
            bool show = enemies != null && cam != null && (run == null || run.State != RunState.Menu) && !UiCover.Covered;
            if (show)
            {
                Vector3 right = cam.transform.right, up = cam.transform.up, toCam = -cam.transform.forward;
                float hpMul = Mathf.Max(0.01f, enemies.HpMultiplier);
                foreach (var e in enemies.Active)
                {
                    if (e == null || !e.IsAlive || e.Config == null || e.Config.isBoss) continue;
                    float max = Mathf.Max(1f, e.MaxHp > 0f ? e.MaxHp : e.Config.maxHp * hpMul);   // 27: gezegenin can ayarı
                    float frac = Mathf.Clamp01(e.Hp / max);
                    float alpha;
                    if (e.Config.alwaysShowHpBar) alpha = 1f;
                    else
                    {
                        if (frac >= 0.999f || !_lastHit.TryGetValue(e, out float hit)) continue;
                        float age = Time.time - hit;
                        if (age > showSeconds) continue;
                        alpha = Mathf.Clamp01((showSeconds - age) / Mathf.Max(0.01f, fadeSeconds));
                    }
                    float w = Mathf.Clamp(e.Config.radius * widthPerRadius, widthRange.x, widthRange.y);
                    Vector3 c = e.Position + Vector3.up * (e.Config.height + lift) + toCam * 0.4f;
                    Quad(c, right, up, w + border * 2f, height + border * 2f, 0f, FxMesh.Lin(backColor, backColor.a * alpha));
                    Color fill = e.Config.alwaysShowHpBar && e.Config.maxHp >= 150f ? eliteFillColor : fillColor;
                    Quad(c - right * (w * (1f - frac) * 0.5f) + toCam * 0.01f, right, up, w * frac, height, 0f, FxMesh.Lin(fill, alpha));
                    VisibleCount++;
                }
                // ölenlerin kaydını temizle
                _drop.Clear();
                foreach (var kv in _lastHit) if (kv.Key == null || !kv.Key.IsAlive) _drop.Add(kv.Key);
                foreach (var e in _drop) _lastHit.Remove(e);
            }
            if (_mesh != null) _fx.Apply(_mesh, new Bounds(Vector3.zero, Vector3.one * 200f));
        }

        private void Quad(Vector3 center, Vector3 right, Vector3 up, float w, float h, float unused, Color color)
        {
            if (w <= 0.0001f) return;
            Vector3 r = right * (w * 0.5f), u = up * (h * 0.5f);
            int i = _fx.Count;
            _fx.Add(center - r - u, color, 0.5f);
            _fx.Add(center + r - u, color, 0.5f);
            _fx.Add(center + r + u, color, 0.5f);
            _fx.Add(center - r + u, color, 0.5f);
            _fx.Tri(i, i + 2, i + 1);
            _fx.Tri(i, i + 3, i + 2);
        }
    }
}
