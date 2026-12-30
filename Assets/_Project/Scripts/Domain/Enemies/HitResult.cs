namespace DiceBastion.Domain
{
    /// <summary>
    /// What a hit did. The view reads it to play the right sound, effect and damage number.
    /// </summary>
    public readonly struct HitResult
    {
        /// <summary>Damage that reached the hit points.</summary>
        public readonly float HpLost;
        /// <summary>Damage taken by the shield.</summary>
        public readonly float ShieldAbsorbed;
        /// <summary>Damage thrown away because a boss shell only yields to dice impacts.</summary>
        public readonly float ShellBlocked;
        /// <summary>The front shield reduced this hit.</summary>
        public readonly bool FrontShieldHit;
        /// <summary>The shield ran out with this hit.</summary>
        public readonly bool ShieldBroken;
        /// <summary>The enemy died from this hit.</summary>
        public readonly bool Killed;

        public HitResult(float hpLost, float shieldAbsorbed, float shellBlocked, bool frontShieldHit, bool shieldBroken, bool killed)
        {
            HpLost = hpLost;
            ShieldAbsorbed = shieldAbsorbed;
            ShellBlocked = shellBlocked;
            FrontShieldHit = frontShieldHit;
            ShieldBroken = shieldBroken;
            Killed = killed;
        }
    }
}
