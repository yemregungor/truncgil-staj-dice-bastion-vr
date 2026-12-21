using UnityEngine;

namespace DiceSiege.Core
{
    /// <summary>
    /// Kamerayı referans en-boy oranının GENİŞLİĞİNE kilitler (05).
    /// Referanstan uzun (dar) ekranlarda dikey görüş büyür, yatay görüş sabit kalır:
    /// yan duvarlar hiçbir telefonda kırpılmaz.
    /// Perspektifte dikey görüş açısını, ortografikte (17, 29.09) ortografik boyutu ayarlar.
    /// Ortografikte (18, 30.09) kadraj alta sabitlenir ve gerekirse uzaklaşır: ekranın alt kenarı
    /// <see cref="frameBottom"/>'un (reaktörün arkası) hemen altında kalır, <see cref="frameTop"/> (kapının tepesi)
    /// üstteki HUD'un altında görünür. Genişlik kilidiyle bu ikisi sığmıyorsa (16:9, 18:9, tablet) kamera uzaklaşır;
    /// sığıyorsa (19.5:9, 20:9) fazla alan üste gider. Kamera kendi yukarı ekseninde kayar.
    /// Sadece çalışırken uygulanır; sahnedeki değerler değişmez.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraWidthFit : MonoBehaviour
    {
        [Tooltip("Genişliği kilitlenen referans oran (genişlik / yükseklik). Portrait 16:9 = 0.5625.")]
        [SerializeField] private float referenceAspect = 9f / 16f;
        [Tooltip("Referans oranda dikey görüş açısı (derece), perspektif kamera için. 0 ise kameranın başlangıç değeri alınır.")]
        [SerializeField] private float referenceVerticalFov = 0f;
        [Tooltip("Referans oranda ortografik boyut (yarım yükseklik, metre), ortografik kamera için. 0 ise kameranın başlangıç değeri alınır.")]
        [SerializeField] private float referenceOrthoSize = 0f;

        [Header("Kadraj (ortografik, 18)")]
        [Tooltip("Ekranın altında kalması gereken en alçak dünya noktası (reaktörün arka alt kenarı).")]
        [SerializeField] private Vector3 frameBottom = new Vector3(0f, -0.25f, -2.41f);
        [Tooltip("HUD'un altında görünmesi gereken en yüksek dünya noktası (kapının tepesi).")]
        [SerializeField] private Vector3 frameTop = new Vector3(0f, 2.8f, 21.8f);
        [Tooltip("Alt ve üst noktaların ekran kenarından / HUD'dan payı (metre, ekranın yukarı ekseninde).")]
        [SerializeField] private float frameMargin = 0.4f;
        [Tooltip("Üst HUD şeridinin yüksekliği (piksel, referans genişlikte). Güvenli alan (çentik) payı ayrıca eklenir.")]
        [SerializeField] private float hudTopPixels = 278f;
        [Tooltip("UI referans genişliği (PanelSettings, genişliğe göre ölçek).")]
        [SerializeField] private float hudReferenceWidth = 1080f;

        private Camera _cam;
        private CameraShake _shake;
        private Vector3 _basePos;
        private float _refFov;
        private float _refSize;
        private int _w, _h;
        private Rect _safe;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _shake = GetComponent<CameraShake>();
            _basePos = transform.position;
            _refFov = referenceVerticalFov > 0f ? referenceVerticalFov : _cam.fieldOfView;
            _refSize = referenceOrthoSize > 0f ? referenceOrthoSize : _cam.orthographicSize;
            Apply();
        }

        private void LateUpdate()
        {
            if (Screen.width != _w || Screen.height != _h || Screen.safeArea != _safe) Apply();
        }

        private void Apply()
        {
            _w = Screen.width;
            _h = Screen.height;
            _safe = Screen.safeArea;
            if (_w <= 0 || _h <= 0) return;
            float aspect = (float)_w / _h;
            if (_cam.orthographic)
            {
                FrameFor(_w, _h, _h - _safe.yMax, out float size, out float shift);
                _cam.orthographicSize = size;
                transform.position = _basePos + transform.up * shift;
                if (_shake != null) _shake.SetBase(transform.localPosition);
            }
            else _cam.fieldOfView = FovFor(aspect);
        }

        /// <summary>Ortografik kadraj: verilen ekran boyutunda (piksel) ve üst güvenli alan payında (piksel)
        /// ortografik boyut ile kameranın başlangıç konumundan yukarı eksenindeki kayması (metre).</summary>
        public void FrameFor(int width, int height, float safeTopPixels, out float size, out float shift)
        {
            float aspect = (float)width / height;
            Vector3 up = transform.up;
            Vector3 origin = Application.isPlaying ? _basePos : transform.position;   // editörde kamera başlangıç yerinde
            float bottom = Vector3.Dot(frameBottom - origin, up) - frameMargin;
            float top = Vector3.Dot(frameTop - origin, up) + frameMargin;
            float hud = Mathf.Clamp((hudTopPixels * width / hudReferenceWidth + Mathf.Max(0f, safeTopPixels)) / height, 0f, 0.8f);
            float fit = (top - bottom) / (2f * (1f - hud));
            size = Mathf.Max(SizeFor(aspect), fit);
            shift = bottom + size;
        }

        /// <summary>Verilen en-boy oranında (genişlik / yükseklik) kullanılacak dikey görüş açısı (perspektif).</summary>
        public float FovFor(float aspect)
        {
            float refFov = _refFov > 0f ? _refFov : referenceVerticalFov;
            if (aspect >= referenceAspect || aspect <= 0f) return refFov;
            float tanHalfHorizontal = Mathf.Tan(refFov * 0.5f * Mathf.Deg2Rad) * referenceAspect;
            return 2f * Mathf.Atan(tanHalfHorizontal / aspect) * Mathf.Rad2Deg;
        }

        /// <summary>Genişlik kilidiyle verilen en-boy oranında kullanılacak ortografik boyut: dar ekranda yatay genişlik sabit kalır.</summary>
        public float SizeFor(float aspect)
        {
            float refSize = _refSize > 0f ? _refSize : referenceOrthoSize;
            if (aspect >= referenceAspect || aspect <= 0f) return refSize;
            return refSize * referenceAspect / aspect;
        }
    }
}
