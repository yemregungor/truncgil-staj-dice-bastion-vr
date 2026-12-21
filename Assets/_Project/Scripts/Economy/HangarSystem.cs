using System;
using System.Collections.Generic;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Economy
{
    /// <summary>Hangar'da bir yüzün durumu (28).</summary>
    public enum HangarBlock { None, Owned, Locked, NotEnoughFlux }

    /// <summary>75 (4.4): Hangar yuvasını yükseltme durumu.</summary>
    public enum SlotBlock { None, Max, Locked, NotEnoughFlux }

    /// <summary>
    /// 28 (Design Session #28, K8): Hangar: zar başına 1 kalıcı yüz yuvası. Yüz bir kez Flux'la alınır (yalnız seviyelerle açılmış
    /// yüzler; draft havuzundaki Blank olmayanlar), bir anda tek zarda takılı olur (başka zara takınca eskisinden çıkar). Koşu
    /// başında (RunController.RunStarting) takılı yüzler DieThrower'a yazılır; zarın ilk Blank'inin yerine Sv1 gelir ve draft'ın
    /// doluluk eğrisine sayılır (DraftController). Kayıt: ProgressData.ownedFaces / hangar. Ekran: HangarScreen.
    /// </summary>
    public class HangarSystem : MonoBehaviour
    {
        [SerializeField] private RunController run;
        [SerializeField] private DieThrower thrower;
        [SerializeField] private DraftController draft;
        [SerializeField] private MetaSystem meta;
        [SerializeField] private bool logHangar = true;
        [Tooltip("30 (K7): Hangar Home Moon'un boss'u geçilince görünür (FtueSystem). Boşsa eski kural: ilk Flux.")]
        [SerializeField] private FtueSystem ftue;

        private readonly List<FaceConfig> _catalog = new List<FaceConfig>(16);

        /// <summary>Alım, takma, çıkarma.</summary>
        public event Action Changed;

        /// <summary>Hangar'da görünen yüzler (draft havuzunun sırası; Blank ve ağırlığı 0 olanlar hariç).</summary>
        public IReadOnlyList<FaceConfig> Catalog
        {
            get
            {
                if (_catalog.Count == 0 && draft != null && draft.Config != null && draft.Config.pool != null)
                    foreach (var f in draft.Config.pool)
                        if (f != null && !(f is BlankFace) && f.draftWeight > 0f && !string.IsNullOrEmpty(f.id) && !_catalog.Contains(f))
                            _catalog.Add(f);
                return _catalog;
            }
        }

        public int Flux => run != null ? run.Flux : 0;
        public int Price => run != null && run.Economy != null ? Mathf.Max(0, run.Economy.permanentFacePrice) : 120;

        // ------------------------------------------------------------------ 75 (4.4): yuva seviyesi
        // Design Session (24.11.2026, geliştirici: "B: Yuva seviyesi (Önerilen)"): her zarın Hangar yuvası Sv1 → Sv3. Sv2'de kalıcı yüz
        // Market seviyesinin 1, Sv3'te 2 üstünde başlar (yüzün tavanı 5). Yükseltme Flux'la (EconomyConfig.hangarSlotPrices; zar başına,
        // kademeli), açılış seviyelerle (LevelConfig.unlocksHangarSlot: L14 → Sv2, L22 → Sv3). Yuva zara aittir, yüze değil.

        public const int MaxSlotLevel = 3;

        /// <summary>Zarın yuva seviyesi (1–3).</summary>
        public int SlotLevel(int die) => run != null ? Mathf.Clamp(run.Progress.HangarSlotLevel(die), 1, MaxSlotLevel) : 1;

        /// <summary>Yuvanın kalıcı yüze verdiği ek seviye (Sv1: 0).</summary>
        public int SlotBonus(int die) => SlotLevel(die) - 1;

        /// <summary>Yuva seviyesini açan seviyenin global numarası (yoksa 0).</summary>
        public int SlotUnlockLevel(int slotLevel)
        {
            var c = run != null ? run.Campaign : null;
            if (c == null || slotLevel <= 1) return 0;
            int n = 0;
            for (int p = 0; p < c.PlanetCount; p++)
            {
                var pl = c.Planet(p);
                if (pl == null) continue;
                for (int i = 0; i < pl.LevelCount; i++)
                {
                    n++;
                    var lv = pl.Level(i);
                    if (lv != null && lv.unlocksHangarSlot == slotLevel) return n;
                }
            }
            return 0;
        }

        /// <summary>Yuva seviyesi açıldı mı (onu açan seviye geçildi; açan seviye yoksa açık sayılmaz).</summary>
        public bool IsSlotLevelOpen(int slotLevel)
        {
            if (slotLevel <= 1) return true;
            var c = run != null ? run.Campaign : null;
            if (c == null) return false;
            for (int p = 0; p < c.PlanetCount; p++)
            {
                var pl = c.Planet(p);
                if (pl == null) continue;
                for (int i = 0; i < pl.LevelCount; i++)
                {
                    var lv = pl.Level(i);
                    if (lv != null && lv.unlocksHangarSlot >= slotLevel && Progression.IsCleared(run.Progress, lv)) return true;
                }
            }
            return false;
        }

        /// <summary>Sıradaki yükseltmenin fiyatı (Flux; en üstteyse 0).</summary>
        public int SlotPrice(int die)
        {
            int lv = SlotLevel(die);
            var prices = run != null && run.Economy != null ? run.Economy.hangarSlotPrices : null;
            if (lv >= MaxSlotLevel) return 0;
            if (prices == null || prices.Length < lv) return lv == 1 ? 150 : 300;
            return Mathf.Max(0, prices[lv - 1]);
        }

        public SlotBlock CheckSlot(int die)
        {
            if (die < 0 || die >= DiceCount) return SlotBlock.Locked;
            int lv = SlotLevel(die);
            if (lv >= MaxSlotLevel) return SlotBlock.Max;
            if (!IsSlotLevelOpen(lv + 1)) return SlotBlock.Locked;
            return Flux >= SlotPrice(die) ? SlotBlock.None : SlotBlock.NotEnoughFlux;
        }

        /// <summary>Zarın yuvasını bir seviye yükseltir (Flux'la, kaydeder). Olmazsa false.</summary>
        public bool UpgradeSlot(int die)
        {
            if (CheckSlot(die) != SlotBlock.None) return false;
            int lv = SlotLevel(die), price = SlotPrice(die);
            run.Progress.SetHangarSlotLevel(die, lv + 1);
            if (!run.SpendFlux(price, "slot" + (lv + 1) + ":" + DieThrower.Label(die)))   // kaydeder; analiz olayı
            {
                run.Progress.SetHangarSlotLevel(die, lv);
                return false;
            }
            if (logHangar) Debug.Log("[HANGAR] die " + DieThrower.Label(die) + " slot " + lv + " -> " + (lv + 1) + " for " + price + " flux (" + run.Flux + " left)");
            Apply();
            Changed?.Invoke();
            return true;
        }
        /// <summary>Elde kaç zar var (yuva sayısı).</summary>
        public int DiceCount => meta != null ? meta.DiceCount : thrower != null ? thrower.BaseCount : 2;
        /// <summary>
        /// Hangar görünür mü. 30 (K7): Home Moon'un boss'u geçilince ya da yüz alınmışsa (FtueSystem.HangarUnlocked). FtueSystem
        /// yoksa 28'in kuralı: Flux hiç kazanıldıysa ya da yüz alındıysa.
        /// </summary>
        public bool Visible
        {
            get
            {
                if (ftue != null) return ftue.HangarUnlocked;
                var d = run != null ? run.Progress : null;
                return d != null && (d.flux > 0 || (d.totals != null && d.totals.fluxEarned > 0) || (d.ownedFaces != null && d.ownedFaces.Count > 0));
            }
        }

        private void OnEnable()
        {
            if (run != null) run.RunStarting += Apply;
        }

        private void OnDisable()
        {
            if (run != null) run.RunStarting -= Apply;
        }

        private void Start() => Apply();

        // ------------------------------------------------------------------ sorgular

        public bool IsUnlocked(FaceConfig f) =>
            f != null && (run == null || run.Campaign == null || Progression.IsFaceUnlocked(run.Campaign, run.Progress, f));

        public bool IsOwned(FaceConfig f) => f != null && run != null && run.Progress.OwnsFace(f.id);

        /// <summary>Yüzü açan seviyenin global numarası (yoksa 0).</summary>
        public int UnlockLevel(FaceConfig f)
        {
            var c = run != null ? run.Campaign : null;
            var r = Progression.UnlockLevelOf(c, f);
            return r.IsValid ? c.Number(r) : 0;
        }

        public HangarBlock Check(FaceConfig f)
        {
            if (f == null) return HangarBlock.Locked;
            if (IsOwned(f)) return HangarBlock.Owned;
            if (!IsUnlocked(f)) return HangarBlock.Locked;
            return Flux >= Price ? HangarBlock.None : HangarBlock.NotEnoughFlux;
        }

        /// <summary>Zarın takılı yüzü (alınmamış ya da katalogda olmayan yüz sayılmaz); yoksa null.</summary>
        public FaceConfig Equipped(int die)
        {
            if (run == null || die < 0) return null;
            string id = run.Progress.HangarFace(die);
            if (string.IsNullOrEmpty(id) || !run.Progress.OwnsFace(id)) return null;
            foreach (var f in Catalog) if (f.id == id) return f;
            return null;
        }

        /// <summary>Yüzün takılı olduğu zar (yoksa −1).</summary>
        public int DieOf(FaceConfig f)
        {
            if (f == null || run == null) return -1;
            var h = run.Progress.hangar;
            if (h == null) return -1;
            for (int i = 0; i < h.Count; i++) if (h[i] == f.id) return i;
            return -1;
        }

        // ------------------------------------------------------------------ işlemler

        /// <summary>Yüzü Flux'la alır ve kaydeder. Alınamıyorsa false.</summary>
        public bool Buy(FaceConfig f)
        {
            if (Check(f) != HangarBlock.None) return false;
            run.Progress.ownedFaces.Add(f.id);
            if (!run.SpendFlux(Price, "face:" + f.id))   // kaydeder; 55: analiz olayı
            {
                run.Progress.ownedFaces.Remove(f.id);
                return false;
            }
            if (logHangar) Debug.Log("[HANGAR] bought " + f.displayName + " for " + Price + " flux (" + run.Flux + " left)");
            Changed?.Invoke();
            return true;
        }

        /// <summary>Alınmış yüzü zara takar (başka zardaysa oradan çıkar; zarın eski yüzü çıkar). face null: zarı boşaltır.</summary>
        public bool Equip(int die, FaceConfig f)
        {
            if (run == null || die < 0 || die >= DiceCount) return false;
            if (f != null && !IsOwned(f)) return false;
            var d = run.Progress;
            if (f != null)
            {
                int was = DieOf(f);
                if (was >= 0 && was != die) d.SetHangarFace(was, "");
            }
            d.SetHangarFace(die, f != null ? f.id : "");
            run.SaveNow();
            if (logHangar) Debug.Log("[HANGAR] die " + DieThrower.Label(die) + ": " + (f != null ? f.displayName : "empty"));
            Apply();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takılı yüzleri zarlara yazar (açılış, koşu başı, değişiklik). Yerleşme DieThrower.ResetLoadouts'ta.</summary>
        public void Apply()
        {
            if (thrower == null) return;
            int dice = DiceCount;
            for (int i = 0; i < thrower.MaxCount; i++) thrower.SetPermanentFace(i, i < dice ? Equipped(i) : null, i < dice ? SlotBonus(i) : 0);   // 75 (4.4)
        }
    }
}
