using UnityEngine;

namespace DiceSiege.Data.Faces
{
    /// <summary>
    /// Kutsama (13, 4b; GDD 4: sonraki fırlatışın gücü ×2; Design Session #11 karar 6: "Çarpılsın"): hasar yok.
    /// Sonra atılan zarın çarpması ve yüzü bu çarpanla çarpılır; buff ve seviyeyle birlikte (GDD 3.5 "Kutsama zinciri").
    /// Çarpan = 1 + taban × seviye × buff: Sv1 ×2, Sv2 ×2.6, Sv3 ×3.2. İki Kutsama üst üste çarpılır (Echo: ikinci kat).
    /// Bekleyen Kutsama'da eldeki zarlar altın parlar (Blessings).
    /// </summary>
    [CreateAssetMenu(menuName = "DiceSiege/Faces/Blessing", fileName = "Face_Blessing")]
    public class BlessingFace : FaceConfig
    {
        /// <summary>Bu tetiklemenin vereceği çarpan.</summary>
        public float MultiplierFor(float powerMultiplier) => 1f + basePower * powerMultiplier;

        public override bool NeedsEnemies => false;

        [Header("Overdrive (75, 2.0)")]
        [Tooltip("Overdrive çubuğuna eklenen oran (Sv2'de; seviye çarpanıyla ölçeklenir, en çok 1). 0: eski Kutsama (sonraki zar ×).")]
        [Range(0f, 1f)] public float chargeFraction = 0.4f;

        /// <summary>Bu seviyede çubuğa eklenen oran.</summary>
        public float ChargeAt(int level) => Mathf.Clamp01(chargeFraction * LevelMultiplier(level));

        public override void Resolve(in FaceContext ctx)
        {
            var od = DiceSiege.Combat.OverdriveSystem.Main;
            if (chargeFraction > 0f && od != null)
                od.AddFraction(Mathf.Clamp01(chargeFraction * ctx.PowerMultiplier), ctx.Position);   // 75 (2.0): Overcharge çubuğu doldurur
            else if (ctx.Blessings != null) ctx.Blessings.Add(MultiplierFor(ctx.PowerMultiplier));
            ctx.Play(cue, ctx.Position, 0.8f, color);
        }

        public override string Describe(int level) =>
            chargeFraction > 0f
                ? Text("Fills Overdrive by {0}%\nOverdrive: all six faces strike", Num(Mathf.Round(ChargeAt(level) * 100f)))   // 75 (2.0)
                : Text("Next thrown dice ×{0}\nImpact and face, stacks", Num(1f + PowerAt(level)));
    }
}
