using DiceSiege.Data;
using DiceSiege.Data.Faces;
using UnityEngine;

namespace DiceSiege.Dice
{
    /// <summary>
    /// Zarın 6 yüz slotu (çalışma anı kopyası) ve yüz materyalleri.
    /// Slot sırası DieBody.FaceDirs ve mesh'in alt-mesh sırasıyla aynı.
    /// Draft SetSlot ile değiştirir; başlangıç asset'i değişmez.
    /// Seviye görseli (07; 20'de çerçeveye taşındı, aşağıda): yüz, seviyesine göre kendi renginde parlar; en yüksek seviyede parlama
    /// nabız gibi atar. Alt-mesh başına MaterialPropertyBlock ile _EmissionColor verilir (emission haritası = ikon);
    /// malzeme paylaşımlı kalır. Buff'lı zar (09): tüm yüzler buff rengiyle hızlı nabız gibi parlar (seviye parlamasına eklenir).
    /// Vurgu (15, Steady atış): tek bir yüz kendi renginde nabız gibi parlar (nişan alınırken Steady'de üstteki yüz; ThrowGuide).
    /// 16 (görsel yön B+D): tüm yüzler sabit baseGlow ile ışır (zar sahnedeki tek parlayan nesne).
    /// 20 (kehribar çekirdek zar, DieFace shader): palet v1 renkleri doygun, yüzün kendi rengini eklemek paneli parlatamıyor;
    /// seviye + vurgu ayrı bir özellikle (_GlowColor) panelin çerçevesini ve kenar duvarlarını yüz renginde yakar
    /// (Sv1 koyu çerçeve, Sv2 yanık, Sv3 yanık + nabız). _EmissionColor = taban ışıması + buff + vurgunun beyazı (bütün yüz).
    /// </summary>
    public class DieFaces : MonoBehaviour
    {
        public const int SlotCount = 6;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

        [SerializeField] private DieLoadoutConfig startingLoadout;
        [SerializeField] private MeshRenderer faceRenderer;
        [Header("Seviye görseli (07, 20)")]
        [Tooltip("Yüz parlaması, yüz renginin katı (emission): Sv1, Sv2, Sv3. Beyaz parlama rengi bozar (Sv3 Fireball sarıya döner).")]
        [SerializeField] private float[] levelGlow = { 0f, 0.6f, 1.1f };
        [Tooltip("En yüksek seviyede parlamanın nabız genliği (oran; 0: sabit).")]
        [SerializeField] private float maxLevelPulse = 0.35f;
        [Tooltip("Nabız hızı (Hz).")]
        [SerializeField] private float pulseHz = 0.8f;
        [Tooltip("Buff parlamasının nabız hızı (Hz, 09).")]
        [SerializeField] private float boostPulseHz = 2.5f;
        [Tooltip("Vurgu parlamasının nabız hızı (Hz, 15: Steady atışta üstteki yüz).")]
        [SerializeField] private float highlightPulseHz = 3f;
        [Header("Görsel yön (16, B+D)")]
        [Tooltip("Her yüzün sabit ışıması (emission haritası = yüz dokusu, beyaz × bu değer). Zar sahnedeki tek parlayan nesne; seviye / buff / vurgu parlaması bunun üstüne eklenir.")]
        [SerializeField] private float baseGlow = 0.35f;
        [Tooltip("20: vurgulanan yüze (Steady) eklenen beyaz ışıma (vurgu gücü x bu). Doygun yüz renkleri kendi renkleriyle parlayamadığı için vurgu bütün paneli beyaza doğru nabız gibi açar; çerçeve de yüz renginde yanar.")]
        [SerializeField] private float highlightWhite = 0.5f;

        private readonly FaceSlot[] _slots = new FaceSlot[SlotCount];
        private MaterialPropertyBlock _block;
        private bool _pulsing;
        private Color _boostColor;
        private float _boost;   // 0: buff yok
        private int _glowCount;   // yüz alt-mesh sayısı (her karede sharedMaterials dizisi üretmemek için)
        private int _highlightSlot = -1;   // 15: vurgulanan yüz (-1: yok)
        private float _highlight;

        /// <summary>64 (Design Session #64, K1, K3): yüzün seviyesi Market'ten gelir (koşu içinde değişmez); Blank Sv1.</summary>
        public FaceSlot Slot(int i)
        {
            var s = _slots[i];
            s.level = LevelOf(s, i);
            return s;
        }

        private int LevelOf(FaceSlot s, int i) =>
            s.face == null || s.face is BlankFace ? Mathf.Max(1, s.level)
                : Mathf.Min(s.face.MaxLevel, s.face.MarketLevel + (i >= 0 && i < SlotCount ? _bonus[i] : 0));

        // 75 (4.4, Design Session: Hangar yuva seviyesi): kalıcı yüzün yuvadan gelen ek seviyesi (Market seviyesinin üstüne, en çok
        // yüzün tavanı). Yalnız DieThrower.ResetLoadouts yazar; slot değişince (draft, Load) sıfırlanır.
        private readonly int[] _bonus = new int[SlotCount];

        /// <summary>75 (4.4): slotun Hangar yuvasından gelen ek seviyesi (0: yok).</summary>
        public void SetSlotBonus(int i, int bonus)
        {
            if (i < 0 || i >= SlotCount) return;
            _bonus[i] = Mathf.Max(0, bonus);
            ApplyVisuals();
        }

        public int BonusOf(int i) => i >= 0 && i < SlotCount ? _bonus[i] : 0;
        public FaceConfig Face(int i) => i >= 0 && i < SlotCount ? _slots[i].face : null;
        public string NameOf(int i) => Face(i) != null ? Face(i).displayName : "?";
        public Color ColorOf(int i) => Face(i) != null ? Face(i).color : Color.white;

        private void Awake()
        {
            if (faceRenderer == null) faceRenderer = GetComponent<MeshRenderer>();
            Load(startingLoadout);
        }

        public void Load(DieLoadoutConfig loadout)
        {
            if (loadout == null || loadout.slots == null) return;
            for (int i = 0; i < SlotCount; i++) _bonus[i] = 0;   // 75 (4.4)
            for (int i = 0; i < SlotCount && i < loadout.slots.Length; i++)
            {
                _slots[i] = loadout.slots[i];
                if (_slots[i].level < 1) _slots[i].level = 1;
            }
            ApplyVisuals();
        }

        public void SetSlot(int i, FaceConfig face, int level)
        {
            if (i < 0 || i >= SlotCount) return;
            _slots[i] = new FaceSlot { face = face, level = Mathf.Max(1, level) };
            _bonus[i] = 0;   // 75 (4.4): yeni yüz yuvanın ek seviyesini taşımaz
            ApplyVisuals();
        }

        private void ApplyVisuals()
        {
            if (faceRenderer == null) return;
            var mats = faceRenderer.sharedMaterials;
            for (int i = 0; i < SlotCount && i < mats.Length; i++)
                if (_slots[i].face != null && _slots[i].face.faceMaterial != null)
                    mats[i] = _slots[i].face.faceMaterial;
            faceRenderer.sharedMaterials = mats;
            _glowCount = Mathf.Min(SlotCount, mats.Length);

            _pulsing = false;
            for (int i = 0; i < SlotCount; i++)
                if (IsPulsing(i)) _pulsing = true;
            ApplyGlow(0f);
        }

        /// <summary>Buff parlaması (09): tüm yüzler bu renkle nabız gibi parlar.</summary>
        public void SetBoost(Color color, float strength)
        {
            _boostColor = color;
            _boost = Mathf.Max(0f, strength);
            ApplyGlow(0f);
        }

        public void ClearBoost()
        {
            if (_boost <= 0f) return;
            _boost = 0f;
            ApplyGlow(0f);
        }

        /// <summary>15: tek bir yüzü kendi renginde nabız gibi parlatır (Steady atışta üstteki yüz). strength 0 ya da slot -1: kapalı.</summary>
        public void SetHighlight(int slot, float strength)
        {
            if (slot < 0 || slot >= SlotCount || strength <= 0f) { slot = -1; strength = 0f; }
            if (slot == _highlightSlot && Mathf.Approximately(strength, _highlight)) return;
            _highlightSlot = slot;
            _highlight = strength;
            ApplyGlow(0f);
        }

        public void ClearHighlight() => SetHighlight(-1, 0f);

        /// <summary>Vurgulanan yüz (-1: yok). Test için.</summary>
        public int HighlightSlot => _highlightSlot;

        private void Update()
        {
            // draft açıkken zaman durur; nabız yine de atsın
            if (_pulsing || _boost > 0f || _highlight > 0f) ApplyGlow(Mathf.Sin(Time.unscaledTime * pulseHz * 2f * Mathf.PI));
        }

        private void ApplyGlow(float wave)
        {
            if (faceRenderer == null) return;
            if (_block == null) _block = new MaterialPropertyBlock();
            Color boost = Color.black;
            if (_boost > 0f)
                boost = _boostColor * (_boost * (0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * boostPulseHz * 2f * Mathf.PI)));
            float hl = _highlight > 0f
                ? _highlight * (0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * highlightPulseHz * 2f * Mathf.PI))
                : 0f;
            for (int i = 0; i < _glowCount; i++)
            {
                float g = Glow(LevelOf(_slots[i], i));
                if (IsPulsing(i)) g *= 1f + maxLevelPulse * wave;
                float white = baseGlow;
                if (i == _highlightSlot) { g += hl; white += hl * highlightWhite; }
                _block.Clear();
                _block.SetColor(EmissionColorId, boost + Color.white * white);
                _block.SetColor(GlowColorId, ColorOf(i) * g);
                faceRenderer.SetPropertyBlock(_block, i);
            }
        }

        private bool IsPulsing(int i) =>
            maxLevelPulse > 0f && _slots[i].face != null && levelGlow != null && levelGlow.Length > 0
            && LevelOf(_slots[i], i) >= levelGlow.Length && Glow(LevelOf(_slots[i], i)) > 0f;

        private float Glow(int level)
        {
            if (levelGlow == null || levelGlow.Length == 0) return 0f;
            return levelGlow[Mathf.Clamp(level - 1, 0, levelGlow.Length - 1)];
        }
    }
}
