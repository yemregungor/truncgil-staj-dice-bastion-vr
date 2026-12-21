using System.Collections.Generic;
using DiceSiege.Dice;
using DiceSiege.Fx;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>
    /// El yuvaları: her eldeki zarın altında yuva, yanında harf (A, B…) ve zarın eşyaları.
    /// 22 (Design Session #22, K1 "A · Engine projeksiyonu"; eski adı DebugHandSlots: çizgi halka + Arial harf + eşya
    /// kısaltmaları): zeminde kesik köşeli pad (kehribar çizgi, arayüzdeki köşe dili), zar dışarıdayken soluk; sonuç
    /// açıklanınca ele dönüş süresi boyunca pad'in alt kenarı boyunca soldan sağa dolan kalın açık kehribar çizgi (pad'in üst
    /// yarısı korkuluğun ve zarın altında kalıyor, çevresi boyunca dolan çizgi görünmüyordu).
    /// Harf ve eşya ikonları (K3, camgöbeği karolar) arayüzün dünya katmanında (<see cref="WorldLayer"/>, Chakra Petch).
    /// 2 zarda harf pad'in dış yanında, 3–4 zarda önünde (yuvalar yakın). Eldeki zar sayısı değişince (meta) yeniden kurulur.
    /// 48: 3–4 zarda eşya ikonları harfin altında zarın üstüne biniyordu (testçi: "zarın üstünde yüz gibi duruyor") → ayrı
    /// etikette, pad'in arkasında (ekranda zarın altında).
    /// Stiller: Hud.uss (.hand-tag).
    /// </summary>
    public class HandSlots : MonoBehaviour
    {
        private static readonly Color Amber = new Color32(240, 162, 28, 255);
        private static readonly Color AmberHi = new Color32(255, 186, 60, 255);

        [SerializeField] private DieThrower thrower;
        [Tooltip("22: M_FxLine (köşe renkli, T_Fx_Line dokulu).")]
        [SerializeField] private Material lineMaterial;
        [SerializeField] private Transform parent;
        [Tooltip("22: pad'in kenarı (m).")]
        [SerializeField] private float padSize = 1.3f;
        [Tooltip("22: köşe kesiği (m).")]
        [SerializeField] private float cut = 0.24f;
        [SerializeField] private float lineWidth = 0.07f;
        [Tooltip("Harfin slot merkezinden dışa doğru (kenara) uzaklığı (x), 2 zarda.")]
        [SerializeField] private float labelOffsetX = 1.05f;
        [Tooltip("14: 3–4 zarda harf yuvanın önünde (+z) bu uzaklıkta.")]
        [SerializeField] private float frontOffsetZ = 1.4f;
        // 48: 3–4 zarda eşya ikonlarının yeri: yuvanın arkasında (−z) bu uzaklıkta (pad'in yarısı 0.65 + ikonun yarısı)
        private const float ItemsBackOffsetZ = 1.2f;
        // 48: eşyalar etiketten çıkınca harf ikonların yarısı kadar aşağı iniyor ve zarın üst kenarına biniyordu → eski yerine
        private const float LetterLiftZ = 0.45f;

        private class Slot
        {
            public Vector3[] Shape;
            public Mesh Base, Progress;
            public MeshRenderer BaseR, ProgressR;
            public int FillStart, FillCount, LineStart, LineCount;
            public float LastP = -2f;
            public float FlashUntil = -1f;   // 75 (1.9): zar ele gelince yuva kısa parlar
            public VisualElement Tag;
            public Label Letter;
            public VisualElement Items;
            public VisualElement ItemsTag;   // 48: 3–4 zarda eşyaların ayrı etiketi (2 zarda null, eşyalar Tag'in içinde)
            public DieItems Src;
        }

        private readonly List<Slot> _slots = new List<Slot>(4);
        private readonly List<GameObject> _made = new List<GameObject>(8);
        private readonly FxMesh _fx = new FxMesh();
        private readonly List<Vector3> _partial = new List<Vector3>(16);
        private Camera _cam;
        private bool _hidden;

        /// <summary>Test: kurulu yuva sayısı.</summary>
        public int SlotCount => _slots.Count;

        private void Start()
        {
            if (thrower == null) return;
            thrower.CountChanged += OnCountChanged;
            Build();
        }

        private void OnCountChanged(DieThrower t) => Build();

        private void Build()
        {
            Clear();
            int n = thrower.Count;
            for (int i = 0; i < n; i++)
            {
                var s = new Slot();
                Vector3 c = thrower.SlotPosition(i);
                s.Shape = FxMesh.Chamfer(new Vector3(c.x, 0.03f, c.z), padSize, cut, 0.03f);
                s.Base = MakeMesh("HandSlot_" + DieThrower.Label(i), out s.BaseR);
                s.Progress = MakeMesh("HandSlotReturn_" + DieThrower.Label(i), out s.ProgressR);
                _fx.Clear();
                s.FillStart = _fx.Count;
                _fx.Fill(s.Shape, FxMesh.Lin(Amber, 0.07f));
                s.FillCount = _fx.Count - s.FillStart;
                s.LineStart = _fx.Strip(s.Shape, lineWidth, FxMesh.Lin(Amber, 0.75f), true);
                s.LineCount = _fx.Count - s.LineStart;
                _fx.Apply(s.Base, new Bounds(c, new Vector3(padSize * 1.5f, 0.5f, padSize * 1.5f)));
                s.Src = thrower.ItemsAt(i);
                if (s.Src != null) s.Src.Changed += OnItemsChanged;
                _slots.Add(s);
            }
            BuildTags();
        }

        private Mesh MakeMesh(string name, out MeshRenderer r)
        {
            var go = new GameObject(name);
            _made.Add(go);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var m = new Mesh { name = name };
            m.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = lineMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return m;
        }

        private void BuildTags()
        {
            var layer = WorldLayer.Get();
            if (layer == null) return;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                s.Tag = new VisualElement { pickingMode = PickingMode.Ignore };
                s.Tag.AddToClassList("hand-tag");
                s.Letter = new Label(DieThrower.Label(i)) { pickingMode = PickingMode.Ignore };
                s.Letter.AddToClassList("hand-tag__letter");
                s.Items = new VisualElement { pickingMode = PickingMode.Ignore };
                s.Items.AddToClassList("hand-tag__items");
                s.Tag.Add(s.Letter);
                if (thrower.Count > 2)
                {
                    // 48: önde harfin altında zarın üstüne biniyordu → pad'in arkasında ayrı etiket
                    s.ItemsTag = new VisualElement { pickingMode = PickingMode.Ignore };
                    s.ItemsTag.AddToClassList("hand-tag");
                    s.ItemsTag.Add(s.Items);
                    layer.Add(s.ItemsTag);
                }
                else
                {
                    s.ItemsTag = null;
                    s.Tag.Add(s.Items);
                }
                layer.Add(s.Tag);
                RefreshItems(s);
            }
        }

        private void OnItemsChanged(DieItems items)
        {
            foreach (var s in _slots) if (s.Src == items) RefreshItems(s);
        }

        // zarın eşyaları: camgöbeği ikon karoları (K3); ikonsuz eşya: kısa ad
        private void RefreshItems(Slot s)
        {
            if (s.Items == null) return;
            s.Items.Clear();
            for (int k = 0; s.Src != null && k < DieItems.SlotCount; k++)
            {
                var it = s.Src.Slot(k);
                if (it == null) continue;
                var chip = new VisualElement { pickingMode = PickingMode.Ignore };
                chip.AddToClassList("hand-tag__item");
                if (it.icon != null) chip.style.backgroundImage = new StyleBackground(it.icon);
                else chip.Add(new Label(DiceSiege.Core.Loc.T(string.IsNullOrEmpty(it.shortLabel) ? it.displayName : it.shortLabel)) { pickingMode = PickingMode.Ignore });   // 48 (15)
                s.Items.Add(chip);
            }
            s.Items.style.display = s.Items.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Harfin yeri: 2 zarda pad'in dış yanında; 3–4 zarda (yuvalar yakın) önünde (14).</summary>
        private Vector3 LabelPosition(int i)
        {
            Vector3 slot = thrower.SlotPosition(i);
            if (thrower.Count > 2) return new Vector3(slot.x, 0.04f, slot.z + frontOffsetZ + LetterLiftZ);   // 48: + LetterLiftZ
            float side = slot.x < 0f ? -1f : 1f;
            return new Vector3(slot.x + side * labelOffsetX, 0.04f, slot.z);
        }

        /// <summary>48: 3–4 zarda eşya ikonlarının yeri (pad'in arkasında, ekranda zarın altında).</summary>
        private Vector3 ItemsPosition(int i)
        {
            Vector3 slot = thrower.SlotPosition(i);
            return new Vector3(slot.x, 0.04f, slot.z - ItemsBackOffsetZ);
        }

        private void LateUpdate()
        {
            if (thrower == null || _slots.Count == 0) return;
            if (_slots[0].Tag == null || _slots[0].Tag.panel == null)
            {
                foreach (var s in _slots)
                {
                    s.Tag = null;
                    if (s.ItemsTag != null) s.ItemsTag.RemoveFromHierarchy();   // 48
                    s.ItemsTag = null;
                }
                BuildTags();
            }
            if (_cam == null) _cam = Camera.main;
            bool hide = UiCover.Covered;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                float p = thrower.ReturnProgress(i);   // < 0: elde; 0: dışarıda, sonuç bekleniyor; 0..1: dönüyor
                if (p < 0f && s.LastP >= 0f) s.FlashUntil = Time.time + FlashSeconds;   // 75 (1.9): ele geldi
                if (!Mathf.Approximately(p, s.LastP) || s.FlashUntil >= 0f) Recolor(s, p);
                if (s.Tag == null) continue;
                if (hide != _hidden || hide)
                {
                    s.Tag.style.visibility = hide ? Visibility.Hidden : Visibility.Visible;
                    if (s.ItemsTag != null) s.ItemsTag.style.visibility = hide ? Visibility.Hidden : Visibility.Visible;   // 48
                }
                if (hide) continue;
                if (WorldLayer.ToPanel(LabelPosition(i), _cam, out var pos))
                {
                    s.Tag.style.left = pos.x;
                    s.Tag.style.top = pos.y;
                    s.Tag.style.visibility = Visibility.Visible;
                }
                if (s.ItemsTag != null && WorldLayer.ToPanel(ItemsPosition(i), _cam, out var ip))   // 48
                {
                    s.ItemsTag.style.left = ip.x;
                    s.ItemsTag.style.top = ip.y;
                    s.ItemsTag.style.visibility = Visibility.Visible;
                }
                s.Tag.EnableInClassList("hand-tag--away", p >= 0f);
            }
            _hidden = hide;
        }

        private const float FlashSeconds = 0.22f;

        // elde: kehribar; dışarıda: soluk; dönüşte çevrede dolan açık kehribar çizgi; 75 (1.9): ele gelişte kısa parlama
        private void Recolor(Slot s, float p)
        {
            s.LastP = p;
            bool home = p < 0f;
            float fl = 0f;
            if (s.FlashUntil >= 0f)
            {
                fl = Mathf.Clamp01((s.FlashUntil - Time.time) / FlashSeconds);
                if (fl <= 0f || !home) s.FlashUntil = -1f;
            }
            var cols = new List<Color>(s.Base.vertexCount);
            s.Base.GetColors(cols);
            var fill = FxMesh.Lin(fl > 0f ? Color.Lerp(Amber, AmberHi, fl) : Amber, (home ? 0.07f : 0.03f) + 0.18f * fl);
            var line = FxMesh.Lin(fl > 0f ? Color.Lerp(Amber, AmberHi, fl) : Amber, Mathf.Min(1f, (home ? 0.75f : 0.25f) + 0.25f * fl));
            for (int k = 0; k < s.FillCount; k++) cols[s.FillStart + k] = fill;
            for (int k = 0; k < s.LineCount; k++) cols[s.LineStart + k] = line;
            s.Base.SetColors(cols);

            bool show = p > 0f;
            s.ProgressR.enabled = show;
            if (!show) return;
            _fx.Clear();
            Vector3 c = s.Base.bounds.center;
            float h = padSize * 0.5f, z = c.z - h;   // alt kenarın üstünde (önündeki reaktör kenarın altını örtüyor)
            _partial.Clear();
            _partial.Add(new Vector3(c.x - h, 0.03f, z));
            _partial.Add(new Vector3(c.x - h + padSize * Mathf.Clamp01(p), 0.03f, z));
            _fx.Strip(_partial, lineWidth * 1.8f, FxMesh.Lin(AmberHi, 1f), false);
            _fx.Apply(s.Progress, s.Base.bounds);
        }

        private void Clear()
        {
            foreach (var s in _slots)
            {
                if (s.Src != null) s.Src.Changed -= OnItemsChanged;
                if (s.Tag != null) s.Tag.RemoveFromHierarchy();
                if (s.ItemsTag != null) s.ItemsTag.RemoveFromHierarchy();   // 48
            }
            _slots.Clear();
            foreach (var go in _made) if (go != null) Destroy(go);
            _made.Clear();
        }

        private void OnDestroy()
        {
            if (thrower != null) thrower.CountChanged -= OnCountChanged;
            Clear();
        }
    }
}
