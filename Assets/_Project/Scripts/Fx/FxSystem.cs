using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Enemies;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Fx
{
    /// <summary>
    /// Görsel tepkilerin tek oynatıcısı (13, Design Session #11: efekt şablonu). Tarif (FxCue): parçacık + zemin halkası +
    /// ses + kamera sarsıntısı + gecikme. Parçacıklar prefab başına havuzlanır (Shuriken; mobilde Unity'nin önerisi),
    /// aynı anda en fazla maxActive sistem (dolunca en eskisi kesilir). Oyun zamanıyla çalışır: duraklatmada ve draft
    /// açıkken donar. Koşu yeniden başlayınca / listeye dönünce hepsi temizlenir. Düşman ölünce (her sebeple) deathCue.
    /// Halka ve zikzak çizgi EffectRings'le çizilir (okunurluk: etkinin yarıçapı; 22'ye kadar adı DebugEffectRings).
    /// 4b: sahne nesneleri (bomba gövdesi, mini zar) de burada havuzlanır (TakeProp / ReturnProp); süreli görsel
    /// Kill ile anında kesilebilir (patlayan bombanın fitili).
    /// </summary>
    public class FxSystem : MonoBehaviour
    {
        /// <summary>
        /// 22: parçacıkların ana anahtarı. Açık (varsayılan). Kapalıyken tarifin halkası / zikzak çizgisi, sarsıntısı ve sahne
        /// nesneleri (bomba gövdesi, mini zar) çalışır; parçacık doğmaz, Attach 0 döner (görsel yok). 22'de kısa süre kapalıydı
        /// (Claude "aradan çıkaralım"ı "kaldıralım" sandı; geliştirici efektlerin yenilenmesini istiyordu).
        /// </summary>
        public static bool ParticlesEnabled = true;

        [SerializeField] private Transform vfxParent;
        [SerializeField] private EffectRings rings;
        [SerializeField] private Sfx sfx;
        [SerializeField] private CameraShake shake;
        [SerializeField] private RunController run;
        [SerializeField] private EnemyManager enemies;

        [Header("Genel tarifler")]
        [Tooltip("Düşman ölünce (her sebeple): küçük poof. Boy düşmanın yarıçapıyla.")]
        [SerializeField] private FxCue deathCue;
        [Tooltip("Açılışta havuzu ısıtılacak tarifler (ilk patlamada takılma olmasın).")]
        [SerializeField] private FxCue[] prewarm;
        [SerializeField, Min(0)] private int prewarmCount = 2;

        [Header("Bütçe")]
        [Tooltip("Aynı anda en fazla bu kadar parçacık sistemi (orta cihazda < 50 önerilir). Dolunca en eskisi kesilir.")]
        [SerializeField, Min(1)] private int maxActive = 24;

        private class Instance
        {
            public ParticleSystem Prefab;
            public ParticleSystem Root;
            public ParticleSystem[] Systems;
            public ParticleSystem.MinMaxGradient[] BaseColors;
            public bool[] Tintable;
            public float EndsAt;
            public bool Looping;
            public float StopAt;     // döngülü: yayını kesme anı
            public Transform Follow;
            public Vector3 Offset;
            public int Handle;
        }

        private struct Pending
        {
            public FxCue Cue;
            public Vector3 Position;
            public float Radius;
            public Color Color;
            public float At;
        }

        private readonly Dictionary<ParticleSystem, Stack<Instance>> _pools = new Dictionary<ParticleSystem, Stack<Instance>>();
        private readonly Dictionary<ParticleSystem, float> _lifetimes = new Dictionary<ParticleSystem, float>();
        private readonly List<Instance> _active = new List<Instance>(32);
        private readonly List<Pending> _pending = new List<Pending>(8);
        private readonly Dictionary<GameObject, Stack<GameObject>> _propPools = new Dictionary<GameObject, Stack<GameObject>>();
        private readonly Dictionary<GameObject, GameObject> _propsOut = new Dictionary<GameObject, GameObject>();   // örnek → prefab
        private int _nextHandle = 1;

        /// <summary>Şu an oynayan parçacık sistemi (test, bütçe).</summary>
        public int ActiveCount => _active.Count;
        /// <summary>Bugüne kadar üretilen örnek sayısı (havuz sızıntısı testi).</summary>
        public int CreatedCount { get; private set; }
        /// <summary>Aynı anda en çok kaç sistem oynadı.</summary>
        public int PeakActive { get; private set; }
        /// <summary>Bütçe dolduğu için erken kesilen sistem sayısı.</summary>
        public int Culled { get; private set; }
        public int MaxActive => maxActive;
        /// <summary>Sahnede kullanılan sahne nesnesi (bomba, mini zar; test).</summary>
        public int PropsOut => _propsOut.Count;

        /// <summary>Oynayan sistemlerdeki toplam parçacık (test; her karede sayar, sadece testte çağır).</summary>
        public int CountParticles()
        {
            int n = 0;
            foreach (var a in _active)
                foreach (var s in a.Systems) n += s.particleCount;
            return n;
        }

        public int PooledCount
        {
            get
            {
                int n = 0;
                foreach (var p in _pools.Values) n += p.Count;
                return n;
            }
        }

        // ------------------------------------------------------------------ yaşam döngüsü

        private void Start()
        {
            if (prewarm == null || !ParticlesEnabled) return;
            foreach (var cue in prewarm)
            {
                if (cue == null || cue.particles == null) continue;
                var pool = PoolFor(cue.particles);
                for (int i = pool.Count; i < prewarmCount; i++) pool.Push(Create(cue.particles));
            }
        }

        private void OnEnable()
        {
            if (run != null) run.StateChanged += OnRunStateChanged;
            if (enemies != null) enemies.Killed += OnEnemyKilled;
        }

        private void OnDisable()
        {
            if (run != null) run.StateChanged -= OnRunStateChanged;
            if (enemies != null) enemies.Killed -= OnEnemyKilled;
        }

        // yeni koşu ya da liste: eski koşunun efektleri kalmasın (bitişte son patlama görünsün diye dokunulmaz)
        private void OnRunStateChanged(RunState s)
        {
            if (s == RunState.Playing || s == RunState.Menu) ClearAll();
        }

        private void OnEnemyKilled(Enemy e)
        {
            if (deathCue == null || e == null) return;
            Vector3 p = e.Position;
            p.y = e.Config.hoverHeight;
            Play(deathCue, p, e.Config.radius, Color.white);
        }

        // ------------------------------------------------------------------ oynatma

        /// <summary>
        /// Tarifi oynatır: konum (zemin ya da havada), etki yarıçapı (halka ve Radius boyu), renk (yüzün rengi).
        /// Tarif yoksa sadece halka (eski geçici görsel).
        /// </summary>
        public void Play(FxCue cue, Vector3 position, float radius, Color color)
        {
            if (cue == null)
            {
                if (rings != null && radius > 0f) rings.Show(position, radius, color);
                return;
            }
            if (cue.delay > 0f)
            {
                _pending.Add(new Pending { Cue = cue, Position = position, Radius = radius, Color = color, At = Time.time + cue.delay });
                return;
            }
            PlayNow(cue, position, radius, color);
        }

        /// <summary>İki nokta arasında sönen zikzak çizgi (yıldırım, kalkan). jitter 0: düz çizgi (4b: taretin oku).</summary>
        public void Bolt(Vector3 from, Vector3 to, Color color, float jitter = 1f)
        {
            if (rings != null) rings.ShowLine(from, to, color, jitter);
        }

        /// <summary>
        /// Süreli görsel (13, 4b: taret, bulut, girdap): tarifin parçacığı süre boyunca yayar (prefab döngülü olmalı),
        /// follow verilirse onu izler. Stop(handle) ya da süre sonunda yayını keser, parçacıklar sönünce havuza döner.
        /// Ses ve sarsıntı başlangıçta bir kez. Dönen tutamaç 0 ise görsel yok.
        /// </summary>
        public int Attach(FxCue cue, Vector3 position, float radius, Color color, float duration, Transform follow = null)
        {
            if (cue == null) return 0;
            PlayExtras(cue, position, radius, color);
            if (!ParticlesEnabled || cue.particles == null) return 0;
            var inst = Spawn(cue, position, radius, color);
            inst.Looping = true;
            inst.StopAt = Time.time + Mathf.Max(0f, duration);
            inst.EndsAt = float.MaxValue;
            inst.Follow = follow;
            // tarifin yüksekliği dahil (Spawn kökü position + height'a koydu)
            inst.Offset = follow != null ? inst.Root.transform.position - follow.position : Vector3.zero;
            return inst.Handle;
        }

        /// <summary>Süreli görseli durdurur (parçacıklar söner).</summary>
        public void Stop(int handle)
        {
            if (handle == 0) return;
            foreach (var a in _active)
            {
                if (a.Handle != handle) continue;
                StopEmitting(a);
                return;
            }
        }

        /// <summary>Süreli görseli anında keser (parçacıklar da silinir; 4b: patlayan bombanın fitili).</summary>
        public void Kill(int handle)
        {
            if (handle == 0) return;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Handle != handle) continue;
                Release(i);
                return;
            }
        }

        /// <summary>Görsel hâlâ oynuyor mu (bütçe dolunca en eskisi kesilebilir).</summary>
        public bool IsAlive(int handle)
        {
            if (handle == 0) return false;
            foreach (var a in _active)
                if (a.Handle == handle) return true;
            return false;
        }

        /// <summary>Oynayan ve bekleyen her şeyi keser (yeni koşu). Sahne nesneleri de havuza döner.</summary>
        public void ClearAll()
        {
            _pending.Clear();
            ScreenFx.Clear();   // 71
            ScreenFx.ResetBudget();
            for (int i = _active.Count - 1; i >= 0; i--) Release(i);
            if (_propsOut.Count == 0) return;
            var outs = new List<GameObject>(_propsOut.Keys);
            foreach (var go in outs) ReturnProp(go);
        }

        // ------------------------------------------------------------------ sahne nesneleri (4b)

        /// <summary>Havuzdan sahne nesnesi alır (bomba gövdesi, mini zar), etkin ve verilen konumda.</summary>
        public GameObject TakeProp(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return null;
            if (!_propPools.TryGetValue(prefab, out var pool))
            {
                pool = new Stack<GameObject>();
                _propPools[prefab] = pool;
            }
            GameObject go = null;
            while (pool.Count > 0 && go == null) go = pool.Pop();
            if (go == null)
            {
                go = Instantiate(prefab, vfxParent != null ? vfxParent : transform);
                go.name = prefab.name;
                CreatedCount++;
            }
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = prefab.transform.localScale;
            go.SetActive(true);
            _propsOut[go] = prefab;
            return go;
        }

        /// <summary>Sahne nesnesini havuza koyar. İki kez çağrılması zararsız (yeni koşuda ClearAll zaten koymuş olabilir).</summary>
        public void ReturnProp(GameObject go)
        {
            if (go == null || !_propsOut.TryGetValue(go, out var prefab)) return;
            _propsOut.Remove(go);
            go.SetActive(false);
            _propPools[prefab].Push(go);
        }

        private void PlayNow(FxCue cue, Vector3 position, float radius, Color color)
        {
            PlayExtras(cue, position, radius, color);
            if (ParticlesEnabled && cue.particles != null) Spawn(cue, position, radius, color);
        }

        private void PlayExtras(FxCue cue, Vector3 position, float radius, Color color)
        {
            if (cue.ring && rings != null && radius > 0f && cue.ringScale > 0f)
            {
                Vector3 g = position;
                g.y = 0f;
                rings.Show(g, radius * cue.ringScale, color);
            }
            if (sfx != null && cue.sound != SfxId.None) sfx.PlayAt(cue.sound, position, Random.Range(cue.pitch.x, cue.pitch.y), cue.gain);   // 31: ekranda sağ / sol
            // 71: yüz sarsıntısı alışmayla küçülür (yoğun anda kamera sürekli titremesin; titreşim aynı kalır)
            float shakeK = cue.shake > 0f ? ScreenFx.ShakeFactor() : 0f;
            if (shake != null && shakeK > 0f) shake.Shake(cue.shake * shakeK, cue.shakeDuration);
            if (cue.shake > 0f) Haptics.Play(cue.shake >= 0.1f ? HapticKind.Medium : HapticKind.Light);   // 31: sarsıntılı efekt titreşir (Fireball, Bomb orta)
            if (cue.screenStrength > 0f) ScreenFx.Pulse(cue.screenColor, cue.screenStrength, cue.screenTime, cue, cue.screenCooldown);   // 71: kenar parlaması
        }

        private Instance Spawn(FxCue cue, Vector3 position, float radius, Color color)
        {
            if (_active.Count >= maxActive)
            {
                Release(0);   // en eski
                Culled++;
            }
            var pool = PoolFor(cue.particles);
            var inst = pool.Count > 0 ? pool.Pop() : Create(cue.particles);
            float size = cue.scaleMode == FxScale.Radius ? Mathf.Max(0.05f, radius) * cue.scale : cue.scale;
            var t = inst.Root.transform;
            t.SetPositionAndRotation(position + Vector3.up * cue.height, Quaternion.identity);
            t.localScale = Vector3.one * size;
            for (int i = 0; i < inst.Systems.Length; i++)
            {
                var main = inst.Systems[i].main;
                main.startColor = cue.tint && inst.Tintable[i] ? Tint(inst.BaseColors[i], color) : inst.BaseColors[i];
            }
            inst.Looping = false;
            inst.Follow = null;
            inst.Handle = _nextHandle++;
            inst.EndsAt = Time.time + _lifetimes[inst.Prefab];
            inst.Root.gameObject.SetActive(true);
            inst.Root.Clear(true);
            inst.Root.Play(true);
            _active.Add(inst);
            if (_active.Count > PeakActive) PeakActive = _active.Count;
            return inst;
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                var p = _pending[i];
                if (now < p.At) continue;
                _pending.RemoveAt(i);
                PlayNow(p.Cue, p.Position, p.Radius, p.Color);
            }
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var a = _active[i];
                if (a.Looping)
                {
                    if (a.Follow != null)
                    {
                        if (a.Follow.gameObject.activeInHierarchy) a.Root.transform.position = a.Follow.position + a.Offset;
                        else StopEmitting(a);
                    }
                    if (now >= a.StopAt) StopEmitting(a);
                    continue;
                }
                if (now >= a.EndsAt) Release(i);
            }
        }

        private void StopEmitting(Instance a)
        {
            if (!a.Looping) return;
            a.Looping = false;
            a.Follow = null;
            // 25: Play'den çıkarken FxSystem süreli efektlerden (EffectRunner.OnDisable) önce yok olabiliyor
            if (a.Root == null) return;
            a.Root.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            a.EndsAt = Time.time + _lifetimes[a.Prefab];
        }

        // ------------------------------------------------------------------ havuz

        private Stack<Instance> PoolFor(ParticleSystem prefab)
        {
            if (!_pools.TryGetValue(prefab, out var pool))
            {
                pool = new Stack<Instance>();
                _pools[prefab] = pool;
                _lifetimes[prefab] = Lifetime(prefab);
            }
            return pool;
        }

        private Instance Create(ParticleSystem prefab)
        {
            var root = Instantiate(prefab, vfxParent != null ? vfxParent : transform);
            root.name = prefab.name;
            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            var inst = new Instance
            {
                Prefab = prefab,
                Root = root,
                Systems = systems,
                BaseColors = new ParticleSystem.MinMaxGradient[systems.Length],
                Tintable = new bool[systems.Length]
            };
            for (int i = 0; i < systems.Length; i++)
            {
                inst.BaseColors[i] = systems[i].main.startColor;
                inst.Tintable[i] = !systems[i].name.EndsWith("_NoTint");
            }
            root.gameObject.SetActive(false);
            CreatedCount++;
            return inst;
        }

        private void Release(int index)
        {
            var a = _active[index];
            _active.RemoveAt(index);
            a.Root.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            a.Root.gameObject.SetActive(false);
            a.Follow = null;
            a.Looping = false;
            a.Handle = 0;
            PoolFor(a.Prefab).Push(a);
        }

        /// <summary>Prefab'ın bir oynatımının süresi: alt sistemler dahil, yayın süresi + en uzun parçacık ömrü.</summary>
        private static float Lifetime(ParticleSystem prefab)
        {
            float max = 0.1f;
            foreach (var s in prefab.GetComponentsInChildren<ParticleSystem>(true))
            {
                var m = s.main;
                max = Mathf.Max(max, m.startDelay.constantMax + m.duration + MaxOf(m.startLifetime));
            }
            return max;
        }

        private static float MaxOf(ParticleSystem.MinMaxCurve c)
        {
            switch (c.mode)
            {
                case ParticleSystemCurveMode.Constant: return c.constant;
                case ParticleSystemCurveMode.TwoConstants: return c.constantMax;
                default: return c.curveMultiplier;
            }
        }

        private static ParticleSystem.MinMaxGradient Tint(ParticleSystem.MinMaxGradient g, Color c)
        {
            switch (g.mode)
            {
                case ParticleSystemGradientMode.Color:
                    return new ParticleSystem.MinMaxGradient(Mul(g.color, c));
                case ParticleSystemGradientMode.TwoColors:
                    return new ParticleSystem.MinMaxGradient(Mul(g.colorMin, c), Mul(g.colorMax, c));
                default:
                    return g;
            }
        }

        // renk çarpılır, saydamlık tabanınki
        private static Color Mul(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a);
    }
}
