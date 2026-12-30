using NUnit.Framework;

namespace DiceBastion.Domain.Tests
{
    public class CastleHealthTests
    {
        private const float Tolerance = 0.0001f;

        // Same values as the castle in the mobile Main scene.
        private static CastleHealth Castle(float timedShieldSeconds = 6f) =>
            new CastleHealth(new CastleSettings(baseHp: 100f, maxShield: 50f, timedShieldSeconds: timedShieldSeconds));

        [Test]
        public void Take_LowersTheHitPoints()
        {
            CastleHealth castle = Castle();

            CastleHitResult result = castle.Take(30f);

            Assert.That(castle.Hp, Is.EqualTo(70f).Within(Tolerance));
            Assert.That(result.HpLost, Is.EqualTo(30f).Within(Tolerance));
            Assert.That(result.Destroyed, Is.False);
        }

        [Test]
        public void Take_DestroysOnlyOnce()
        {
            CastleHealth castle = Castle();

            Assert.That(castle.Take(500f).Destroyed, Is.True);
            Assert.That(castle.Hp, Is.EqualTo(0f));
            Assert.That(castle.Take(500f).Destroyed, Is.False);
        }

        [Test]
        public void Take_UsesTheShieldFirst()
        {
            CastleHealth castle = Castle();
            castle.AddShield(20f);

            CastleHitResult result = castle.Take(30f);

            Assert.That(result.ShieldAbsorbed, Is.EqualTo(20f).Within(Tolerance));
            Assert.That(result.HpLost, Is.EqualTo(10f).Within(Tolerance));
            Assert.That(castle.Shield, Is.EqualTo(0f));
        }

        [Test]
        public void Shield_StaysUnderItsMaximum()
        {
            CastleHealth castle = Castle();

            Assert.That(castle.AddShield(40f), Is.EqualTo(40f).Within(Tolerance));
            Assert.That(castle.AddTimedShield(40f, now: 0f), Is.EqualTo(10f).Within(Tolerance));
            Assert.That(castle.AddShield(5f), Is.EqualTo(0f));
            Assert.That(castle.Shield, Is.EqualTo(50f).Within(Tolerance));
        }

        [TestCase(15.9f, 30f)]
        [TestCase(16f, 10f)]
        public void TimedShield_FadesAndTheLastingShieldStays(float now, float expectedShield)
        {
            CastleHealth castle = Castle();
            castle.AddShield(10f);
            castle.AddTimedShield(20f, now: 10f);

            castle.FadeShield(now);

            Assert.That(castle.Shield, Is.EqualTo(expectedShield).Within(Tolerance));
        }

        [Test]
        public void TimedShield_IsLasting_WhenTheTimeIsZero()
        {
            CastleHealth castle = Castle(timedShieldSeconds: 0f);
            castle.AddTimedShield(20f, now: 0f);

            castle.FadeShield(10000f);

            Assert.That(castle.Shield, Is.EqualTo(20f).Within(Tolerance));
        }

        [Test]
        public void Damage_UsesTheShieldThatFadesFirst()
        {
            CastleHealth castle = Castle();
            castle.AddShield(10f);
            castle.AddTimedShield(10f, now: 3f);
            castle.AddTimedShield(10f, now: 0f);

            castle.Take(15f);

            // Left: 5 of the layer that fades at 9, and the lasting 10.
            castle.FadeShield(6f);
            Assert.That(castle.Shield, Is.EqualTo(15f).Within(Tolerance));
            castle.FadeShield(9f);
            Assert.That(castle.Shield, Is.EqualTo(10f).Within(Tolerance));
        }

        [Test]
        public void Repair_StopsAtFullHitPoints()
        {
            CastleHealth castle = Castle();
            castle.Take(20f);

            Assert.That(castle.Repair(15f), Is.EqualTo(15f).Within(Tolerance));
            Assert.That(castle.Repair(15f), Is.EqualTo(5f).Within(Tolerance));
            Assert.That(castle.Hp, Is.EqualTo(100f).Within(Tolerance));
        }

        [Test]
        public void FallenCastle_TakesNoRepairAndNoShield()
        {
            CastleHealth castle = Castle();
            castle.Take(100f);

            Assert.That(castle.Repair(50f), Is.EqualTo(0f));
            Assert.That(castle.AddShield(50f), Is.EqualTo(0f));
            Assert.That(castle.AddTimedShield(50f, now: 0f), Is.EqualTo(0f));
            Assert.That(castle.IsDestroyed, Is.True);
        }

        [Test]
        public void Revive_BringsBackAFallenCastleWithoutItsShield()
        {
            CastleHealth castle = Castle();
            castle.Take(100f);

            Assert.That(castle.Revive(0.5f), Is.EqualTo(50f).Within(Tolerance));
            Assert.That(castle.IsDestroyed, Is.False);
            Assert.That(castle.Shield, Is.EqualTo(0f));
        }

        [TestCase(0f, 1f, 100f, 100f)]
        [TestCase(50f, 1f, 150f, 150f)]
        [TestCase(0f, 0.75f, 100f, 75f)]
        [TestCase(-20f, 1f, 100f, 100f)]
        [TestCase(0f, 0f, 100f, 1f)]
        [TestCase(0f, 2f, 100f, 100f)]
        public void StartRun_AppliesUpgradesAndDamagedStarts(float bonusHp, float startFraction, float expectedMax, float expectedHp)
        {
            CastleHealth castle = Castle();

            castle.StartRun(bonusHp, startFraction);

            Assert.That(castle.MaxHp, Is.EqualTo(expectedMax).Within(Tolerance));
            Assert.That(castle.Hp, Is.EqualTo(expectedHp).Within(Tolerance));
        }

        [Test]
        public void StartRun_RemovesTheShieldOfTheLastRun()
        {
            CastleHealth castle = Castle();
            castle.AddShield(30f);

            castle.StartRun();

            Assert.That(castle.Shield, Is.EqualTo(0f));
        }
    }
}
