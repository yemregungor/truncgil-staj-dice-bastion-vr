using System;

namespace DiceBastion.Domain
{
    /// <summary>
    /// Hit points and shield of one enemy. A hit passes the front shield, then the shield, then the boss threshold,
    /// and only the rest reaches the hit points.
    /// </summary>
    public sealed class EnemyHealth
    {
        private readonly FrontShield _frontShield;

        public float MaxHp { get; private set; }
        public float Hp { get; private set; }
        /// <summary>Shield left. It takes damage before the hit points.</summary>
        public float Shield { get; private set; }
        /// <summary>Largest shield so far, for the shield display.</summary>
        public float MaxShield { get; private set; }
        /// <summary>True while the shield is a boss shell: only dice impacts wear it down, everything else is lost.</summary>
        public bool HasShell { get; private set; }
        /// <summary>One hit cannot push the hit points below this value. 0 means no threshold.</summary>
        public float HpFloor { get; set; }
        /// <summary>True while a boss performs its threshold move and takes no damage.</summary>
        public bool Invulnerable { get; set; }

        public bool IsAlive => Hp > 0f;

        public EnemyHealth(float maxHp, float shield = 0f, FrontShield frontShield = default)
        {
            _frontShield = frontShield;
            Reset(maxHp, shield);
        }

        /// <summary>Starts a new life, for example when the enemy comes back from the pool.</summary>
        public void Reset(float maxHp, float shield = 0f)
        {
            Hp = MaxHp = maxHp;
            Shield = MaxShield = shield;
            HasShell = false;
            HpFloor = 0f;
            Invulnerable = false;
        }

        /// <summary>
        /// Raises the shield to at least this amount. Shields do not add up, and a boss shell is left alone.
        /// </summary>
        /// <returns>True when the shield changed.</returns>
        public bool RaiseShield(float amount)
        {
            if (!IsAlive || HasShell || Shield >= amount) return false;
            Shield = amount;
            MaxShield = Math.Max(MaxShield, amount);
            return true;
        }

        /// <summary>Puts on a full boss shell. It replaces the current shield.</summary>
        public void PutOnShell(float amount)
        {
            Shield = MaxShield = amount;
            HasShell = true;
        }

        public HitResult Take(in Hit hit)
        {
            if (!IsAlive || Invulnerable || hit.Amount <= 0f) return default;

            bool frontShieldHit = _frontShield.Covers(hit);
            float amount = frontShieldHit ? _frontShield.Reduce(hit.Amount) : hit.Amount;

            if (Shield > 0f && HasShell && hit.Type != DamageType.Impact)
                return new HitResult(0f, 0f, amount, frontShieldHit, false, false);

            float absorbed = Math.Min(Shield, amount);
            bool shieldBroken = WearShield(absorbed);
            float hpLost = LimitToFloor(amount - absorbed);
            Hp = Math.Max(0f, Hp - hpLost);
            return new HitResult(hpLost, absorbed, 0f, frontShieldHit, shieldBroken, !IsAlive);
        }

        private bool WearShield(float amount)
        {
            if (Shield <= 0f) return false;
            Shield -= amount;
            if (Shield > 0f) return false;
            Shield = 0f;
            HasShell = false;
            return true;
        }

        private float LimitToFloor(float amount)
        {
            if (HpFloor <= 0f || Hp - amount >= HpFloor) return amount;
            return Math.Max(0f, Hp - HpFloor);
        }
    }
}
