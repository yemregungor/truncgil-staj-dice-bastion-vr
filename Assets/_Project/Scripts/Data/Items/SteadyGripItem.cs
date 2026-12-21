using UnityEngine;

namespace DiceSiege.Data.Items
{
    /// <summary>
    /// Steady Grip (15): takıldığı zarın Steady eşiği artar; daha uzağa kayarak atılan zar da eldeki yüzü kesin getirir.
    /// Toplam (taban + meta Steady Hand + eşya) ThrowConfig.steadyCapPower'ı geçmez. Aynı eşya bir zara iki kez takılmaz.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Items/Steady Grip", fileName = "Item_SteadyGrip")]
    public class SteadyGripItem : DieItemConfig
    {
        [Header("Steady Grip")]
        [Tooltip("Steady eşiğine eklenen güç. 0.1 ≈ kayan zar +2.5 m. İlk değer; ince ayar denge aşamasında.")]
        [Range(0f, 0.5f)] public float steadyBonus = 0.1f;

        public override float SteadyRangeBonus => steadyBonus;

        public override string Describe() => Text("Steady throws\n+{0}% reach", Num(steadyBonus * 100f));
    }
}
