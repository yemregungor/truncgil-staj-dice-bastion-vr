using DiceSiege.Core;
using DiceSiege.Data.Faces;
using DiceSiege.Data.Items;

namespace DiceSiege.Run
{
    /// <summary>Draft kartının türü (11, paket 2).</summary>
    public enum CardKind
    {
        /// <summary>Yeni yüz: bir yüzün yerine geçer ya da aynı yüzü birleştirir (07).</summary>
        Face,
        /// <summary>Seçilen (Blank olmayan) yüze +seviye.</summary>
        Upgrade,
        /// <summary>Zar eşyası: zarın eşya yuvasına.</summary>
        Item,
        /// <summary>Kale onarımı: dokun, Continue.</summary>
        Repair
    }

    /// <summary>Draft'ta sunulan bir kart (11).</summary>
    public struct DraftCard
    {
        public CardKind Kind;
        /// <summary>Face kartı: yüz.</summary>
        public FaceConfig Face;
        /// <summary>Item kartı: eşya.</summary>
        public DieItemConfig Item;
        /// <summary>Upgrade: + seviye. Repair: + can.</summary>
        public float Amount;

        /// <summary>Kartın adı (İngilizce).</summary>
        public string Title
        {
            get
            {
                switch (Kind)
                {
                    case CardKind.Face: return Face != null ? Face.displayName : "Face";
                    case CardKind.Item: return Item != null ? Item.displayName : "Item";
                    case CardKind.Upgrade: return "Upgrade";
                    default: return "Repair";
                }
            }
        }

        /// <summary>33: ekranda görünen ad, dile göre (48 / 15: yüz ve eşya adları da çevrilir).</summary>
        public string DisplayTitle => Loc.T(Title);

        /// <summary>Günlük için: "Fireball", "Upgrade +1", "Weighted (item)", "Repair +25".</summary>
        public string LogText
        {
            get
            {
                switch (Kind)
                {
                    case CardKind.Upgrade: return "Upgrade +" + Amount.ToString("0");
                    case CardKind.Item: return Title + " (item)";
                    case CardKind.Repair: return "Repair +" + Amount.ToString("0");
                    default: return Amount >= 2f ? Title + " Sv" + Amount.ToString("0") : Title;
                }
            }
        }
    }
}
