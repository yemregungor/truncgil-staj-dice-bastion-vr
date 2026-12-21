using System;
using System.Collections.Generic;
using DiceSiege.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// 30 (Design Session #30, K1, K3–K8): ilk açılışın arayüz katmanı. Ana belgenin (MainUI) en üstünde, dokunuşa kapalı
    /// (oyunun ve arayüzün girdisini engellemez). Üç şey çizer:
    /// <list type="bullet">
    /// <item><b>Hayalet el</b>: sürükleme (bir noktadan diğerine kayar, bırakır, döngü) ya da dokunma (yerinde nabız). Parmak ucu
    /// hedefin tam üstünde.</item>
    /// <item><b>İşaret</b> (callout): kısa yazı (en çok 4 kelime) ve hedefi gösteren ok; dünyadaki bir noktaya (düşman, buff, kılavuz
    /// halkası) ya da bir arayüz öğesine bağlı. Süreli ya da kaldırılana kadar. Dünyaya bağlı olanlar süre durunca (draft, duraklatma)
    /// gizlenir ve süreleri işlemez.</item>
    /// <item><b>NEW rozeti</b>: yeni açılan sekme / düğmenin köşesinde.</item>
    /// <item><b>Karartma</b> (50, 15.10): ekran kararır, hedef düğme aydınlıkta kalır (çevresinde nabız atan halka); hedefe
    /// dokunulabilir, dışarıya dokunulunca kapanır (FtueSystem'e haber verir). Tek dokunuşa açık parça bu.</item>
    /// <item><b>Komuta paneli</b> (50, Design Session #50, K1–K2): HUD şeridinin altında görev satırı ("GÖREV 2/5" + yazı; bitince
    /// kısa süre "TAMAM!") ve Komuta'nın tek satırlık sesi (süreli, görevin yerini alır). Yalnız FtueSystem izin verdiği karede
    /// görünür (koşu sürüyor, pencere yok); süreler yalnız görünürken işler.</item>
    /// </list>
    /// Mantık FtueSystem'de; bu sınıf yalnız çizer. Konumlar katman koordinatında (sol üst köken, panel pikseli).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class FtueOverlay : MonoBehaviour
    {
        [SerializeField] private Camera cam;
        [Tooltip("El ikonunun boyu (panel pikseli).")]
        [SerializeField] private float handSize = 170f;
        [Tooltip("Parmak ucu, ikonun sol üstünden oran (T_Icon_Hand: 256'lık kutuda ~(119, 18)).")]
        [SerializeField] private Vector2 fingerTip = new Vector2(0.465f, 0.07f);
        [Tooltip("Sürükleme döngüsü (sn, gerçek zaman).")]
        [SerializeField] private float dragCycle = 1.8f;
        [Tooltip("Dokunma döngüsü (sn, gerçek zaman).")]
        [SerializeField] private float tapCycle = 1.1f;
        [Tooltip("İşaretin hedeften uzaklığı (panel pikseli).")]
        [SerializeField] private float calloutGap = 34f;
        [Tooltip("İşaretin ekran kenarından en az uzaklığı (panel pikseli).")]
        [SerializeField] private float edgeMargin = 24f;

        public enum HandMode { None, Drag, Tap }

        private class Callout
        {
            public string Id;
            public VisualElement Root, Arrow;
            public Label Text;
            public Func<Vector2?> Anchor;
            public float Left = -1f;   // süreli: kalan süre (sn); -1 sınırsız
            public bool World, Below;
            public float Waited;       // 71: sırada beklediği süre (sn, gerçek zaman)
        }

        private VisualElement _layer, _hand;
        private HandMode _mode;
        private string _handKey;
        private Func<Vector2?> _from, _to;
        private float _since;
        private readonly List<Callout> _callouts = new List<Callout>(4);
        private readonly Dictionary<VisualElement, Label> _badges = new Dictionary<VisualElement, Label>();
        // 50: Komuta paneli
        private VisualElement _cmd;
        private Label _cmdHead, _cmdText;
        private string _missionHead, _missionText, _doneText, _sayText;
        private float _doneLeft, _sayLeft;
        private bool _cmdWanted;
        // 50 (15.10): karartma: hedefin çevresinde 4 koyu parça (ortası açık, hedefe dokunulur), hedefi çevreleyen halka
        private const float SpotPad = 18f;
        private VisualElement _spot, _spotRing;
        private readonly VisualElement[] _spotDim = new VisualElement[4];
        private VisualElement _spotTarget;
        private Action _spotOutside;
        private string _spotKey;

        public HandMode Mode => _mode;
        /// <summary>Elin şu anki görevi (test): "throw", "draft-place"…</summary>
        public string HandKey => _mode != HandMode.None ? _handKey : null;
        /// <summary>El şu an çiziliyor mu (hedefi görünür ve döngünün görünen kısmında olmasa da etkin).</summary>
        public bool HandActive => _hand != null && _hand.style.display == DisplayStyle.Flex;
        /// <summary>Elin parmak ucunun son konumu (test).</summary>
        public Vector2 HandTip { get; private set; }

        /// <summary>Bu kimlikle bir işaret var mı (gizli de olsa).</summary>
        public bool HasCallout(string id) => Find(id) != null;
        /// <summary>İşaretin yazısı (yoksa null; test).</summary>
        public string CalloutText(string id) => Find(id)?.Text.text;
        /// <summary>İşaret görünür mü (test).</summary>
        public bool CalloutVisible(string id)
        {
            var c = Find(id);
            return c != null && c.Root.style.display == DisplayStyle.Flex;
        }
        /// <summary>Etkin işaretlerin kimlikleri (test).</summary>
        public string CalloutIds
        {
            get
            {
                var s = "";
                foreach (var c in _callouts) s += (s.Length > 0 ? "," : "") + c.Id;
                return s;
            }
        }

        // ------------------------------------------------------------------ kurulum

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null) return;
            _layer = new VisualElement { name = "ftue-layer", pickingMode = PickingMode.Ignore };
            _layer.AddToClassList("ftue-layer");
            root.Add(_layer);
            _hand = new VisualElement { pickingMode = PickingMode.Ignore };
            _hand.AddToClassList("ftue-hand");
            _hand.style.width = handSize;
            _hand.style.height = handSize;
            _hand.style.transformOrigin = new TransformOrigin(Length.Percent(fingerTip.x * 100f), Length.Percent(fingerTip.y * 100f));
            _hand.style.display = DisplayStyle.None;
            _layer.Add(_hand);
            // 50: Komuta paneli
            _cmd = new VisualElement { name = "ftue-cmd", pickingMode = PickingMode.Ignore };
            _cmd.AddToClassList("ftue-cmd");
            _cmdHead = new Label { pickingMode = PickingMode.Ignore };
            _cmdHead.AddToClassList("ftue-cmd__head");
            _cmdText = new Label { pickingMode = PickingMode.Ignore };
            _cmdText.AddToClassList("ftue-cmd__text");
            _cmd.Add(_cmdHead);
            _cmd.Add(_cmdText);
            _cmd.style.display = DisplayStyle.None;
            _layer.Add(_cmd);
            // 50 (15.10): karartma (katmanın en altında: el, işaret ve Komuta üstünde)
            _spot = new VisualElement { name = "ftue-spot", pickingMode = PickingMode.Ignore };
            _spot.AddToClassList("ftue-spot");
            for (int i = 0; i < _spotDim.Length; i++)
            {
                var d = new VisualElement { pickingMode = PickingMode.Position };
                d.AddToClassList("ftue-spot__dim");
                d.RegisterCallback<PointerDownEvent>(e =>
                {
                    e.StopPropagation();
                    var outside = _spotOutside;
                    HideSpotlight();
                    outside?.Invoke();
                });
                _spotDim[i] = d;
                _spot.Add(d);
            }
            _spotRing = new VisualElement { pickingMode = PickingMode.Ignore };
            _spotRing.AddToClassList("ftue-spot__ring");
            _spot.Add(_spotRing);
            _spot.style.display = DisplayStyle.None;
            _layer.Insert(0, _spot);
            if (cam == null) cam = Camera.main;
        }

        private void OnDisable()
        {
            foreach (var b in _badges.Values) b.RemoveFromHierarchy();
            _badges.Clear();
            _callouts.Clear();
            if (_layer != null) _layer.RemoveFromHierarchy();
            _layer = null;
            _hand = null;
            _cmd = null;
            _spot = _spotRing = null;
            _spotTarget = null;
            _spotOutside = null;
            _spotKey = null;
            _mode = HandMode.None;
        }

        // ------------------------------------------------------------------ konumlar

        /// <summary>Dünya noktası → katman koordinatı. Kamera arkasındaysa ya da katman yoksa null.</summary>
        public Vector2? World(Vector3 world)
        {
            if (_layer == null || _layer.panel == null) return null;
            if (cam == null) cam = Camera.main;
            if (cam == null || cam.WorldToViewportPoint(world).z <= 0f) return null;
            return _layer.WorldToLocal(RuntimePanelUtils.CameraTransformWorldToPanel(_layer.panel, world, cam));
        }

        /// <summary>Arayüz öğesinde bir nokta (oran: 0.5, 0.5 merkez). Öğe görünmüyorsa null.</summary>
        public Vector2? On(VisualElement e, float fx = 0.5f, float fy = 0.5f)
        {
            if (e == null || e.panel == null || _layer == null || !IsVisible(e)) return null;
            var r = e.worldBound;
            if (float.IsNaN(r.width) || r.width <= 0f || r.height <= 0f) return null;
            return _layer.WorldToLocal(new Vector2(r.xMin + r.width * fx, r.yMin + r.height * fy));
        }

        /// <summary>Ekran pikselinin panel pikseli karşılığı (ölçek; katman yoksa 1).</summary>
        public float PanelPerScreenPixel =>
            _layer != null && _layer.resolvedStyle.width > 1f && Screen.width > 0 ? _layer.resolvedStyle.width / Screen.width : 1f;

        /// <summary>Katmanın boyu (panel pikseli).</summary>
        public Vector2 Size => _layer != null ? new Vector2(_layer.resolvedStyle.width, _layer.resolvedStyle.height) : Vector2.zero;

        private static bool IsVisible(VisualElement e)
        {
            for (var x = e; x != null; x = x.parent)
            {
                var s = x.resolvedStyle;
                if (s.display == DisplayStyle.None || s.visibility == Visibility.Hidden || s.opacity < 0.05f) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ el

        /// <summary>Sürükleme: from'dan to'ya kayar, bırakır, baştan. Aynı anahtarla tekrar çağrı döngüyü bozmaz.</summary>
        public void ShowDrag(string key, Func<Vector2?> from, Func<Vector2?> to) => SetHand(key, HandMode.Drag, from, to);

        /// <summary>Dokunma: hedefin üstünde nabız.</summary>
        public void ShowTap(string key, Func<Vector2?> at) => SetHand(key, HandMode.Tap, at, null);

        public void HideHand()
        {
            _mode = HandMode.None;
            _handKey = null;
            _from = _to = null;
            if (_hand != null) _hand.style.display = DisplayStyle.None;
        }

        private void SetHand(string key, HandMode mode, Func<Vector2?> a, Func<Vector2?> b)
        {
            if (_mode != mode || _handKey != key) _since = Time.unscaledTime;
            _mode = mode;
            _handKey = key;
            _from = a;
            _to = b;
        }

        // ------------------------------------------------------------------ 50 (15.10): karartma

        /// <summary>Karartmanın görevi ("spot_daily"…); yoksa null.</summary>
        public string SpotKey => _spotTarget != null ? _spotKey : null;
        /// <summary>Karartma şu an çiziliyor mu (hedef görünür).</summary>
        public bool SpotShown => _spot != null && _spot.style.display == DisplayStyle.Flex;
        /// <summary>Test: karartmanın parçası (0 üst, 1 alt, 2 sol, 3 sağ) ve halka.</summary>
        public VisualElement SpotDim(int i) => i >= 0 && i < _spotDim.Length ? _spotDim[i] : null;
        public VisualElement SpotRing => _spotRing;

        /// <summary>
        /// Ekranı karartır, hedef aydınlıkta kalır (dokunulabilir). Dışarıya dokunulunca karartma kalkar ve onOutside çağrılır.
        /// Aynı anahtarla tekrar çağrı bir şey değiştirmez.
        /// </summary>
        public void ShowSpotlight(string key, VisualElement target, Action onOutside)
        {
            if (_spot == null || target == null) return;
            _spotKey = key;
            _spotTarget = target;
            _spotOutside = onOutside;
        }

        public void HideSpotlight()
        {
            _spotKey = null;
            _spotTarget = null;
            _spotOutside = null;
            if (_spot != null) _spot.style.display = DisplayStyle.None;
        }

        private void DrawSpot()
        {
            if (_spot == null) return;
            var t = _spotTarget;
            if (t == null || t.panel == null || !IsVisible(t))
            {
                _spot.style.display = DisplayStyle.None;
                return;
            }
            var wb = t.worldBound;
            float w = _layer.resolvedStyle.width, h = _layer.resolvedStyle.height;
            if (float.IsNaN(wb.width) || wb.width <= 0f || float.IsNaN(w) || w <= 0f)
            {
                _spot.style.display = DisplayStyle.None;
                return;
            }
            Vector2 a = _layer.WorldToLocal(wb.min), b = _layer.WorldToLocal(wb.max);
            float l = Mathf.Max(0f, a.x - SpotPad), top = Mathf.Max(0f, a.y - SpotPad);
            float r = Mathf.Min(w, b.x + SpotPad), bottom = Mathf.Min(h, b.y + SpotPad);
            Place(_spotDim[0], 0f, 0f, w, top);
            Place(_spotDim[1], 0f, bottom, w, h - bottom);
            Place(_spotDim[2], 0f, top, l, bottom - top);
            Place(_spotDim[3], r, top, w - r, bottom - top);
            Place(_spotRing, l, top, r - l, bottom - top);
            _spotRing.style.opacity = 0.6f + 0.4f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f));   // nabız
            _spot.style.display = DisplayStyle.Flex;
        }

        private static void Place(VisualElement e, float x, float y, float w, float h)
        {
            e.style.left = x;
            e.style.top = y;
            e.style.width = Mathf.Max(0f, w);
            e.style.height = Mathf.Max(0f, h);
        }

        // ------------------------------------------------------------------ işaret

        /// <summary>
        /// İşaret göster (aynı kimlik varsa yazısını ve hedefini günceller). seconds &gt; 0: süreli. world: dünyaya bağlı (süre durunca
        /// gizli, süresi işlemez). below: hedefin altında (ok yukarı).
        /// </summary>
        /// <param name="maxWidth">53: kutunun en çok genişliği (panel pikseli; 0: USS'teki 960). Yazı alt satıra geçer.</param>
        public void ShowCallout(string id, string text, Func<Vector2?> anchor, float seconds = -1f, bool world = false, bool below = false,
                                float maxWidth = 0f)
        {
            if (_layer == null || string.IsNullOrEmpty(id)) return;
            var c = Find(id);
            if (c == null)
            {
                c = new Callout { Id = id, Root = new VisualElement { pickingMode = PickingMode.Ignore } };
                c.Root.AddToClassList("ftue-callout");
                c.Text = new Label { pickingMode = PickingMode.Ignore };
                c.Text.AddToClassList("ftue-callout__text");
                c.Arrow = new VisualElement { pickingMode = PickingMode.Ignore };
                c.Arrow.AddToClassList("ftue-callout__arrow");
                c.Root.Add(c.Arrow);
                c.Root.Add(c.Text);
                c.Root.style.display = DisplayStyle.None;
                _layer.Add(c.Root);
                _callouts.Add(c);
                if (seconds > 0f) c.Left = seconds;
                Sfx.Emit(SfxId.Callout);   // 31: yeni ipucu
            }
            else if (seconds > 0f && c.Left < 0f) c.Left = seconds;
            c.Text.text = text;
            c.Anchor = anchor;
            c.World = world;
            c.Below = below;
            c.Root.EnableInClassList("ftue-callout--below", below);
            if (maxWidth > 0f) c.Root.style.maxWidth = maxWidth;
            else c.Root.style.maxWidth = StyleKeyword.Null;
        }

        public void HideCallout(string id)
        {
            var c = Find(id);
            if (c == null) return;
            c.Root.RemoveFromHierarchy();
            _callouts.Remove(c);
        }

        /// <summary>Dünyaya bağlı bütün işaretleri kaldırır (koşu bitti).</summary>
        public void ClearWorld()
        {
            for (int i = _callouts.Count - 1; i >= 0; i--)
                if (_callouts[i].World)
                {
                    _callouts[i].Root.RemoveFromHierarchy();
                    _callouts.RemoveAt(i);
                }
        }

        private Callout Find(string id)
        {
            foreach (var c in _callouts) if (c.Id == id) return c;
            return null;
        }

        // ------------------------------------------------------------------ 50: Komuta paneli

        /// <summary>Görev satırı (başlık "GÖREV 2/5", yazı). text null: görev yok.</summary>
        public void SetMission(string head, string text)
        {
            _missionHead = head;
            _missionText = text;
        }

        /// <summary>Görev tamamlandı: panel bir süre "TAMAM!" ve görevin yazısını gösterir (ses), sonra sıradaki görev.</summary>
        public void CompleteMission(string text, float seconds = 1.6f)
        {
            _doneText = text;
            _doneLeft = seconds;
            Sfx.Emit(SfxId.Star, 1.26f);
        }

        /// <summary>Komuta'nın tek satırı: süre boyunca görev satırının yerini alır (yalnız panel görünürken işler).</summary>
        public void Say(string text, float seconds)
        {
            _sayText = text;
            _sayLeft = seconds;
            Sfx.Emit(SfxId.Callout);
        }

        /// <summary>Komuta'nın satırı ve "TAMAM!" kalkar (koşu bitti).</summary>
        public void ClearCommand()
        {
            _sayLeft = 0f;
            _doneLeft = 0f;
            _missionText = null;
        }

        /// <summary>Panel bu karede gösterilebilir mi (FtueSystem her kare yazar).</summary>
        public void SetCommandVisible(bool on) => _cmdWanted = on;

        /// <summary>Test: panel görünür mü, başlığı ve yazısı.</summary>
        public bool CommandShown => _cmd != null && _cmd.style.display == DisplayStyle.Flex;
        public string CommandHead => _cmdHead != null ? _cmdHead.text : null;
        public string CommandText => _cmdText != null ? _cmdText.text : null;
        public VisualElement CommandPanel => _cmd;
        /// <summary>Komuta'nın satırı sürüyor mu.</summary>
        public bool Saying => _sayLeft > 0f;

        private void DrawCommand()
        {
            if (_cmd == null) return;
            bool say = _sayLeft > 0f && !string.IsNullOrEmpty(_sayText);
            bool done = _doneLeft > 0f && !string.IsNullOrEmpty(_doneText);
            bool mission = !string.IsNullOrEmpty(_missionText);
            if (!_cmdWanted || !(say || done || mission))
            {
                _cmd.style.display = DisplayStyle.None;
                return;
            }
            string head, text;
            if (done)   // önce biten görev, sonra Komuta'nın satırı
            {
                head = Loc.T("DONE!");
                text = _doneText;
                _doneLeft -= Time.unscaledDeltaTime;
            }
            else if (say)
            {
                head = Loc.T("COMMAND");
                text = _sayText;
                _sayLeft -= Time.unscaledDeltaTime;
            }
            else
            {
                head = _missionHead;
                text = _missionText;
            }
            _cmd.EnableInClassList("ftue-cmd--say", say && !done);
            _cmd.EnableInClassList("ftue-cmd--done", done);
            if (_cmdHead.text != head) _cmdHead.text = head;
            if (_cmdText.text != text) _cmdText.text = text;
            _cmd.style.display = DisplayStyle.Flex;
            _cmd.style.top = HudScreen.StripBottom > 1f ? HudScreen.StripBottom + 14f : 150f;
        }

        // ------------------------------------------------------------------ rozet

        /// <summary>Öğenin köşesinde NEW rozeti (açık / kapalı).</summary>
        public void SetBadge(VisualElement target, bool on, string text = null)
        {
            if (target == null) return;
            if (text == null) text = Loc.T("NEW");   // 33
            if (_badges.TryGetValue(target, out var b))
            {
                if (on) { b.text = text; return; }
                b.RemoveFromHierarchy();
                _badges.Remove(target);
                return;
            }
            if (!on) return;
            b = new Label(text) { pickingMode = PickingMode.Ignore };
            b.AddToClassList("ftue-new");
            // 32: öğenin kendi sayaç rozeti varsa (DAILY'nin kırmızı sayısı sağ üstte) NEW alt köşeye: üst üste biniyordu
            b.EnableInClassList("ftue-new--low", target.Q(className: "home__badge") != null);
            target.Add(b);
            _badges[target] = b;
        }

        public bool HasBadge(VisualElement target) => target != null && _badges.ContainsKey(target);

        // ------------------------------------------------------------------ çizim

        private void LateUpdate()
        {
            if (_layer == null) return;
            DrawSpot();   // 50 (15.10)
            DrawHand();
            DrawCallouts();
            DrawCommand();   // 50
            bool any = _mode != HandMode.None || _callouts.Count > 0 || (_cmd != null && _cmd.style.display == DisplayStyle.Flex) || SpotShown;
            var parent = _layer.parent;
            if (any && parent != null && parent.IndexOf(_layer) != parent.childCount - 1) _layer.BringToFront();
        }

        private void DrawHand()
        {
            if (_hand == null) return;
            Vector2? a = _mode != HandMode.None ? _from?.Invoke() : null;
            Vector2? b = _mode == HandMode.Drag ? _to?.Invoke() : null;
            if (a == null || (_mode == HandMode.Drag && b == null))
            {
                _hand.style.display = DisplayStyle.None;
                return;
            }
            float t = Time.unscaledTime - _since;
            Vector2 pos;
            float alpha = 1f, scale = 1f;
            if (_mode == HandMode.Drag)
            {
                float c = (t % dragCycle) / dragCycle;
                if (c < 0.14f)
                {
                    float k = c / 0.14f;
                    pos = a.Value;
                    alpha = k;
                    scale = Mathf.Lerp(1.1f, 0.92f, k);   // basar
                }
                else if (c < 0.7f)
                {
                    float k = (c - 0.14f) / 0.56f;
                    k = k * k * (3f - 2f * k);
                    pos = Vector2.Lerp(a.Value, b.Value, k);
                    scale = 0.92f;
                }
                else if (c < 0.86f)
                {
                    float k = (c - 0.7f) / 0.16f;
                    pos = b.Value;
                    scale = Mathf.Lerp(0.92f, 1.08f, k);   // bırakır
                    alpha = 1f - k;
                }
                else
                {
                    pos = b.Value;
                    alpha = 0f;
                }
            }
            else
            {
                float c = (t % tapCycle) / tapCycle;
                pos = a.Value;
                scale = c < 0.25f ? Mathf.Lerp(1.1f, 0.86f, c / 0.25f) : Mathf.Lerp(0.86f, 1.1f, (c - 0.25f) / 0.75f);
            }
            HandTip = pos;
            _hand.style.display = DisplayStyle.Flex;
            _hand.style.left = pos.x - handSize * fingerTip.x;
            _hand.style.top = pos.y - handSize * fingerTip.y;
            _hand.style.opacity = alpha;
            _hand.style.scale = new Scale(new Vector3(scale, scale, 1f));
            _hand.BringToFront();
        }

        /// <summary>71 (geliştirici: tutorial yazıları "aşırı kalabalık"): sırada bekleyen süreli işaret bu kadar beklerse düşer (bayat).</summary>
        private const float MaxQueueWait = 8f;

        /// <summary>
        /// 71: ekranda aynı anda tek işaret. Öncelik: nişan etiketi ("aim", nişan alırken), sonra ilk eklenen gösterilebilir işaret
        /// (FIFO). Diğerleri gizli bekler; süreleri işlemez, <see cref="MaxQueueWait"/> sn'den çok bekleyen süreli işaret düşer.
        /// </summary>
        private void DrawCallouts()
        {
            bool stopped = Time.timeScale <= 0f;
            float w = _layer.resolvedStyle.width;
            Callout active = null;
            foreach (var c in _callouts) if (c.Id == "aim" && Eligible(c, stopped)) { active = c; break; }
            if (active == null) foreach (var c in _callouts) if (Eligible(c, stopped)) { active = c; break; }
            for (int i = _callouts.Count - 1; i >= 0; i--)
            {
                var c = _callouts[i];
                if (c != active)
                {
                    c.Root.style.display = DisplayStyle.None;
                    if (c.Left > 0f && Eligible(c, stopped))
                    {
                        c.Waited += Time.unscaledDeltaTime;
                        if (c.Waited > MaxQueueWait)
                        {
                            c.Root.RemoveFromHierarchy();
                            _callouts.RemoveAt(i);
                        }
                    }
                    continue;
                }
                if (c.Left > 0f)
                {
                    c.Left -= c.World ? Time.deltaTime : Time.unscaledDeltaTime;
                    if (c.Left <= 0f)
                    {
                        c.Root.RemoveFromHierarchy();
                        _callouts.RemoveAt(i);
                        continue;
                    }
                }
                var p = c.Anchor?.Invoke();
                if (p == null)
                {
                    c.Root.style.display = DisplayStyle.None;
                    continue;
                }
                c.Root.style.display = DisplayStyle.Flex;
                float bw = c.Root.resolvedStyle.width, bh = c.Root.resolvedStyle.height;
                if (float.IsNaN(bw) || bw <= 0f) { bw = 300f; bh = 80f; }   // ilk kare: boy henüz yok
                float left = Mathf.Clamp(p.Value.x - bw * 0.5f, edgeMargin, Mathf.Max(edgeMargin, w - edgeMargin - bw));
                // 32: dünyaya bağlı işaret HUD şeridine (seviye satırı, boss çubuğu) binmesin: üstte yer yoksa hedefin altına
                bool below = c.Below;
                float top = below ? p.Value.y + calloutGap : p.Value.y - calloutGap - bh;
                if (!below && c.World && top < HudScreen.StripBottom + 8f)
                {
                    below = true;
                    top = p.Value.y + calloutGap;
                }
                c.Root.EnableInClassList("ftue-callout--below", below);
                c.Root.style.left = left;
                c.Root.style.top = top;
                c.Arrow.style.left = Mathf.Clamp(p.Value.x - left - 15f, 16f, Mathf.Max(16f, bw - 46f));
            }
        }

        /// <summary>71: işaret şu an gösterilebilir mi (süre dururken dünyaya bağlı olanlar ve hedefi görünmeyenler hayır).</summary>
        private static bool Eligible(Callout c, bool stopped)
        {
            if (c.World && stopped) return false;
            return c.Anchor != null && c.Anchor.Invoke().HasValue;
        }
    }
}
