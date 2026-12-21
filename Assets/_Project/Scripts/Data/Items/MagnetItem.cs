using UnityEngine;

namespace DiceSiege.Data.Items
{
    /// <summary>Magnet (11): zar buff'ları daha uzaktan alır. Nişan geri bildirimi de bu mesafeyi kullanır.</summary>
    [CreateAssetMenu(menuName = "DiceSiege/Items/Magnet", fileName = "Item_Magnet")]
    public class MagnetItem : DieItemConfig
    {
        [Header("Magnet")]
        [Tooltip("Buff alma mesafesine eklenen (m). Normal: buff yarıçapı + dieReach (0.5).")]
        public float reachBonus = 0.6f;

        public override float PickupReachBonus => reachBonus;

        public override string Describe() => Text("Picks up buffs\nfrom +{0} m further", Num(reachBonus));
    }
}
