using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>Boş yüz: etkisi yok, sadece zarın çarpma hasarı (GDD 3.4).</summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Blank", fileName = "Face_Blank")]
    public class BlankFace : FaceConfig
    {
        public override void Resolve(in FaceContext ctx) { }

        public override string Describe(int level) => Text("No effect\nImpact damage only");
    }
}
