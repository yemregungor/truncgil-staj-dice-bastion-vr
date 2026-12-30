using NUnit.Framework;

namespace DiceBastion.Domain.Tests
{
    public class EnemyControlTests
    {
        private const float Tolerance = 0.0001f;

        [Test]
        public void Knockback_IsUnchangedOnNormalGround()
        {
            Knockback push = new Knockback(2f, 0.5f, 0.3f).On(groundSlide: 1f, planetScale: 1f, resistance: 0f);

            Assert.That(push.Distance, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(push.Hop, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(push.Duration, Is.EqualTo(0.3f).Within(Tolerance));
        }

        [Test]
        public void Knockback_ResistanceShortensTheWayButNotTheTime()
        {
            Knockback push = new Knockback(2f, 0.5f, 0.3f).On(1f, 1f, 0.6f);

            Assert.That(push.Distance, Is.EqualTo(0.8f).Within(Tolerance));
            Assert.That(push.Hop, Is.EqualTo(0.2f).Within(Tolerance));
            Assert.That(push.Duration, Is.EqualTo(0.3f).Within(Tolerance));
        }

        [Test]
        public void Knockback_IceOnlyAddsDistance()
        {
            Knockback push = new Knockback(2f, 0.5f, 0.3f).On(1.5f, 1f, 0f);

            Assert.That(push.Distance, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(push.Hop, Is.EqualTo(0.5f).Within(Tolerance));
        }

        [Test]
        public void Knockback_LowGravityThrowsFartherLongerAndMuchHigher()
        {
            Knockback push = new Knockback(2f, 0.5f, 0.3f).On(1f, 2f, 0f);

            Assert.That(push.Distance, Is.EqualTo(4f).Within(Tolerance));
            Assert.That(push.Hop, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(push.Duration, Is.EqualTo(0.6f).Within(Tolerance));
        }

        [TestCase(0.3f, 0f, true)]
        [TestCase(0.3f, 1f, false)]
        [TestCase(0f, 0f, false)]
        public void Knockback_DoesNotMoveBossesOrLastZeroSeconds(float duration, float resistance, bool expected)
        {
            Assert.That(new Knockback(2f, 0.5f, duration).On(1f, 1f, resistance).Moves, Is.EqualTo(expected));
        }

        [TestCase(0f, 2f, 0f, 2f)]
        [TestCase(0f, 2f, 0.5f, 1f)]
        [TestCase(0f, 2f, 1f, 0f)]
        [TestCase(3f, 2f, 0f, 3f)]
        [TestCase(3f, 0f, 0f, 3f)]
        public void Freeze_KeepsTheLongerTime(float timeLeft, float duration, float resistance, float expected)
        {
            Assert.That(ColdRules.Freeze(timeLeft, duration, resistance), Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(0f, 0f, 1f)]
        [TestCase(0.4f, 0f, 0.6f)]
        [TestCase(0.4f, 0.5f, 0.8f)]
        [TestCase(0.4f, 1f, 1f)]
        [TestCase(1.5f, 0f, 0f)]
        public void WalkFactor_SlowsByTheGroundMinusTheResistance(float slow, float resistance, float expected)
        {
            Assert.That(ColdRules.WalkFactor(slow, resistance), Is.EqualTo(expected).Within(Tolerance));
        }
    }
}
