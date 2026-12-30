using System;

namespace DiceBastion.Domain
{
    /// <summary>
    /// Hit points and shield of the castle during a run. The shield takes damage first.
    /// Time comes from outside, so the rules do not need a clock.
    /// </summary>
    public sealed class CastleHealth
    {
        private const float LowestStartHp = 1f;

        private readonly CastleSettings _settings;
        private readonly ShieldLayers _shield;

        public float MaxHp { get; private set; }
        public float Hp { get; private set; }
        public float Shield => _shield.Total;
        public bool IsDestroyed => Hp <= 0f;

        public CastleHealth(CastleSettings settings)
        {
            _settings = settings;
            _shield = new ShieldLayers(settings.MaxShield);
            StartRun();
        }

        /// <summary>Sets the castle up for a new run, without a shield.</summary>
        /// <param name="bonusHp">Extra hit points from upgrades. Negative values are ignored.</param>
        /// <param name="startFraction">Part of the hit points at the start (0–1). Some levels start with a damaged castle.</param>
        public void StartRun(float bonusHp = 0f, float startFraction = 1f)
        {
            MaxHp = _settings.BaseHp + Math.Max(0f, bonusHp);
            Restore(startFraction);
        }

        /// <summary>Brings the castle back, even after it fell. The shield is lost.</summary>
        /// <param name="fraction">Part of the full hit points (0–1).</param>
        /// <returns>Change in hit points.</returns>
        public float Revive(float fraction)
        {
            float before = Hp;
            Restore(fraction);
            return Hp - before;
        }

        /// <summary>Repairs the castle up to its full hit points. A fallen castle cannot be repaired.</summary>
        /// <returns>Hit points gained.</returns>
        public float Repair(float amount)
        {
            if (IsDestroyed || amount <= 0f) return 0f;
            float before = Hp;
            Hp = Math.Min(MaxHp, Hp + amount);
            return Hp - before;
        }

        /// <summary>Adds a shield that does not fade, such as the starting shield from upgrades.</summary>
        /// <returns>The amount that fitted under the maximum.</returns>
        public float AddShield(float amount) => IsDestroyed ? 0f : _shield.AddLasting(amount);

        /// <summary>Adds the shield of a die face. It fades after the time in the settings.</summary>
        /// <param name="amount">Shield to add.</param>
        /// <param name="now">Current game time (seconds).</param>
        /// <returns>The amount that fitted under the maximum.</returns>
        public float AddTimedShield(float amount, float now)
        {
            if (_settings.TimedShieldSeconds <= 0f) return AddShield(amount);
            return IsDestroyed ? 0f : _shield.AddUntil(amount, now + _settings.TimedShieldSeconds);
        }

        /// <summary>Removes the shield layers whose time is over. Call it once per frame.</summary>
        public void FadeShield(float now) => _shield.Fade(now);

        public CastleHitResult Take(float damage)
        {
            if (IsDestroyed || damage <= 0f) return default;
            float absorbed = _shield.Absorb(damage);
            float hpLost = damage - absorbed;
            if (hpLost <= 0f) return new CastleHitResult(0f, absorbed, false);
            Hp = Math.Max(0f, Hp - hpLost);
            return new CastleHitResult(hpLost, absorbed, IsDestroyed);
        }

        private void Restore(float fraction)
        {
            Hp = Math.Max(LowestStartHp, MaxHp * Math.Max(0f, Math.Min(1f, fraction)));
            _shield.Clear();
        }
    }
}
