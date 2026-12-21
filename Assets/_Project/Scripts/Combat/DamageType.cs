namespace DiceSiege.Combat
{
    /// <summary>
    /// Hasarın türü (Design Session #4). Shield Tank'ın ön kalkanı sadece mermi hasarını keser;
    /// alan etkileri ve zarın çarpması tam işler (GDD 5.1).
    /// </summary>
    public enum DamageType
    {
        /// <summary>Alan etkisi (Fireball, Frost Nova, Shockwave...).</summary>
        Area,
        /// <summary>Zarın fiziksel çarpması.</summary>
        Impact,
        /// <summary>Ok, taret gibi tek hedefli mermi (13, 4b: Turret). Chain Lightning alan sayılır (07).</summary>
        Projectile
    }
}
