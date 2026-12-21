using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Data;
using DiceSiege.Dice;
using DiceSiege.Enemies;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// Düşmanın üstünde yükselip kaybolan hasar sayıları; 09: zar buff alınca zarın üstünde "×2!" (buff renginde).
    /// 22 (Design Session #22; eski adı DebugDamageNumbers, IMGUI): arayüzün dünya katmanında (<see cref="WorldLayer"/>)
    /// havuzlu UI Toolkit yazıları: Chakra Petch, koyu dış çizgi; öldüren vuruş büyük açık kehribar. Doğarken büyüyüp
    /// oturur (vuruş hissi), yükselir, son yarıda söner; üst üste binmesin diye küçük yatay kayma. Oyun zamanıyla akar.
    /// Tam ekran arayüz açıkken gizli. Stiller: Hud.uss (.dmg).
    /// </summary>
    public class DamageNumbers : MonoBehaviour
    {
        private class Entry
        {
            public Label Label;
            public Vector3 Pos;
            public float Born;
            public float Jitter;
            public bool Active;
        }

        [SerializeField] private EnemyManager enemies;
        [Tooltip("Buff alındığında yazı (09). Boş bırakılabilir.")]
        [SerializeField] private BuffManager buffs;
        [SerializeField] private Camera cam;
        [SerializeField] private float lifetime = 0.8f;
        [SerializeField] private float rise = 1.2f;
        [Tooltip("22: aynı anda en çok kaç yazı (havuz).")]
        [SerializeField, Min(4)] private int poolSize = 48;
        [Tooltip("22: doğarken büyüme (1.4 = %40 büyük başlar).")]
        [SerializeField] private float pop = 1.4f;
        [Tooltip("22: büyümenin oturma süresi (sn).")]
        [SerializeField] private float popTime = 0.12f;
        [Tooltip("22: yatay rastgele kayma (m).")]
        [SerializeField] private float jitter = 0.25f;

        private readonly List<Entry> _pool = new List<Entry>(48);
        private VisualElement _layer;
        private int _next;
        private bool _hidden;

        /// <summary>Test: şu an görünen yazı sayısı.</summary>
        public int ActiveCount
        {
            get { int n = 0; foreach (var e in _pool) if (e.Active) n++; return n; }
        }

        private void OnEnable()
        {
            if (enemies != null) enemies.Damaged += OnDamaged;
            if (buffs != null) buffs.Collected += OnBuffCollected;
        }

        private void OnDisable()
        {
            if (enemies != null) enemies.Damaged -= OnDamaged;
            if (buffs != null) buffs.Collected -= OnBuffCollected;
            foreach (var e in _pool) Hide(e);
        }

        private void OnBuffCollected(DieBody die, BuffConfig buff)
        {
            Spawn(die.Body.position + Vector3.up * 0.9f, DiceSiege.Core.Loc.T(buff.label) + "!", "dmg--buff", buff.color);
        }

        private void OnDamaged(Enemy e, float amount)
        {
            if (amount > 1000f) return;   // test tuşu X
            bool kill = e.Hp <= 0f;
            Spawn(e.Position + Vector3.up * (e.Config.TopHeight + 0.2f), Mathf.RoundToInt(amount).ToString(), kill ? "dmg--kill" : null, null);
        }

        private bool EnsureLayer()
        {
            var layer = WorldLayer.Get();
            if (layer == null) return false;
            if (layer == _layer && _pool.Count > 0 && _pool[0].Label.parent == layer) return true;
            _layer = layer;
            _pool.Clear();
            for (int i = 0; i < poolSize; i++)
            {
                var l = new Label { pickingMode = PickingMode.Ignore };
                l.AddToClassList("dmg");
                l.style.display = DisplayStyle.None;
                layer.Add(l);
                _pool.Add(new Entry { Label = l });
            }
            return true;
        }

        private void Spawn(Vector3 pos, string text, string cls, Color? color)
        {
            if (!EnsureLayer()) return;
            // boş yazı; yoksa en eskisi
            Entry pick = null;
            for (int k = 0; k < _pool.Count; k++)
            {
                var e = _pool[(_next + k) % _pool.Count];
                if (!e.Active) { pick = e; break; }
            }
            if (pick == null)
            {
                pick = _pool[0];
                foreach (var e in _pool) if (e.Born < pick.Born) pick = e;
            }
            _next = (_pool.IndexOf(pick) + 1) % _pool.Count;
            pick.Active = true;
            pick.Pos = pos;
            pick.Born = Time.time;
            pick.Jitter = Random.Range(-jitter, jitter);
            var l = pick.Label;
            l.text = text;
            l.RemoveFromClassList("dmg--kill");
            l.RemoveFromClassList("dmg--buff");
            if (cls != null) l.AddToClassList(cls);
            l.style.color = color.HasValue ? new StyleColor(color.Value) : new StyleColor(StyleKeyword.Null);
            l.style.display = DisplayStyle.Flex;
            Place(pick, 0f);
        }

        private void LateUpdate()
        {
            if (_pool.Count == 0) return;
            bool hide = UiCover.Covered;   // duraklatma / özet / draft açıkken çizilmesin
            if (hide != _hidden)
            {
                _hidden = hide;
                if (_layer != null) foreach (var e in _pool) if (e.Active) e.Label.style.visibility = hide ? Visibility.Hidden : Visibility.Visible;
            }
            float now = Time.time;
            foreach (var e in _pool)
            {
                if (!e.Active) continue;
                float age = now - e.Born;
                if (age > lifetime) { Hide(e); continue; }
                Place(e, age);
            }
        }

        private void Place(Entry e, float age)
        {
            if (cam == null) cam = Camera.main;
            float t = Mathf.Clamp01(age / lifetime);
            float up = rise * (1f - (1f - t) * (1f - t));   // hızlı çıkar, yavaşlar
            Vector3 w = e.Pos + Vector3.up * up + (cam != null ? cam.transform.right * e.Jitter : Vector3.zero);
            if (!WorldLayer.ToPanel(w, cam, out var p)) { e.Label.style.visibility = Visibility.Hidden; return; }
            var l = e.Label;
            l.style.visibility = _hidden ? Visibility.Hidden : Visibility.Visible;
            l.style.left = p.x;
            l.style.top = p.y;
            float k = Mathf.Clamp01(age / Mathf.Max(0.01f, popTime));
            float s = Mathf.Lerp(pop, 1f, 1f - (1f - k) * (1f - k));
            l.style.scale = new Scale(new Vector3(s, s, 1f));
            l.style.opacity = 1f - Mathf.Clamp01((t - 0.55f) / 0.45f);
        }

        private static void Hide(Entry e)
        {
            e.Active = false;
            if (e.Label != null) e.Label.style.display = DisplayStyle.None;
        }
    }
}
