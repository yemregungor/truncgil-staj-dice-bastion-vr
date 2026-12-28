namespace DiceBastion.Domain
{
    /// <summary>
    /// Tuning values that decide how a throw behaves. Plain numbers, so the rules run without Unity.
    /// </summary>
    public readonly struct ThrowSettings
    {
        /// <summary>Pulls shorter than this (cm) cancel the throw.</summary>
        public readonly float DeadZoneCm;
        /// <summary>Pull length (cm) that reaches full power.</summary>
        public readonly float MaxDragCm;
        /// <summary>Launch speed at power 0 (units per second).</summary>
        public readonly float MinSpeed;
        /// <summary>Launch speed at power 1 (units per second).</summary>
        public readonly float MaxSpeed;
        /// <summary>Shape of the pull-to-power curve. Below 1, short pulls gain power faster.</summary>
        public readonly float PowerExponent;
        /// <summary>Launch angle above the ground (degrees).</summary>
        public readonly float LaunchAngleDeg;
        /// <summary>Tumble speed at power 0 (radians per second).</summary>
        public readonly float MinSpin;
        /// <summary>Tumble speed at power 1 (radians per second).</summary>
        public readonly float MaxSpin;
        /// <summary>Highest power that is still a steady throw, before bonuses.</summary>
        public readonly float SteadyMaxPower;
        /// <summary>Bonuses cannot raise the steady limit above this power.</summary>
        public readonly float SteadyCapPower;

        public ThrowSettings(float deadZoneCm, float maxDragCm, float minSpeed, float maxSpeed, float powerExponent,
            float launchAngleDeg, float minSpin, float maxSpin, float steadyMaxPower, float steadyCapPower)
        {
            DeadZoneCm = deadZoneCm;
            MaxDragCm = maxDragCm;
            MinSpeed = minSpeed;
            MaxSpeed = maxSpeed;
            PowerExponent = powerExponent;
            LaunchAngleDeg = launchAngleDeg;
            MinSpin = minSpin;
            MaxSpin = maxSpin;
            SteadyMaxPower = steadyMaxPower;
            SteadyCapPower = steadyCapPower;
        }
    }
}
