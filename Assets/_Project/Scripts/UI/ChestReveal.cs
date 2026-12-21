using System;
using System.Collections.Generic;
using DiceSiege.Core;
using DiceSiege.Data.Faces;
using UnityEngine;
using UnityEngine.UIElements;

namespace DiceSiege.UI
{
    /// <summary>75 (4.9): sandıktan çıkanlar (açılış ekranı yalnız gösterir; ödüller açmadan önce verilmiş ve kaydedilmiş olur).</summary>
    public class ChestLoot
    {
        public string Title;
        public int Crystals;
        public int Flux;
        /// <summary>Bedava yüz seviyesi (yıldız sandığı, ilk sandık); null: yok.</summary>
        public FaceConfig Face;
        public int FaceFrom, FaceTo;
        /// <summary>Günlük Sandık'ın tadım yüzü (bugünkü ilk koşuda zarda); null: yok.</summary>
        public FaceConfig Taster;
    }

    /// <summary>
    /// 75 (4.9, Design Session: sandıklar; geliştirici: "sandık açılma kısmı yapmak istiyorum şu anda sandık açınca dümdüz bir şeyler
    /// ekleniyor o his yok" · "Sandığı ve açılış animasyonunu falan da bu arada oyunun görsel pipelineına uygun yapmanı istiyorum
    /// çıkan ödüller de gösterilmeli"). Bütün sandıkların ortak açılış ekranı (yıldız, ilk, Günlük, haftalık).
    /// Akış (N3TWORK \"Choreographed Emotion\", Overwatch / Halo 5 geliştiricileri, Kotaku 2017): oyuncunun dokunuşuyla başlar →
    /// titreme + parıltı (~0,6 sn, yükselen tık, hafif titreşim) → patlama (kapak açılır, halka, ışık, güçlü titreşim) → ödüller
    /// sandıktan tek tek çıkar (kristal / Flux sayarak, yüz kartı döner \"SV 2 → 3\"; en değerli en sonda ve gürültülü) → TOPLA.
    /// ~2,5 sn; açılırken ekrana dokunmak sona atlar (art arda açılanlar uzun sürmesin). Görseller oyunun hattından: Blender ikmal kapsülü
    /// (Tools/ArtPipeline/ui_chest.py → UI/Sprites/T_UI_Chest_Closed / Half / Open.png; kapaklar titremenin sonunda aralanır), oyunun efekt dokuları (VFX/Textures: Burst, Ring, Soft);
    /// stiller Common.uss → .chest-reveal*. Zaman ölçeğinden bağımsız (unscaledTime): özet ekranında oyun duruyor olabilir.
    /// </summary>
    public static class ChestReveal
    {
        private const float ShakeTime = 0.6f, PopTime = 0.28f, FirstItem = 0.25f, ItemGap = 0.45f, BigItemGap = 0.6f, ItemFly = 0.32f;

        /// <summary>Açılış ekranı açık mı (test, FTUE).</summary>
        public static bool Busy => _active != null;
        /// <summary>Test: açık ekranın kökü ve TOPLA düğmesi.</summary>
        public static VisualElement Root => _active != null ? _active.Root : null;
        public static Button CollectButton => _active != null ? _active.Collect : null;
        /// <summary>Test: gösterilen ödül kartı sayısı.</summary>
        public static int ShownItems => _active != null ? _active.Shown : 0;

        private static Reveal _active;

        /// <summary>Açılış ekranını <paramref name="anchor"/>'ın panelinin üstünde açar. Bir tane açıkken yenisi açılmaz.</summary>
        public static bool Show(VisualElement anchor, ChestLoot loot, Action onClosed = null)
        {
            if (anchor == null || anchor.panel == null || loot == null || _active != null) return false;
            _active = new Reveal(anchor.panel.visualTree, loot, onClosed);
            return true;
        }

        /// <summary>Test: dokunuşu taklit eder (kapalıysa açar, açılıyorsa sona atlar, bittiyse toplar).</summary>
        public static void Tap() => _active?.OnTap();

        private class Item
        {
            public VisualElement Card;
            public Label Value;
            public int Amount;
            public bool Big;
            public float At;
            public bool Shown, Done;
        }

        private class Reveal
        {
            public readonly VisualElement Root;
            public readonly Button Collect;
            public int Shown;
            private readonly VisualElement _stage, _chest, _rays, _glow, _ring, _flash, _row;
            private readonly Label _title, _hint;
            private readonly List<Item> _items = new List<Item>(4);
            private readonly Action _onClosed;
            private IVisualElementScheduledItem _tick;
            private float _t0 = -1f, _end, _closeAt = -1f, _born;
            private int _ticks;
            private bool _opened, _finished, _closing, _half;

            public Reveal(VisualElement tree, ChestLoot loot, Action onClosed)
            {
                _onClosed = onClosed;
                _born = Time.unscaledTime;
                Root = new VisualElement { name = "chest-reveal", pickingMode = PickingMode.Position };
                Root.AddToClassList("chest-reveal");
                Root.RegisterCallback<PointerDownEvent>(e => { OnTap(); e.StopPropagation(); });

                _title = new Label(loot.Title ?? "") { pickingMode = PickingMode.Ignore };
                _title.AddToClassList("chest-reveal__title");
                Root.Add(_title);

                _stage = new VisualElement { pickingMode = PickingMode.Ignore };
                _stage.AddToClassList("chest-reveal__stage");
                _glow = Layer("chest-reveal__glow");
                _rays = Layer("chest-reveal__rays");
                _ring = Layer("chest-reveal__ring");
                _chest = Layer("chest-reveal__img");
                _stage.Add(_glow);
                _stage.Add(_rays);
                _stage.Add(_ring);
                _stage.Add(_chest);
                Root.Add(_stage);

                _row = new VisualElement { pickingMode = PickingMode.Ignore };
                _row.AddToClassList("chest-reveal__row");
                Root.Add(_row);

                _hint = new Label(Loc.T("TAP TO OPEN")) { pickingMode = PickingMode.Ignore };
                _hint.AddToClassList("chest-reveal__hint");
                Root.Add(_hint);

                Collect = new Button(Close) { name = "chest-reveal-collect", text = Loc.T("COLLECT") };
                Collect.AddToClassList("button");
                Collect.AddToClassList("button--primary");
                Collect.AddToClassList("chest-reveal__collect");
                Collect.AddToClassList(UiRoot.CustomSoundClass);
                Collect.style.display = DisplayStyle.None;
                Root.Add(Collect);

                _flash = Layer("chest-reveal__flash");
                _flash.style.opacity = 0f;
                Root.Add(_flash);

                // ödüller: sıradan → değerli (en değerli en sonda, Kotaku / N3TWORK)
                if (loot.Crystals > 0) AddCurrency("crystal", loot.Crystals);
                if (loot.Flux > 0) AddCurrency("flux", loot.Flux);
                if (loot.Taster != null) AddFace(loot.Taster, Loc.T("TRY IT TODAY"), null, false);
                if (loot.Face != null) AddFace(loot.Face, Loc.T("FACE UPGRADE"), Loc.F("LV {0}", loot.FaceFrom) + "  →  " + loot.FaceTo, true);

                float t = ShakeTime + PopTime + FirstItem;
                foreach (var it in _items) { it.At = t; t += it.Big ? BigItemGap : ItemGap; }
                _end = t + 0.1f;

                tree.Add(Root);
                Root.style.opacity = 0f;
                _tick = Root.schedule.Execute(Update).Every(16);
                Sfx.Emit(SfxId.UiOpen);
            }

            private static VisualElement Layer(string cls)
            {
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                e.AddToClassList(cls);
                return e;
            }

            private void AddCurrency(string icon, int amount)
            {
                var it = new Item { Amount = amount };
                it.Card = Card(false);
                var ic = new VisualElement { pickingMode = PickingMode.Ignore };
                ic.AddToClassList("icon");
                ic.AddToClassList("icon--" + icon);
                ic.AddToClassList("chest-reveal__icon");
                it.Card.Add(ic);
                it.Value = new Label("+0") { pickingMode = PickingMode.Ignore };
                it.Value.AddToClassList("chest-reveal__value");
                it.Card.Add(it.Value);
                _items.Add(it);
            }

            private void AddFace(FaceConfig f, string caption, string levels, bool big)
            {
                var it = new Item { Big = big };
                it.Card = Card(big);
                var cap = new Label(caption) { pickingMode = PickingMode.Ignore };
                cap.AddToClassList("chest-reveal__caption");
                it.Card.Add(cap);
                var tile = new VisualElement { pickingMode = PickingMode.Ignore };
                tile.AddToClassList("chest-reveal__tile");
                var ic = new VisualElement { pickingMode = PickingMode.Ignore };
                ic.AddToClassList("chest-reveal__face");
                if (f.icon != null) ic.style.backgroundImage = new StyleBackground(f.icon);
                tile.Add(ic);
                it.Card.Add(tile);
                var name = new Label(Loc.TU(f.displayName)) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("chest-reveal__name");
                it.Card.Add(name);
                if (levels != null)
                {
                    it.Value = new Label(levels) { pickingMode = PickingMode.Ignore };
                    it.Value.AddToClassList("chest-reveal__levels");
                    it.Card.Add(it.Value);
                }
                _items.Add(it);
            }

            private VisualElement Card(bool big)
            {
                var c = new VisualElement { pickingMode = PickingMode.Ignore };
                c.AddToClassList("chest-reveal__card");
                if (big) c.AddToClassList("chest-reveal__card--big");
                c.style.opacity = 0f;
                _row.Add(c);
                return c;
            }

            public void OnTap()
            {
                if (_closing) return;
                if (_t0 < 0f)
                {
                    if (Time.unscaledTime - _born < 0.15f) return;   // açılış dokunuşu ekranı geçmesin
                    _t0 = Time.unscaledTime;
                    _hint.style.display = DisplayStyle.None;
                    return;
                }
                if (!_finished) { SkipToEnd(); return; }
                Close();
            }

            private void SkipToEnd()
            {
                _t0 = Time.unscaledTime - _end;
                if (!_opened) Burst(false);
            }

            private void Update()
            {
                float now = Time.unscaledTime;
                // giriş / çıkış soluklaşması
                if (_closing)
                {
                    float k = Mathf.Clamp01((now - _closeAt) / 0.18f);
                    Root.style.opacity = 1f - k;
                    if (k >= 1f) Finish();
                    return;
                }
                Root.style.opacity = Mathf.Clamp01((now - _born) / 0.18f);
                float idle = now - _born;
                _glow.style.rotate = new Rotate(new Angle(idle * 6f));

                if (_t0 < 0f)
                {
                    // kapalı bekleyiş: sandık hafifçe süzülür, ışık nabız
                    _chest.style.translate = new Translate(0, Mathf.Sin(idle * 2.6f) * 8f);
                    _glow.style.opacity = 0.35f + 0.12f * Mathf.Sin(idle * 3.1f);
                    _hint.style.opacity = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(idle * 2.2f));
                    return;
                }

                float t = now - _t0;
                if (t < ShakeTime)
                {
                    float k = t / ShakeTime;
                    float amp = 3f + 9f * k;
                    _chest.style.rotate = new Rotate(new Angle(Mathf.Sin(t * 42f) * amp));
                    _chest.style.translate = new Translate(Mathf.Sin(t * 57f) * 4f * k, 0);
                    _chest.style.scale = new Scale(Vector3.one * (1f + 0.1f * k));
                    _glow.style.opacity = 0.35f + 0.55f * k;
                    _glow.style.scale = new Scale(Vector3.one * (1f + 0.35f * k));
                    if (k > 0.8f && !_half)
                    {
                        _half = true;   // kapaklar aralanır (ara kare), sonra patlama
                        _chest.AddToClassList("chest-reveal__img--half");
                    }
                    int tick = Mathf.FloorToInt(t / 0.18f);
                    if (tick > _ticks - 1 && tick < 4)
                    {
                        _ticks = tick + 1;
                        Sfx.Emit(SfxId.CountTick, 1f + 0.18f * tick);
                        Haptics.Play(HapticKind.Light);
                    }
                    return;
                }
                if (!_opened) Burst(true);

                float p = t - ShakeTime;
                // patlama: kapak açık, sandık sıçrar ve oturur; halka büyüyüp söner; ışınlar yavaş döner
                float pop = Mathf.Clamp01(p / PopTime);
                float s = pop < 1f ? Mathf.Lerp(1.25f, 1f, EaseOut(pop)) : 1f;
                _chest.style.scale = new Scale(Vector3.one * s);
                _chest.style.rotate = new Rotate(new Angle(0));
                _chest.style.translate = new Translate(0, 0);
                float rk = Mathf.Clamp01(p / 0.55f);
                _ring.style.scale = new Scale(Vector3.one * Mathf.Lerp(0.35f, 2.1f, EaseOut(rk)));
                _ring.style.opacity = 1f - rk;
                _flash.style.opacity = Mathf.Clamp01(0.55f * (1f - p / 0.22f));
                _rays.style.rotate = new Rotate(new Angle(p * 14f));
                _rays.style.opacity = Mathf.Clamp01(p / 0.3f) * 0.85f;
                _rays.style.scale = new Scale(Vector3.one * (1f + 0.04f * Mathf.Sin(p * 3f)));
                _glow.style.opacity = 0.9f;

                foreach (var it in _items)
                {
                    float q = t - it.At;
                    if (q < 0f) continue;
                    if (!it.Shown)
                    {
                        it.Shown = true;
                        Shown++;
                        Sfx.Emit(it.Big ? SfxId.Unlock : it.Amount > 0 ? SfxId.CrystalTick : SfxId.Star);
                        Haptics.Play(it.Big ? HapticKind.Success : HapticKind.Light);
                    }
                    float f = Mathf.Clamp01(q / ItemFly);
                    float e = EaseOut(f);
                    it.Card.style.opacity = f;
                    // sandıktan çıkar: yukarıdan (sandığın ağzından) satırdaki yerine iner, büyür
                    it.Card.style.translate = new Translate(0, Mathf.Lerp(-260f, 0f, e));
                    float sc = it.Big ? Mathf.Lerp(0.4f, 1f, e) * (1f + 0.12f * Mathf.Sin(Mathf.Clamp01(q / 0.5f) * Mathf.PI)) : Mathf.Lerp(0.5f, 1f, e);
                    it.Card.style.scale = new Scale(new Vector3(it.Big ? Mathf.Lerp(0.05f, 1f, e) * sc : sc, sc, 1f));   // yüz kartı döner
                    if (it.Amount > 0 && it.Value != null)
                    {
                        float c = Mathf.Clamp01(q / 0.45f);
                        it.Value.text = "+" + Mathf.RoundToInt(it.Amount * EaseOut(c));
                        if (c >= 1f && !it.Done) { it.Done = true; Sfx.Emit(SfxId.CrystalTotal); }
                    }
                }

                if (t >= _end && !_finished)
                {
                    _finished = true;
                    Collect.style.display = DisplayStyle.Flex;
                    Collect.style.opacity = 0f;
                }
                if (_finished) Collect.style.opacity = Mathf.Clamp01((t - _end) / 0.2f);
            }

            private void Burst(bool loud)
            {
                _opened = true;
                _chest.AddToClassList("chest-reveal__img--open");
                if (loud)
                {
                    Sfx.Emit(SfxId.ChestOpen);
                    Haptics.Play(HapticKind.Success);
                }
            }

            private void Close()
            {
                if (_closing) return;
                if (!_finished) { SkipToEnd(); return; }
                _closing = true;
                _closeAt = Time.unscaledTime;
                Sfx.Emit(SfxId.CrystalTotal, 1.1f);
                Haptics.Play(HapticKind.Light);
            }

            private void Finish()
            {
                _tick?.Pause();
                Root.RemoveFromHierarchy();
                if (_active == this) _active = null;
                _onClosed?.Invoke();
            }

            private static float EaseOut(float x) => 1f - (1f - x) * (1f - x) * (1f - x);
        }
    }
}
