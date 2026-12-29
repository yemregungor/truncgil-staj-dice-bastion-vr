using System;
using NUnit.Framework;

namespace DiceBastion.Domain.Tests
{
    public class ThrowRulesTests
    {
        private const float Tolerance = 0.0001f;

        // Same values as ThrowConfig.asset.
        private static ThrowRules Rules(float maxDragCm = 3.5f, float steadyCapPower = 0.6f) =>
            new ThrowRules(new ThrowSettings(
                deadZoneCm: 0.3f, maxDragCm: maxDragCm, minSpeed: 6f, maxSpeed: 21f, powerExponent: 0.7f,
                launchAngleDeg: 30f, minSpin: 2f, maxSpin: 40f, steadyMaxPower: 0.4f, steadyCapPower: steadyCapPower));

        [TestCase(0f, false)]
        [TestCase(0.29f, false)]
        [TestCase(0.3f, true)]
        [TestCase(2f, true)]
        public void IsArmed_NeedsAPullOutsideTheDeadZone(float pullCm, bool expected)
        {
            Assert.That(Rules().IsArmed(pullCm), Is.EqualTo(expected));
        }

        [TestCase(0f, 0f)]
        [TestCase(0.3f, 0f)]
        [TestCase(1.9f, 0.5f)]
        [TestCase(3.5f, 1f)]
        [TestCase(10f, 1f)]
        public void PullRatio_GoesFromDeadZoneToLongestPull(float pullCm, float expected)
        {
            Assert.That(Rules().PullRatio(pullCm), Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void PullRatio_StaysValid_WhenLongestPullIsInsideTheDeadZone()
        {
            float ratio = Rules(maxDragCm: 0.1f).PullRatio(0.35f);

            Assert.That(ratio, Is.EqualTo(1f).Within(Tolerance));
        }

        [TestCase(-1f, 0f)]
        [TestCase(0f, 0f)]
        [TestCase(0.5f, 0.6156f)]
        [TestCase(1f, 1f)]
        [TestCase(2f, 1f)]
        public void Power_FollowsTheCurveAndStaysInRange(float pullRatio, float expected)
        {
            Assert.That(Rules().Power(pullRatio), Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(0f, 6f)]
        [TestCase(0.5f, 13.5f)]
        [TestCase(1f, 21f)]
        public void Speed_GrowsWithPower(float power, float expected)
        {
            Assert.That(Rules().Speed(power), Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(0f, 2f)]
        [TestCase(1f, 40f)]
        public void Spin_GrowsWithPower(float power, float expected)
        {
            Assert.That(Rules().Spin(power), Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(0f, 0.4f)]
        [TestCase(0.1f, 0.5f)]
        [TestCase(-0.1f, 0.3f)]
        [TestCase(0.5f, 0.6f)]
        [TestCase(-1f, 0f)]
        public void SteadyLimit_AddsTheBonusAndStaysUnderTheCap(float bonus, float expected)
        {
            Assert.That(Rules().SteadyLimit(bonus), Is.EqualTo(expected).Within(Tolerance));
        }

        [TestCase(0f, true)]
        [TestCase(0.4f, true)]
        [TestCase(0.41f, false)]
        [TestCase(1f, false)]
        public void IsSteady_UpToTheLimit(float power, bool expected)
        {
            Assert.That(Rules().IsSteady(power, 0f), Is.EqualTo(expected));
        }

        [Test]
        public void IsSteady_BonusTurnsAWildThrowIntoASteadyOne()
        {
            Assert.That(Rules().IsSteady(0.45f, 0f), Is.False);
            Assert.That(Rules().IsSteady(0.45f, 0.1f), Is.True);
        }

        [Test]
        public void IsSteady_IsNeverTrue_WhenTheLimitIsZero()
        {
            Assert.That(Rules(steadyCapPower: 0f).IsSteady(0f, 0f), Is.False);
            Assert.That(Rules().IsSteady(0f, -1f), Is.False);
        }

        [Test]
        public void Launch_KeepsTheSpeedAndTheAngle()
        {
            Rules().Launch(1f, 1f, out float forward, out float up);

            double speed = Math.Sqrt(forward * forward + up * up);
            double angleDeg = Math.Atan2(up, forward) * 180.0 / Math.PI;
            Assert.That(speed, Is.EqualTo(21.0).Within(0.001));
            Assert.That(angleDeg, Is.EqualTo(30.0).Within(0.001));
        }

        [Test]
        public void Launch_ScalesBothPartsWithThePlanet()
        {
            Rules().Launch(0.5f, 1f, out float forward, out float up);
            Rules().Launch(0.5f, 1.5f, out float scaledForward, out float scaledUp);

            Assert.That(scaledForward, Is.EqualTo(forward * 1.5f).Within(Tolerance));
            Assert.That(scaledUp, Is.EqualTo(up * 1.5f).Within(Tolerance));
        }
    }
}
