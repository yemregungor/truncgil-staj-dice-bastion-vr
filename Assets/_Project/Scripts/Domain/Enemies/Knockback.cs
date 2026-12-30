namespace DiceBastion.Domain
{
    /// <summary>
    /// A push that throws an enemy back: how far, how high and how long.
    /// </summary>
    public readonly struct Knockback
    {
        public readonly float Distance;
        public readonly float Hop;
        public readonly float Duration;

        public Knockback(float distance, float hop, float duration)
        {
            Distance = distance;
            Hop = hop;
            Duration = duration;
        }

        /// <summary>
        /// The push after the ground, the planet and the enemy's own resistance.
        /// </summary>
        /// <param name="groundSlide">Distance multiplier of the ground, above 1 on ice.</param>
        /// <param name="planetScale">Low gravity throws farther, longer and much higher; 1 changes nothing.</param>
        /// <param name="resistance">Resistance of the enemy (0–1). At 1 the enemy does not move.</param>
        public Knockback On(float groundSlide, float planetScale, float resistance)
        {
            if (Duration <= 0f || resistance >= 1f) return default;
            float left = 1f - resistance;
            return new Knockback(
                Distance * groundSlide * planetScale * left,
                Hop * (planetScale * planetScale) * left,
                Duration * planetScale);
        }

        /// <summary>False when the enemy stays where it is.</summary>
        public bool Moves => Duration > 0f;
    }
}
