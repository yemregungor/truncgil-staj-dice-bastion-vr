using System;
using DiceSiege.Data.Faces;
using UnityEngine;

namespace DiceSiege.Data
{
    [Serializable]
    public struct FaceSlot
    {
        public FaceConfig face;
        [Min(1)] public int level;
    }

    /// <summary>
    /// Bir zarın başlangıç yüz dizilimi. Slot sırası DieBody.FaceDirs ile aynı:
    /// 0 sağ, 1 sol, 2 üst, 3 alt, 4 ileri, 5 geri.
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Die Loadout", fileName = "Loadout")]
    public class DieLoadoutConfig : ScriptableObject
    {
        public FaceSlot[] slots = new FaceSlot[6];
    }
}
