using System;
using DiceSiege.Combat;
using DiceSiege.Core;
using DiceSiege.Data;
using DiceSiege.Data.Faces;
using DiceSiege.Run;
using UnityEngine;

namespace DiceSiege.Economy
{
    /// <summary>Dükkanın kalemleri (14, karar 4; GDD 6.2). Sıra ekrandaki kart sırası.</summary>
    public enum ShopItem { Repair, FaceCard, Power }

    /// <summary>Bir kalemin neden alınamadığı.</summary>
    public enum ShopBlock { None, Closed, NotEnoughGold, FullHealth, NoCard }

    /// <summary>
    /// Koşu içi dükkan (14, Design Session #12, karar 3–4): dalga temizlenir → draft → dükkan (süre durur) → Continue →
    /// hazırlık. Final'den sonra yok (draft da yok). Kalemler:
    /// Repair (kaleye +30 can; fiyat her alımda ×1.5), Face card (havuzdan rastgele yüz, dükkanda görünür; alınınca tek kartlık
    /// draft olarak açılır, yerleştirince dükkana dönülür; sonraki kart yeniden çekilir), Dice power (bu koşuda +%10, yığılır).
    /// Fiyatlar ve artışlar EconomyConfig'te; alım sayıları koşu başında sıfırlanır. Arayüzden bağımsız: ShopScreen gösterir.
    /// Akış DraftController'la: HoldPrep → HandedOff (açılır) → ReleaseHold (Continue).
    /// Meta (14, Adım 4): koşu başına FreeFaceCards kadar yüz kartı bedava (fiyat 0, sonraki fiyatı artırmaz).
    /// 24 (Karar 8): Supply Drop seviyeyle açılır (Progression.IsShopUnlocked); kapalıyken draft'tan sonra doğrudan hazırlık.
    /// Yüz kartı yalnız açılmış yüzlerden (DraftController.RollFace).
    /// </summary>
    public class ShopController : MonoBehaviour
    {
        public const int ItemCount = 3;

        [SerializeField] private EconomyConfig config;
        [SerializeField] private RunWallet wallet;
        [SerializeField] private DraftController draft;
        [SerializeField] private RunController run;
        [SerializeField] private Castle castle;
        [SerializeField] private RunBoosts boosts;
        [Tooltip("Satın alma sesi. Boş bırakılabilir.")]
        [SerializeField] private Sfx sfx;
        [Tooltip("Kapalı: draft'tan sonra doğrudan hazırlık (dükkan yok).")]
        [SerializeField] private bool shopEnabled = true;
        [SerializeField] private bool logShop = true;

        private readonly int[] _bought = new int[ItemCount];
        // 48: yerleştirilmekte olan dükkân kartı (İptal'de Scrap iadesi)
        private FaceConfig _placingFace;
        private int _placingPrice;
        private bool _placingFree;
        private int _freeUsed;
        private bool _unlocked = true;   // 24: bu koşuda Supply Drop açık mı

        /// <summary>Dükkan açık (yüz kartı yerleştirilirken de).</summary>
        public bool IsOpen { get; private set; }
        /// <summary>Satın alınan yüz kartı yerleştiriliyor (draft ekranı önde, dükkan arkada bekler).</summary>
        public bool IsPlacing { get; private set; }
        /// <summary>Dükkan ekranı görünmeli mi.</summary>
        public bool IsShowing => IsOpen && !IsPlacing;
        /// <summary>Şu an satılan yüz kartı (alınınca yeniden çekilir).</summary>
        public FaceConfig OfferedFace { get; private set; }
        /// <summary>Dükkanın açıldığı dalga.</summary>
        public int Wave { get; private set; }
        /// <summary>Fiyat çarpanı (Adım 5: kademe kuralı "Shop prices +25%"). 1: normal.</summary>
        public float PriceMultiplier { get; set; } = 1f;
        /// <summary>Koşu başına bedava yüz kartı (14: meta düğümü).</summary>
        public int FreeFaceCards { get; set; }
        /// <summary>Bu koşuda kalan bedava yüz kartı.</summary>
        public int FreeFaceCardsLeft => Mathf.Max(0, FreeFaceCards - _freeUsed);
        public bool ShopEnabled => shopEnabled;
        /// <summary>24: Supply Drop bu koşuda var mı (sahnede açık ve seviyeyle açılmış).</summary>
        public bool Available => shopEnabled && _unlocked;

        public EconomyConfig Config => config;
        public RunWallet Wallet => wallet;
        public Castle Castle => castle;
        public RunBoosts Boosts => boosts;
        public DraftController Draft => draft;

        public event Action<ShopController> Opened;
        /// <summary>Altın, fiyat, teklif ya da görünürlük değişti (ekran yenilenir).</summary>
        public event Action<ShopController> Changed;
        public event Action<ShopController, ShopItem> Bought;
        /// <summary>Dükkan kapandı (Continue ya da koşu yeniden başladı / bitti).</summary>
        public event Action<ShopController> Closed;

        // ------------------------------------------------------------------ yaşam döngüsü

        private void OnEnable()
        {
            if (draft != null)
            {
                draft.HoldPrep = shopEnabled;
                draft.HandedOff += OnHandedOff;
                draft.SingleFinished += OnSingleFinished;
            }
            if (run != null) run.StateChanged += OnRunStateChanged;
            if (wallet != null) wallet.Changed += OnWalletChanged;
        }

        private void OnDisable()
        {
            if (draft != null)
            {
                draft.HoldPrep = false;
                draft.HandedOff -= OnHandedOff;
                draft.SingleFinished -= OnSingleFinished;
            }
            if (run != null) run.StateChanged -= OnRunStateChanged;
            if (wallet != null) wallet.Changed -= OnWalletChanged;
            if (IsOpen)
            {
                Close();
                if (draft != null) draft.ReleaseHold();   // hazırlık askıda kalmasın
            }
        }

        private void OnRunStateChanged(RunState s)
        {
            if (s == RunState.Playing)
            {
                for (int i = 0; i < ItemCount; i++) _bought[i] = 0;
                _freeUsed = 0;
                // 24: Supply Drop seviyeyle açılır
                _unlocked = run == null || run.Campaign == null || Progression.IsShopUnlocked(run.Campaign, run.Progress);
                if (draft != null) draft.HoldPrep = Available;
            }
            Close();   // yeniden başlatma / bitiş / menü: hazırlığa geçmeden kapanır
        }

        private void OnWalletChanged()
        {
            if (IsOpen) Changed?.Invoke(this);
        }

        // ------------------------------------------------------------------ akış

        private void OnHandedOff(DraftController d)
        {
            IsOpen = true;
            IsPlacing = false;
            Wave = d.Wave;
            OfferedFace = d.RollFace();   // her dükkanda yeni yüz kartı
            if (logShop)
                Debug.Log(string.Format("[SHOP w{0}] open: gold {1} | repair {2}, {3} {4}, power {5}", Wave,
                    wallet != null ? wallet.Gold : 0, Price(ShopItem.Repair),
                    OfferedFace != null ? OfferedFace.displayName : "-", Price(ShopItem.FaceCard), Price(ShopItem.Power)));
            Opened?.Invoke(this);
            Changed?.Invoke(this);
        }

        private void OnSingleFinished(DraftController d, bool applied)
        {
            if (!IsPlacing) return;
            IsPlacing = false;
            if (!applied) RefundPlacing();   // 48: kart yerleştirilmeden kapandı (İptal)
            _placingFace = null;
            Changed?.Invoke(this);
        }

        /// <summary>
        /// 48 (testçi: "scraple yüz alınca geri alınamıyor yani zar doluysa illa koymak zorundasın"; geliştirici: "İptal düğmesi"):
        /// yerleştirilmeden kapanan dükkân kartının Scrap'i geri verilir, alım sayılmaz (fiyat artmaz; bedava kart hakkı geri gelir),
        /// kart dükkâna döner (yerine çekilen sonraki kart geri gider).
        /// </summary>
        private void RefundPlacing()
        {
            if (_placingFace == null) return;
            if (wallet != null) wallet.Refund(_placingPrice);
            if (_placingFree) _freeUsed = Mathf.Max(0, _freeUsed - 1);
            else _bought[(int)ShopItem.FaceCard] = Mathf.Max(0, _bought[(int)ShopItem.FaceCard] - 1);
            OfferedFace = _placingFace;
            if (logShop) Debug.Log("[SHOP w" + Wave + "] face card cancelled: " + _placingFace.displayName + " refund " + _placingPrice + ", gold " + (wallet != null ? wallet.Gold : 0));
        }

        /// <summary>Dükkanı kapatır, hazırlık başlar ("Continue"). Kart yerleştirilirken olmaz.</summary>
        public void Continue()
        {
            if (!IsShowing) return;
            if (logShop) Debug.Log("[SHOP w" + Wave + "] continue: gold " + (wallet != null ? wallet.Gold : 0));
            Close();
            if (draft != null) draft.ReleaseHold();
        }

        private void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            IsPlacing = false;
            Closed?.Invoke(this);
        }

        // ------------------------------------------------------------------ fiyat ve alım

        /// <summary>Kalemin bu koşudaki alım sayısı.</summary>
        public int BoughtCount(ShopItem item) => _bought[(int)item];

        /// <summary>Kalemin şu anki fiyatı (alım sayısına göre artmış, × PriceMultiplier).</summary>
        public int Price(ShopItem item)
        {
            if (config == null) return 0;
            if (item == ShopItem.FaceCard && FreeFaceCardsLeft > 0) return 0;   // 14: meta
            int n = _bought[(int)item];
            int p;
            switch (item)
            {
                case ShopItem.Repair: p = EconomyConfig.PriceAt(config.repairPrice, config.repairPriceGrowth, n); break;
                case ShopItem.FaceCard: p = EconomyConfig.PriceAt(config.faceCardPrice, config.faceCardPriceGrowth, n); break;
                default: p = EconomyConfig.PriceAt(config.powerPrice, config.powerPriceGrowth, n); break;
            }
            return Mathf.CeilToInt(p * Mathf.Max(0f, PriceMultiplier) - 1e-3f);
        }

        /// <summary>Kalem alınabilir mi; alınamıyorsa neden.</summary>
        public ShopBlock Check(ShopItem item)
        {
            if (!IsShowing || config == null || wallet == null) return ShopBlock.Closed;
            switch (item)
            {
                case ShopItem.Repair:
                    if (castle == null || castle.IsDestroyed || castle.Hp >= castle.MaxHp - 0.01f) return ShopBlock.FullHealth;
                    break;
                case ShopItem.FaceCard:
                    if (OfferedFace == null || draft == null || draft.State != DraftState.Closed) return ShopBlock.NoCard;
                    break;
                default:
                    if (boosts == null) return ShopBlock.NoCard;
                    break;
            }
            return wallet.Gold < Price(item) ? ShopBlock.NotEnoughGold : ShopBlock.None;
        }

        /// <summary>Kalemi satın alır (altın yetiyorsa). Yüz kartında tek kartlık draft açılır.</summary>
        public bool Buy(ShopItem item)
        {
            if (Check(item) != ShopBlock.None) return false;
            int price = Price(item);
            if (!wallet.TrySpend(price)) return false;
            bool free = item == ShopItem.FaceCard && FreeFaceCardsLeft > 0;
            if (free) _freeUsed++;   // bedava: sonraki fiyat artmaz
            else _bought[(int)item]++;
            string log;
            switch (item)
            {
                case ShopItem.Repair:
                {
                    float before = castle.Hp;
                    castle.Heal(config.repairAmount);
                    log = string.Format("repair: castle {0:0} -> {1:0}", before, castle.Hp);
                    break;
                }
                case ShopItem.FaceCard:
                {
                    var face = OfferedFace;
                    OfferedFace = draft.RollFace();   // sonraki kart
                    IsPlacing = true;
                    _placingFace = face;   // 48: İptal'de geri dönecek
                    _placingPrice = price;
                    _placingFree = free;
                    draft.OpenSingle(new DraftCard { Kind = CardKind.Face, Face = face, Amount = draft.CardLevel });
                    log = "face card: " + face.displayName + " (next " + (OfferedFace != null ? OfferedFace.displayName : "-") + ")";
                    break;
                }
                default:
                    boosts.AddDicePower(config.powerStep);
                    log = "dice power x" + boosts.DicePower.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                    break;
            }
            if (sfx != null) sfx.Play(SfxId.Buy);
            if (logShop) Debug.Log("[SHOP w" + Wave + "] bought " + item + " for " + price + ", " + log + ", gold " + wallet.Gold);
            Bought?.Invoke(this, item);
            Changed?.Invoke(this);
            return true;
        }
    }
}
