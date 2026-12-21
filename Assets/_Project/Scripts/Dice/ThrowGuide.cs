using DiceSiege.Combat;
using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Dice
{
    /// <summary>
    /// Yorunge kilavuzu (09, Design Session #8). Nisan alinirken zarin ilk degecegi yerde halka ve onunde
    /// gucle buyuyen, sonen silik yuvarlanma kuyrugu. Havadaki yol tamamen ongorulebilir (sadece yercekimi):
    /// ilk degme olcumde +-0.2 m. Sonrasi (sekme, yuvarlanma) belirsiz; kuyruk bu belirsizligi gosterir
    /// (boy ve genislik olcumden, ThrowConfig egrileri). Ucus yayi bilerek cizilmez.
    /// Zar once duvara / engele / kaleye degecekse halka turuncu olur ve o noktanin zemindeki izine konur.
    /// Kuyruk yan ve arka duvarda yansir (acili atista zar duvardan donup ortaya gelir).
    /// 15 (Design Session #13, karar 3b): halkanin ortasinda ikon: Steady atista gelecek yuzun ikonu (eldeki ust yuz,
    /// FaceConfig.icon), Wild'da "?". Steady'de eldeki zarin ust yuzu nabiz gibi parlar (DieFaces.SetHighlight), Wild'da
    /// ve atinca soner; ayrica ust yuzu yuz renginde nabiz gibi atan bir cerceve cevirir. Steady'de kuyruk kayma
    /// olcumuyle (ThrowConfig.guideSteadyTail*): kisa ve dar.
    /// 22 (Design Session #22, K1 "A · Engine projeksiyonu"): halka 8 parcali nisan isareti (kehribar; duvara carpacaksa
    /// Copper), kuyruk kehribar ve ortasinda kesik cizgi (en olasi yuvarlanma yolu). Agi FxMesh kurar (T_Fx_Line, M_FxLine).
    /// </summary>
    public class ThrowGuide : MonoBehaviour
    {
        private const int RingSegments = 40;
        private const int ReticleArcs = 8;
        private const float ReticleGapDeg = 14f;
        private const float ReticleWidth = 0.09f;
        private const float DashWidth = 0.06f;
        private const int TailSegments = 14;
        private const float Lift = 0.035f;
        private const float StepTime = 0.01f;
        private const float MaxTime = 2.5f;

        [SerializeField] private DieThrower thrower;
        [SerializeField] private Transform vfxParent;
        [Tooltip("Halka: renkli cizgi malzemesi (22: M_FxLine; EffectRings ile ayni).")]
        [SerializeField] private Material ringMaterial;
        [Tooltip("Kuyruk: kose renkli saydam malzeme (M_Zone).")]
        [SerializeField] private Material tailMaterial;
        [Tooltip("Carpisma aranan katmanlar: zemin, duvar, engel, kale. Zar ve dusman haric.")]
        [SerializeField] private LayerMask hitMask = 1;
        [Tooltip("22: kehribar (240, 162, 28).")]
        [SerializeField] private Color groundColor = new Color32(240, 162, 28, 242);
        [Tooltip("22: duvar / engel: Copper (198, 113, 65).")]
        [SerializeField] private Color wallColor = new Color32(198, 113, 65, 242);
        [Tooltip("22: kuyruk kehribar.")]
        [SerializeField] private Color tailColor = new Color32(240, 162, 28, 255);
        [Tooltip("Zar merkezinin yan duvarda ulasabildigi en uc x (duvar ic yuzu 5 - zar yarisi 0.55).")]
        [SerializeField] private float wallX = 4.45f;
        [Tooltip("Zar merkezinin arka duvarda ulasabildigi en uc z.")]
        [SerializeField] private float backZ = 21.45f;
        [Tooltip("Duvardan sekince kuyrugun kalan boyu bu oranla kisalir.")]
        [SerializeField] private float wallBounceKeep = 0.65f;
        [Tooltip("15: Steady'de kayan zar duvardan dik bileseninin bu kadarini geri alir (sekme; yan bileseni korunur). Olcum: ~0.4.")]
        [SerializeField] private float steadyWallBounce = 0.4f;
        [Tooltip("15: Steady'de duvardan sonra kuyrugun kalan boyu bu oranla kisalir.")]
        [SerializeField] private float steadyWallKeep = 0.6f;

        [Header("Steady / Wild (15)")]
        [Tooltip("Ikon malzemesi (opak, dokusu _BaseMap; URP Unlit).")]
        [SerializeField] private Material iconMaterial;
        [Tooltip("Wild atista halkanin ortasindaki ikon ('?'). Steady'de gelecek yuzun ikonu.")]
        [SerializeField] private Texture2D unknownIcon;
        [Tooltip("Ikonun kenari (m). Halkanin icine sigar (halka yaricapi 0.45).")]
        [SerializeField] private float iconSize = 0.62f;
        [Tooltip("Steady'de eldeki zarin ust yuzunun vurgu parlamasi (DieFaces.SetHighlight). 0: kapali.")]
        [SerializeField] private float handGlow = 1.3f;
        [Tooltip("Steady'de eldeki zarin ust yuzunu ceviren yuz renginde parlayan cerceve: yuzun kenarindan payi (m).")]
        [SerializeField] private float haloMargin = 0.1f;
        [Tooltip("Cercevenin kalinligi (m), nabizla bu ile 1.6 kati arasinda.")]
        [SerializeField] private float haloWidth = 0.08f;
        [Tooltip("Cercevenin nabiz hizi (Hz).")]
        [SerializeField] private float haloPulseHz = 2.5f;

        private MeshRenderer _ring;   // 22: parçalı nişan işareti (yarıçap 1 m'de kurulur, ölçeklenir)
        private Mesh _dash;
        private MeshRenderer _dashRenderer;
        private MaterialPropertyBlock _ringBlock;
        private readonly DiceSiege.Fx.FxMesh _fx = new DiceSiege.Fx.FxMesh();
        private readonly System.Collections.Generic.List<Vector3> _dashPts = new System.Collections.Generic.List<Vector3>(4);
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        /// <summary>25: kızaran / püsküren lav bacası üstündeki halkanın rengi.</summary>
        private static readonly Color VentColor = new Color32(255, 64, 36, 242);
        private MeshRenderer _tailRenderer;
        private Mesh _tail;
        private readonly Vector3[] _tailVerts = new Vector3[(TailSegments + 1) * 3];
        private readonly Color[] _tailColors = new Color[(TailSegments + 1) * 3];
        private readonly Vector3[] _center = new Vector3[TailSegments + 1];
        private readonly float[] _halfW = new float[TailSegments + 1];
        private int[] _tailTris;
        private bool _trisSet;
        private bool _shown;
        // 15: ikon ve eldeki zar vurgusu
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private MeshRenderer _icon;
        private MaterialPropertyBlock _iconBlock;
        private Texture _iconTex;
        private DieFaces _glowFaces;
        private int _glowSlot = -1;
        private LineRenderer _halo;
        private readonly Vector3[] _haloPts = new Vector3[4];

        /// <summary>Son hesaplanan ilk degme noktasi (zeminde). Test ve olcum icin.</summary>
        public Vector3 LastContact { get; private set; }
        /// <summary>Son hesaplamada zar once duvara / engele mi degiyordu.</summary>
        public bool LastHitWall { get; private set; }
        /// <summary>25 (Storm Giant): son hesaplamada zarın ilk değmedeki hızı (rüzgârla döner; kuyruğun yönü).</summary>
        public Vector3 LastContactVelocity { get; private set; }
        /// <summary>15: son cizimde atis Steady miydi. Test icin.</summary>
        public bool LastSteady { get; private set; }
        /// <summary>15: halkadaki ikonun dokusu (Steady: yuz ikonu, Wild: '?'). Test icin.</summary>
        public Texture IconTexture => _iconTex;
        /// <summary>15: eldeki zarin cercevesi gorunuyor mu (Steady). Test icin.</summary>
        public bool HaloShown => _halo != null && _halo.enabled;

        private void Awake()
        {
            // 75 (2.0, Design Session #6): Steady ↔ Wild eşiği geçilince kısa yazı + hafif titreşim (UI/AimModeLabel)
            if (GetComponent<DiceSiege.UI.AimModeLabel>() == null) gameObject.AddComponent<DiceSiege.UI.AimModeLabel>();
            var parent = vfxParent != null ? vfxParent : transform;

            // 22: 8 parçalı nişan işareti (beyaz ağ, renk blokla); yarıçap 1 m, DrawRing ölçekler
            var ringGo = new GameObject("GuideRing");
            ringGo.transform.SetParent(parent, false);
            var ringMesh = new Mesh { name = "GuideReticle" };
            _fx.Clear();
            var arc = new Vector3[7];
            for (int s = 0; s < ReticleArcs; s++)
            {
                float a0 = 90f - s * 360f / ReticleArcs - ReticleGapDeg * 0.5f, a1 = a0 - (360f / ReticleArcs - ReticleGapDeg);
                for (int q = 0; q < arc.Length; q++)
                {
                    float a = Mathf.Lerp(a0, a1, q / (float)(arc.Length - 1)) * Mathf.Deg2Rad;
                    arc[q] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                }
                _fx.Strip(arc, ReticleWidth, Color.white, false);
            }
            // içe bakan dört kısa çentik (nişangah)
            for (int s = 0; s < 4; s++)
            {
                float a = (45f + 90f * s) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                _fx.Strip(new[] { d * 0.62f, d * 0.82f }, ReticleWidth * 0.8f, Color.white, false);
            }
            _fx.Apply(ringMesh, new Bounds(Vector3.zero, new Vector3(2.4f, 0.2f, 2.4f)));
            ringGo.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            _ring = ringGo.AddComponent<MeshRenderer>();
            _ring.sharedMaterial = ringMaterial;
            _ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ring.receiveShadows = false;
            _ring.enabled = false;
            _ringBlock = new MaterialPropertyBlock();

            // 22: kuyruğun ortasında kesik çizgi (en olası yuvarlanma yolu)
            var dashGo = new GameObject("GuideDash");
            dashGo.transform.SetParent(parent, false);
            _dash = new Mesh { name = "GuideDash" };
            _dash.MarkDynamic();
            dashGo.AddComponent<MeshFilter>().sharedMesh = _dash;
            _dashRenderer = dashGo.AddComponent<MeshRenderer>();
            _dashRenderer.sharedMaterial = ringMaterial;
            _dashRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _dashRenderer.receiveShadows = false;
            _dashRenderer.enabled = false;

            var tailGo = new GameObject("GuideTail");
            tailGo.transform.SetParent(parent, false);
            _tail = new Mesh { name = "GuideTail" };
            _tail.MarkDynamic();
            tailGo.AddComponent<MeshFilter>().sharedMesh = _tail;
            _tailRenderer = tailGo.AddComponent<MeshRenderer>();
            _tailRenderer.sharedMaterial = tailMaterial;
            _tailRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tailRenderer.receiveShadows = false;
            _tailRenderer.enabled = false;

            // 15: ikon: halkanin ortasinda zemine yatik kare
            var iconGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            iconGo.name = "GuideIcon";
            var iconCol = iconGo.GetComponent<Collider>();
            if (iconCol != null) Destroy(iconCol);
            iconGo.transform.SetParent(parent, false);
            iconGo.transform.localScale = Vector3.one * iconSize;
            _icon = iconGo.GetComponent<MeshRenderer>();
            if (iconMaterial != null) _icon.sharedMaterial = iconMaterial;
            _icon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _icon.receiveShadows = false;
            _icon.enabled = false;
            _iconBlock = new MaterialPropertyBlock();

            // 15: eldeki zarin ust yuzunu ceviren parlayan cerceve (Steady)
            var haloGo = new GameObject("GuideHandHalo");
            haloGo.transform.SetParent(parent, false);
            _halo = haloGo.AddComponent<LineRenderer>();
            _halo.useWorldSpace = true;
            _halo.loop = true;
            _halo.positionCount = 4;
            _halo.numCornerVertices = 3;
            _halo.alignment = LineAlignment.TransformZ;
            haloGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // cizgi yuzu yukari baksin
            _halo.sharedMaterial = ringMaterial;
            _halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _halo.receiveShadows = false;
            _halo.enabled = false;

            // ucgenler: her kesitte sol-orta-sag uc kose, ardisik kesitler arasinda 4 ucgen
            _tailTris = new int[TailSegments * 12];
            int k = 0;
            for (int s = 0; s < TailSegments; s++)
            {
                int a = s * 3, b = (s + 1) * 3;
                _tailTris[k++] = a; _tailTris[k++] = b; _tailTris[k++] = a + 1;
                _tailTris[k++] = a + 1; _tailTris[k++] = b; _tailTris[k++] = b + 1;
                _tailTris[k++] = a + 1; _tailTris[k++] = b + 1; _tailTris[k++] = a + 2;
                _tailTris[k++] = a + 2; _tailTris[k++] = b + 1; _tailTris[k++] = b + 2;
            }
        }

        private void LateUpdate()
        {
            int die = thrower != null && thrower.isActiveAndEnabled ? thrower.AimDie : -1;
            if (die < 0 || die >= thrower.Count)
            {
                Show(false);
                SetHandGlow(null, -1);
                DrawHalo(null, Color.white);
                return;
            }
            var body = thrower.Dice[die].Body;
            Vector3 dir = thrower.AimDirection;
            float power = thrower.AimPower;
            bool steady = thrower.IsSteady(die, power);   // 15: zar basina esik (meta + esya)
            Predict(body.position, thrower.LaunchVelocity(dir, power), out Vector3 contact, out bool wall);
            LastContact = contact;
            LastHitWall = wall;
            LastSteady = steady;
            DrawRing(contact, wall);
            DrawTail(contact, TailDirection(dir), power, steady);

            // 15: Steady: gelecek yuz (eldeki ust yuz) halkada ve elde parlar; Wild: '?'
            var faces = thrower.FacesAt(die);
            int top = thrower.Dice[die].TopFaceIndex();
            var face = faces != null ? faces.Face(top) : null;
            DrawIcon(contact, steady ? (face != null && face.icon != null ? face.icon : unknownIcon) : unknownIcon);
            SetHandGlow(steady ? faces : null, top);
            DrawHalo(steady ? thrower.Dice[die] : null, faces != null ? faces.ColorOf(top) : Color.white);
            Show(true);
        }

        /// <summary>
        /// 15: Steady'de eldeki zarin ust yuzunu yuz renginde, nabiz gibi atan bir cerceveyle cevirir (emisyon parlamasi
        /// parlak yuzlerde az fark ediliyor). Eldeki zar hep 90 derecelik duruslarda: cerceve dunya eksenlerine hizali.
        /// </summary>
        private void DrawHalo(DieBody die, Color color)
        {
            if (_halo == null) return;
            if (die == null) { _halo.enabled = false; return; }
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * haloPulseHz * 2f * Mathf.PI);
            float h = die.FlatHeight + haloMargin;
            Vector3 top = die.Body.position + Vector3.up * (die.FlatHeight + 0.02f);
            _haloPts[0] = top + new Vector3(-h, 0f, -h);
            _haloPts[1] = top + new Vector3(-h, 0f, h);
            _haloPts[2] = top + new Vector3(h, 0f, h);
            _haloPts[3] = top + new Vector3(h, 0f, -h);
            _halo.SetPositions(_haloPts);
            _halo.widthMultiplier = haloWidth * (1f + 0.6f * wave);
            var c = color; c.a = 0.55f + 0.45f * wave;
            _halo.startColor = c;
            _halo.endColor = c;
            _halo.enabled = true;
        }

        private void OnDisable()
        {
            SetHandGlow(null, -1);
            if (_halo != null) _halo.enabled = false;
        }

        /// <summary>15: halkanin ortasina ikonu koyar (zemine yatik, halkanin hemen ustunde).</summary>
        private void DrawIcon(Vector3 c, Texture tex)
        {
            if (_icon == null) return;
            _icon.transform.SetPositionAndRotation(new Vector3(c.x, Lift * 2f, c.z), Quaternion.Euler(90f, 0f, 0f));
            if (tex == _iconTex) return;
            _iconTex = tex;
            _icon.GetPropertyBlock(_iconBlock);
            if (tex != null) _iconBlock.SetTexture(BaseMapId, tex);
            _icon.SetPropertyBlock(_iconBlock);
        }

        /// <summary>15: eldeki zarin yuzunu vurgular (Steady); null: onceki vurguyu kapatir.</summary>
        private void SetHandGlow(DieFaces faces, int slot)
        {
            if (faces == null || handGlow <= 0f) slot = -1;
            if (faces == _glowFaces && slot == _glowSlot) return;
            if (_glowFaces != null && _glowFaces != faces) _glowFaces.ClearHighlight();
            _glowFaces = slot >= 0 ? faces : null;
            _glowSlot = slot;
            if (_glowFaces != null) _glowFaces.SetHighlight(slot, handGlow);
        }

        /// <summary>
        /// 25 (Storm Giant): kuyruğun yönü: rüzgâr koridoru varsa zarın inerken gittiği yatay yön (rüzgârla döner), yoksa
        /// atış yönü.
        /// </summary>
        private Vector3 TailDirection(Vector3 aim)
        {
            if (WindLane.Count == 0) return aim;
            Vector3 h = LastContactVelocity;
            h.y = 0f;
            return h.sqrMagnitude > 0.25f ? h.normalized : aim;
        }

        /// <summary>
        /// Havadaki yolu kucuk adimlarla izler (yercekimi; zar dondugu icin sapmaz) ve ilk carpismayi bulur.
        /// Carpisma zeminde degilse (duvar, engel, kale) wall = true; nokta zeminin o noktadaki izi.
        /// 25 (Storm Giant): rüzgâr koridorlarının ivmesi her adımda eklenir (zarla aynı: WindLane.AccelAt).
        /// </summary>
        public bool Predict(Vector3 start, Vector3 velocity, out Vector3 contact, out bool wall)
        {
            var cfg = thrower.Config;
            float r = cfg.guideContactRadius;
            Vector3 g = Physics.gravity;
            bool windy = WindLane.Count > 0;
            Vector3 p = start, v = velocity;
            for (float t = 0f; t < MaxTime; t += StepTime)
            {
                Vector3 a = windy ? g + WindLane.AccelAt(p, p.y < r + 0.25f) : g;
                Vector3 next = p + v * StepTime + 0.5f * a * (StepTime * StepTime);
                Vector3 seg = next - p;
                float len = seg.magnitude;
                if (len > 1e-5f && Physics.SphereCast(p, r, seg / len, out RaycastHit hit, len, hitMask, QueryTriggerInteraction.Ignore))
                {
                    Vector3 c = p + seg / len * hit.distance;
                    wall = hit.normal.y < 0.5f;
                    contact = new Vector3(c.x, 0f, c.z);
                    LastContactVelocity = v;
                    return true;
                }
                p = next;
                v += a * StepTime;
                if (p.y < -1f) break;
            }
            contact = new Vector3(p.x, 0f, p.z);
            LastContactVelocity = v;
            wall = false;
            return false;
        }

        private void DrawRing(Vector3 c, bool wall)
        {
            float r = thrower.Config.guideRingRadius;
            _ring.transform.SetPositionAndRotation(new Vector3(c.x, Lift * 1.5f, c.z), Quaternion.identity);
            _ring.transform.localScale = new Vector3(r, 1f, r);
            // 25: halka kızaran / püsküren lav bacasının üstündeyse kırmızı (zar fırlayabilir)
            bool hot = LavaVent.Count > 0 && LavaVent.HotAt(c);
            _ringBlock.SetColor(ColorId, hot ? VentColor : wall ? wallColor : groundColor);   // malzeme rengi: Unity Linear'a çevirir
            _ring.SetPropertyBlock(_ringBlock);
        }

        /// <summary>
        /// Kuyruk orta cizgisini ve yari genisliklerini kurar: ilk degmeden atis yonunde, yan ve arka duvarda
        /// yansir (zar seker; kalan boy wallBounceKeep ile kisalir). Genislik halka boyundan baslar, %35'te tam,
        /// ucta yuvarlak kapanir. Olcum (09): acili atista zar yan duvardan donup ortaya geri gelir.
        /// </summary>
        public void BuildTail(Vector3 c, Vector3 dir, float power) =>
            BuildTail(c, dir, power, thrower.IsSteady(Mathf.Max(0, thrower.AimDie), power));

        /// <summary>Kuyrugu kurar; steady (15): kayma olcumunun egrileri (kisa, dar).</summary>
        public void BuildTail(Vector3 c, Vector3 dir, float power, bool steady)
        {
            var cfg = thrower.Config;
            // 25: gezegenin fiziği (Crystal Rock: düşük yerçekiminde zar yerde daha uzun gider; çarpan ölçümle)
            float length = Mathf.Max(0.1f, (steady ? cfg.guideSteadyTailLength : cfg.guideTailLength).Evaluate(power) * PlanetPhysics.TailScale);
            float halfW = Mathf.Max(cfg.guideRingRadius, (steady ? cfg.guideSteadyTailHalfWidth : cfg.guideTailHalfWidth).Evaluate(power));
            float r0 = cfg.guideRingRadius;
            Vector3 f = new Vector3(dir.x, 0f, dir.z).normalized;
            Vector3 p = new Vector3(c.x, Lift, c.z);
            float ds = length / TailSegments;
            for (int s = 0; s <= TailSegments; s++)
            {
                float u = (float)s / TailSegments;
                float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.35f));
                float close = Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Max(0f, (u - 0.6f) / 0.4f), 2f)));
                _center[s] = p;
                _halfW[s] = Mathf.Lerp(r0, halfW, open) * close;
                // 25: yuzey alaninda (buz) zar daha uzaga kayar: kuyruk orada uzar
                Vector3 next = p + f * (ds * SurfaceZone.TailMultiplierAt(p, steady));
                if (Mathf.Abs(next.x) > wallX)
                {
                    float sign = Mathf.Sign(next.x);
                    next.x = sign * wallX - (next.x - sign * wallX) * (steady ? steadyWallBounce : 1f);
                    f.x = -f.x * (steady ? steadyWallBounce : 1f);
                    f = f.normalized;
                    ds *= steady ? steadyWallKeep : wallBounceKeep;
                }
                if (next.z > backZ)
                {
                    next.z = backZ - (next.z - backZ) * (steady ? steadyWallBounce : 1f);
                    f.z = -f.z * (steady ? steadyWallBounce : 1f);
                    f = f.normalized;
                    ds *= steady ? steadyWallKeep : wallBounceKeep;
                }
                p = next;
            }
        }

        /// <summary>Kilavuz su an ciziliyor mu (nisan aliniyor).</summary>
        public bool IsShowing => _shown;

        /// <summary>
        /// 10: zar bu noktanin yakinindan (reach) alcaktan gececek mi: ilk degme noktasi ya da kuyrugun orta cizgisi
        /// (en olasi yuvarlanma yolu). Buff'in nisan geri bildirimi icin. Kuyruk genisligi (belirsizlik) sayilmaz.
        /// </summary>
        public bool PassesNear(Vector3 point, float reach)
        {
            if (!_shown) return false;
            point.y = Lift;
            float r2 = reach * reach;
            if ((point - _center[0]).sqrMagnitude <= r2) return true;
            for (int i = 0; i < TailSegments; i++)
            {
                Vector3 a = _center[i], b = _center[i + 1];
                Vector3 ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
                if ((point - (a + ab * t)).sqrMagnitude <= r2) return true;
            }
            return false;
        }

        /// <summary>Nokta son kurulan kuyrugun (ya da halkanin) icinde mi. Test ve olcum icin.</summary>
        public bool InTail(Vector3 point, float tolerance)
        {
            point.y = Lift;
            float r0 = thrower.Config.guideRingRadius;
            if ((point - _center[0]).magnitude <= r0 + tolerance) return true;
            for (int i = 0; i < TailSegments; i++)
            {
                Vector3 a = _center[i], b = _center[i + 1];
                Vector3 ab = b - a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
                float w = Mathf.Lerp(_halfW[i], _halfW[i + 1], t);
                if ((point - (a + ab * t)).magnitude <= w + tolerance) return true;
            }
            return false;
        }

        private void DrawTail(Vector3 c, Vector3 dir, float power, bool steady)
        {
            BuildTail(c, dir, power, steady);
            float alpha0 = thrower.Config.guideTailAlpha;
            for (int s = 0; s <= TailSegments; s++)
            {
                float u = (float)s / TailSegments;
                Vector3 prev = _center[Mathf.Max(0, s - 1)], next = _center[Mathf.Min(TailSegments, s + 1)];
                Vector3 f = next - prev;
                f.y = 0f;
                f = f.sqrMagnitude > 1e-6f ? f.normalized : new Vector3(dir.x, 0f, dir.z).normalized;
                Vector3 side = new Vector3(f.z, 0f, -f.x) * _halfW[s];
                _tailVerts[s * 3] = _center[s] - side;
                _tailVerts[s * 3 + 1] = _center[s];
                _tailVerts[s * 3 + 2] = _center[s] + side;
                // 22: Mesh.colors Linear'a çevrilmez (çevrilmezse soluk)
                var lin = QualitySettings.activeColorSpace == ColorSpace.Linear ? tailColor.linear : tailColor;
                var edge = lin; edge.a = 0f;
                var center = lin; center.a = alpha0 * (1f - u);
                _tailColors[s * 3] = edge;
                _tailColors[s * 3 + 1] = center;
                _tailColors[s * 3 + 2] = edge;
            }
            _tail.vertices = _tailVerts;
            _tail.colors = _tailColors;
            if (!_trisSet) { _tail.triangles = _tailTris; _trisSet = true; }
            _tail.RecalculateBounds();
            DrawDashes();
        }

        // 22: orta çizgide kesikler: iki segmentte bir, uca doğru incelir ve söner
        private void DrawDashes()
        {
            if (_dash == null) return;
            _fx.Clear();
            var lin = QualitySettings.activeColorSpace == ColorSpace.Linear ? tailColor.linear : tailColor;
            for (int s = 1; s < TailSegments - 1; s += 2)
            {
                float u = (float)s / TailSegments;
                _dashPts.Clear();
                _dashPts.Add(_center[s] + Vector3.up * 0.005f);
                _dashPts.Add(_center[s + 1] + Vector3.up * 0.005f);
                var c = lin; c.a = 0.85f * (1f - u);
                _fx.Strip(_dashPts, DashWidth * (1f - 0.5f * u), c, false);
            }
            _fx.Apply(_dash, new Bounds(_center[TailSegments / 2], new Vector3(30f, 1f, 30f)));
        }

        private void Show(bool on)
        {
            if (_shown == on) return;
            _shown = on;
            _ring.enabled = on;
            _tailRenderer.enabled = on;
            if (_dashRenderer != null) _dashRenderer.enabled = on;
            if (_icon != null) _icon.enabled = on;
        }
    }
}
