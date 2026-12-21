#if UNITY_EDITOR   // 37: debug katmanı yalnız editörde (yayında yok; sahnedeki nesnesi EditorOnly)
using DiceSiege.Dice;
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>
    /// Gecici gelistirme paneli (IMGUI). Bu oturumdaki atislari guc gruplarina gore toplar.
    /// Tab: goster/gizle, K: sifirla.
    /// </summary>
    public class ThrowStatsPanel : MonoBehaviour
    {
        [SerializeField] private DieThrower thrower;
        [SerializeField] private bool visible = true;
        [Tooltip("Bu gucun altindaki atislar 'kisa'.")]
        [SerializeField, Range(0f, 1f)] private float shortMax = 0.33f;
        [Tooltip("Bu gucun ustundeki atislar 'uzun'.")]
        [SerializeField, Range(0f, 1f)] private float longMin = 0.66f;

        private class Bucket
        {
            public readonly string Name;
            public int Count;
            public float SumTurns;
            public float SumResolve;
            public int SameFace;

            public Bucket(string name) { Name = name; }

            public void Clear()
            {
                Count = 0; SumTurns = 0f; SumResolve = 0f; SameFace = 0;
            }

            public string Turns => Count > 0 ? (SumTurns / Count).ToString("F1") : "—";
            public string Resolve => Count > 0 ? (SumResolve / Count).ToString("F2") : "—";
            // elde ustte duran yuz atistan sonra da ustte geldi mi
            public string Same => Count > 0 ? string.Format("{0:F0}%", 100f * SameFace / Count) : "—";
        }

        private readonly Bucket[] _buckets = { new Bucket("Short"), new Bucket("Mid"), new Bucket("Long") };
        private int _total, _corrected, _forced, _mismatch;
        // 06: elde birden fazla zar; durum takibi zar basina
        private readonly System.Collections.Generic.List<DieBody> _dice = new System.Collections.Generic.List<DieBody>(4);
        private DieState[] _prevState;
        private int[] _announcedFace;

        private GUIStyle _label, _value, _head, _small;
        private Texture2D _bg;
        private int _styleSize;

        private void Start()
        {
            if (thrower == null) return;
            foreach (var d in thrower.Dice)
            {
                _dice.Add(d);
                d.Resolved += OnResolved;
            }
            _prevState = new DieState[_dice.Count];
            _announcedFace = new int[_dice.Count];
            for (int i = 0; i < _dice.Count; i++) { _prevState[i] = DieState.Held; _announcedFace[i] = -1; }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.K)) ResetStats();
            if (_prevState == null) return;

            // durum gecislerinden say: duzeltme ve 'aciklanan yuz = son yuz' kontrolu
            for (int i = 0; i < _dice.Count; i++)
            {
                var d = _dice[i];
                var st = d.State;
                if (st == DieState.Correcting && _prevState[i] != DieState.Correcting) _corrected++;
                if (st == DieState.Settled && _prevState[i] != DieState.Settled && _announcedFace[i] >= 0)
                {
                    if (d.TopFaceIndex() != _announcedFace[i]) _mismatch++;
                    _announcedFace[i] = -1;
                }
                _prevState[i] = st;
            }
        }

        private void OnResolved(DieBody die, ThrowReport r)
        {
            var b = r.Power01 < shortMax ? _buckets[0] : r.Power01 > longMin ? _buckets[2] : _buckets[1];
            b.Count++;
            b.SumTurns += r.TurnsAir + r.TurnsGround;
            b.SumResolve += r.ResolveTime;
            if (r.TopFace == r.StartFace) b.SameFace++;
            _total++;
            if (r.Forced) _forced++;
            int di = _dice.IndexOf(die);
            if (di >= 0) _announcedFace[di] = r.TopFace;
        }

        private void ResetStats()
        {
            foreach (var b in _buckets) b.Clear();
            _total = _corrected = _forced = _mismatch = 0;
        }

        private void OnDestroy()
        {
            foreach (var d in _dice) if (d != null) d.Resolved -= OnResolved;
            if (_bg != null) Destroy(_bg);
        }

        private void OnGUI()
        {
            if (!visible || DebugUI.Suppressed) return;
            EnsureStyles();

            float w = Screen.width * 0.92f;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height * 0.12f + DebugUI.TopInset;   // 3b: HUD şeridinin altında
            float rowH = _styleSize * 1.4f;
            float h = rowH * 5f + _styleSize * 2.6f + 20f;
            GUI.DrawTexture(new Rect(x, y, w, h), _bg);

            float pad = 12f;
            float w0 = w * 0.34f;
            float wc = (w - w0 - pad * 2f) / 3f;
            float cx = x + pad;
            float cy = y + 8f;

            Row(cx, ref cy, w0, wc, rowH, "", _buckets[0].Name, _buckets[1].Name, _buckets[2].Name, _head);
            Row(cx, ref cy, w0, wc, rowH, "Throws",
                _buckets[0].Count.ToString(), _buckets[1].Count.ToString(), _buckets[2].Count.ToString(), _value);
            Row(cx, ref cy, w0, wc, rowH, "Turns", _buckets[0].Turns, _buckets[1].Turns, _buckets[2].Turns, _value);
            Row(cx, ref cy, w0, wc, rowH, "Resolve s", _buckets[0].Resolve, _buckets[1].Resolve, _buckets[2].Resolve, _value);
            Row(cx, ref cy, w0, wc, rowH, "Same face*", _buckets[0].Same, _buckets[1].Same, _buckets[2].Same, _value);

            float sh = _styleSize * 1.2f;
            GUI.Label(new Rect(cx, cy + 4f, w - pad * 2f, sh),
                string.Format("Total {0}  ·  corrected {1}  ·  timeout {2}  ·  announced≠final {3}",
                    _total, _corrected, _forced, _mismatch), _small);
            GUI.Label(new Rect(cx, cy + 4f + sh, w - pad * 2f, sh),
                "* face on top in hand stayed on top  ·  Tab / 3 fingers: debug  ·  K reset  ·  R die to hand", _small);
        }

        private void Row(float x, ref float y, float w0, float wc, float h,
                         string label, string a, string b, string c, GUIStyle style)
        {
            GUI.Label(new Rect(x, y, w0, h), label, _label);
            GUI.Label(new Rect(x + w0, y, wc, h), a, style);
            GUI.Label(new Rect(x + w0 + wc, y, wc, h), b, style);
            GUI.Label(new Rect(x + w0 + 2f * wc, y, wc, h), c, style);
            y += h;
        }

        private void EnsureStyles()
        {
            int size = Mathf.Max(12, Mathf.RoundToInt(Screen.width * 0.03f));
            if (_label != null && _styleSize == size) return;
            _styleSize = size;

            _label = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = TextAnchor.MiddleLeft };
            _label.normal.textColor = new Color(0.85f, 0.88f, 0.95f);
            _value = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter };
            _value.normal.textColor = Color.white;
            _head = new GUIStyle(_value) { fontStyle = FontStyle.Bold };
            _head.normal.textColor = new Color(1f, 0.8f, 0.45f);
            _small = new GUIStyle(_label) { fontSize = Mathf.RoundToInt(size * 0.72f) };
            _small.normal.textColor = new Color(0.7f, 0.74f, 0.82f);

            if (_bg == null)
            {
                _bg = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
                _bg.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.06f, 0.62f));
                _bg.Apply();
            }
        }
    }
}
#endif
