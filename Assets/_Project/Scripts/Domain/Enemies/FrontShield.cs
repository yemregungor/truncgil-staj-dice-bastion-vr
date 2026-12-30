namespace DiceBastion.Domain
{
    /// <summary>
    /// Shield carried in front of an enemy, like the Shield Tank's. It weakens projectiles from the front;
    /// area effects and dice impacts pass at full strength.
    /// </summary>
    public readonly struct FrontShield
    {
        /// <summary>Part of the damage that is stopped (0–1). 0 means there is no front shield.</summary>
        public readonly float Reduction;
        /// <summary>Full width of the covered arc (degrees).</summary>
        public readonly float ArcDeg;

        public FrontShield(float reduction, float arcDeg)
        {
            Reduction = reduction;
            ArcDeg = arcDeg;
        }

        /// <summary>True when this hit lands on the shield.</summary>
        public bool Covers(in Hit hit) =>
            hit.Type == DamageType.Projectile && Reduction > 0f && hit.AngleDeg.HasValue && hit.AngleDeg.Value <= ArcDeg * 0.5f;

        /// <summary>Damage left after the shield, for a hit that it covers.</summary>
        public float Reduce(float amount) => amount * (1f - Reduction);
    }
}
