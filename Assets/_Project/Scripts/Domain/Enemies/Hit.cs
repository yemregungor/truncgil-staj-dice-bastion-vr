using System;

namespace DiceBastion.Domain
{
    /// <summary>
    /// One hit on an enemy: how much, what kind and from which side.
    /// </summary>
    public readonly struct Hit
    {
        private const float RadToDeg = 360f / ((float)Math.PI * 2f);
        private const float MinSourceDistanceSquared = 0.0001f;
        private const float MinLengthProduct = 1e-15f;

        public readonly float Amount;
        public readonly DamageType Type;

        /// <summary>
        /// Angle between where the enemy looks and where the hit comes from: 0 is the front, 180 the back.
        /// Null when the side does not matter or is not known.
        /// </summary>
        public readonly float? AngleDeg;

        public Hit(float amount, DamageType type, float? angleDeg = null)
        {
            Amount = amount;
            Type = type;
            AngleDeg = angleDeg;
        }

        /// <summary>
        /// Builds a hit from ground directions: where the enemy looks, and the way from the enemy to the source.
        /// A source on top of the enemy has no side.
        /// </summary>
        public static Hit FromSource(float amount, DamageType type, float facingX, float facingZ, float toSourceX, float toSourceZ)
        {
            float distanceSquared = toSourceX * toSourceX + toSourceZ * toSourceZ;
            if (distanceSquared <= MinSourceDistanceSquared) return new Hit(amount, type);

            float facingSquared = facingX * facingX + facingZ * facingZ;
            float lengths = (float)Math.Sqrt(facingSquared * distanceSquared);
            if (lengths < MinLengthProduct) return new Hit(amount, type, 0f);

            float cos = (facingX * toSourceX + facingZ * toSourceZ) / lengths;
            float angle = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, cos))) * RadToDeg;
            return new Hit(amount, type, angle);
        }
    }
}
