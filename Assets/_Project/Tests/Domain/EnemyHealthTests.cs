using NUnit.Framework;

namespace DiceBastion.Domain.Tests
{
    public class EnemyHealthTests
    {
        private const float Tolerance = 0.0001f;

        // Same values as EliteShieldTank.asset.
        private static EnemyHealth ShieldTank() => new EnemyHealth(600f, 0f, new FrontShield(0.5f, 120f));

        private static Hit Area(float amount) => new Hit(amount, DamageType.Area);
        private static Hit Impact(float amount) => new Hit(amount, DamageType.Impact);
        private static Hit Shot(float amount, float? angleDeg) => new Hit(amount, DamageType.Projectile, angleDeg);

        [Test]
        public void Hit_LowersTheHitPoints()
        {
            var enemy = new EnemyHealth(20f);

            HitResult result = enemy.Take(Area(8f));

            Assert.That(enemy.Hp, Is.EqualTo(12f).Within(Tolerance));
            Assert.That(result.HpLost, Is.EqualTo(8f).Within(Tolerance));
            Assert.That(result.Killed, Is.False);
        }

        [Test]
        public void Hit_KillsOnce()
        {
            var enemy = new EnemyHealth(20f);

            Assert.That(enemy.Take(Area(50f)).Killed, Is.True);
            Assert.That(enemy.Hp, Is.EqualTo(0f));
            Assert.That(enemy.IsAlive, Is.False);
            Assert.That(enemy.Take(Area(50f)).Killed, Is.False);
        }

        [TestCase(0f)]
        [TestCase(-5f)]
        public void Hit_WithoutDamageDoesNothing(float amount)
        {
            var enemy = new EnemyHealth(20f, 10f);

            enemy.Take(Area(amount));

            Assert.That(enemy.Hp, Is.EqualTo(20f));
            Assert.That(enemy.Shield, Is.EqualTo(10f));
        }

        [TestCase(0f, 50f)]
        [TestCase(60f, 50f)]
        [TestCase(61f, 100f)]
        [TestCase(180f, 100f)]
        public void FrontShield_HalvesProjectilesInsideItsArc(float angleDeg, float expectedLoss)
        {
            Assert.That(ShieldTank().Take(Shot(100f, angleDeg)).HpLost, Is.EqualTo(expectedLoss).Within(Tolerance));
        }

        [Test]
        public void FrontShield_LetsAreaAndImpactThrough()
        {
            Assert.That(ShieldTank().Take(new Hit(100f, DamageType.Area, 0f)).HpLost, Is.EqualTo(100f).Within(Tolerance));
            Assert.That(ShieldTank().Take(new Hit(100f, DamageType.Impact, 0f)).HpLost, Is.EqualTo(100f).Within(Tolerance));
        }

        [Test]
        public void FrontShield_IgnoresShotsWithoutASide()
        {
            HitResult result = ShieldTank().Take(Shot(100f, null));

            Assert.That(result.HpLost, Is.EqualTo(100f).Within(Tolerance));
            Assert.That(result.FrontShieldHit, Is.False);
        }

        // Same values as CrystalInfantry.asset.
        [Test]
        public void Shield_TakesDamageFirstAndPassesTheRestOn()
        {
            var enemy = new EnemyHealth(20f, 10f);

            HitResult first = enemy.Take(Area(6f));
            HitResult second = enemy.Take(Area(6f));

            Assert.That(first.ShieldAbsorbed, Is.EqualTo(6f).Within(Tolerance));
            Assert.That(first.HpLost, Is.EqualTo(0f));
            Assert.That(first.ShieldBroken, Is.False);
            Assert.That(second.ShieldAbsorbed, Is.EqualTo(4f).Within(Tolerance));
            Assert.That(second.HpLost, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(second.ShieldBroken, Is.True);
        }

        [Test]
        public void RaiseShield_DoesNotAddUp()
        {
            var enemy = new EnemyHealth(20f, 10f);

            Assert.That(enemy.RaiseShield(8f), Is.False);
            Assert.That(enemy.RaiseShield(15f), Is.True);
            Assert.That(enemy.Shield, Is.EqualTo(15f));
            Assert.That(enemy.MaxShield, Is.EqualTo(15f));
        }

        [TestCase(DamageType.Area)]
        [TestCase(DamageType.Projectile)]
        public void Shell_StopsEverythingButImpacts(DamageType type)
        {
            var boss = new EnemyHealth(2400f);
            boss.PutOnShell(300f);

            HitResult result = boss.Take(new Hit(500f, type));

            Assert.That(result.ShellBlocked, Is.EqualTo(500f).Within(Tolerance));
            Assert.That(boss.Shield, Is.EqualTo(300f));
            Assert.That(boss.Hp, Is.EqualTo(2400f));
        }

        [Test]
        public void Shell_BreaksFromImpactsAndThenEveryDamageWorks()
        {
            var boss = new EnemyHealth(2400f);
            boss.PutOnShell(300f);

            Assert.That(boss.Take(Impact(300f)).ShieldBroken, Is.True);
            Assert.That(boss.HasShell, Is.False);
            Assert.That(boss.Take(Area(100f)).HpLost, Is.EqualTo(100f).Within(Tolerance));
        }

        [Test]
        public void Shell_IsNotReplacedByAShieldAura()
        {
            var boss = new EnemyHealth(2400f);
            boss.PutOnShell(5f);

            Assert.That(boss.RaiseShield(50f), Is.False);
        }

        [Test]
        public void HpFloor_StopsOneHitFromSkippingAThreshold()
        {
            var boss = new EnemyHealth(2400f) { HpFloor = 1600f };

            HitResult result = boss.Take(Area(5000f));

            Assert.That(boss.Hp, Is.EqualTo(1600f).Within(Tolerance));
            Assert.That(result.HpLost, Is.EqualTo(800f).Within(Tolerance));
            Assert.That(result.Killed, Is.False);
        }

        [Test]
        public void HpFloor_HoldsUntilItIsLowered()
        {
            var boss = new EnemyHealth(2400f) { HpFloor = 1600f };
            boss.Take(Area(5000f));

            Assert.That(boss.Take(Area(10f)).HpLost, Is.EqualTo(0f));
            boss.HpFloor = 0f;
            Assert.That(boss.Take(Area(5000f)).Killed, Is.True);
        }

        [Test]
        public void Invulnerable_IgnoresEveryHit()
        {
            var boss = new EnemyHealth(2400f, 100f) { Invulnerable = true };

            boss.Take(Impact(5000f));

            Assert.That(boss.Hp, Is.EqualTo(2400f));
            Assert.That(boss.Shield, Is.EqualTo(100f));
        }

        [Test]
        public void Reset_ClearsEverythingFromTheLastLife()
        {
            var enemy = new EnemyHealth(2400f) { HpFloor = 1600f, Invulnerable = true };
            enemy.PutOnShell(300f);

            enemy.Reset(20f, 10f);

            Assert.That(enemy.Hp, Is.EqualTo(20f));
            Assert.That(enemy.MaxShield, Is.EqualTo(10f));
            Assert.That(enemy.HasShell, Is.False);
            Assert.That(enemy.Take(Area(30f)).Killed, Is.True);
        }

        [TestCase(0f, 1f, 0f)]
        [TestCase(1f, 0f, 90f)]
        [TestCase(0f, -1f, 180f)]
        [TestCase(5f, 5f, 45f)]
        public void HitFromSource_MeasuresTheAngleFromTheFront(float toSourceX, float toSourceZ, float expectedDeg)
        {
            Hit hit = Hit.FromSource(10f, DamageType.Projectile, 0f, 1f, toSourceX, toSourceZ);

            Assert.That(hit.AngleDeg.Value, Is.EqualTo(expectedDeg).Within(0.001f));
        }

        [Test]
        public void HitFromSource_HasNoSideWhenTheSourceIsOnTheEnemy()
        {
            Assert.That(Hit.FromSource(10f, DamageType.Projectile, 0f, 1f, 0.005f, 0f).AngleDeg.HasValue, Is.False);
        }
    }
}
