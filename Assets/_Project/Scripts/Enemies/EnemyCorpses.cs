using System.Collections.Generic;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Enemies
{
    /// <summary>
    /// 16 (Adım 4): ölen VAT'lı düşmanın ölüm klibini oynatan hafif görsel (oyun mantığından ayrı).
    /// Düşman ölünce hemen havuza döner (oyun kuralı değişmez); onun yerine aynı mesh / materyalle havuzlu bir
    /// "ceset" ölüm klibini oynar, biraz bekler, masaya gömülüp kaybolur. Koşu yeniden başlayınca hepsi temizlenir.
    /// 26: iskeletli düşman (boss, EnemyAnimator): görselin kopyası Death durumunu oynar, sonra gömülür; dökülmüş parçaların
    /// kemikleri kopyada da gizli kalır (animasyondan sonra, LateUpdate). Boss nadir öldüğü için kopya havuzsuz.
    /// </summary>
    public class EnemyCorpses : MonoBehaviour
    {
        [SerializeField] private EnemyManager enemies;
        [SerializeField] private RunController run;
        [Tooltip("Klip bittikten sonra yerde kalma süresi (sn).")]
        [SerializeField] private float hold = 0.35f;
        [Tooltip("Gömülme süresi (sn) ve derinliği (m).")]
        [SerializeField] private float sinkTime = 0.45f;
        [SerializeField] private float sinkDepth = 0.5f;
        [Tooltip("Aynı anda en fazla ceset; aşılırsa en eskisi yeniden kullanılır.")]
        [SerializeField] private int maxCorpses = 24;

        private class Corpse
        {
            public GameObject go;
            public MeshFilter filter;
            public MeshRenderer renderer;
            public float t0, length, scale;
            public Vector3 position;
            public MeshFilter shadowFilter;      // 34: düşmanın gölge diski (Courier: ceset düşerken de gölgesi kalsın)
            public MeshRenderer shadowRenderer;
        }

        private readonly List<Corpse> _active = new List<Corpse>();
        private class RigCorpse
        {
            public GameObject go;
            public float t0, length, scale;
            public Vector3 position;
            public Transform[] hidden;
        }
        private readonly List<RigCorpse> _rigs = new List<RigCorpse>();
        private readonly Stack<Corpse> _pool = new Stack<Corpse>();
        private MaterialPropertyBlock _block;

        public int ActiveCount => _active.Count;

        private void OnEnable()
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            if (enemies != null) enemies.Killed += OnKilled;
            if (run != null) run.RunStarting += Clear;
        }

        private void OnDisable()
        {
            if (enemies != null) enemies.Killed -= OnKilled;
            if (run != null) run.RunStarting -= Clear;
        }

        private void OnKilled(Enemy e)
        {
            if (e == null) return;
            var ea = e.GetComponent<EnemyAnimator>();
            if (ea != null && ea.Animator != null) { SpawnRig(ea); return; }
            var ev = e.GetComponent<EnemyVat>();
            if (ev == null || ev.Vat == null || ev.Renderer == null) return;
            int ci = ev.Vat.IndexOf(ev.DeathClip);
            if (ci < 0) return;
            var c = ev.Vat.clips[ci];

            Corpse corpse;
            if (_active.Count >= Mathf.Max(1, maxCorpses)) { corpse = _active[0]; _active.RemoveAt(0); }
            else corpse = _pool.Count > 0 ? _pool.Pop() : Create();

            var src = ev.Renderer.transform;
            corpse.position = src.position;
            corpse.go.transform.SetPositionAndRotation(src.position, src.rotation);
            corpse.scale = src.lossyScale.y;                       // 19: elites (1.5x) kept their size only while alive
            corpse.go.transform.localScale = src.lossyScale;
            corpse.filter.sharedMesh = ev.Renderer.GetComponent<MeshFilter>().sharedMesh;
            corpse.renderer.sharedMaterial = ev.Renderer.sharedMaterial;
            corpse.t0 = Time.timeSinceLevelLoad;
            corpse.length = c.Length;
            _block.Clear();
            _block.SetVector(EnemyVat.VatClipId, new Vector4(c.startRow, c.frames, c.fps, 0f));
            _block.SetVector(EnemyVat.VatStateId, new Vector4(corpse.t0, 0f, 1f, 0f));
            _block.SetColor(EnemyVat.BaseColorId, Color.white);
            _block.SetColor(EnemyVat.EmissionColorId, Color.black);
            corpse.renderer.SetPropertyBlock(_block);
            CopyShadow(corpse, e.transform.Find(ShadowChild), src);
            corpse.go.SetActive(true);
            _active.Add(corpse);
        }

        private void SpawnRig(EnemyAnimator ea)
        {
            var src = ea.Animator.transform;
            var go = Instantiate(src.gameObject, src.position, src.rotation, transform);
            go.name = "RigCorpse";
            go.transform.localScale = src.lossyScale;
            var an = go.GetComponent<Animator>();
            float length = 1.5f;
            if (an != null)
            {
                an.speed = 1f;
                an.Play(ea.DeathState, 0, 0f);
                foreach (var c in an.runtimeAnimatorController.animationClips)
                    if (c.name.EndsWith(ea.DeathState)) length = c.length;
            }
            var hidden = new List<Transform>();
            foreach (var name in ea.ShedNames)
            {
                var t = EnemyAnimator.FindDeep(go.transform, name);
                if (t != null) hidden.Add(t);
            }
            _rigs.Add(new RigCorpse { go = go, t0 = Time.timeSinceLevelLoad, length = length, scale = src.lossyScale.y,
                                      position = src.position, hidden = hidden.ToArray() });
        }

        private void LateUpdate()
        {
            foreach (var r in _rigs)
                foreach (var t in r.hidden)
                    if (t != null) t.localScale = Vector3.zero;
        }

        private Corpse Create()
        {
            var go = new GameObject("Corpse");
            go.transform.SetParent(transform, false);
            var c = new Corpse { go = go, filter = go.AddComponent<MeshFilter>(), renderer = go.AddComponent<MeshRenderer>() };
            c.renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var sh = new GameObject(ShadowChild);
            sh.transform.SetParent(go.transform, false);
            c.shadowFilter = sh.AddComponent<MeshFilter>();
            c.shadowRenderer = sh.AddComponent<MeshRenderer>();
            c.shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c.shadowRenderer.receiveShadows = false;
            sh.SetActive(false);
            go.SetActive(false);
            return c;
        }

        /// <summary>Düşmanın gölge diski çocuğunun adı (Courier gibi uçanlarda var; yer düşmanlarında kaide var, gölge yok).</summary>
        private const string ShadowChild = "Shadow";

        /// <summary>
        /// 34 (19'un açığı): düşmanın gölge diski cesette de dursun: aynı mesh / malzeme / dünya konumu ve boyu. Ceset gömülürken
        /// disk de zeminin altına iner. Gölgesi olmayan düşmanda kapalı.
        /// </summary>
        private static void CopyShadow(Corpse c, Transform shadow, Transform src)
        {
            var sh = c.shadowFilter != null ? c.shadowFilter.gameObject : null;
            if (sh == null) return;
            var mf = shadow != null ? shadow.GetComponent<MeshFilter>() : null;
            var mr = shadow != null ? shadow.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null || !mr.enabled || !shadow.gameObject.activeInHierarchy)
            {
                sh.SetActive(false);
                return;
            }
            c.shadowFilter.sharedMesh = mf.sharedMesh;
            c.shadowRenderer.sharedMaterial = mr.sharedMaterial;
            sh.transform.SetPositionAndRotation(shadow.position, shadow.rotation);
            Vector3 ps = src.lossyScale, ls = shadow.lossyScale;
            sh.transform.localScale = new Vector3(ls.x / Mathf.Max(1e-4f, ps.x), ls.y / Mathf.Max(1e-4f, ps.y), ls.z / Mathf.Max(1e-4f, ps.z));
            sh.SetActive(true);
        }

        private void Update()
        {
            float now = Time.timeSinceLevelLoad;
            for (int i = _rigs.Count - 1; i >= 0; i--)
            {
                var r = _rigs[i];
                float age = now - r.t0 - r.length - hold * 3f;
                if (age <= 0f) continue;
                float k = age / Mathf.Max(0.01f, sinkTime * 2f);
                if (k >= 1f) { Destroy(r.go); _rigs.RemoveAt(i); continue; }
                r.go.transform.position = r.position + Vector3.down * (sinkDepth * r.scale * k * k);
            }
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var c = _active[i];
                float age = now - c.t0 - c.length - hold;
                if (age <= 0f) continue;
                float k = age / Mathf.Max(0.01f, sinkTime);
                if (k >= 1f) { Recycle(i); continue; }
                c.go.transform.position = c.position + Vector3.down * (sinkDepth * c.scale * k * k);
            }
        }

        private void Recycle(int i)
        {
            var c = _active[i];
            _active.RemoveAt(i);
            c.go.SetActive(false);
            _pool.Push(c);
        }

        public void Clear()
        {
            foreach (var r in _rigs) if (r.go != null) Destroy(r.go);
            _rigs.Clear();
            for (int i = _active.Count - 1; i >= 0; i--) Recycle(i);
        }
    }
}
