namespace DiceBastion.Domain
{
    /// <summary>
    /// Tuning values of the castle. Plain numbers, so the rules run without Unity.
    /// </summary>
    public readonly struct CastleSettings
    {
        /// <summary>Hit points before upgrades.</summary>
        public readonly float BaseHp;
        /// <summary>All shield layers together cannot go above this.</summary>
        public readonly float MaxShield;
        /// <summary>Seconds until the shield of a die face fades. 0 means it never fades.</summary>
        public readonly float TimedShieldSeconds;

        public CastleSettings(float baseHp, float maxShield, float timedShieldSeconds)
        {
            BaseHp = baseHp;
            MaxShield = maxShield;
            TimedShieldSeconds = timedShieldSeconds;
        }
    }
}
