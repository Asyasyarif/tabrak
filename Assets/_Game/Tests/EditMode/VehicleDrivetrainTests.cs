using NUnit.Framework;
using UnityEngine;
using RoadCombat.Vehicles;

namespace RoadCombat.Tests.EditMode
{
    public sealed class VehicleDrivetrainTests
    {
        [Test]
        public void CustomLateralCompoundControlsGripAtPeakSlip()
        {
            var curve = AnimationCurve.Linear(0f, 0f, 1f, 0.5f);
            float force = SuspensionMath.SlipLateralForce(1f, 1f, -5000f, 2000f, 45f, 0.8f, curve);
            Assert.That(force, Is.EqualTo(-1000f).Within(0.01f));
        }

        [Test]
        public void LimitedSlip_UnloadedWheelSpinsUpAndCouplesFromRest()
        {
            var drive = new VehicleDrivetrain();
            var settings = new DriveSettings { differential = DifferentialMode.LimitedSlip };
            drive.SetContact(1, false);
            for (int tick = 0; tick < 8; tick++)
            {
                drive.BeginStep(settings, 0f, 30f, 3, 0.02f);
                drive.FreeSpin(1, 0.35f, 2000f);
            }
            Assert.That(drive.AngularSpeed(1), Is.GreaterThan(4f));
            Assert.That(drive.Solve(0, 0f, 0.35f, 300f, 5000f, 2000f, false, false, false), Is.GreaterThan(0f));
        }

        [Test]
        public void AirborneWheelKeepsMomentumAndTransmissionIgnoresAirSpeed()
        {
            var drive = new VehicleDrivetrain();
            var settings = new DriveSettings();
            drive.BeginStep(settings, 2f, 30f, 4, 0.02f);
            float force = drive.Solve(0, 2f, 0.4f, 300f, 200f, 2000f, false, false, false);
            Assert.That(force, Is.InRange(0f, 200f));
            drive.Commit(0, force);
            float spin = drive.AngularSpeed(0);
            Assert.That(spin, Is.GreaterThan(5f));
            drive.SetContact(0, false);
            drive.SetContact(1, false);
            drive.FreeSpin(0, 0.4f, 2000f);
            drive.BeginStep(settings, 28f, 30f, 0, 0.02f);
            Assert.That(drive.AngularSpeed(0), Is.EqualTo(spin));
            Assert.That(drive.Gear, Is.EqualTo(1));
            drive.BeginStep(settings, 28f, 30f, 4, 0.02f);
            Assert.That(drive.Gear, Is.GreaterThan(1));
        }

        [Test]
        public void AbsPreventsFrontLockWithoutReleasingRearHandbrake()
        {
            var drive = new VehicleDrivetrain();
            var settings = new DriveSettings { abs = 1f };
            drive.BeginStep(settings, 10f, 30f, 4, 0.02f);
            float front = drive.Solve(0, 10f, 0.4f, 300f, 1500f, -9000f, true, false, false);
            drive.Commit(0, front);
            Assert.That(front, Is.LessThan(0f));
            Assert.That(drive.AngularSpeed(0), Is.GreaterThan(0f));
            Assert.That(drive.Solve(2, 10f, 0.4f, 300f, 1500f, -9000f, true, false, false), Is.Zero);
            float rear = drive.Solve(2, 10f, 0.4f, 300f, 1500f, 0f, false, false, true);
            drive.Commit(2, rear);
            Assert.That(rear, Is.LessThan(0f));
            Assert.That(drive.AngularSpeed(2), Is.Zero);
        }

        [Test]
        public void TractionBrakeRestoresTorqueWithOneWheelLifted()
        {
            var drive = new VehicleDrivetrain();
            var settings = new DriveSettings { differential = DifferentialMode.Open };
            drive.SetContact(1, false);
            drive.BeginStep(settings, 2f, 30f, 3, 0.02f);
            Assert.That(drive.Solve(0, 2f, 0.4f, 300f, 5000f, 1500f, false, false, false), Is.Zero);
            settings.differential = DifferentialMode.TractionBrake;
            drive.BeginStep(settings, 2f, 30f, 3, 0.02f);
            Assert.That(drive.Solve(0, 2f, 0.4f, 300f, 5000f, 1500f, false, false, false), Is.GreaterThan(0f));
        }

        [Test]
        public void TractionControlCutsQuicklyThenRecoversGradually()
        {
            var drive = new VehicleDrivetrain();
            var settings = new DriveSettings { tractionControl = 1f };
            drive.BeginStep(settings, 2f, 30f, 4, 0.02f);
            drive.Commit(0, drive.Solve(0, 2f, 0.4f, 300f, 100f, 2000f, false, false, false));
            drive.BeginStep(settings, 2f, 30f, 4, 0.02f);
            float cut = drive.PowerFraction;
            Assert.That(cut, Is.LessThan(0.5f));
            drive.Commit(0, drive.Solve(0, 2f, 0.4f, 300f, 5000f, 0f, false, true, false));
            drive.BeginStep(settings, 2f, 30f, 4, 0.02f);
            Assert.That(drive.PowerFraction, Is.GreaterThan(cut).And.LessThan(1f));
        }

        [Test]
        public void RuntimeGripCurveIsIndependentAndRejectsInvalidGrip()
        {
            var profile = new DriveSettings();
            var copy = profile.DeepCopy();
            copy.slidingGrip.AddKey(0.5f, -1f);
            Assert.That(copy.IsValid(), Is.False);
            Assert.That(profile.IsValid(), Is.True);
        }
    }
}
