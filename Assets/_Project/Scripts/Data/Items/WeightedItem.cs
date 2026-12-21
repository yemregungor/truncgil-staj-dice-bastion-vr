using UnityEngine;

namespace DiceSiege.Data.Items
{
    /// <summary>Weighted (11): zarın kendisi silah. Çarpma hasarı ve savurma büyür (Heavy buff'ının kalıcı küçük hali).</summary>
    [CreateAssetMenu(menuName = "DiceSiege/Items/Weighted", fileName = "Item_Weighted")]
    public class WeightedItem : DieItemConfig
    {
        [Header("Weighted")]
        [Tooltip("Çarpma hasarı × bu (buff'larla da çarpılır).")]
        public float impactMultiplier = 1.5f;
        [Tooltip("Çarpmada savurma × bu.")]
        public float knockbackMultiplier = 1.5f;

        public override float ImpactMultiplier => impactMultiplier;
        public override float KnockbackMultiplier => knockbackMultiplier;

        public override string Describe() =>
            Text("Impact damage x{0}\nKnockback +{1}%", Num(impactMultiplier), Num((knockbackMultiplier - 1f) * 100f));
    }
}
