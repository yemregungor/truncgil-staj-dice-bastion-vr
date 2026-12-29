using System;

namespace DiceBastion.Domain
{
    /// <summary>
    /// Rules of a dice throw: how a pull becomes power, how power becomes speed and spin, and when a throw is steady.
    /// Touch and VR controllers share these rules, so both follow the same balance.
    /// </summary>
    public readonly struct ThrowRules
    {
        private const float DegToRad = (float)Math.PI * 2f / 360f;
        private const float MinPullRangeCm = 0.01f;

        private readonly ThrowSettings _settings;

        public ThrowRules(ThrowSettings settings)
        {
            _settings = settings;
        }

        /// <summary>True when the pull is long enough to throw. Shorter pulls cancel.</summary>
        public bool IsArmed(float pullCm) => pullCm >= _settings.DeadZoneCm;

        /// <summary>Pull length as 0–1: 0 at the dead zone, 1 at the longest pull.</summary>
        public float PullRatio(float pullCm)
        {
            float range = Math.Max(MinPullRangeCm, _settings.MaxDragCm - _settings.DeadZoneCm);
            return Clamp((pullCm - _settings.DeadZoneCm) / range, 0f, 1f);
        }

        /// <summary>Throw power (0–1) for a pull ratio (0–1).</summary>
        public float Power(float pullRatio) => (float)Math.Pow(Clamp(pullRatio, 0f, 1f), _settings.PowerExponent);

        /// <summary>Launch speed for a power (0–1).</summary>
        public float Speed(float power) => Lerp(_settings.MinSpeed, _settings.MaxSpeed, power);

        /// <summary>Tumble speed of a wild throw for a power (0–1).</summary>
        public float Spin(float power) => Lerp(_settings.MinSpin, _settings.MaxSpin, power);

        /// <summary>
        /// Highest power that is still steady. The bonus comes from upgrades and items and can be negative.
        /// </summary>
        public float SteadyLimit(float bonus) => Clamp(_settings.SteadyMaxPower + bonus, 0f, _settings.SteadyCapPower);

        /// <summary>
        /// A steady throw slides and keeps the top face; a wild throw tumbles and lands on a random face.
        /// With a limit of 0 no throw is steady.
        /// </summary>
        public bool IsSteady(float power, float bonus)
        {
            float limit = SteadyLimit(bonus);
            return limit > 0f && power <= limit;
        }

        /// <summary>
        /// Launch speed split into its ground and upward parts.
        /// </summary>
        /// <param name="power">Throw power (0–1).</param>
        /// <param name="planetScale">Speed multiplier of the current planet; 1 changes nothing.</param>
        /// <param name="forward">Speed along the throw direction.</param>
        /// <param name="up">Speed upward.</param>
        public void Launch(float power, float planetScale, out float forward, out float up)
        {
            float speed = Speed(power) * planetScale;
            float angle = _settings.LaunchAngleDeg * DegToRad;
            forward = (float)Math.Cos(angle) * speed;
            up = (float)Math.Sin(angle) * speed;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            return value > max ? max : value;
        }

        private static float Lerp(float from, float to, float t) => from + (to - from) * Clamp(t, 0f, 1f);
    }
}
