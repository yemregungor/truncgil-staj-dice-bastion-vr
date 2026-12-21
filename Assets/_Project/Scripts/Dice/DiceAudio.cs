using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data.Faces;
using UnityEngine;

namespace DiceSiege.Dice
{
    /// <summary>
    /// Zarın sesleri (31, K5): fırlatma "vınn"ı (güçle perde / düzey), her çarpma hızına göre sert / orta / hafif zar tıkırtısı
    /// (Wild'da yerde takla atarken her yeni üst yüz bir tık), duvara / engele çarpma, zar ↔ zar, Steady'de kayma döngüsü
    /// (düzeyi yatay hızla), sonucun kilitlenmesi (Blank boğuk, Sv2 / Sv3 daha parlak) ve ele dönüş. Fırlatmada hafif titreşim.
    /// Sesler dünyadaki konuma göre hafif sağ / sol (Sfx.EmitAt).
    /// </summary>
    public class DiceAudio : MonoBehaviour
    {
        [SerializeField] private DieThrower thrower;
        [Tooltip("Bu hız değişiminden (m/sn) büyükse sert vuruş.")]
        [SerializeField] private float hardImpact = 6f;
        [Tooltip("Bundan büyükse orta vuruş; altı hafif.")]
        [SerializeField] private float mediumImpact = 2.8f;
        [Tooltip("Taklada (yerde dönerken yüz değişimi) bu güçten büyükse orta tık, altı hafif.")]
        [SerializeField] private float rollMedium = 4.5f;
        [Tooltip("Zar ↔ zar sesi için en az göreli hız (m/sn).")]
        [SerializeField] private float minContact = 1.5f;
        [Tooltip("Steady kaymasının tam düzeyde olduğu yatay hız (m/sn).")]
        [SerializeField] private float slideFullSpeed = 6f;

        private readonly List<DieBody> _hooked = new List<DieBody>(4);
        private readonly Dictionary<DieBody, int> _slide = new Dictionary<DieBody, int>(4);
        private readonly HashSet<DieBody> _thrown = new HashSet<DieBody>();

        /// <summary>Test: tür başına çarpma sesi isteği.</summary>
        public int Ground, Side, Roll, Contacts;

        private void OnDisable()
        {
            foreach (var d in _hooked) Unhook(d);
            _hooked.Clear();
            StopSlides();
        }

        private void Hook()
        {
            if (thrower == null || thrower.Dice.Count == _hooked.Count) return;
            foreach (var d in thrower.Dice)
            {
                if (d == null || _hooked.Contains(d)) continue;
                d.Launched += OnLaunched;
                d.Impacted += OnImpacted;
                d.DieContact += OnContact;
                d.Locked += OnLocked;
                d.Held += OnHeld;
                _hooked.Add(d);
            }
        }

        private void Unhook(DieBody d)
        {
            if (d == null) return;
            d.Launched -= OnLaunched;
            d.Impacted -= OnImpacted;
            d.DieContact -= OnContact;
            d.Locked -= OnLocked;
            d.Held -= OnHeld;
        }

        private void Update()
        {
            Hook();
            var sfx = Sfx.Main;
            if (sfx == null) return;
            foreach (var d in _hooked)
            {
                if (d == null) continue;
                float level = 0f;
                if (d.Grounded && d.IsSteady)
                {
                    var v = d.Body.linearVelocity;
                    level = Mathf.Clamp01(new Vector2(v.x, v.z).magnitude / Mathf.Max(0.1f, slideFullSpeed));
                }
                _slide.TryGetValue(d, out int h);
                if (level > 0.04f)
                {
                    if (h == 0)
                    {
                        h = sfx.StartLoop(SfxId.DieSlide);
                        _slide[d] = h;
                    }
                    sfx.SetLoop(h, level, 0.85f + 0.3f * level);
                }
                else if (h != 0)
                {
                    sfx.StopLoop(h);
                    _slide[d] = 0;
                }
            }
        }

        private void StopSlides()
        {
            var sfx = Sfx.Main;
            foreach (var kv in _slide) if (kv.Value != 0 && sfx != null) sfx.StopLoop(kv.Value);
            _slide.Clear();
        }

        private void OnLaunched(DieBody d)
        {
            _thrown.Add(d);
            Sfx.EmitAt(SfxId.DieThrow, d.Body.position, 0.9f + 0.3f * d.Power, 0.6f + 0.4f * d.Power);
            Haptics.Play(HapticKind.Light);
        }

        private void OnImpacted(DieBody d, float strength, DieImpact kind)
        {
            SfxId id;
            float gain;
            if (kind == DieImpact.Roll)
            {
                // takla: her yeni üst yüz bir kenar tıkı; iniş vuruşundan hafif (en çok orta)
                id = strength >= rollMedium ? SfxId.DieHitMedium : SfxId.DieHitLight;
                gain = Mathf.Clamp(0.5f + 0.05f * strength, 0.5f, 0.8f);
            }
            else
            {
                if (kind == DieImpact.Side && strength >= mediumImpact) id = SfxId.DieWall;
                else id = strength >= hardImpact ? SfxId.DieHitHard : strength >= mediumImpact ? SfxId.DieHitMedium : SfxId.DieHitLight;
                gain = Mathf.Clamp01(0.45f + strength / (hardImpact * 1.6f));
            }
            Sfx.EmitAt(id, d.Body.position, 1f, gain);
            if (kind == DieImpact.Ground) Ground++;
            else if (kind == DieImpact.Side) Side++;
            else Roll++;
        }

        private void OnContact(DieBody a, DieBody b, float rel)
        {
            if (rel < minContact) return;
            Contacts++;
            Sfx.EmitAt(SfxId.DieDie, (a.Body.position + b.Body.position) * 0.5f, 1f, Mathf.Clamp01(0.4f + rel / 10f));
        }

        private void OnLocked(DieBody d, int slot)
        {
            float pitch = 1f;
            int i = thrower != null ? IndexOf(d) : -1;
            var faces = i >= 0 ? thrower.FacesAt(i) : null;
            if (faces != null && slot >= 0 && slot < DieFaces.SlotCount)
            {
                var s = faces.Slot(slot);
                if (s.face == null || s.face is BlankFace) pitch = 0.84f;
                else if (s.level >= 3) pitch = 1.12f;
                else if (s.level == 2) pitch = 1.06f;
            }
            Sfx.EmitAt(SfxId.DieResult, d.Body.position, pitch, d.IsSteady ? 1f : 0.85f);
        }

        private void OnHeld(DieBody d)
        {
            if (_slide.TryGetValue(d, out int h) && h != 0 && Sfx.Main != null)
            {
                Sfx.Main.StopLoop(h);
                _slide[d] = 0;
            }
            if (_thrown.Remove(d)) Sfx.EmitAt(SfxId.DieReturn, d.Body.position);
        }

        private int IndexOf(DieBody d)
        {
            var list = thrower.Dice;
            for (int i = 0; i < list.Count; i++) if (list[i] == d) return i;
            return -1;
        }
    }
}
