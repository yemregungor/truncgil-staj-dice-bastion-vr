using UnityEngine;

namespace DiceSiege.Dice
{
    /// <summary>
    /// 16 (görsel yön B+D): zarın sahte parıltısı ve blob gölgesi.
    /// Hale: zarın arkasında kameraya bakan, eklemeli (additive) yumuşak ışık düzlemi (bloom yok, K2).
    /// Blob gölge: zarın altında zemine yatık yumuşak disk; zar yükseldikçe büyür ve silikleşir (gerçek zamanlı gölge kapalı).
    /// İkisi de zarın alt nesnesi; konum ve dönüş her karede dünya uzayında yeniden kurulur (zarın taklasından etkilenmez).
    /// </summary>
    public class DieDecor : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static Mesh _quad;

        [SerializeField] private Material haloMaterial;
        [SerializeField] private Material blobMaterial;
        [Header("Hale")]
        [SerializeField] private float haloSize = 2.6f;
        [Tooltip("Hale düzlemi zarın merkezinden kameradan uzağa bu kadar itilir (zar ortasını örter).")]
        [SerializeField] private float haloPushBack = 0.7f;
        [Header("Blob gölge")]
        [SerializeField] private float blobSize = 1.5f;
        [SerializeField] private float blobMaxSize = 2.4f;
        [SerializeField, Range(0f, 1f)] private float blobAlpha = 0.55f;
        [SerializeField, Range(0f, 1f)] private float blobMinAlpha = 0.12f;
        [Tooltip("Bu yükseklikte (m) blob en büyük ve en silik halinde.")]
        [SerializeField] private float blobFadeHeight = 6f;
        [SerializeField] private float groundY = 0.012f;

        private Transform _halo, _blob;
        private MeshRenderer _blobRenderer, _haloRenderer;
        private MaterialPropertyBlock _haloBlock;
        private MaterialPropertyBlock _block;
        private Color _blobBase;
        private Camera _cam;
        // 75 (2.0): yüz tetiklenince hale parlaması
        private Color? _skinTint;
        private Color _flashColor;
        private float _flashAge = -1f;
        private const float FlashTime = 0.5f;

        public bool HaloVisible => _halo != null && _halo.gameObject.activeInHierarchy;

        private void Awake()
        {
            if (_quad == null) _quad = BuildQuad();
            if (haloMaterial != null)
            {
                var h = MakeChild("Halo", haloMaterial);
                _halo = h.transform;
                _haloRenderer = h.GetComponent<MeshRenderer>();
            }
            if (blobMaterial != null)
            {
                var go = MakeChild("Blob", blobMaterial);
                _blob = go.transform;
                _blobRenderer = go.GetComponent<MeshRenderer>();
                _blobBase = blobMaterial.HasProperty(ColorId) ? blobMaterial.GetColor(ColorId) : new Color(0f, 0f, 0f, 0.5f);
                _block = new MaterialPropertyBlock();
            }
        }

        /// <summary>59: halenin rengi (zar kaplaması). null: malzemenin kendi rengi. Alfa malzemeninki kalır.</summary>
        public void SetHaloTint(Color? tint)
        {
            _skinTint = tint;
            if (_flashAge >= 0f) return;   // parlama bitince uygulanır
            ApplyTint(tint);
        }

        /// <summary>75 (2.0): halenin kısa parlaması (yüzün rengi; büyür, söner, kaplamanın rengine döner). Sürekli parlama yok.</summary>
        public void Flash(Color c)
        {
            if (_haloRenderer == null) return;
            _flashColor = c;
            _flashAge = 0f;
        }

        private void ApplyTint(Color? tint)
        {
            if (_haloRenderer == null) return;
            if (tint == null)
            {
                _haloRenderer.SetPropertyBlock(null);
                return;
            }
            if (_haloBlock == null) _haloBlock = new MaterialPropertyBlock();
            Color baseC = haloMaterial != null && haloMaterial.HasProperty(ColorId) ? haloMaterial.GetColor(ColorId) : Color.white;
            Color c = tint.Value;
            c.a = baseC.a;
            _haloBlock.SetColor(ColorId, c);
            _haloRenderer.SetPropertyBlock(_haloBlock);
        }

        private GameObject MakeChild(string childName, Material mat)
        {
            var go = new GameObject(childName);
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private void LateUpdate()
        {
            Vector3 p = transform.position;
            if (_halo != null)
            {
                if (_cam == null) _cam = Camera.main;
                if (_cam != null)
                {
                    Vector3 fwd = _cam.transform.forward;
                    _halo.SetPositionAndRotation(p + fwd * haloPushBack, _cam.transform.rotation);
                    float grow = 1f;
                    if (_flashAge >= 0f)
                    {
                        _flashAge += Time.deltaTime;
                        float k = 1f - Mathf.Clamp01(_flashAge / FlashTime);   // 1 → 0
                        k *= k;
                        grow = 1f + 0.8f * k;
                        if (_haloBlock == null) _haloBlock = new MaterialPropertyBlock();
                        Color baseC = haloMaterial != null && haloMaterial.HasProperty(ColorId) ? haloMaterial.GetColor(ColorId) : Color.white;
                        Color from = _skinTint ?? baseC;
                        Color c = Color.Lerp(from, _flashColor, k);
                        c.a = Mathf.Min(1f, baseC.a * (1f + 0.9f * k));
                        _haloBlock.SetColor(ColorId, c);
                        _haloRenderer.SetPropertyBlock(_haloBlock);
                        if (_flashAge >= FlashTime) { _flashAge = -1f; ApplyTint(_skinTint); }
                    }
                    _halo.localScale = Vector3.one * haloSize * grow;
                }
            }
            if (_blob != null)
            {
                float h = Mathf.Clamp01(Mathf.Max(0f, p.y) / Mathf.Max(0.01f, blobFadeHeight));
                _blob.SetPositionAndRotation(new Vector3(p.x, groundY, p.z), Quaternion.Euler(90f, 0f, 0f));
                _blob.localScale = Vector3.one * Mathf.Lerp(blobSize, blobMaxSize, h);
                var c = _blobBase;
                c.a = Mathf.Lerp(blobAlpha, blobMinAlpha, h);
                _block.SetColor(ColorId, c);
                _blobRenderer.SetPropertyBlock(_block);
            }
        }

        private static Mesh BuildQuad()
        {
            var m = new Mesh { name = "DieDecorQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, Vector3.one);
            return m;
        }
    }
}
