#if UNITY_EDITOR   // 37: debug katmanı yalnız editörde (yayında yok; sahnedeki nesnesi EditorOnly)
using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Dice;
using UnityEngine;

namespace DiceSiege.Utils
{
    /// <summary>
    /// Geçici test yazısı (IMGUI): son olayın zarı ve sonucu ("A: FIREBALL ×2"), yüzün renginde.
    /// Bütün zarlar eldeyken üstteki yüzleri ("A: Fireball · B: Blank"). 06: elde birden fazla zar.
    /// Nihai UI sistemi seçilene kadar sadece geliştirme için.
    /// </summary>
    public class DieResultDebugOverlay : MonoBehaviour
    {
        [SerializeField] private DieThrower thrower;
        [SerializeField] private FaceResolver resolver;

        private readonly List<DieBody> _dice = new List<DieBody>(4);
        private DieState[] _prev;
        private DieBody _headDie;
        private string _head = "Drag back in the bottom half, release";
        private string _detail = "";
        private string _buffTag = "";
        private Color _color = Color.white;
        private GUIStyle _style;
        private GUIStyle _shadow;
        private int _styleSize;
        private bool _hasResult;

        private void OnEnable()
        {
            if (resolver != null) resolver.FaceTriggered += OnFaceTriggered;
        }

        private void OnDisable()
        {
            if (resolver != null) resolver.FaceTriggered -= OnFaceTriggered;
        }

        private void Start()
        {
            if (thrower == null) return;
            foreach (var d in thrower.Dice)
            {
                _dice.Add(d);
                d.Locked += OnLocked;
                d.Resolved += OnResolved;
            }
            _prev = new DieState[_dice.Count];
            for (int i = 0; i < _prev.Length; i++) _prev[i] = DieState.Held;
        }

        private void OnDestroy()
        {
            foreach (var d in _dice)
            {
                if (d == null) continue;
                d.Locked -= OnLocked;
                d.Resolved -= OnResolved;
            }
        }

        private void Update()
        {
            if (_prev == null) return;
            bool returned = false, allHeld = true;
            for (int i = 0; i < _dice.Count; i++)
            {
                var d = _dice[i];
                var st = d.State;
                if (st != DieState.Held) allHeld = false;
                if (st == DieState.Held && _prev[i] != DieState.Held) returned = true;
                else if (st == DieState.Flying && _prev[i] == DieState.Held)
                    Set(d, Label(d) + ": rolling…", "", Color.white, false);
                else if (st == DieState.Correcting && _prev[i] != DieState.Correcting && !(_headDie == d && _hasResult))
                    Set(d, Label(d) + ": cocked — correcting…", "", new Color(1f, 0.7f, 0.3f), false);
                _prev[i] = st;
            }
            if (returned && allHeld) ShowHand();
        }

        private void ShowHand()
        {
            var sb = new System.Text.StringBuilder("in hand — ");
            for (int i = 0; i < _dice.Count; i++)
            {
                var f = thrower.FacesOf(_dice[i]);
                if (i > 0) sb.Append("  ·  ");
                sb.Append(Label(_dice[i])).Append(": ").Append(f != null ? f.NameOf(_dice[i].TopFaceIndex()) : "?");
            }
            Set(null, sb.ToString(), "", Color.white, false);
        }

        private void Set(DieBody die, string head, string detail, Color color, bool result)
        {
            _headDie = die;
            _head = head;
            _detail = detail;
            _buffTag = "";
            _color = color;
            _hasResult = result;
        }

        private string Label(DieBody d) => thrower != null ? thrower.LabelOf(d) : "?";

        private string FaceName(DieBody d, int i)
        {
            var f = thrower != null ? thrower.FacesOf(d) : null;
            return f != null ? f.NameOf(i).ToUpperInvariant() : "FACE " + i;
        }

        private Color FaceColor(DieBody d, int i)
        {
            var f = thrower != null ? thrower.FacesOf(d) : null;
            return f != null ? f.ColorOf(i) : Color.white;
        }

        private void OnLocked(DieBody die, int face)
        {
            Set(die, Label(die) + " LOCKED: " + FaceName(die, face), "", FaceColor(die, face), false);
        }

        private void OnResolved(DieBody die, ThrowReport r)
        {
            string lockTxt = r.LockTime >= 0f ? r.LockTime.ToString("F2") + " s" : "none";
            string detail = string.Format("lock {0}  ·  resolve {1:F2} s{2}",
                lockTxt, r.ResolveTime, r.Corrected ? "  ·  corrected" : "");
            // FaceResolver buff etiketini bu olaydan önce vermiş olabilir: aynı zarsa koru
            string buffTag = _headDie == die ? _buffTag : "";
            Set(die, Label(die) + ": " + FaceName(die, r.TopFace), detail, FaceColor(die, r.TopFace), true);
            _buffTag = buffTag;
        }

        // FaceResolver bu olayı OnResolved'dan önce ya da sonra çağırabilir; metin OnGUI'de birleşiyor
        private void OnFaceTriggered(FaceResult r)
        {
            if (r.IsEcho) return;   // 10: Echo'nun ikinci tetiklemesi yazıyı değiştirmez
            if (r.Die != null && r.Die != _headDie) _headDie = r.Die;
            _buffTag = r.Buff != null ? "  " + r.Buff.label : "";
            if (r.Behaviour != null) _buffTag += (r.Buff != null ? " + " : "  ") + r.Behaviour.label;
        }

        private void OnGUI()
        {
            if (DebugUI.Suppressed) return;   // tam ekran arayüz açık (07)
            int size = Mathf.Max(14, Mathf.RoundToInt(Screen.width * 0.042f));
            if (_style == null || _styleSize != size)
            {
                _styleSize = size;
                _style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = size,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.UpperCenter,
                    wordWrap = true
                };
                _shadow = new GUIStyle(_style);
                _shadow.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            }
            string text = _head + (_hasResult ? _buffTag : "") + (string.IsNullOrEmpty(_detail) ? "" : "\n" + _detail);
            _style.normal.textColor = _color;
            // güvenli alanın altında ve sol üstteki FPS satırının (05) altında başla
            float top = Screen.height - Screen.safeArea.yMax + DebugUI.TopInset;   // 3b: HUD şeridinin altında
            var r = new Rect(20f, top + Screen.width * 0.09f, Screen.width - 40f, size * 3.5f);
            GUI.Label(new Rect(r.x + 3f, r.y + 3f, r.width, r.height), text, _shadow);
            GUI.Label(r, text, _style);
        }
    }
}
#endif
