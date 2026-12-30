using System;

namespace DiceBastion.Domain
{
    /// <summary>
    /// Freezing and slowing. Both get weaker with the enemy's cold resistance (0–1).
    /// </summary>
    public static class ColdRules
    {
        /// <summary>
        /// Freeze time left after a new freeze. A shorter freeze never cuts a longer one.
        /// </summary>
        public static float Freeze(float timeLeft, float duration, float resistance)
        {
            if (duration <= 0f) return timeLeft;
            return Math.Max(timeLeft, duration * (1f - resistance));
        }

        /// <summary>Walking speed multiplier on slowing ground: 1 is normal, 0 stands still.</summary>
        /// <param name="slow">Slowing of the ground (0–1).</param>
        /// <param name="resistance">Cold resistance of the enemy (0–1).</param>
        public static float WalkFactor(float slow, float resistance)
        {
            float factor = 1f - slow * (1f - resistance);
            return Math.Max(0f, Math.Min(1f, factor));
        }
    }
}
