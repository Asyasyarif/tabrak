using System;
using NUnit.Framework;
using RoadCombat.Combat;
using RoadCombat.Core;
using RoadCombat.Gameplay.Input;
using UnityEngine;

namespace RoadCombat.Tests.EditMode
{
    /// <summary>
    /// Pure combat rules (plan §10.1/§10.4, §6.5.1, owner round 13): damage resolver clamp/death-once,
    /// damage stage thresholds, machine gun 12 rounds/s with DPS preserved from 4 dmg / 0.35 s and
    /// no overheat lockout (continuous 60 s hold), special edge detection/cooldown, rocket target
    /// selection cone/range/hysteresis/LOS, fixed-forward aim + crosshair projection math, spread
    /// determinism, fixed-pool reuse and held-fire input semantics (steer stick + other fingers).
    /// </summary>
    public class CombatLogicTests
    {
        private const float Dt = 1f / 60f;

        // ---------------------------------------------------------------- damage resolver

        [Test]
        public void DamageResolver_ClampsHealthAndReportsDeathExactlyOnce()
        {
            var health = new HealthState(100f);

            DamageOutcome first = health.ApplyDamage(40f);
            Assert.That(first.Applied, Is.EqualTo(40f).Within(1e-4f));
            Assert.That(first.Killed, Is.False);
            Assert.That(first.Ignored, Is.False);
            Assert.That(health.Current, Is.EqualTo(60f).Within(1e-4f));
            Assert.That(health.IsAlive, Is.True);

            DamageOutcome killing = health.ApplyDamage(80f);
            Assert.That(killing.Applied, Is.EqualTo(60f).Within(1e-4f));
            Assert.That(killing.Killed, Is.True);
            Assert.That(health.Current, Is.EqualTo(0f));
            Assert.That(health.IsAlive, Is.False);

            DamageOutcome afterDeath = health.ApplyDamage(10f);
            Assert.That(afterDeath.Ignored, Is.True);
            Assert.That(afterDeath.Applied, Is.EqualTo(0f));
            Assert.That(afterDeath.Killed, Is.False);
            Assert.That(health.Current, Is.EqualTo(0f));
        }

        [Test]
        public void DamageResolver_InvulnerableOrNonPositiveAmountIsIgnored()
        {
            var health = new HealthState(100f);

            DamageOutcome invulnerable = health.ApplyDamage(50f, invulnerable: true);
            Assert.That(invulnerable.Ignored, Is.True);
            Assert.That(invulnerable.Killed, Is.False);
            Assert.That(health.Current, Is.EqualTo(100f));

            DamageOutcome zero = health.ApplyDamage(0f);
            Assert.That(zero.Ignored, Is.True);
            Assert.That(zero.Killed, Is.False);

            DamageOutcome negative = health.ApplyDamage(-5f);
            Assert.That(negative.Ignored, Is.True);
            Assert.That(health.Current, Is.EqualTo(100f));
        }

        [Test]
        public void DamageResolver_ResetRestoresFullHealth()
        {
            var health = new HealthState(60f);
            health.ApplyDamage(60f);
            Assert.That(health.IsAlive, Is.False);
            health.Reset();
            Assert.That(health.Current, Is.EqualTo(60f));
            Assert.That(health.IsAlive, Is.True);
            Assert.That(health.Stage, Is.EqualTo(DamageStage.Intact));
        }

        [Test]
        public void DamageStageRules_MatchesPlanThresholdsAtBoundaries()
        {
            Assert.That(DamageStageRules.FromHealth(1.00f), Is.EqualTo(DamageStage.Intact));
            Assert.That(DamageStageRules.FromHealth(0.76f), Is.EqualTo(DamageStage.Intact));
            Assert.That(DamageStageRules.FromHealth(0.75f), Is.EqualTo(DamageStage.Damaged));
            Assert.That(DamageStageRules.FromHealth(0.51f), Is.EqualTo(DamageStage.Damaged));
            Assert.That(DamageStageRules.FromHealth(0.50f), Is.EqualTo(DamageStage.Wrecked));
            Assert.That(DamageStageRules.FromHealth(0.26f), Is.EqualTo(DamageStage.Wrecked));
            Assert.That(DamageStageRules.FromHealth(0.25f), Is.EqualTo(DamageStage.Wrecked));
            Assert.That(DamageStageRules.FromHealth(0.24f), Is.EqualTo(DamageStage.Critical));
            Assert.That(DamageStageRules.FromHealth(0.00f), Is.EqualTo(DamageStage.Critical));
        }

        [Test]
        public void ExplosionDamage_FallsOffLinearlyToEdgeAndZeroOutside()
        {
            Assert.That(DamageResolver.ExplosionDamage(0f, 5f, 22f, 8f), Is.EqualTo(22f).Within(1e-4f));
            Assert.That(DamageResolver.ExplosionDamage(2.5f, 5f, 22f, 8f), Is.EqualTo(15f).Within(1e-4f));
            Assert.That(DamageResolver.ExplosionDamage(5f, 5f, 22f, 8f), Is.EqualTo(0f));
            Assert.That(DamageResolver.ExplosionDamage(9f, 5f, 22f, 8f), Is.EqualTo(0f));
        }

        // ---------------------------------------------------------------- machine gun

        [Test]
        public void MachineGun_FirstShotIsImmediateThenRespectsFireInterval()
        {
            var gun = new MachineGunState();
            MachineGunConfig config = MachineGunConfig.Default;

            // Owner round 13 rate: 0.083 s interval -> 12 rounds/s at the 60 Hz fixed step (5 steps).
            Assert.That(config.fireInterval, Is.InRange(0.08f, 0.1f), "fire interval is 0.08-0.1 s");
            Assert.That(gun.Tick(Dt, true, config), Is.True, "first held tick fires immediately");
            Assert.That(gun.ShotsFired, Is.EqualTo(1));

            // 4 more ticks = 0.0667 s < 0.083 s: still cooling down.
            for (int i = 0; i < 4; i++) Assert.That(gun.Tick(Dt, true, config), Is.False);
            // The 5th tick after the shot lands at 0.0833 s: next shot.
            Assert.That(gun.Tick(Dt, true, config), Is.True);
            Assert.That(gun.ShotsFired, Is.EqualTo(2));

            // 1 second at 60 Hz -> 12 rounds/s.
            var secondGun = new MachineGunState();
            int shotsInOneSecond = 0;
            for (int i = 0; i < 60; i++)
            {
                if (secondGun.Tick(Dt, true, config)) shotsInOneSecond++;
            }
            Assert.That(shotsInOneSecond, Is.EqualTo(12));
        }

        [Test]
        public void MachineGun_DpsMatchesTheLegacyBaseline()
        {
            MachineGunConfig config = MachineGunConfig.Default;
            float legacyDps = 4f / 0.35f;                 // 11.4286 DPS (plan §10.3 sheet)
            float newDps = config.damage / config.fireInterval;
            Assert.That(newDps, Is.EqualTo(legacyDps).Within(0.35f), "new DPS stays close to 4 dmg / 0.35 s");
            Assert.That(config.damage, Is.LessThan(4f), "damage per shot scaled down for the higher rate");
            Assert.That(config.damage, Is.EqualTo(0.95f).Within(1e-4f));
        }

        [Test]
        public void MachineGun_DoesNotFireWhenNotHeld_AndCoolsDown()
        {
            var gun = new MachineGunState();
            MachineGunConfig config = MachineGunConfig.Default;
            for (int i = 0; i < 30; i++) gun.Tick(Dt, true, config);
            float heated = gun.Heat01;
            Assert.That(heated, Is.GreaterThan(0f));

            float heatBefore = gun.Heat01;
            int shotsBefore = gun.ShotsFired;
            for (int i = 0; i < 60; i++) Assert.That(gun.Tick(Dt, false, config), Is.False);
            Assert.That(gun.ShotsFired, Is.EqualTo(shotsBefore));
            Assert.That(gun.Heat01, Is.LessThan(heatBefore));
        }

        [Test]
        public void MachineGun_HeldFireNeverLocksOut_ContinuousFor60Seconds()
        {
            // Owner round 13 (supersedes MachineGun_OverheatsAfterSustainedFire_LocksOutThenRecovers):
            // holding Fire fires for as long as it is held, forever. Heat is cosmetic only.
            var gun = new MachineGunState();
            MachineGunConfig config = MachineGunConfig.Default;

            int totalTicks = 60 * 60; // 60 s at the 60 Hz fixed step
            int lastShotTick = -1;
            int maxGapTicks = 0;
            int gap = 0;
            for (int tick = 0; tick < totalTicks; tick++)
            {
                if (gun.Tick(Dt, true, config))
                {
                    if (lastShotTick >= 0) maxGapTicks = Mathf.Max(maxGapTicks, tick - lastShotTick);
                    lastShotTick = tick;
                    gap = 0;
                }
                else
                {
                    gap++;
                }
            }

            Assert.That(gun.ShotsFired, Is.InRange(700, 730), "12 rounds/s over 60 s (about 720 shots)");
            Assert.That(maxGapTicks, Is.LessThanOrEqualTo(6), "no lockout gap: at most one fire interval between shots");
            Assert.That(lastShotTick, Is.GreaterThanOrEqualTo(totalTicks - 6), "still firing at the end of the 60 s hold");
            Assert.That(gun.Heat01, Is.LessThanOrEqualTo(1f), "heat stays clamped and never blocks fire");
        }

        [Test]
        public void MachineGun_HeatIsCosmetic_KeepsFiringAtFullHeat()
        {
            var gun = new MachineGunState();
            MachineGunConfig config = MachineGunConfig.Default;

            // Drive heat into its 1.0 ceiling band (about 6 s of held fire) and keep holding. Heat
            // oscillates inside one fire interval (cools between shots) so compare the band.
            for (int i = 0; i < 600; i++) gun.Tick(Dt, true, config);
            Assert.That(gun.Heat01, Is.InRange(0.95f, 1f), "heat sits at the cosmetic ceiling band");

            int before = gun.ShotsFired;
            // 30 s more at full heat: still 12 rounds/s, no lockout.
            for (int i = 0; i < 1800; i++) gun.Tick(Dt, true, config);
            Assert.That(gun.ShotsFired - before, Is.InRange(350, 370), "full heat does not slow or stop firing");
        }

        // ---------------------------------------------------------------- special

        [Test]
        public void Special_OneActivationPerPress_HoldDoesNotRepeat()
        {
            var special = new SpecialAbilityState();
            RocketConfig config = RocketConfig.Default;

            Assert.That(special.Tick(Dt, true, config), Is.True);
            Assert.That(special.Activations, Is.EqualTo(1));
            for (int i = 0; i < 120; i++) Assert.That(special.Tick(Dt, true, config), Is.False);
            Assert.That(special.Activations, Is.EqualTo(1));
        }

        [Test]
        public void Special_RespectsCooldownAndNeedsNewPress()
        {
            var special = new SpecialAbilityState();
            RocketConfig config = RocketConfig.Default; // 6 s cooldown

            Assert.That(special.Tick(Dt, true, config), Is.True);
            Assert.That(special.Tick(Dt, false, config), Is.False);

            // Press again after 1 s: still on cooldown, swallowed, no activation.
            for (int i = 0; i < 59; i++) special.Tick(Dt, false, config);
            Assert.That(special.Tick(Dt, true, config), Is.False);
            Assert.That(special.Activations, Is.EqualTo(1));
            special.Tick(Dt, false, config);

            // Total elapsed now ~1.02 s. Step to 5.9 s: a press is still rejected.
            int remainingToFiveNine = Mathf.RoundToInt((5.9f - 1.02f) * 60f);
            for (int i = 0; i < remainingToFiveNine; i++) special.Tick(Dt, false, config);
            Assert.That(special.Tick(Dt, true, config), Is.False, "not ready before 6 s");
            special.Tick(Dt, false, config);

            // Push past 6 s and press: activates again.
            for (int i = 0; i < 10; i++) special.Tick(Dt, false, config);
            Assert.That(special.Tick(Dt, true, config), Is.True);
            Assert.That(special.Activations, Is.EqualTo(2));
        }

        [Test]
        public void Special_NotAllowedTracksPressEdgeButDoesNotActivate()
        {
            var special = new SpecialAbilityState();
            RocketConfig config = RocketConfig.Default;

            Assert.That(special.Tick(Dt, true, config, allowed: false), Is.False);
            Assert.That(special.Activations, Is.EqualTo(0));
            Assert.That(special.CooldownRemaining, Is.EqualTo(0f));

            // Holding while disabled does not auto-fire when re-enabled: a fresh press is required.
            Assert.That(special.Tick(Dt, true, config, allowed: true), Is.False);
            special.Tick(Dt, false, config);
            Assert.That(special.Tick(Dt, true, config, allowed: true), Is.True);
        }

        // ---------------------------------------------------------------- targeting

        private static readonly Func<Vector3, Vector3, bool> AlwaysVisible = (_, _) => true;

        private static TargetCandidate Candidate(int id, Vector3 position, bool alive = true, int team = 1)
        {
            return new TargetCandidate(id, position, alive, team);
        }

        [Test]
        public void Targeting_ChoosesNearestLivingEnemyInConeAndRange()
        {
            TargetingConfig config = TargetingConfig.Default;
            var candidates = new[]
            {
                Candidate(1, new Vector3(0f, 0f, 20f)),
                Candidate(2, new Vector3(0f, 0f, 10f)),
                Candidate(3, new Vector3(0f, 0f, -5f)),      // behind
                Candidate(4, new Vector3(30f, 0f, 5f)),      // outside 45 deg cone
                Candidate(5, new Vector3(0f, 0f, 6f), false), // dead
                Candidate(6, new Vector3(0f, 0f, 7f), true, 0), // same team
            };

            int lockId = TargetingMath.SelectTarget(
                Vector3.zero, Vector3.forward, candidates, candidates.Length, config, 0, 0, AlwaysVisible);

            Assert.That(lockId, Is.EqualTo(2));
        }

        [Test]
        public void Targeting_SkipsCandidatesBlockedByLineOfSight()
        {
            TargetingConfig config = TargetingConfig.Default;
            var candidates = new[]
            {
                Candidate(1, new Vector3(0f, 0f, 10f)),
                Candidate(2, new Vector3(0f, 0f, 20f)),
            };

            int lockId = TargetingMath.SelectTarget(
                Vector3.zero, Vector3.forward, candidates, candidates.Length, config, 0, 0,
                (from, to) => to.z > 15f);

            Assert.That(lockId, Is.EqualTo(2));

            int none = TargetingMath.SelectTarget(
                Vector3.zero, Vector3.forward, candidates, candidates.Length, config, 0, 0,
                (from, to) => false);
            Assert.That(none, Is.EqualTo(0));
        }

        [Test]
        public void Targeting_RangeBoundaryIsInclusive()
        {
            TargetingConfig config = TargetingConfig.Default; // range 35
            var atRange = new[] { Candidate(1, new Vector3(0f, 0f, 35f)) };
            var outside = new[] { Candidate(1, new Vector3(0f, 0f, 35.1f)) };

            Assert.That(TargetingMath.SelectTarget(Vector3.zero, Vector3.forward, atRange, 1, config, 0, 0, AlwaysVisible), Is.EqualTo(1));
            Assert.That(TargetingMath.SelectTarget(Vector3.zero, Vector3.forward, outside, 1, config, 0, 0, AlwaysVisible), Is.EqualTo(0));
        }

        [Test]
        public void Targeting_Hysteresis_KeepsCurrentLockEvenWhenCloserTargetAppears()
        {
            TargetingConfig config = TargetingConfig.Default; // cone 45, keep cone 65
            // Locked target id 1 sits at ~50 deg (outside the fresh cone, inside the keep cone).
            var candidates = new[]
            {
                Candidate(1, new Vector3(15.3f, 0f, 12.85f)),
                Candidate(2, new Vector3(0f, 0f, 8f)),
            };

            // Without a current lock only id 2 is inside the 45 deg cone.
            Assert.That(TargetingMath.SelectTarget(Vector3.zero, Vector3.forward, candidates, 2, config, 0, 0, AlwaysVisible), Is.EqualTo(2));
            // With id 1 locked, hysteresis keeps it despite the closer target 2.
            Assert.That(TargetingMath.SelectTarget(Vector3.zero, Vector3.forward, candidates, 2, config, 0, 1, AlwaysVisible), Is.EqualTo(1));
        }

        [Test]
        public void Targeting_Hysteresis_DropsLockOutsideKeepRangeOrWhenLosLost()
        {
            TargetingConfig config = TargetingConfig.Default; // range 35 + 5 keep = 40, cone 45 + 20 keep = 65
            var far = new[]
            {
                Candidate(1, new Vector3(0f, 0f, 41f)),
                Candidate(2, new Vector3(0f, 0f, 12f)),
            };
            Assert.That(TargetingMath.SelectTarget(Vector3.zero, Vector3.forward, far, 2, config, 0, 1, AlwaysVisible), Is.EqualTo(2));

            var near = new[]
            {
                Candidate(1, new Vector3(0f, 0f, 10f)),
                Candidate(2, new Vector3(0f, 0f, 14f)),
            };
            int switched = TargetingMath.SelectTarget(
                Vector3.zero, Vector3.forward, near, 2, config, 0, 1,
                (from, to) => Mathf.Abs(to.z - 10f) > 0.01f);
            Assert.That(switched, Is.EqualTo(2), "LOS loss drops the lock and reacquires");
        }

        // ---------------------------------------------------------------- spread + pools

        [Test]
        public void AimMath_ApplySpreadIsBoundedAndDeterministic()
        {
            Vector3 forward = Vector3.forward;
            var rngA = new XorShift32(12345u);
            var rngB = new XorShift32(12345u);
            const float spread = 1.2f;

            for (int i = 0; i < 500; i++)
            {
                Vector3 a = AimMath.ApplySpread(forward, spread, ref rngA);
                Vector3 b = AimMath.ApplySpread(forward, spread, ref rngB);
                Assert.That(Vector3.Angle(a, b), Is.LessThan(1e-4f), "same seed yields same spread");
                Assert.That(Vector3.Angle(forward, a), Is.LessThanOrEqualTo(spread + 0.01f));
                Assert.That(a.magnitude, Is.EqualTo(1f).Within(1e-4f));
            }

            var zeroRng = new XorShift32(7u);
            Vector3 noSpread = AimMath.ApplySpread(new Vector3(1f, 0f, 0f), 0f, ref zeroRng);
            Assert.That(Vector3.Angle(noSpread, Vector3.right), Is.LessThan(1e-4f));
        }

        [Test]
        public void AimMath_GunDirection_PitchesDownAboutRightAxisAndFollowsVehicleRotation()
        {
            MachineGunConfig config = MachineGunConfig.Default;
            Assert.That(config.gunPitchDegrees, Is.EqualTo(1.5f).Within(1e-4f), "default downward gun pitch is 1.5 degrees");

            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;
            Vector3 level = AimMath.GunDirection(forward, right, 0f);
            Assert.That(Vector3.Angle(level, forward), Is.LessThan(1e-4f), "zero pitch is vehicle forward");

            Vector3 pitched = AimMath.GunDirection(forward, right, config.gunPitchDegrees);
            Assert.That(Vector3.Angle(pitched, forward), Is.EqualTo(config.gunPitchDegrees).Within(1e-3f), "pitch angle is exact");
            Assert.That(pitched.y, Is.LessThan(0f), "positive pitch tilts the gun line downward");
            Assert.That(Mathf.Abs(pitched.x), Is.LessThan(1e-5f), "rotation is about the vehicle right axis");
            Assert.That(pitched.magnitude, Is.EqualTo(1f).Within(1e-4f));

            // Vehicle pitched and rolled: the gun line rotates with the car and stays perpendicular
            // to its right axis (so it follows both pitch and roll, no world-space down bias).
            Quaternion chassis = Quaternion.Euler(-8f, 20f, 12f);
            Vector3 tiltedForward = chassis * Vector3.forward;
            Vector3 tiltedRight = chassis * Vector3.right;
            Vector3 aimed = AimMath.GunDirection(tiltedForward, tiltedRight, config.gunPitchDegrees);
            Assert.That(Vector3.Angle(aimed, tiltedForward), Is.EqualTo(config.gunPitchDegrees).Within(1e-3f));
            Assert.That(Mathf.Abs(Vector3.Dot(aimed, tiltedRight)), Is.LessThan(1e-4f), "stays in the vehicle's forward/up plane");
            Vector3 chassisLocal = Quaternion.Inverse(chassis) * aimed;
            float expectedSin = Mathf.Sin(config.gunPitchDegrees * Mathf.Deg2Rad);
            float expectedCos = Mathf.Cos(config.gunPitchDegrees * Mathf.Deg2Rad);
            Assert.That(chassisLocal.y, Is.EqualTo(-expectedSin).Within(1e-4f), "downward relative to the chassis, following its pitch/roll");
            Assert.That(chassisLocal.z, Is.EqualTo(expectedCos).Within(1e-4f));
            Assert.That(Mathf.Abs(chassisLocal.x), Is.LessThan(1e-4f));
        }

        [Test]
        public void FixedPool_PrewarmsFixedCapacityAndReusesWithoutGrowth()
        {
            int created = 0;
            var pool = new FixedPool<object>(4, () => { created++; return new object(); });

            Assert.That(created, Is.EqualTo(4), "prewarmed at construction");
            Assert.That(pool.Capacity, Is.EqualTo(4));

            var seen = new object[4];
            for (int i = 0; i < 4; i++) seen[i] = pool.Next();
            Assert.That(created, Is.EqualTo(4));

            for (int round = 0; round < 25; round++)
            {
                for (int i = 0; i < 4; i++)
                {
                    Assert.That(ReferenceEquals(pool.Next(), seen[i]), Is.True, "round-robin reuse");
                }
            }
            Assert.That(created, Is.EqualTo(4), "never grows after warmup");
        }

        [Test]
        public void CombatFeedback_RaisesHitAndShakeEvents()
        {
            var feedback = new CombatFeedback();
            Vector3 hitPoint = Vector3.zero;
            bool killed = false;
            Vector3 shakePoint = Vector3.zero;
            float amplitude = 0f;
            feedback.HitConfirmed += (point, isKilled) => { hitPoint = point; killed = isKilled; };
            feedback.ShakeRequested += (point, amp) => { shakePoint = point; amplitude = amp; };

            feedback.RaiseHit(new Vector3(1f, 2f, 3f), true);
            feedback.RaiseShake(new Vector3(4f, 5f, 6f), 0.75f);

            Assert.That(hitPoint, Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(killed, Is.True);
            Assert.That(shakePoint, Is.EqualTo(new Vector3(4f, 5f, 6f)));
            Assert.That(amplitude, Is.EqualTo(0.75f).Within(1e-4f));
        }

        // ---------------------------------------------------------------- crosshair aim math

        [Test]
        public void AimMath_ResolveAimPoint_UsesHitPointOrMaxRangeAlongGunLine()
        {
            Vector3 muzzle = new Vector3(0f, 1f, 2f);
            Vector3 forward = Vector3.forward;

            Vector3 aimAtHit = AimMath.ResolveAimPoint(muzzle, forward, 35f, true, new Vector3(0.2f, 1f, 12f));
            Assert.That(aimAtHit, Is.EqualTo(new Vector3(0.2f, 1f, 12f)), "first hit is the aim point");

            Vector3 aimAtRange = AimMath.ResolveAimPoint(muzzle, forward, 35f, false, Vector3.zero);
            Assert.That((aimAtRange - new Vector3(0f, 1f, 37f)).magnitude, Is.LessThan(1e-4f), "no hit -> muzzle + forward * range");
            Assert.That((aimAtRange - muzzle).magnitude, Is.EqualTo(35f).Within(1e-4f));

            Vector3 aimDown = AimMath.ResolveAimPoint(Vector3.zero, new Vector3(0f, -1f, 0f), 10f, false, Vector3.zero);
            Assert.That((aimDown - new Vector3(0f, -10f, 0f)).magnitude, Is.LessThan(1e-4f));
        }

        [Test]
        public void AimMath_WorldAimToViewport_HidesBehindCameraAndClampsOffScreen()
        {
            Assert.That(AimMath.WorldAimToViewport(new Vector3(0.5f, 0.5f, -1f), 0.04f, out _), Is.False, "behind camera -> hidden");
            Assert.That(AimMath.WorldAimToViewport(new Vector3(0.5f, 0.5f, 0f), 0.04f, out _), Is.False, "at/behind the camera plane -> hidden");
            Assert.That(AimMath.WorldAimToViewport(new Vector3(float.NaN, 0.5f, 5f), 0.04f, out _), Is.False, "NaN -> hidden");

            Assert.That(AimMath.WorldAimToViewport(new Vector3(0.5f, 0.5f, 5f), 0.04f, out Vector2 centre), Is.True);
            Assert.That(centre.x, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(centre.y, Is.EqualTo(0.5f).Within(1e-5f));

            Assert.That(AimMath.WorldAimToViewport(new Vector3(1.4f, -0.2f, 5f), 0.04f, out Vector2 clamped), Is.True);
            Assert.That(clamped.x, Is.EqualTo(0.96f).Within(1e-5f), "off-screen right clamps to 1 - margin");
            Assert.That(clamped.y, Is.EqualTo(0.04f).Within(1e-5f), "off-screen below clamps to margin");
        }

        [Test]
        public void AimMath_SmoothViewport_ConvergesMonotonicallyWithoutOvershoot()
        {
            Vector2 target = new Vector2(0.8f, 0.2f);
            Vector2 current = new Vector2(0.5f, 0.5f);
            float previousDistance = (target - current).magnitude;
            for (int i = 0; i < 60; i++)
            {
                Vector2 next = AimMath.SmoothViewport(current, target, Dt, 26f);
                float distance = (target - next).magnitude;
                Assert.That(distance, Is.LessThanOrEqualTo(previousDistance), "converges monotonically (no divergence)");
                Assert.That(next.x, Is.LessThanOrEqualTo(target.x), "no overshoot");
                Assert.That(next.y, Is.GreaterThanOrEqualTo(target.y));
                current = next;
                previousDistance = distance;
            }
            Assert.That(current.x, Is.EqualTo(target.x).Within(1e-3f));
            Assert.That(current.y, Is.EqualTo(target.y).Within(1e-3f));

            // Frame-rate independence: one 1/30 s step equals two 1/60 s steps.
            Vector2 start = new Vector2(0.2f, 0.9f);
            Vector2 coarse = AimMath.SmoothViewport(start, target, Dt * 2f, 26f);
            Vector2 fine = AimMath.SmoothViewport(AimMath.SmoothViewport(start, target, Dt, 26f), target, Dt, 26f);
            Assert.That((coarse - fine).magnitude, Is.LessThan(1e-5f));
        }

        [Test]
        public void AimMath_DecayKick_ReturnsToZeroLinearly()
        {
            float kick = 1f;
            kick = AimMath.DecayKick(kick, 0.05f, 0.1f);
            Assert.That(kick, Is.EqualTo(0.5f).Within(1e-4f));
            kick = AimMath.DecayKick(kick, 0.5f, 0.1f);
            Assert.That(kick, Is.EqualTo(0f));
            Assert.That(AimMath.DecayKick(1f, 0f, 0.1f), Is.EqualTo(1f), "zero dt holds the kick");
        }

        // ---------------------------------------------------------------- hold-to-fire input path

        [Test]
        public void TouchInput_HoldingFireWithSteerStickAndOtherFingers_StaysHeld()
        {
            // Owner round 13: verify the hold itself. Fire held by one finger while the other thumb
            // owns the steer stick, extra fingers press/release elsewhere, drifting off the Fire rect
            // never releases (TouchControlButton only reacts to pointer up).
            var state = new TouchInputState();
            state.Press(TouchControl.Fire, 2);
            state.SetStick(1, 0.7f, 0.9f, 0f);
            state.Press(TouchControl.Special, 3);
            state.Release(TouchControl.Special, 3);
            state.Press(TouchControl.SteerLeft, 4);
            state.Release(TouchControl.SteerLeft, 4);

            Assert.That(state.IsHeld(TouchControl.Fire), Is.True, "Fire stays held while the other thumb steers");
            Assert.That(state.Steer, Is.EqualTo(0.7f).Within(1e-4f));
            Assert.That(state.StickThrottle, Is.EqualTo(0.9f).Within(1e-4f));
            Assert.That(state.Compose().FireHeld, Is.True);

            // A second finger landing on Fire and lifting must not release the first finger's hold.
            state.Press(TouchControl.Fire, 9);
            state.Release(TouchControl.Fire, 9);
            Assert.That(state.IsHeld(TouchControl.Fire), Is.True, "extra finger on Fire keeps the original hold");
            Assert.That(state.Compose().FireHeld, Is.True);

            // Other pointer cancellations / releases never touch Fire.
            state.ReleasePointer(1);
            Assert.That(state.IsHeld(TouchControl.Fire), Is.True, "releasing the steer finger keeps Fire held");

            // Only lifting the owning pointer releases Fire.
            state.Release(TouchControl.Fire, 2);
            Assert.That(state.IsHeld(TouchControl.Fire), Is.False);
            Assert.That(state.Compose().FireHeld, Is.False);
        }
    }
}
