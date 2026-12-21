using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Fx
{
    /// <summary>Yüzün gökten gelişinin biçimi (75, 2.0: "zar ana gemiden destek çağırır"). Sıra kayıtlı (yalnız sona eklenir).</summary>
    public enum SkyStyle
    {
        /// <summary>Gökten bir şey gelmez.</summary>
        None,
        /// <summary>Kuyruklu yıldız: buz kristali (Cryo Nova); yüz yoksa (Overdrive'ın kinetik vuruşu) tungsten çubuk.</summary>
        Meteor,
        /// <summary>Önce yerde nişan halkası + ince lazer, sonra gemiden katmanlı ışın (Plasma Blast). Büyük kademe.</summary>
        Beam,
        /// <summary>Gökten zikzak yıldırım, iki kez yeniden çakar (Chain Lightning). Büyük kademe.</summary>
        Lightning,
        /// <summary>İnce, titreşen çekici ışın; halkalar yukarı akar (Levitate).</summary>
        Tractor,
        /// <summary>İniş kapsülü (Turret): fren alevi, yere oturur, kapakları açılır, çöker.</summary>
        Pod,
        /// <summary>Kanatlı bomba (Fusion Bomb): yere değince yerdeki bomba sürer; patlamada büyük kademe + yanık.</summary>
        Bomb,
        /// <summary>75 (DS #3): yerden: zemin çatlağı + çift halka + toz + kıymıklar (Shockwave). Gecikme yok.</summary>
        Quake,
        /// <summary>75 (DS #3): gökten dönerek inen spiral (Vortex).</summary>
        Spiral,
        /// <summary>75 (DS #3): gökten Çekirdeğe ışık sütunu (Shield). Gecikme yok.</summary>
        Pillar,
        /// <summary>75 (DS #3): iki küçük kapsül (Twin).</summary>
        Twin
    }

    /// <summary>
    /// 75 (2.0, Design Session #2–#3): yüz etkilerinin gökten gelen görünüşü ve Overdrive'ın yörünge saldırısı. Hasar yere değme
    /// anında (çağıranlar <see cref="LeadFor"/> kadar bekler); burada yalnız görünüş. Gösteri kademeleri (alışmaya karşı): küçük / orta
    /// yerel, büyük (Plasma, Chain Lightning, Fusion Bomb patlaması, kinetik vuruş) yalnız efektle büyür (76: gök kararması kaldırıldı),
    /// Overdrive hafif kararma + ana geminin gölgesi. "EKRAN EFEKTİ" kapalıyken kararma ve gölge yok. Oyun zamanıyla; havuzlu.
    /// 75 efektler 2. tur (geliştirici: "efektler biraz ucuz görünüyor … oyunun görsel hattına uydur"): oyunun efekt dili (22 · K1
    /// "A · Engine projeksiyonu", Tools/ArtPipeline/fx_sprites_75.py): ışınlar üç katman (geniş soluk parlama + akan şerit + beyaz
    /// çekirdek), yukarıda incelir, titreşir; ışın boyunca inen kesik halkalar; yere değişte FX_SkyImpact (yıldız parlaması, kıymık,
    /// altıgen kıvılcım, halka; büyük kademede FX_SkyImpactBig); zeminde yanık + kızgın kenar. Modeller Blender'da
    /// (Tools/ArtPipeline/prop_skystrikes.py; parlayan kısım yüzün rengini alır; kapsülün kapakları "Petal*" çocukları).
    /// </summary>
    public class SkyStrikes : MonoBehaviour
    {
        public static SkyStrikes Main { get; private set; }

        [SerializeField] private RunController run;
        [Tooltip("Çizgi malzemesi (M_FxLine, köşe renkli).")]
        [SerializeField] private Material lineMaterial;
        [SerializeField] private FxSystem fx;
        [Tooltip("Sahnenin güneşi (kısa kararma).")]
        [SerializeField] private Light sun;
        [Tooltip("Gökten düşüşün başladığı yükseklik (m).")]
        [SerializeField] private float height = 14f;
        [Tooltip("Düşüş süresi (sn); yüzün hasarı bu kadar gecikir. 75 DS #3: 0,2 → 0,3 (geliştirici: \"fazla hızlı girip çıkıyor\").")]
        [SerializeField, Min(0.02f)] private float fallTime = 0.3f;
        [Tooltip("75 (2. tur): Plasma Blast'ın gecikmesi (sn): önce nişan (~%50), sonra ışın iner.")]
        [SerializeField, Min(0.02f)] private float beamLead = 0.42f;
        [SerializeField] private float trail = 3.2f;
        [SerializeField] private float meteorWidth = 0.32f;
        [SerializeField] private float beamWidth = 0.9f;
        [Tooltip("İniş sütununun sönme süresi (sn). 75 DS #3: 0,28 → 0,45.")]
        [SerializeField] private float flashTime = 0.45f;
        [Tooltip("Overdrive'da güneşin ve ortam ışığının düştüğü oran. 76 (geliştirici: \"Overdrive'da kararabilir sadece ama çok kararmasın\"): 0,42 → 0,75.")]
        [SerializeField, Range(0f, 1f)] private float darkTo = 0.75f;
        [SerializeField, Min(1)] private int pool = 16;
        [Tooltip("Overdrive'da zemin örtüsü. 76: 0,5 → 0,2.")]
        [SerializeField, Range(0f, 1f)] private float shadeAlpha = 0.2f;
        // 76 (geliştirici: "ekran kararması olan yüzlerdeki ekran kararmasını kaldıralım"): büyük kademenin kararması
        // (Plasma, Chain Lightning, Fusion Bomb) kaldırıldı; efektler aynı. Kararma yalnız Overdrive'da, hafif.

        [Header("Modeller (Blender; boş: yalnız iz)")]
        [SerializeField] private GameObject podModel;
        [SerializeField] private GameObject bombModel;
        [SerializeField] private GameObject shardModel;
        [SerializeField] private GameObject dartModel;
        [Tooltip("Parlayan kısmın malzemesi (yüzün rengini alır; modeldeki bu malzemeli alt mesh).")]
        [SerializeField] private Material glowMaterial;
        [SerializeField, Min(0.1f)] private float modelScale = 1.6f;

        [Header("Zemin izleri")]
        [SerializeField] private Material crackMaterial;
        [SerializeField] private Material softMaterial;
        [SerializeField] private Material spiralMaterial;
        [SerializeField] private Material shipShadowMaterial;
        [Tooltip("Shockwave'in tozu (Fx_Levitate_Land).")]
        [SerializeField] private FxCue dustCue;
        [SerializeField] private CameraShake shake;

        [Header("75 · 2. tur (oyunun efekt hattı)")]
        [Tooltip("Işın şeridi (M_Fx_Beam_Add; u boyunca döşenir, kayar).")]
        [SerializeField] private Material beamMaterial;
        [Tooltip("Kesik halka (M_Fx_CutRing_Add): ışın boyunca inen halkalar, nişan, iniş halkası.")]
        [SerializeField] private Material ringMaterial;
        [Tooltip("Yanık izi (M_Fx_Scorch_Alpha, koyu boyanır).")]
        [SerializeField] private Material scorchMaterial;
        [Tooltip("Kızgın kenar (M_Fx_Ember_Add).")]
        [SerializeField] private Material emberMaterial;
        [Tooltip("Yere değiş (Fx_SkyImpact).")]
        [SerializeField] private FxCue impactCue;
        [Tooltip("Büyük kademe yere değiş (Fx_SkyImpact_Big).")]
        [SerializeField] private FxCue impactBigCue;
        [Tooltip("75 (1.8, kademeli A): orta kademe yere değiş (Fx_SkyImpact_Mid: + gecikmeli duman ve kor). Boşsa küçük.")]
        [SerializeField] private FxCue impactMidCue;
        [Tooltip("Yanığın süresi (sn).")]
        [SerializeField, Min(0.2f)] private float scorchTime = 3.2f;

        private class Model
        {
            public GameObject Go;
            public Renderer[] Renderers;
            public int[] Glow;
            public Transform[] Petals;
            public Quaternion[] PetalBase;
            public Vector3[] PetalAxis;
        }

        private class Drop
        {
            public LineRenderer Glow, Line, Core;
            public MeshRenderer RingA, RingB;
            public readonly Dictionary<GameObject, Model> Models = new Dictionary<GameObject, Model>();
            public Model Shown;
            public Vector3 SpinAxis;
            public SkyStyle Style;
            public bool Kinetic;
            public Vector3 Target;
            public Color Color;
            public float Age, Delay, Scale = 1f, Seed;
            public bool Active, Landed;
            /// <summary>76: Turret kapsülünün yerde ek kalma süresi (sn; taret süresince).</summary>
            public float Hold;
        }

        private enum DecalKind { Crack, Crater, Spiral, Scorch, Ember, Ring, Reticle }

        private class Decal
        {
            public MeshRenderer Renderer;
            public DecalKind Kind;
            public Vector3 At;
            public Color Color;
            public float Age, Delay, Life, Size, Spin;
            public bool Active;
        }

        private readonly List<Drop> _strikes = new List<Drop>(16);
        private readonly List<Decal> _decals = new List<Decal>(20);
        private float _sunBase = -1f;
        private Color _ambientBase;
        private float _darkAge = -1f, _darkTime, _darkShade, _darkSun;
        private MeshRenderer _shade, _ship;
        private Material _shadeMat;
        private float _shipAge = -1f;
        private Vector3 _shipFrom, _shipTo;
        private MaterialPropertyBlock _mpb;
        private Castle _castle;
        private static Mesh _quad;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MainTexStId = Shader.PropertyToID("_MainTex_ST");
        private static readonly Color HotEmber = new Color(1f, 0.52f, 0.16f, 1f);
        private static readonly Color ScorchDark = new Color(0.05f, 0.04f, 0.05f, 1f);
        private static readonly Color AimRed = new Color(1f, 0.2f, 0.15f, 1f);

        /// <summary>Düşüş süresi (sn).</summary>
        public float FallTime => fallTime;
        /// <summary>Test: başlatılan düşüş sayısı.</summary>
        public int Count { get; private set; }

        /// <summary>Yüzün hasarı ne kadar sonra (sn). Yüz yoksa (kinetik vuruş) düşüş süresi; yerden ve Çekirdeğe gelenlerde 0.</summary>
        public float LeadFor(FaceConfig face)
        {
            if (face == null) return fallTime;
            switch (face.sky)
            {
                case SkyStyle.None:
                case SkyStyle.Quake:
                case SkyStyle.Pillar:
                    return 0f;
                case SkyStyle.Beam:
                    return beamLead;
                default:
                    return fallTime;
            }
        }

        private float FallOf(SkyStyle s) => s == SkyStyle.Beam ? beamLead : fallTime;

        /// <summary>
        /// 75 (1.8, kademeli A; geliştirici: "hala çok hızlı olup bitiyor"): gösteri kademesi. 0 küçük (Shield, Twin, bomba inişi),
        /// 1 orta (Cryo Nova, Shockwave, Vortex, Levitate, Turret), 2 büyük (Plasma, Chain Lightning, Overdrive'ın kinetik vuruşu).
        /// Hasar anı değişmez; yalnız sonrası (ışının sönmesi, duman, kor, iz) kademeyle uzar.
        /// </summary>
        private static int TierOf(Drop k)
        {
            switch (k.Style)
            {
                case SkyStyle.Beam:
                case SkyStyle.Lightning:
                    return 2;
                case SkyStyle.Meteor:
                    return k.Kinetic ? 2 : 1;
                case SkyStyle.Pod:
                    return k.Scale < 0.99f ? 0 : 1;
                case SkyStyle.Tractor:
                case SkyStyle.Spiral:
                case SkyStyle.Quake:
                    return 1;
                default:   // Pillar (Shield), Bomb inişi
                    return 0;
            }
        }

        /// <summary>75 (1.8): sütunun / ışının sönme süresi kademeyle: küçük 0,45 · orta ×1,55 (~0,7) · büyük ×2 (~0,9) ·
        /// Overdrive ×2,2 (~1,0). Kapsül kendi zamanlamasıyla (açılır, çöker).</summary>
        private float FlashOf(Drop k)
        {
            if (k.Style == SkyStyle.Pod) return flashTime;
            if (k.Kinetic) return flashTime * 2.2f;
            int t = TierOf(k);
            return t >= 2 ? flashTime * 2f : t == 1 ? flashTime * 1.55f : flashTime;
        }

        private void Awake()
        {
            Main = this;
            if (_quad == null) _quad = BuildQuad();
            for (int i = 0; i < Mathf.Max(1, pool); i++) _strikes.Add(NewStrike(i));
            for (int i = 0; i < 20; i++) _decals.Add(NewDecal(i));
            BuildShade();
            _castle = FindFirstObjectByType<Castle>();
        }

        private void OnEnable()
        {
            if (run != null) run.StateChanged += OnRunStateChanged;
        }

        private void OnDisable()
        {
            if (run != null) run.StateChanged -= OnRunStateChanged;
            Restore();
        }

        private void OnDestroy()
        {
            if (Main == this) Main = null;
            if (_shadeMat != null) Destroy(_shadeMat);
        }

        private void OnRunStateChanged(RunState s)
        {
            foreach (var k in _strikes) Hide(k);
            foreach (var d in _decals) HideDecal(d);
            Restore();
        }

        // ------------------------------------------------------------------ kurulum

        private static Mesh BuildQuad()
        {
            var m = new Mesh { name = "SkyQuad" };
            m.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.RecalculateBounds();
            return m;
        }

        private MeshRenderer QuadObject(string n, Material mat)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        // zemin örtüsü: kamera görüşünü kaplayan, zeminin hemen üstünde siyah yarı saydam dörtgen (derinlik testiyle düşmanlar örtülmez)
        private void BuildShade()
        {
            if (lineMaterial != null)
            {
                var m = new Mesh { name = "SkyShade" };
                m.vertices = _quad.vertices;
                m.triangles = _quad.triangles;
                m.colors = _quad.colors;
                var mid = new Vector2(0.5f, 0.5f);   // çizgi dokusunun dolu ortası (köşede saydam)
                m.uv = new[] { mid, mid, mid, mid };
                m.RecalculateBounds();
                _shade = QuadObject("SkyShade", null);
                _shade.GetComponent<MeshFilter>().sharedMesh = m;
                _shadeMat = new Material(lineMaterial) { name = "SkyShadeMat", renderQueue = 2950 };
                _shadeMat.color = new Color(0f, 0f, 0.02f, 0f);
                _shade.sharedMaterial = _shadeMat;
            }
            if (shipShadowMaterial != null) _ship = QuadObject("SkyShipShadow", shipShadowMaterial);
        }

        private Drop NewStrike(int i) => new Drop
        {
            Glow = Line("SkyStrikeGlow" + i, 0.45f),
            Line = Line("SkyStrike" + i, 0.45f),
            Core = Line("SkyStrikeCore" + i, 0.3f),
            RingA = QuadObject("SkyRingA" + i, ringMaterial),
            RingB = QuadObject("SkyRingB" + i, ringMaterial),
            Seed = i * 1.37f
        };

        private Decal NewDecal(int i) => new Decal { Renderer = QuadObject("SkyDecal" + i, softMaterial) };

        // narrow: yukarıdaki (ilk) ucun genişlik oranı (ışın yukarıda incelir, iz kuyrukta)
        private LineRenderer Line(string n, float narrow)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.sharedMaterial = lineMaterial;
            lr.widthMultiplier = 1f;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, narrow), new Keyframe(1f, 1f));
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        private Model ModelFor(Drop k, GameObject prefab)
        {
            if (prefab == null) return null;
            if (k.Models.TryGetValue(prefab, out var m)) return m;
            var go = Instantiate(prefab, transform);
            go.name = prefab.name + "_Sky";
            var rs = go.GetComponentsInChildren<Renderer>(true);
            var glow = new int[rs.Length];
            for (int r = 0; r < rs.Length; r++)
            {
                glow[r] = -1;
                var mats = rs[r].sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] == glowMaterial) glow[r] = i;
                rs[r].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rs[r].receiveShadows = false;
            }
            // kapsülün kapakları (Blender'da "Petal0..": gövdenin çevresinde, menteşe üstte)
            var petals = new List<Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t != go.transform && t.name.StartsWith("Petal")) petals.Add(t);
            m = new Model { Go = go, Renderers = rs, Glow = glow, Petals = petals.ToArray() };
            m.PetalBase = new Quaternion[m.Petals.Length];
            m.PetalAxis = new Vector3[m.Petals.Length];
            for (int i = 0; i < m.Petals.Length; i++)
            {
                m.PetalBase[i] = m.Petals[i].localRotation;
                Vector3 radial = m.Petals[i].localPosition;
                radial.y = 0f;
                if (radial.sqrMagnitude < 1e-6f) radial = Vector3.forward;
                m.PetalAxis[i] = Vector3.Cross(Vector3.up, radial.normalized);   // dışa açılır
            }
            go.SetActive(false);
            k.Models[prefab] = m;
            return m;
        }

        // ------------------------------------------------------------------ dışarıdan

        /// <summary>Yüzün gökten gelişini oynatır (face null: kinetik vuruş). delay: başlamadan önce (sn).</summary>
        public void Strike(FaceConfig face, Vector3 target, float? delay)
        {
            var style = face != null ? face.sky : SkyStyle.Meteor;
            if (style == SkyStyle.None) return;
            Color c = face != null ? face.color : new Color(1f, 0.78f, 0.28f, 1f);
            target.y = 0f;
            float d = delay ?? 0f;
            switch (style)
            {
                case SkyStyle.Quake:
                    Quake(target, c, d);
                    return;
                case SkyStyle.Twin:
                    Launch(SkyStyle.Pod, false, target + new Vector3(-0.8f, 0f, 0.2f), c, d, 0.65f);
                    Launch(SkyStyle.Pod, false, target + new Vector3(0.8f, 0f, -0.2f), c, d + 0.08f, 0.65f);
                    return;
                case SkyStyle.Pillar:
                    if (_castle != null) target = new Vector3(_castle.transform.position.x, 0f, _castle.transform.position.z - 1.6f);
                    break;
                case SkyStyle.Pod:
                    // 76: kapsül zarın üstüne değil önüne iner; taret çalışırken ikinci kapsül (Echo) inmez
                    target += PodOffset;
                    var held = PodNear(target);
                    if (held != null && held.Hold > 0f) return;
                    break;
            }
            Launch(style, face == null, target, c, d, 1f);
        }

        /// <summary>75 (2. tur): zeminde yanık + kızgın kenar (Fusion Bomb patlaması gibi gökten gelmeyen büyük vuruşlar).</summary>
        /// <param name="emberLife">75 (1.8): kızgın kenarın süresi (küçük 1,3; orta ~1,7; büyük 2,2–2,4).</param>
        public void Scorch(Vector3 at, float size, float delay = 0f, float emberLife = 1.3f)
        {
            at.y = 0f;
            AddDecal(DecalKind.Scorch, at, ScorchDark, delay, scorchTime, size);
            AddDecal(DecalKind.Ember, at, HotEmber, delay, emberLife, size * 0.9f);
        }

        private void Launch(SkyStyle style, bool kinetic, Vector3 target, Color c, float delay, float scale)
        {
            Drop pick = null;
            foreach (var k in _strikes)
            {
                if (!k.Active) { pick = k; break; }
                if (pick == null || k.Age > pick.Age) pick = k;
            }
            if (pick == null) return;
            Hide(pick);
            pick.Style = style;
            pick.Kinetic = kinetic;
            pick.Target = target;
            pick.Color = c;
            pick.Age = 0f;
            pick.Delay = delay;
            pick.Scale = scale;
            pick.Active = true;
            pick.Landed = false;
            pick.Hold = 0f;
            pick.SpinAxis = Random.onUnitSphere;
            // ışın biçimlerinde gövde akan şerit dokusuyla; ötekilerde (iz) düz çizgi
            bool beamy = style == SkyStyle.Beam || style == SkyStyle.Tractor || style == SkyStyle.Pillar || style == SkyStyle.Spiral;
            pick.Line.sharedMaterial = beamy && beamMaterial != null ? beamMaterial : lineMaterial;
            GameObject prefab = style == SkyStyle.Pod ? podModel : style == SkyStyle.Bomb ? bombModel
                : style == SkyStyle.Meteor ? (kinetic ? dartModel : shardModel) : null;
            pick.Shown = ModelFor(pick, prefab);
            if (pick.Shown != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                for (int r = 0; r < pick.Shown.Renderers.Length; r++)
                {
                    if (pick.Shown.Glow[r] < 0) continue;
                    _mpb.Clear();
                    _mpb.SetColor(BaseColorId, Color.Lerp(c, Color.white, 0.25f));
                    pick.Shown.Renderers[r].SetPropertyBlock(_mpb, pick.Shown.Glow[r]);
                }
                for (int i = 0; i < pick.Shown.Petals.Length; i++) pick.Shown.Petals[i].localRotation = pick.Shown.PetalBase[i];
            }
            if (style == SkyStyle.Spiral) AddDecal(DecalKind.Spiral, target, c, delay, fallTime + 0.7f, 3.2f);
            if (style == SkyStyle.Beam) AddDecal(DecalKind.Reticle, target, AimRed, delay, beamLead * 0.62f, 2.4f);   // nişan
            Count++;
        }

        /// <summary>Yörünge saldırısı: ana geminin gölgesi sahanın üstünden geçer, gökyüzü koyu kararır (ayar açıksa).</summary>
        public void BeginOrbital(Vector3 center, float duration)
        {
            center.y = 0f;
            AddDecal(DecalKind.Reticle, center, new Color(1f, 0.78f, 0.28f, 1f), 0f, 0.5f, 5.5f);   // büyük nişan (ayardan bağımsız, yerel)
            if (!ScreenEffects.Enabled || sun == null) return;
            Dim(shadeAlpha, darkTo, Mathf.Max(0.4f, duration));
            if (_ship != null)
            {
                _shipAge = 0f;
                _shipFrom = new Vector3(center.x - 3f, 0.14f, -14f);
                _shipTo = new Vector3(center.x + 3f, 0.14f, 36f);
                _ship.enabled = true;
            }
            Sfx.Emit(SfxId.BigWave, 0.8f);
        }

        /// <summary>76 (geliştirici: "Taret de zarla iç içe giriyor"): Turret kapsülü zarın bu kadar önüne (düşman tarafına) iner.
        /// 2,6 m: zar 1,1 m (yarısı 0,55), açık kapsülün kanatları merkezden 1,79 m; arada ~0,25 m boşluk (1,5 m'de kanatlar zara 0,84 m giriyordu).</summary>
        public static readonly Vector3 PodOffset = new Vector3(0f, 0f, 2.6f);
        /// <summary>76: açık kapsülün ağzı (m, zeminden); taretin okları buradan çıkar.</summary>
        public const float PodMuzzle = 1.9f;

        private Drop PodNear(Vector3 at)
        {
            at.y = 0f;
            for (int i = 0; i < _strikes.Count; i++)
            {
                var k = _strikes[i];
                if (k.Active && k.Style == SkyStyle.Pod && k.Scale > 0.99f && (k.Target - at).sqrMagnitude < 0.09f) return k;
            }
            return null;
        }

        /// <summary>76: zarın (dieAt) Turret kapsülü taret süresince yerde kalır. Kapsül yoksa false (oklar zardan çıkar).</summary>
        public bool HoldPod(Vector3 dieAt, float seconds)
        {
            var k = PodNear(dieAt + PodOffset);
            if (k == null) return false;
            k.Hold = Mathf.Max(k.Hold, seconds);
            return true;
        }

        /// <summary>76: taret bitti: kapsül hemen çökmeye başlar.</summary>
        public void ReleasePod(Vector3 dieAt)
        {
            var k = PodNear(dieAt + PodOffset);
            if (k == null) return;
            float since = k.Age - k.Delay - FallOf(k.Style);
            k.Hold = k.Landed ? Mathf.Clamp(since - 0.7f, 0f, k.Hold) : 0f;
        }

        private void Dim(float shade, float sunTo, float time)
        {
            if (_sunBase < 0f)
            {
                _sunBase = sun.intensity;
                _ambientBase = RenderSettings.ambientLight;
            }
            _darkAge = 0f;
            _darkTime = time;
            _darkShade = shade;
            _darkSun = sunTo;
            if (_shade != null)
            {
                var cam = Camera.main;
                Vector3 c = Vector3.zero;
                if (cam != null)
                {
                    var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                    if (Mathf.Abs(ray.direction.y) > 1e-3f) c = ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);
                }
                _shade.transform.position = new Vector3(c.x, 0.12f, c.z);
                _shade.transform.localScale = new Vector3(60f, 1f, 90f);
                _shade.enabled = true;
            }
        }

        private void Restore()
        {
            if (_shade != null) _shade.enabled = false;
            if (_ship != null) _ship.enabled = false;
            _shipAge = -1f;
            if (_sunBase < 0f) return;
            if (sun != null) sun.intensity = _sunBase;
            RenderSettings.ambientLight = _ambientBase;
            _sunBase = -1f;
            _darkAge = -1f;
        }

        // ------------------------------------------------------------------ kare

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            for (int i = 0; i < _strikes.Count; i++)
            {
                var k = _strikes[i];
                if (!k.Active) continue;
                k.Age += dt;
                float t = k.Age - k.Delay;
                if (t < 0f) continue;
                float fall = FallOf(k.Style);
                if (!k.Landed)
                {
                    float f = Mathf.Clamp01(t / fall);
                    Fall(k, f, t);
                    if (f >= 1f) Land(k);
                }
                else
                {
                    float linger = k.Style == SkyStyle.Pod ? 0.75f + k.Hold : k.Style == SkyStyle.Tractor ? 0.25f : 0f;
                    float f = Mathf.Clamp01((t - fall) / (FlashOf(k) + linger));   // 75 (1.8): kademeli
                    Flash(k, 1f - f, t - fall);
                    if (f >= 1f) Hide(k);
                }
            }
            for (int i = 0; i < _decals.Count; i++) if (_decals[i].Active) UpdateDecal(_decals[i], dt);
            UpdateDark(dt);
            if (_shipAge >= 0f && _ship != null)
            {
                _shipAge += dt;
                const float ShipTime = 1.1f;
                float u = Mathf.Clamp01(_shipAge / ShipTime);
                _ship.transform.position = Vector3.Lerp(_shipFrom, _shipTo, u);
                _ship.transform.rotation = Quaternion.LookRotation(_shipTo - _shipFrom, Vector3.up);
                _ship.transform.localScale = new Vector3(13f, 1f, 16f);
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                _mpb.Clear();
                _mpb.SetColor(ColorId, new Color(0f, 0f, 0f, 0.35f * Mathf.Sin(u * Mathf.PI)));   // 76: 0,55 → 0,35
                _ship.SetPropertyBlock(_mpb);
                if (u >= 1f) { _shipAge = -1f; _ship.enabled = false; }
            }
        }

        private void UpdateDark(float dt)
        {
            if (_darkAge < 0f) return;
            _darkAge += dt;
            const float In = 0.12f, Out = 0.35f;
            float k;
            if (_darkAge < In) k = _darkAge / In;
            else if (_darkAge < _darkTime) k = 1f;
            else k = 1f - Mathf.Clamp01((_darkAge - _darkTime) / Out);
            float m = Mathf.Lerp(1f, _darkSun, k);
            if (sun != null) sun.intensity = _sunBase * m;
            RenderSettings.ambientLight = _ambientBase * m;
            if (_shadeMat != null) _shadeMat.color = new Color(0f, 0f, 0.02f, _darkShade * k);
            if (_darkAge >= _darkTime + Out)
            {
                if (sun != null) sun.intensity = _sunBase;
                RenderSettings.ambientLight = _ambientBase;
                _sunBase = -1f;
                _darkAge = -1f;
                if (_shade != null) _shade.enabled = false;
            }
        }

        // titreşim: 0,82–1,18 arası, damla başına ayrı (sinüs karışımı; oyun zamanıyla)
        private static float Flicker(Drop k, float speed = 1f)
        {
            float a = k.Age * 47f * speed + k.Seed * 11f;
            return 1f + 0.12f * Mathf.Sin(a) + 0.06f * Mathf.Sin(a * 2.7f + 1.3f);
        }

        // üç katmanlı ışın (geniş soluk parlama + akan şerit + beyaz çekirdek), from → to
        private void Beam(Drop k, Vector3 from, Vector3 to, float width, float alpha, float scroll)
        {
            float fl = Flicker(k);
            Set(k.Glow, from, to, width * 2.4f * fl, k.Color, 0.45f * alpha, 0.25f);
            Set(k.Line, from, to, width * 1.25f * fl, k.Color, alpha, 0.4f);
            Set(k.Core, from, to, width * 0.38f * fl, Color.white, alpha, 0.55f);
            if (k.Line.enabled && k.Line.sharedMaterial == beamMaterial && beamMaterial != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                _mpb.Clear();
                float len = Vector3.Distance(from, to);
                _mpb.SetVector(MainTexStId, new Vector4(Mathf.Max(1f, len / 2.2f), 1f, -k.Age * scroll, 0f));
                k.Line.SetPropertyBlock(_mpb);
            }
        }

        // kesik halka (havadaki): y yükseklikte, size çap, spin derece, alpha
        private void Ring(MeshRenderer r, Vector3 at, float size, float spin, Color c, float alpha)
        {
            if (r == null || ringMaterial == null || alpha <= 0.01f) { if (r != null) r.enabled = false; return; }
            var tr = r.transform;
            tr.position = at;
            tr.rotation = Quaternion.Euler(0f, spin, 0f);
            tr.localScale = new Vector3(size, 1f, size);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _mpb.Clear();
            _mpb.SetColor(ColorId, new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha)));
            r.SetPropertyBlock(_mpb);
            r.enabled = true;
        }

        private void Fall(Drop k, float f, float t)
        {
            Vector3 top = k.Target + Vector3.up * height;
            switch (k.Style)
            {
                case SkyStyle.Lightning:
                    // yıldırım düşmez: inişten önce gök kararır, gökte kısa kıvılcım, iniş anında çakar
                    if (f > 0.55f && fx != null && Random.value < 0.35f)
                        fx.Bolt(top + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-1f, 1f)), top + new Vector3(Random.Range(-2f, 2f), -Random.Range(1.5f, 3f), 0f), k.Color, 1.2f);
                    break;
                case SkyStyle.Beam:
                {
                    const float Aim = 0.52f;   // nişan (yerde halka + ince lazer), sonra ışın iner
                    if (f < Aim)
                    {
                        float blink = 0.6f + 0.4f * Mathf.Sin(k.Age * 60f);
                        Set(k.Glow, top, k.Target, 0.22f, AimRed, 0.25f * blink, 0.2f);
                        Set(k.Line, top, k.Target, 0.07f, AimRed, 0.85f * blink, 0.4f);
                        k.Line.sharedMaterial = lineMaterial;
                        k.Core.enabled = false;
                    }
                    else
                    {
                        k.Line.sharedMaterial = beamMaterial != null ? beamMaterial : lineMaterial;
                        float g = (f - Aim) / (1f - Aim);
                        Vector3 head = Vector3.Lerp(top, k.Target, g * g);
                        Beam(k, top, head, beamWidth * 0.6f, 1f, 6f);
                        // ışının ucunda inen iki kesik halka
                        Ring(k.RingA, head + Vector3.up * 0.3f, beamWidth * 2.6f, k.Age * 540f, k.Color, 0.9f);
                        Ring(k.RingB, Vector3.Lerp(top, head, 0.6f), beamWidth * 1.8f, -k.Age * 400f, k.Color, 0.55f);
                    }
                    break;
                }
                case SkyStyle.Tractor:
                case SkyStyle.Pillar:
                {
                    Vector3 head = Vector3.Lerp(top, k.Target, f * f);
                    float w = k.Style == SkyStyle.Pillar ? beamWidth * 0.75f : meteorWidth * 0.9f;
                    Beam(k, top, head, w, 0.85f, k.Style == SkyStyle.Tractor ? -3f : 5f);
                    Ring(k.RingA, head + Vector3.up * 0.2f, w * 3.2f, k.Age * 360f, k.Color, 0.8f);
                    k.RingB.enabled = false;
                    break;
                }
                case SkyStyle.Spiral:
                {
                    // spiral zemin izi olarak (Decal); üstünden ince girdap ışını iner
                    Vector3 head = Vector3.Lerp(top, k.Target, f * f);
                    Beam(k, top, head, meteorWidth * 0.6f, 0.6f, 8f);
                    break;
                }
                default:
                {
                    Vector3 head = Vector3.Lerp(top, k.Target, f * f);
                    bool model = k.Shown != null;
                    float ms = modelScale * k.Scale;
                    Vector3 from = model ? head + Vector3.up * 0.45f * ms : head;
                    float w = (k.Style == SkyStyle.Meteor ? meteorWidth : meteorWidth * 0.7f) * k.Scale;
                    Vector3 tail = from + Vector3.up * trail * Mathf.Lerp(0.4f, 1f, f);
                    float fl = Flicker(k, 0.6f);
                    Set(k.Glow, tail, from, w * 2.4f * fl, k.Color, 0.35f, 0f);
                    Set(k.Line, tail, from, w * fl, k.Color, 0.95f, 0f);
                    Set(k.Core, tail + (from - tail) * 0.45f, from, w * 0.45f, Color.white, 1f, 0f);
                    if (model)
                    {
                        var tr = k.Shown.Go.transform;
                        if (!k.Shown.Go.activeSelf) k.Shown.Go.SetActive(true);
                        tr.position = head + Vector3.up * 0.4f * ms;
                        tr.localScale = Vector3.one * ms;
                        tr.rotation = k.Style == SkyStyle.Meteor && !k.Kinetic
                            ? Quaternion.AngleAxis(k.Age * 540f, k.SpinAxis)                 // kristal takla atar
                            : Quaternion.AngleAxis(k.Age * 360f, Vector3.up);                 // burun aşağı, kendi ekseninde
                        // kapsül: son anda fren alevi (burnun altında kısa, beyaz çekirdekli)
                        if (k.Style == SkyStyle.Pod && f > 0.55f)
                        {
                            float b = (f - 0.55f) / 0.45f;
                            Vector3 nose = head - Vector3.up * 0.05f * ms;
                            Ring(k.RingA, new Vector3(k.Target.x, 0.06f, k.Target.z), ms * Mathf.Lerp(1.6f, 1.1f, b), k.Age * 300f, k.Color, 0.5f * b);
                            Set(k.Core, nose, nose - Vector3.up * 0.5f * ms * b, w * 1.6f, Color.white, 0.9f * b, 1f);
                        }
                    }
                    break;
                }
            }
        }

        private void Land(Drop k)
        {
            k.Landed = true;
            k.RingA.enabled = false;
            k.RingB.enabled = false;
            switch (k.Style)
            {
                case SkyStyle.Lightning:
                    if (fx != null)
                    {
                        fx.Bolt(k.Target + Vector3.up * height, k.Target + Vector3.up * 0.4f, k.Color, 2.2f);
                        fx.Bolt(k.Target + Vector3.up * height * 0.7f + Vector3.right * 0.6f, k.Target + Vector3.up * 0.4f, Color.white, 1.4f);
                        fx.Bolt(k.Target + Vector3.up * height * 0.8f - Vector3.right * 0.8f, k.Target + Vector3.up * 0.3f, k.Color, 1.8f);
                        // yeniden çakma (gerçek yıldırım gibi iki kez titrer)
                        Vector3 at = k.Target;
                        Color c = k.Color;
                        StartCoroutine(After(0.07f, () => { if (fx != null) fx.Bolt(at + Vector3.up * height, at + Vector3.up * 0.3f, Color.white, 1.8f); }));
                        StartCoroutine(After(0.16f, () => { if (fx != null) fx.Bolt(at + Vector3.up * height * 0.9f + Vector3.forward * 0.5f, at + Vector3.up * 0.3f, c, 2f); }));
                    }
                    Impact(k.Target, 1.3f, k.Color, 2);
                    Scorch(k.Target, 1.9f, 0f, 2.2f);
                    break;
                case SkyStyle.Beam:
                    Impact(k.Target, 1.6f, k.Color, 2);
                    AddDecal(DecalKind.Crater, k.Target, new Color(1f, 0.45f, 0.12f), 0f, 3.4f, 2.2f);   // erimiş krater (1.8: 2,6 → 3,4)
                    Scorch(k.Target, 2.6f, 0f, 2.4f);
                    if (shake != null) shake.Shake(0.04f * ScreenFx.ShakeFactor(), 0.15f);
                    break;
                case SkyStyle.Pod:
                    if (fx != null && dustCue != null) fx.Play(dustCue, k.Target, 0.9f * k.Scale, Color.white);
                    Impact(k.Target, 0.75f * k.Scale, k.Color, TierOf(k));
                    Scorch(k.Target, 1.5f * k.Scale, 0f, TierOf(k) >= 1 ? 1.7f : 1.3f);
                    break;
                case SkyStyle.Meteor:
                    Impact(k.Target, k.Kinetic ? 1.1f : 1.2f, k.Color, TierOf(k));
                    if (k.Kinetic)
                    {
                        Scorch(k.Target, 1.7f, 0f, 2.4f);
                        AddDecal(DecalKind.Crack, k.Target, Color.Lerp(k.Color, Color.white, 0.3f), 0f, 1.6f, 2.4f);   // 1.8: 1 → 1,6
                    }
                    break;
                case SkyStyle.Bomb:
                    Impact(k.Target, 0.6f, k.Color, 0);
                    if (fx != null && dustCue != null) fx.Play(dustCue, k.Target, 0.7f, Color.white);
                    break;
                case SkyStyle.Tractor:
                    Impact(k.Target, 0.8f, k.Color, 1);
                    break;
                case SkyStyle.Pillar:
                    Impact(k.Target, 1.4f, k.Color, 0);
                    AddDecal(DecalKind.Ring, k.Target, k.Color, 0f, 0.5f, 3.2f);
                    break;
                case SkyStyle.Spiral:
                    Impact(k.Target, 1f, k.Color, 1);
                    break;
            }
            if (k.Shown != null && k.Style != SkyStyle.Pod) k.Shown.Go.SetActive(false);   // etki (patlama, bomba, buz) yerde başlar
        }

        /// <summary>75 (1.8): tier 0 küçük, 1 orta (yoksa küçük), 2 büyük.</summary>
        private void Impact(Vector3 at, float radius, Color c, int tier)
        {
            if (fx == null) return;
            var cue = tier >= 2 && impactBigCue != null ? impactBigCue : tier == 1 && impactMidCue != null ? impactMidCue : impactCue;
            if (cue != null) fx.Play(cue, at, radius, c);
        }

        /// <summary>75 (1.8): gökten gelmeyen vuruşun (Fusion Bomb patlaması) sonrası: kademeli darbe + duman + kor.</summary>
        public void Aftermath(Vector3 at, float radius, Color c, int tier)
        {
            at.y = 0f;
            Impact(at, radius, c, tier);
        }

        private void Flash(Drop k, float a, float since)
        {
            switch (k.Style)
            {
                case SkyStyle.Lightning:
                case SkyStyle.Spiral:
                    k.Glow.enabled = false;
                    k.Line.enabled = false;
                    k.Core.enabled = false;
                    return;
                case SkyStyle.Pod:
                {
                    // kapsül yere oturur (iz söner), kapakları açılır, kısa durur, sonra yere çöker
                    float trailA = Mathf.Clamp01(1f - since / flashTime);
                    Set(k.Glow, k.Target + Vector3.up * 2.5f, k.Target, meteorWidth * 1.6f * k.Scale, k.Color, 0.25f * trailA, 0f);
                    Set(k.Line, k.Target + Vector3.up * 2.5f, k.Target, meteorWidth * 0.6f * k.Scale, k.Color, 0.6f * trailA, 0f);
                    k.Core.enabled = false;
                    if (k.Shown != null)
                    {
                        float ms = modelScale * k.Scale;
                        float sink = Mathf.Clamp01((since - 0.7f - k.Hold) / 0.45f);   // 76: taret süresince bekler
                        float bump = since < 0.12f ? 1f - 0.15f * Mathf.Sin(since / 0.12f * Mathf.PI) : 1f;   // inişte basılma
                        var tr = k.Shown.Go.transform;
                        tr.position = k.Target + Vector3.up * (0.62f * ms * (1f - sink) - 0.1f * sink);
                        tr.localScale = new Vector3(ms, ms * bump * (1f - 0.8f * sink), ms);
                        float open = Mathf.Clamp01((since - 0.08f) / 0.22f);
                        open = 1f - (1f - open) * (1f - open);
                        for (int i = 0; i < k.Shown.Petals.Length; i++)
                            k.Shown.Petals[i].localRotation = Quaternion.AngleAxis(75f * open, k.Shown.PetalAxis[i]) * k.Shown.PetalBase[i];
                    }
                    return;
                }
            }
            bool tall = k.Style == SkyStyle.Beam || k.Style == SkyStyle.Tractor || k.Style == SkyStyle.Pillar;
            Vector3 top = k.Target + Vector3.up * (tall ? height : height * 0.5f);
            if (tall)
            {
                // ışın: değişte kısa şişer (0,08 sn), sonra incelerek söner; halka tabanda açılır (Tractor: yukarı akar)
                float swell = since < 0.08f ? 1f + 0.5f * Mathf.Sin(since / 0.08f * Mathf.PI) : 1f;
                float w = (k.Style == SkyStyle.Tractor ? meteorWidth * 0.9f : k.Style == SkyStyle.Pillar ? beamWidth * 0.75f : beamWidth * 0.6f)
                          * Mathf.Lerp(0.25f, 1f, a) * swell * k.Scale;
                Beam(k, top, k.Target, w, a, k.Style == SkyStyle.Tractor ? -3f : 6f);
                if (k.Style == SkyStyle.Tractor)
                {
                    float u1 = Mathf.Repeat(since * 0.9f, 1f), u2 = Mathf.Repeat(since * 0.9f + 0.5f, 1f);
                    Ring(k.RingA, k.Target + Vector3.up * (0.3f + 3.5f * u1), w * 3.4f, since * 300f, k.Color, a * (1f - u1));
                    Ring(k.RingB, k.Target + Vector3.up * (0.3f + 3.5f * u2), w * 3.4f, -since * 300f, k.Color, a * (1f - u2));
                }
                else
                {
                    float open = Mathf.Clamp01(since / 0.3f);
                    Ring(k.RingA, k.Target + Vector3.up * 0.08f, w * Mathf.Lerp(2.6f, 5f, open), since * 200f, k.Color, a * (1f - open));
                    k.RingB.enabled = false;
                }
                return;
            }
            float ww = (k.Style == SkyStyle.Meteor && !k.Kinetic ? meteorWidth * 1.6f : meteorWidth * 1.3f) * Mathf.Lerp(0.3f, 1f, a) * k.Scale;
            Set(k.Glow, top, k.Target, ww * 2f, k.Color, 0.3f * a, 0.1f);
            Set(k.Line, top, k.Target, ww, k.Color, 0.8f * a, 0.1f);
            Set(k.Core, top, k.Target, ww * 0.35f, Color.white, a, 0.2f);
        }

        // ------------------------------------------------------------------ zemin izleri

        private void Quake(Vector3 at, Color c, float delay)
        {
            AddDecal(DecalKind.Crack, at, Color.Lerp(c, Color.white, 0.3f), delay, 1.8f, 3.4f);   // 1.8: 1,3 → 1,8
            AddDecal(DecalKind.Ring, at, c, delay, 0.6f, 4.4f);                                    // 0,45 → 0,6
            if (fx == null) return;
            if (delay <= 0f) QuakeNow(at, c);
            else StartCoroutine(After(delay, () => QuakeNow(at, c)));
        }

        private void QuakeNow(Vector3 at, Color c)
        {
            if (dustCue != null) fx.Play(dustCue, at, 1.6f, Color.white);
            Impact(at, 1.3f, c, 1);   // yerden fırlayan kıymıklar (1.8: orta kademe, duman ve kor)
            StartCoroutine(After(0.14f, () => { if (fx != null) fx.Play(null, at, 4.2f, c); }));   // ikinci halka
            if (shake != null) shake.Shake(0.05f * ScreenFx.ShakeFactor(), 0.18f);
        }

        private static System.Collections.IEnumerator After(float s, System.Action a)
        {
            yield return new WaitForSeconds(s);
            a();
        }

        private void AddDecal(DecalKind kind, Vector3 at, Color c, float delay, float life, float size)
        {
            Decal pick = null;
            foreach (var d in _decals)
            {
                if (!d.Active) { pick = d; break; }
                if (pick == null || d.Age - d.Delay > pick.Age - pick.Delay) pick = d;
            }
            if (pick == null) return;
            Material mat;
            switch (kind)
            {
                case DecalKind.Crack: mat = crackMaterial; break;
                case DecalKind.Spiral: mat = spiralMaterial; break;
                case DecalKind.Scorch: mat = scorchMaterial; break;
                case DecalKind.Ember: mat = emberMaterial; break;
                case DecalKind.Ring:
                case DecalKind.Reticle: mat = ringMaterial; break;
                default: mat = softMaterial; break;
            }
            if (mat == null) return;
            pick.Renderer.sharedMaterial = mat;
            pick.Kind = kind;
            pick.At = at;
            pick.Color = c;
            pick.Age = 0f;
            pick.Delay = delay;
            pick.Life = life;
            pick.Size = size;
            pick.Spin = Random.value * 360f;
            pick.Active = true;
            pick.Renderer.enabled = false;
        }

        private void UpdateDecal(Decal d, float dt)
        {
            d.Age += dt;
            float t = d.Age - d.Delay;
            if (t < 0f) return;
            float u = Mathf.Clamp01(t / d.Life);
            if (u >= 1f) { HideDecal(d); return; }
            var tr = d.Renderer.transform;
            float a, s;
            Vector3 p = d.At;
            switch (d.Kind)
            {
                case DecalKind.Crack:
                    a = u < 0.08f ? u / 0.08f : 1f - Mathf.Clamp01((u - 0.4f) / 0.6f);
                    s = d.Size * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(u / 0.12f));
                    p.y = 0.03f;
                    break;
                case DecalKind.Spiral:
                {
                    // gökten dönerek iner (düşüş süresi), yerde hızlanıp söner
                    float land = fallTime / d.Life;
                    float g = Mathf.Clamp01(u / land);
                    p.y = Mathf.Lerp(6f, 0.15f, g * g);
                    s = Mathf.Lerp(d.Size * 1.3f, d.Size, g) * (u > land ? Mathf.Lerp(1f, 0.6f, (u - land) / (1f - land)) : 1f);
                    a = u < land ? Mathf.Lerp(0.3f, 1f, g) : 1f - (u - land) / (1f - land);
                    d.Spin += dt * (u < land ? 360f : 900f);
                    break;
                }
                case DecalKind.Scorch:
                    // hızla belirir, uzun süre kalır, sonda söner (saydam: koyu)
                    a = (u < 0.03f ? u / 0.03f : 1f) * (1f - Mathf.Clamp01((u - 0.6f) / 0.4f)) * 0.9f;
                    s = d.Size;
                    p.y = 0.045f;   // zeminin (Home Moon ~0,03) üstünde
                    break;
                case DecalKind.Ember:
                    a = 1f - u;
                    a *= a;
                    s = d.Size * Mathf.Lerp(0.85f, 1.05f, u);
                    p.y = 0.055f;
                    d.Color = Color.Lerp(new Color(1f, 0.85f, 0.5f), HotEmber, Mathf.Clamp01(u * 3f));
                    break;
                case DecalKind.Ring:
                {
                    float e = 1f - (1f - u) * (1f - u);
                    a = 1f - u;
                    s = d.Size * Mathf.Lerp(0.35f, 1f, e);
                    p.y = 0.05f;
                    d.Spin += dt * 180f;
                    break;
                }
                case DecalKind.Reticle:
                {
                    // nişan: büyükten küçülerek kilitlenir, döner, yanıp söner
                    float e = 1f - (1f - u) * (1f - u);
                    a = (u < 0.15f ? u / 0.15f : 1f) * (0.75f + 0.25f * Mathf.Sin(t * 50f));
                    s = d.Size * Mathf.Lerp(1.5f, 0.75f, e);
                    p.y = 0.06f;
                    d.Spin += dt * 260f;
                    break;
                }
                default:   // Crater
                    a = 1f - u;
                    a *= a;
                    s = d.Size;
                    p.y = 0.04f;
                    break;
            }
            tr.position = p;
            tr.rotation = Quaternion.Euler(0f, d.Spin, 0f);
            tr.localScale = new Vector3(s, 1f, s);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _mpb.Clear();
            _mpb.SetColor(ColorId, new Color(d.Color.r, d.Color.g, d.Color.b, Mathf.Clamp01(a)));
            d.Renderer.SetPropertyBlock(_mpb);
            d.Renderer.enabled = true;
        }

        private static void HideDecal(Decal d)
        {
            d.Active = false;
            if (d.Renderer != null) d.Renderer.enabled = false;
        }

        // ------------------------------------------------------------------ yardımcı

        // tailA: ilk ucun (yukarı / kuyruk) saydamlık oranı
        private static void Set(LineRenderer lr, Vector3 a, Vector3 b, float width, Color c, float alpha, float tailA)
        {
            lr.enabled = alpha > 0.01f && width > 0.001f;
            if (!lr.enabled) return;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.widthMultiplier = width;
            lr.startColor = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha * tailA));
            lr.endColor = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
        }

        private static void Hide(Drop k)
        {
            k.Active = false;
            k.Landed = false;
            if (k.Glow != null) k.Glow.enabled = false;
            if (k.Line != null) { k.Line.enabled = false; k.Line.SetPropertyBlock(null); }
            if (k.Core != null) k.Core.enabled = false;
            if (k.RingA != null) k.RingA.enabled = false;
            if (k.RingB != null) k.RingB.enabled = false;
            foreach (var m in k.Models.Values) if (m.Go != null && m.Go.activeSelf) m.Go.SetActive(false);
            k.Shown = null;
        }
    }
}
