using System.Collections.Generic;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Enemies;
using DiceSiege.Fx;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>Lav bacasının ritmi (25, Volcanic World).</summary>
    public enum VentPhase { Idle, Warning, Erupting }

    /// <summary>
    /// Lav bacası (25, Volcanic World'ün kuralı; Design Session #25 K2: kural alanın parçası, düzen prefab'ında durur).
    /// Ritimle patlar: sönük → kızarma (uyarı) → püskürme. Püskürmede (1) bacadaki düşmanlar yanar (saniyede hasar, ateş
    /// direnciyle azalır; EnemyConfig.fireResistance), (2) bacaya değen, sonucu henüz kesinleşmemiş zar havaya fırlar, biraz
    /// ileri gider ve yeniden yuvarlanır (Steady'nin "üst yüz gelir" güvencesi bozulur; DieBody). Kılavuzun halkası
    /// kızaran / püsküren bacanın üstündeyken kırmızı (ThrowGuide). Fizik collider'ı yok: zar ve düşmanlar konumla sorar.
    /// Zaman oyun zamanı (draft / duraklatmada durur). Görünüm: koyu taş halka + lav göbeği (FxMesh, M_FxLine), editörde de
    /// çizilir (kaydedilmez). Sayılar ilk değerler (Zorluk + Denge Design Session'ı).
    /// </summary>
    [ExecuteAlways]
    public class LavaVent : MonoBehaviour
    {
        [Tooltip("Bacanın yarıçapı (m).")]
        [SerializeField, Min(0.1f)] private float radius = 0.9f;

        [Header("Ritim (sn)")]
        [SerializeField, Min(0f)] private float idleTime = 4f;
        [SerializeField, Min(0.1f)] private float warningTime = 1f;
        [SerializeField, Min(0.1f)] private float eruptTime = 1.5f;
        [Tooltip("Döngünün kaydırması (sn): yan yana bacalar aynı anda patlamasın.")]
        [SerializeField] private float phaseOffset;

        [Header("Düşman")]
        [Tooltip("Püskürmede bacadaki düşmana saniyede hasar.")]
        [SerializeField, Min(0f)] private float damagePerSecond = 15f;
        [SerializeField, Min(0.05f)] private float damageTick = 0.25f;
        [Tooltip("19: etkiler uçanları da etkiler (püskürme sütunu).")]
        [SerializeField] private bool hitsFlying = true;

        [Header("Zar")]
        [Tooltip("Fırlatmada dikey hız (m/sn). Yerçekimi 3× (29.4): 6 → ~0.6 m yükseklik, ~0.4 sn havada.")]
        [SerializeField, Min(0f)] private float launchUp = 6f;
        [Tooltip("Zarın yatay hızının korunan oranı (Adım 1 ölçümü: tamamı korunup 1.5 eklenince Steady zar 10.8 m gitti).")]
        [SerializeField, Range(0f, 1f)] private float keepHorizontal = 0.4f;
        [Tooltip("Zarın gittiği yöne eklenen yatay hız (m/sn).")]
        [SerializeField, Min(0f)] private float launchForward = 0.5f;
        [Tooltip("Rastgele dönüş (rad/sn): zar yeniden yuvarlanır.")]
        [SerializeField, Min(0f)] private float launchSpin = 12f;

        [Header("Görünüm")]
        [SerializeField] private Material material;
        [SerializeField] private FxCue eruptCue;
        [SerializeField] private Color rockColor = new Color(0.10f, 0.08f, 0.08f, 0.95f);
        [SerializeField] private Color idleColor = new Color(0.55f, 0.12f, 0.04f, 0.95f);
        [SerializeField] private Color warnColor = new Color(1f, 0.38f, 0.06f, 1f);
        [SerializeField] private Color eruptColor = new Color(1f, 0.82f, 0.32f, 1f);
        [SerializeField] private float lift = 0.012f;

        private const int Segments = 24;
        private static readonly List<LavaVent> Active = new List<LavaVent>(8);
        private static EnemyManager _enemies;
        private static FxSystem _fx;

        private readonly FxMesh _mesh = new FxMesh();
        private readonly List<Vector3> _ring = new List<Vector3>(Segments);
        private Mesh _view;
        private GameObject _viewGo;
        private float _clock, _nextTick, _shownGlow = -1f;
        private VentPhase _shownPhase = (VentPhase)(-1);

        /// <summary>Oyundaki etkin baca sayısı (hızlı çıkış için).</summary>
        public static int Count => Active.Count;
        public VentPhase Phase { get; private set; }
        /// <summary>Her püskürmede artar (bir zar aynı püskürmede bir kez fırlar).</summary>
        public int EruptionId { get; private set; }
        public float Radius => radius;
        public float LaunchUp => launchUp;
        public float LaunchForward => launchForward;
        public float KeepHorizontal => keepHorizontal;
        public float LaunchSpin => launchSpin;
        public float Period => idleTime + warningTime + eruptTime;
        /// <summary>Test: bu bacanın verdiği toplam hasar.</summary>
        public float DamageDealt { get; private set; }

        /// <summary>Noktada (XZ) püsküren baca; yoksa null.</summary>
        public static LavaVent EruptingAt(Vector3 world)
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var v = Active[i];
                if (v != null && v.Phase == VentPhase.Erupting && v.Contains(world)) return v;
            }
            return null;
        }

        /// <summary>Noktada kızaran ya da püsküren baca var mı (kılavuz).</summary>
        public static bool HotAt(Vector3 world)
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var v = Active[i];
                if (v != null && v.Phase != VentPhase.Idle && v.Contains(world)) return true;
            }
            return false;
        }

        public bool Contains(Vector3 world)
        {
            Vector3 d = world - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= radius * radius;
        }

        /// <summary>Koddan kurulan baca (test, geçici baca). Görünümü yeniden kurar.</summary>
        public void Configure(float r, float idle, float warning, float erupt, float offset, Material mat, FxCue cue)
        {
            radius = Mathf.Max(0.1f, r);
            idleTime = Mathf.Max(0f, idle);
            warningTime = Mathf.Max(0.1f, warning);
            eruptTime = Mathf.Max(0.1f, erupt);
            phaseOffset = offset;
            if (mat != null) material = mat;
            if (cue != null) eruptCue = cue;
            _clock = 0f;
            _shownPhase = (VentPhase)(-1);
            Rebuild(Glow());
        }

        /// <summary>25: püskürmedeki yanma hasarı (saniyede; Eruption yüzünün geçici bacası). Ateş direnci yine işler.</summary>
        public void SetBurn(float perSecond) => damagePerSecond = Mathf.Max(0f, perSecond);

        private void OnEnable()
        {
            if (Application.isPlaying)
            {
                if (!Active.Contains(this)) Active.Add(this);
                if (_enemies == null) _enemies = FindFirstObjectByType<EnemyManager>();
                if (_fx == null) _fx = FindFirstObjectByType<FxSystem>();
            }
            _clock = 0f;
            Phase = PhaseAt(0f);
            _shownPhase = (VentPhase)(-1);
            Rebuild(Glow());
        }

        private void OnDisable() => Active.Remove(this);

        private void OnDestroy()
        {
            Active.Remove(this);
            if (_viewGo != null) { if (Application.isPlaying) Destroy(_viewGo); else DestroyImmediate(_viewGo); }
            if (_view != null) { if (Application.isPlaying) Destroy(_view); else DestroyImmediate(_view); }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (isActiveAndEnabled) UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(Glow()); };
        }
#endif

        /// <summary>Döngüde t anındaki aşama (phaseOffset dahil).</summary>
        private VentPhase PhaseAt(float t)
        {
            float p = Period;
            if (p <= 0f) return VentPhase.Idle;
            float u = Mathf.Repeat(t + phaseOffset, p);
            if (u < idleTime) return VentPhase.Idle;
            return u < idleTime + warningTime ? VentPhase.Warning : VentPhase.Erupting;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _clock += dt;
            var phase = PhaseAt(_clock);
            if (phase != Phase)
            {
                Phase = phase;
                if (phase == VentPhase.Erupting)
                {
                    EruptionId++;
                    _nextTick = 0f;
                    if (_fx != null && eruptCue != null) _fx.Play(eruptCue, transform.position, radius, eruptColor);
                }
            }
            if (Phase == VentPhase.Erupting)
            {
                _nextTick -= dt;
                if (_nextTick <= 0f)
                {
                    _nextTick += damageTick;
                    Burn(damagePerSecond * damageTick);
                }
            }
            float g = Glow();
            if (Phase != _shownPhase || Mathf.Abs(g - _shownGlow) > 0.02f) Rebuild(g);
        }

        private void Burn(float amount)
        {
            if (_enemies == null || amount <= 0f) return;
            var em = _enemies;
            FaceConfig.ForEachInRadius(em, transform.position, radius * 0.8f, hitsFlying, (e, d) =>
            {
                float k = 1f - e.Config.fireResistance;
                if (k <= 0f) return;
                float a = amount * k;
                DamageDealt += Mathf.Min(a, e.Hp);
                em.Damage(e, a, DamageType.Area);
            });
        }

        /// <summary>Göbeğin parlaklığı 0..1: sönük 0, kızarmada nabız (hızlanan), püskürmede 1.</summary>
        private float Glow()
        {
            switch (Phase)
            {
                case VentPhase.Erupting: return 1f;
                case VentPhase.Warning:
                    float u = Mathf.Repeat(_clock + phaseOffset, Period) - idleTime;   // 0..warningTime
                    float k = Mathf.Clamp01(u / warningTime);
                    return 0.35f + 0.45f * k + 0.2f * Mathf.Sin(u * (10f + 14f * k));
                default: return 0f;
            }
        }

        private void Rebuild(float glow)
        {
            _shownPhase = Phase;
            _shownGlow = glow;
            EnsureView();
            if (_view == null) return;
            _mesh.Clear();
            Circle(radius * 1.18f);
            _mesh.Fill(_ring, FxMesh.Lin(rockColor, rockColor.a));
            Color core = Phase == VentPhase.Idle ? idleColor
                : Phase == VentPhase.Erupting ? eruptColor
                : Color.Lerp(idleColor, warnColor, Mathf.Clamp01(glow));
            Circle(radius * 0.86f);
            _mesh.Fill(_ring, FxMesh.Lin(core, core.a));
            Circle(radius * 0.98f);
            Color rim = Phase == VentPhase.Idle ? Color.Lerp(rockColor, idleColor, 0.6f) : Color.Lerp(warnColor, eruptColor, glow);
            _mesh.Strip(_ring, radius * 0.1f, FxMesh.Lin(rim, 1f), true);
            if (Phase != VentPhase.Idle)
            {
                Circle(radius * (0.35f + 0.25f * glow));
                Color hot = Color.Lerp(warnColor, Color.white, 0.4f * glow);
                _mesh.Fill(_ring, FxMesh.Lin(hot, 0.85f));
            }
            float r = radius * 1.2f;
            _mesh.Apply(_view, new Bounds(new Vector3(0f, lift, 0f), new Vector3(r * 2f, 0.1f, r * 2f)));
        }

        private void Circle(float r)
        {
            _ring.Clear();
            for (int i = 0; i < Segments; i++)
            {
                float a = i / (float)Segments * Mathf.PI * 2f;
                _ring.Add(new Vector3(Mathf.Sin(a) * r, lift, Mathf.Cos(a) * r));
            }
        }

        private void EnsureView()
        {
            if (_viewGo == null)
            {
                var old = transform.Find("VentView");
                if (old != null) { if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject); }
                _viewGo = new GameObject("VentView") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
                _viewGo.transform.SetParent(transform, false);
                _viewGo.layer = gameObject.layer;
                _view = new Mesh { name = "LavaVent", hideFlags = HideFlags.DontSave };
                _view.MarkDynamic();
                _viewGo.AddComponent<MeshFilter>().sharedMesh = _view;
                var mr = _viewGo.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            var rend = _viewGo.GetComponent<MeshRenderer>();
            if (rend != null && rend.sharedMaterial != material) rend.sharedMaterial = material;
        }
    }
}
