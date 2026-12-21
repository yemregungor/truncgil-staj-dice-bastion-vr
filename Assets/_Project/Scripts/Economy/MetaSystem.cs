using System;
using System.Collections.Generic;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Dice;
using DiceSiege.Run;
using DiceSiege.Waves;
using UnityEngine;

namespace DiceSiege.Economy
{
    /// <summary>Bir meta düğümünün neden alınamadığı. 28: TierLocked = açık katmanın tavanında (sıradaki boss açar).</summary>
    public enum MetaBlock { None, Maxed, Locked, NotEnoughCrystals, TierLocked, NoDie }

    /// <summary>
    /// Market (14, Design Session #12; 28, Design Session #28). Seviyeler kayıtta (ProgressData.meta); alım kristali düşer ve
    /// hemen kaydeder.
    /// <para>28: <b>DICE</b> (K1, K2): zar başına Impact / Recharge / Power / Steady, her zarın kendi seviyesi ("id@zar");
    /// <b>CORE</b>: Core HP, Wave Repair, Start Shield, Scavenger, Head Start, Crystal Finder + tek seferlik Free Face Card,
    /// Fourth Card. <b>Katman</b> (K3): her gezegenin boss'u bir katman açar, katman başına +1 seviye; boss'tan gelen zar önceki
    /// katmanın tavanında gelir (K4). Kurallar <see cref="MarketRules"/>'ta.</para>
    /// Etkiler: kalıcı ayarlar (Apply: açılışta, alımda, her koşu başında RunController.RunStarting ile, sistemler sıfırlanmadan
    /// önce): kale azami canı, zar başına çarpma / ele dönüş / yüz gücü / Steady (DieThrower.SetUpgrade), eldeki zar sayısı,
    /// altın çarpanı ve başlangıç altını, draft kart sayısı, bedava dükkan kartı, kristal çarpanı; koşu içi: koşu başında kalkan,
    /// dalga arası onarım.
    /// </summary>
    [DefaultExecutionOrder(50)]   // RunController'ın (100) Start'ından önce: ilk koşu meta'yla başlasın
    public class MetaSystem : MonoBehaviour
    {
        [SerializeField] private MetaNodeConfig[] nodes;
        [Tooltip("27: Market'ten kalkan düğümler (3. / 4. zar boss ödülü oldu). Almış kayda fiyatı bir kez geri verilir, seviyesi 0'lanır.")]
        [SerializeField] private MetaNodeConfig[] retiredNodes;
        [SerializeField] private RunController run;
        [SerializeField] private RunWallet wallet;
        [SerializeField] private Castle castle;
        [SerializeField] private DieThrower thrower;
        [SerializeField] private DraftController draft;
        [SerializeField] private ShopController shop;
        [SerializeField] private DieImpactSystem impact;
        [SerializeField] private WaveSpawner waves;
        [SerializeField] private bool logMeta = true;

        private readonly List<MetaNodeConfig> _sorted = new List<MetaNodeConfig>(12);

        /// <summary>Düğümler: önce DICE (zar başına), sonra CORE; dal ve sıraya göre.</summary>
        public IReadOnlyList<MetaNodeConfig> Nodes => _sorted;

        /// <summary>Bir düğüm alındı (ekranlar yenilenir). die: DICE düğümünde zar, CORE'da -1. 64: yüz seviyesi alınınca node null.</summary>
        public event Action<MetaNodeConfig, int> Bought;

        /// <summary>64: bir yüzün seviyesi alındı.</summary>
        public event Action<FaceConfig> FaceBought;

        private void Awake()
        {
            _sorted.Clear();
            if (nodes != null) foreach (var n in nodes) if (n != null && !_sorted.Contains(n)) _sorted.Add(n);
            _sorted.Sort((a, b) => a.perDie != b.perDie ? (a.perDie ? -1 : 1)
                : a.branch != b.branch ? a.branch.CompareTo(b.branch) : a.order.CompareTo(b.order));
        }

        private void OnEnable()
        {
            FaceConfig.MarketLevelSource = FaceLevel;   // 64: zara konan yüzler Market seviyesiyle (DieFaces.Slot)
            if (run != null)
            {
                run.RunStarting += Apply;
                run.StateChanged += OnRunStateChanged;
            }
            if (waves != null) waves.WaveCleared += OnWaveCleared;
        }

        private void OnDisable()
        {
            if (FaceConfig.MarketLevelSource == (Func<FaceConfig, int>)FaceLevel) FaceConfig.MarketLevelSource = null;
            if (run != null)
            {
                run.RunStarting -= Apply;
                run.StateChanged -= OnRunStateChanged;
            }
            if (waves != null) waves.WaveCleared -= OnWaveCleared;
        }

        private void Start() => Apply();

        // ------------------------------------------------------------------ katman, zar, seviye ve fiyat

        private ProgressData Progress => run != null ? run.Progress : null;

        /// <summary>En yüksek seviye (MVP'de 5 = 5 katman).</summary>
        public int MaxTier
        {
            get
            {
                int m = 1;
                foreach (var n in _sorted) m = Mathf.Max(m, n.MaxLevel + n.unlockTier - 1);
                return m;
            }
        }

        /// <summary>28 (K3): açık katman.</summary>
        public int Tier => MarketRules.Tier(run != null ? run.Campaign : null, Progress, MaxTier);

        /// <summary>28: sıradaki katmanı açacak gezegen (boss'u); yoksa null.</summary>
        public PlanetConfig NextTierPlanet => MarketRules.NextTierPlanet(run != null ? run.Campaign : null, Progress);

        /// <summary>Elde kaç zar var (taban + boss ödülleri).</summary>
        public int DiceCount => (thrower != null ? thrower.BaseCount : 2)
                                + (run != null ? Progression.BonusDice(run.Campaign, Progress) : 0);

        /// <summary>28 (K4): zarın taban seviyesi (boss'tan gelen zar önceki katmanın tavanında).</summary>
        public int DieFloor(int die) => MarketRules.DieFloor(run != null ? run.Campaign : null, Progress, die,
            thrower != null ? thrower.BaseCount : 2, MaxTier);

        /// <summary>Düğümün seviyesi (DICE: o zarda).</summary>
        public int Level(MetaNodeConfig node, int die = -1) =>
            MarketRules.Level(node, Progress, die, node != null && node.perDie ? DieFloor(die) : 0);

        public bool IsMaxed(MetaNodeConfig node, int die = -1) => node == null || Level(node, die) >= node.MaxLevel;

        /// <summary>Ön koşul sağlanmadı.</summary>
        public bool IsLocked(MetaNodeConfig node) => node != null && node.requires != null && Level(node.requires) < 1;

        /// <summary>Açık katmanda alınabilecek en yüksek seviye.</summary>
        public int Cap(MetaNodeConfig node) => node != null ? node.CapAt(Tier) : 0;

        /// <summary>Sıradaki seviyenin fiyatı; en üstteyse -1.</summary>
        public int Price(MetaNodeConfig node, int die = -1) => IsMaxed(node, die) ? -1 : node.PriceFor(Level(node, die) + 1);

        public MetaBlock Check(MetaNodeConfig node, int die = -1)
        {
            if (node == null || IsMaxed(node, die)) return MetaBlock.Maxed;
            if (node.perDie && (die < 0 || die >= DiceCount)) return MetaBlock.NoDie;
            if (IsLocked(node)) return MetaBlock.Locked;
            if (Level(node, die) >= Cap(node)) return MetaBlock.TierLocked;
            return run == null || run.Crystals < Price(node, die) ? MetaBlock.NotEnoughCrystals : MetaBlock.None;
        }

        /// <summary>Sıradaki seviyeyi alır: kristal düşer, kayıt yazılır, etki hemen uygulanır.</summary>
        public bool Buy(MetaNodeConfig node, int die = -1)
        {
            if (Check(node, die) != MetaBlock.None) return false;
            int price = Price(node, die);
            int level = Level(node, die) + 1;
            string key = node.Key(die);
            int before = Progress.MetaLevelOf(key);
            Progress.SetMetaLevel(key, level);
            if (!run.SpendCrystals(price, "upgrade:" + node.id))   // kaydeder; 55: analiz olayı
            {
                Progress.SetMetaLevel(key, before);
                return false;
            }
            if (logMeta) Debug.Log("[META] " + node.displayName + (node.perDie ? " (die " + DieThrower.Label(die) + ")" : "")
                                   + " -> level " + level + " for " + price + " (crystals " + run.Crystals + ")");
            Apply();
            Bought?.Invoke(node, node.perDie ? die : -1);
            return true;
        }

        /// <summary>69 (K5): şimdi alınabilen bir yükseltme (her zarda) ya da yüz seviyesi var mı (özetin MARKET noktası).</summary>
        public bool AnyAffordable()
        {
            foreach (var n in _sorted)
            {
                if (n == null) continue;
                if (n.perDie)
                {
                    for (int d = 0; d < DiceCount; d++)
                        if (Check(n, d) == MetaBlock.None) return true;
                }
                else if (Check(n) == MetaBlock.None) return true;
            }
            foreach (var f in Faces)
                if (CheckFace(f) == MetaBlock.None) return true;
            return false;
        }

        /// <summary>CORE: bu etkiye sahip düğümlerin toplam değeri (seviye × seviye başı değer).</summary>
        public float Total(MetaEffect effect)
        {
            float t = 0f;
            foreach (var n in _sorted)
                if (!n.perDie && n.effect == effect) t += n.valuePerLevel * Level(n);
            return t;
        }

        /// <summary>DICE: bu zarda bu etkinin toplam değeri.</summary>
        public float DieTotal(MetaEffect effect, int die)
        {
            float t = 0f;
            foreach (var n in _sorted)
                if (n.perDie && n.effect == effect) t += n.valuePerLevel * Level(n, die);
            return t;
        }

        // ------------------------------------------------------------------ 64 (Design Session #64): yüz seviyeleri

        /// <summary>64: kayıttaki anahtar ("face:fireball"); MetaLevelOf / SetMetaLevel listesinde durur (yeni kayıt alanı yok).</summary>
        public static string FaceKey(FaceConfig f) => "face:" + (f != null ? f.id : "");

        private EconomyConfig Economy => run != null ? run.Economy : null;

        /// <summary>Market'teki yüzler: draft havuzu (Blank hariç), açılma sırasına göre.</summary>
        public IReadOnlyList<FaceConfig> Faces
        {
            get
            {
                if (_faces == null)
                {
                    _faces = new List<FaceConfig>(16);
                    var pool = draft != null && draft.Config != null ? draft.Config.pool : null;
                    if (pool != null) foreach (var f in pool) if (f != null && !(f is BlankFace) && !_faces.Contains(f)) _faces.Add(f);
                    var c = run != null ? run.Campaign : null;
                    _faces.Sort((a, b) => UnlockOrder(c, a).CompareTo(UnlockOrder(c, b)));
                }
                return _faces;
            }
        }
        private List<FaceConfig> _faces;

        private static int UnlockOrder(CampaignConfig c, FaceConfig f)
        {
            var r = Progression.UnlockLevelOf(c, f);
            return r.IsValid ? r.planet * 100 + r.level + 1 : 0;
        }

        /// <summary>Yüzün Market seviyesi (1..MaxLevel; alınmamışsa 1).</summary>
        public int FaceLevel(FaceConfig f)
        {
            if (f == null || f is BlankFace) return 1;
            int saved = Progress != null ? Progress.MetaLevelOf(FaceKey(f)) : 0;
            return Mathf.Clamp(Mathf.Max(1, saved), 1, f.MaxLevel);
        }

        /// <summary>K2: açık katmanda yüzün alınabilecek en yüksek seviyesi.</summary>
        public int FaceCap(FaceConfig f)
        {
            var e = Economy;
            int cap = e != null ? e.FaceLevelCap(Tier) : 1;
            return f != null ? Mathf.Min(cap, f.MaxLevel) : cap;
        }

        /// <summary>Yüz açılmış mı (seviyelerle; açılmamış yüz yükseltilemez).</summary>
        public bool FaceUnlocked(FaceConfig f) =>
            f != null && run != null && Progression.IsFaceUnlocked(run.Campaign, Progress, f);

        /// <summary>Sıradaki seviyenin fiyatı; en üstteyse -1.</summary>
        public int FacePrice(FaceConfig f)
        {
            if (f == null || FaceLevel(f) >= f.MaxLevel || Economy == null) return -1;
            return Economy.FaceUpgradePrice(FaceLevel(f));
        }

        public MetaBlock CheckFace(FaceConfig f)
        {
            if (f == null || FaceLevel(f) >= f.MaxLevel || FacePrice(f) < 0) return MetaBlock.Maxed;
            if (!FaceUnlocked(f)) return MetaBlock.Locked;
            if (FaceLevel(f) >= FaceCap(f)) return MetaBlock.TierLocked;
            return run == null || run.Crystals < FacePrice(f) ? MetaBlock.NotEnoughCrystals : MetaBlock.None;
        }

        /// <summary>Yüzün sıradaki seviyesini alır: kristal düşer, kayıt yazılır (analiz: "face:id").</summary>
        public bool BuyFace(FaceConfig f)
        {
            if (CheckFace(f) != MetaBlock.None) return false;
            int price = FacePrice(f);
            int before = Progress.MetaLevelOf(FaceKey(f));
            int level = FaceLevel(f) + 1;
            Progress.SetMetaLevel(FaceKey(f), level);
            if (!run.SpendCrystals(price, FaceKey(f)))
            {
                Progress.SetMetaLevel(FaceKey(f), before);
                return false;
            }
            if (logMeta) Debug.Log("[META] face " + f.displayName + " -> level " + level + " for " + price + " (crystals " + run.Crystals + ")");
            FaceBought?.Invoke(f);
            Bought?.Invoke(null, -1);   // Günlük görev "Market'ten al", FTUE Market dersi (ikisi de node'a bakmıyor)
            return true;
        }

        // ------------------------------------------------------------------ 75 (4.9): sandıktan bedava yüz seviyesi

        /// <summary>Sandıktan bedava seviye alabilir mi: açık, en üstte değil, açık katmanın tavanının altında.</summary>
        public bool CanGrantFace(FaceConfig f) =>
            f != null && !(f is BlankFace) && FaceUnlocked(f) && FaceLevel(f) < f.MaxLevel && FaceLevel(f) < FaceCap(f);

        /// <summary>
        /// 75 (4.9, geliştirici: "Kristal + bedava yüz seviyesi olsun"): yıldız sandığının yükselttiği yüz; rastgele değil, kuralla:
        /// en çok kullanılan (StyleProgress.faces.uses), eşitlikte seviyesi düşük, sonra açılma sırası öndeki. Uygun yüz yoksa null.
        /// </summary>
        public FaceConfig PickChestFace()
        {
            FaceConfig best = null;
            int bestUses = -1, bestLevel = int.MaxValue, bestOrder = int.MaxValue;
            var c = run != null ? run.Campaign : null;
            foreach (var f in Faces)
            {
                if (!CanGrantFace(f)) continue;
                var st = Progress != null && Progress.style != null ? Progress.style.Face(f.id, false) : null;
                int uses = st != null ? st.uses : 0, lv = FaceLevel(f), order = UnlockOrder(c, f);
                bool better = uses > bestUses || (uses == bestUses && (lv < bestLevel || (lv == bestLevel && order < bestOrder)));
                if (!better) continue;
                best = f; bestUses = uses; bestLevel = lv; bestOrder = order;
            }
            return best;
        }

        /// <summary>75 (4.9): yüzün Market seviyesini bedava bir artırır ve kaydeder (kristal düşmez, Günlük "Market'ten al" sayılmaz).</summary>
        public bool GrantFaceLevel(FaceConfig f)
        {
            if (!CanGrantFace(f) || Progress == null) return false;
            int level = FaceLevel(f) + 1;
            Progress.SetMetaLevel(FaceKey(f), level);
            if (run != null) run.SaveNow();
            if (logMeta) Debug.Log("[META] chest: face " + f.displayName + " -> level " + level + " (free)");
            Analytics.Event("chest_face", "face", f.id, "level", level);
            FaceBought?.Invoke(f);
            return true;
        }

        // ------------------------------------------------------------------ etkiler

        /// <summary>Kalıcı ayarları sistemlere yazar (açılış, alım, koşu başı).</summary>
        public void Apply()
        {
            MigrateDieFloors();
            RefundRetired();
            if (castle != null) castle.MaxHpBonus = Total(MetaEffect.CastleHp);
            if (thrower != null)
            {
                // 28: eski küresel düğümler (Quick Return, Steady Hand) Market'ten çıktı; değerleri zar başına (DieThrower.SetUpgrade)
                thrower.ReturnTimeMultiplier = Mathf.Max(0.1f, 1f - Total(MetaEffect.ReturnTime));
                thrower.SteadyBonus = Total(MetaEffect.SteadyRange);
                // 27: 3. / 4. zar boss ödülü (Progression.BonusDice); ExtraDie düğümü Market'te yok (retiredNodes)
                int bonus = run != null ? Progression.BonusDice(run.Campaign, Progress) : 0;
                thrower.SetCount(thrower.BaseCount + bonus + Mathf.RoundToInt(Total(MetaEffect.ExtraDie)));
                for (int i = 0; i < thrower.MaxCount; i++)
                    thrower.SetUpgrade(i, new DieUpgrade
                    {
                        Impact = DieTotal(MetaEffect.DieImpact, i),
                        ReturnMultiplier = Mathf.Max(0.1f, 1f - DieTotal(MetaEffect.DieReturn, i)),
                        Power = 1f + DieTotal(MetaEffect.DiePower, i),
                        Steady = DieTotal(MetaEffect.DieSteady, i)
                    });
            }
            if (impact != null) impact.FlatBonus = Total(MetaEffect.ImpactDamage);
            if (wallet != null)
            {
                wallet.Multiplier = 1f + Total(MetaEffect.GoldGain);
                wallet.StartBonus = Mathf.RoundToInt(Total(MetaEffect.StartGold));
            }
            if (draft != null) draft.BonusCards = Mathf.RoundToInt(Total(MetaEffect.DraftCard));
            if (shop != null) shop.FreeFaceCards = Mathf.RoundToInt(Total(MetaEffect.FreeShopCard));
            if (run != null) run.CrystalMultiplier = 1f + Total(MetaEffect.CrystalGain);
        }

        /// <summary>27: Market'ten kalkan düğümleri almış kayda fiyatlarını geri verir (bir kez: seviye 0'lanır).</summary>
        /// <summary>57: yeni zarlar Market'te sıfırdan (<see cref="MarketRules.DieFloor"/> 0). Eski kayıtta boss'tan gelmiş zarların
        /// eski taban seviyeleri (<see cref="MarketRules.LegacyDieFloor"/>) kayda bir kez yazılır; oyuncu güç kaybetmez.</summary>
        private void MigrateDieFloors()
        {
            var d = Progress;
            if (d == null || d.dieFloorMigrated || run == null) return;
            int baseDice = thrower != null ? thrower.BaseCount : 2;
            int dice = baseDice + Progression.BonusDice(run.Campaign, d);
            int written = 0;
            for (int z = baseDice; z < dice; z++)
            {
                int floor = MarketRules.LegacyDieFloor(run.Campaign, d, z, baseDice, MaxTier);
                if (floor <= 0) continue;
                foreach (var n in _sorted)
                {
                    if (n == null || !n.perDie) continue;
                    int target = Mathf.Min(floor, n.MaxLevel);
                    if (d.MetaLevelOf(n.Key(z)) >= target) continue;
                    d.SetMetaLevel(n.Key(z), target);
                    written++;
                }
            }
            d.dieFloorMigrated = true;
            run.SaveNow();
            if (logMeta) Debug.Log("[META] die floors migrated: " + written + " levels written (dice " + dice + ")");
        }

        private void RefundRetired()
        {
            var d = Progress;
            if (d == null || retiredNodes == null) return;
            int refund = 0;
            foreach (var n in retiredNodes)
            {
                if (n == null) continue;
                int lvl = d.MetaLevelOf(n.id);
                if (lvl <= 0) continue;
                for (int l = 1; l <= lvl; l++) refund += Mathf.Max(0, n.PriceFor(l));
                d.SetMetaLevel(n.id, 0);
            }
            if (refund <= 0) return;
            d.crystals += refund;
            if (run != null) run.SaveNow();
            if (logMeta) Debug.Log("[META] retired nodes refunded: +" + refund + " crystals (now " + d.crystals + ")");
        }

        private void OnRunStateChanged(RunState s)
        {
            if (s != RunState.Playing || castle == null) return;
            float shield = Total(MetaEffect.StartShield);   // kale ResetHp'de kalkanı sıfırladı
            if (shield > 0f) castle.AddShield(shield);
        }

        private void OnWaveCleared(int wave)
        {
            if (castle == null || waves == null || waves.IsFinal) return;
            if (run != null && run.State != RunState.Playing) return;
            float heal = Total(MetaEffect.WaveRepair);
            if (heal > 0f) castle.Heal(heal);
        }
    }
}
