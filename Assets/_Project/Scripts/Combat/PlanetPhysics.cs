using DiceSiege.Data;
using UnityEngine;

namespace DiceSiege.Combat
{
    /// <summary>
    /// 25 (Crystal Rock): gezegenin fiziği. Zarın yerçekimi (`Physics.gravity`: sahnede kinematik olmayan tek cisim zar,
    /// düşmanlar ve efektler etkilenmez; zarın kodu ve kılavuzun uçuş tahmini yerçekimini oradan okur), atış hızı, kılavuzun
    /// yerdeki kuyruğu ve düşman savrulması gezegen başına çarpanla (PlanetConfig, 0 = etkisiz). LevelDirector seviye kurarken
    /// uygular, yok olurken geri alır: `Physics.gravity` proje ayarı, editörde Play'den sonra değişik kalmasın.
    /// </summary>
    public static class PlanetPhysics
    {
        /// <summary>Projenin yerçekimi (3 × 9.81: zar ağır düşsün, çabuk otursun).</summary>
        public static readonly Vector3 BaseGravity = new Vector3(0f, -29.43f, 0f);

        public static float GravityScale { get; private set; } = 1f;
        public static float ThrowSpeedScale { get; private set; } = 1f;
        public static float TailScale { get; private set; } = 1f;
        public static float KnockbackScale { get; private set; } = 1f;

        /// <summary>Gezegenin çarpanlarını uygular (boş gezegen: varsayılanlar).</summary>
        public static void Apply(PlanetConfig planet)
        {
            GravityScale = Or1(planet != null ? planet.diceGravityScale : 0f);
            ThrowSpeedScale = Or1(planet != null ? planet.throwSpeedScale : 0f);
            TailScale = Or1(planet != null ? planet.guideTailScale : 0f);
            KnockbackScale = Or1(planet != null ? planet.knockbackScale : 0f);
            Physics.gravity = BaseGravity * GravityScale;
        }

        /// <summary>Varsayılanlara döner (yerçekimi dahil).</summary>
        public static void Reset() => Apply(null);

        public static bool IsDefault => GravityScale == 1f && ThrowSpeedScale == 1f && TailScale == 1f && KnockbackScale == 1f;

        public static string Describe() => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "gravity x{0:0.##}, throw x{1:0.##}, tail x{2:0.##}, knockback x{3:0.##}", GravityScale, ThrowSpeedScale, TailScale, KnockbackScale);

        private static float Or1(float v) => v > 0f ? v : 1f;
    }
}
