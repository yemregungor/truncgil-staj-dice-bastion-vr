namespace DiceBastion.Domain
{
    /// <summary>
    /// How damage reaches an enemy. Front shields and boss shells react differently to each type.
    /// </summary>
    public enum DamageType
    {
        /// <summary>Area effect of a die face.</summary>
        Area,
        /// <summary>The die itself hits the enemy.</summary>
        Impact,
        /// <summary>Single-target shot, for example from a turret.</summary>
        Projectile
    }
}
