namespace DiceBastion.Domain
{
    /// <summary>
    /// What a hit on the castle did. The view reads it to play the right sound and effect.
    /// </summary>
    public readonly struct CastleHitResult
    {
        /// <summary>Damage that reached the hit points.</summary>
        public readonly float HpLost;
        /// <summary>Damage taken by the shield.</summary>
        public readonly float ShieldAbsorbed;
        /// <summary>The castle fell from this hit.</summary>
        public readonly bool Destroyed;

        public CastleHitResult(float hpLost, float shieldAbsorbed, bool destroyed)
        {
            HpLost = hpLost;
            ShieldAbsorbed = shieldAbsorbed;
            Destroyed = destroyed;
        }
    }
}
