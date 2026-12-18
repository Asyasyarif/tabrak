using NUnit.Framework;
using RoadCombat.Gameplay.Input;

namespace RoadCombat.Tests.EditMode
{
    public class TouchInputStateTests
    {
        [Test]
        public void BothPedalsRequireDeliberateThrottleForHandbrake()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Brake, 1);
            Assert.That(state.Compose(true).HandbrakeHeld, Is.False);
            state.Press(TouchControl.Accelerate, 2);
            var frame = state.Compose();
            Assert.That(frame.HandbrakeHeld, Is.True);
            Assert.That(frame.Throttle, Is.Zero);
            state.ReleasePointer(2);
            Assert.That(state.Compose().HandbrakeHeld, Is.False);
        }

        [Test]
        public void TouchInputState_WhenNothingHeld_ComposesNeutral()
        {
            var state = new TouchInputState();

            var frame = state.Compose();

            Assert.That(frame.Steer, Is.EqualTo(0f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));
            Assert.That(frame.Brake, Is.EqualTo(0f));
            Assert.That(frame.FireHeld, Is.False);
            Assert.That(frame.SpecialPressed, Is.False);
            Assert.That(frame.RecoverPressed, Is.False);
            Assert.That(state.ActivePointerCount, Is.EqualTo(0));
        }

        [Test]
        public void TouchInputState_WhenThreePointersHoldDifferentControls_ComposesSimultaneousInput()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.SteerLeft, 1);
            state.Press(TouchControl.Accelerate, 2);
            state.Press(TouchControl.Fire, 3);

            var frame = state.Compose();

            Assert.That(frame.Steer, Is.EqualTo(-1f));
            Assert.That(frame.Throttle, Is.EqualTo(1f));
            Assert.That(frame.Brake, Is.EqualTo(0f));
            Assert.That(frame.FireHeld, Is.True);
            Assert.That(state.IsHeld(TouchControl.SteerLeft), Is.True);
            Assert.That(state.IsHeld(TouchControl.Accelerate), Is.True);
            Assert.That(state.IsHeld(TouchControl.Fire), Is.True);
            Assert.That(state.ActivePointerCount, Is.EqualTo(3));
        }

        [Test]
        public void TouchInputState_WhenSteerRightHeld_SteersRight()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.SteerRight, 1);

            Assert.That(state.Compose().Steer, Is.EqualTo(1f));
        }

        [Test]
        public void TouchInputState_WhenBothSteerButtonsHeld_SteerIsNeutral()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.SteerLeft, 1);
            state.Press(TouchControl.SteerRight, 2);

            Assert.That(state.Compose().Steer, Is.EqualTo(0f));
        }

        [Test]
        public void TouchInputState_WhenOneSteerButtonReleased_SteersWithRemainingButton()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.SteerLeft, 1);
            state.Press(TouchControl.SteerRight, 2);

            state.Release(TouchControl.SteerLeft, 1);

            Assert.That(state.Compose().Steer, Is.EqualTo(1f));
        }

        [Test]
        public void TouchInputState_WhenBrakeAndAccelerateHeld_BrakeOverridesThrottle()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Accelerate, 1);
            state.Press(TouchControl.Brake, 2);

            var frame = state.Compose();

            Assert.That(frame.Brake, Is.EqualTo(1f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));
        }

        [Test]
        public void TouchInputState_WhenBrakingWithAutoAccelerate_ThrottleIsZero()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Brake, 1);

            var frame = state.Compose(autoAccelerate: true);

            Assert.That(frame.Brake, Is.EqualTo(1f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));
        }

        [Test]
        public void TouchInputState_WhenAutoAccelerateEnabledAndNoBrake_ThrottleIsOne()
        {
            var state = new TouchInputState();

            var frame = state.Compose(autoAccelerate: true);

            Assert.That(frame.Throttle, Is.EqualTo(1f));
            Assert.That(frame.Brake, Is.EqualTo(0f));
        }

        [Test]
        public void TouchInputState_WhenBrakeReleasedWithAutoAccelerate_ThrottleResumes()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Brake, 1);
            state.Release(TouchControl.Brake, 1);

            Assert.That(state.Compose(autoAccelerate: true).Throttle, Is.EqualTo(1f));
        }

        [Test]
        public void TouchInputState_WhenAccelerateHeldWithoutAutoAccelerate_ThrottleIsOne()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Accelerate, 1);

            Assert.That(state.Compose(autoAccelerate: false).Throttle, Is.EqualTo(1f));
        }

        [Test]
        public void TouchInputState_WhenSamePointerPressesControlTwice_StaysHeldOnce()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Fire, 7);
            state.Press(TouchControl.Fire, 7);

            Assert.That(state.ActivePointerCount, Is.EqualTo(1));
            Assert.That(state.IsHeld(TouchControl.Fire), Is.True);

            state.Release(TouchControl.Fire, 7);

            Assert.That(state.IsHeld(TouchControl.Fire), Is.False);
            Assert.That(state.ActivePointerCount, Is.EqualTo(0));
        }

        [Test]
        public void TouchInputState_WhenReleaseRepeatedOrUnknown_StaysClear()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Fire, 3);

            state.Release(TouchControl.Fire, 3);
            state.Release(TouchControl.Fire, 3);
            state.Release(TouchControl.Fire, 99);
            state.ReleasePointer(1234);

            Assert.That(state.IsHeld(TouchControl.Fire), Is.False);
            Assert.That(state.ActivePointerCount, Is.EqualTo(0));
        }

        [Test]
        public void TouchInputState_WhenTwoPointersShareControl_ReleaseKeepsOtherPointerHeld()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Fire, 1);
            state.Press(TouchControl.Fire, 2);

            state.Release(TouchControl.Fire, 1);

            Assert.That(state.IsHeld(TouchControl.Fire), Is.True);
            Assert.That(state.Compose().FireHeld, Is.True);
            Assert.That(state.ActivePointerCount, Is.EqualTo(1));

            state.Release(TouchControl.Fire, 2);

            Assert.That(state.IsHeld(TouchControl.Fire), Is.False);
        }

        [Test]
        public void TouchInputState_WhenPointerCancelled_RemovesPointerFromAllControlsOnly()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.SteerRight, 5);
            state.Press(TouchControl.Fire, 5);
            state.Press(TouchControl.Accelerate, 6);

            state.ReleasePointer(5);

            Assert.That(state.IsHeld(TouchControl.SteerRight), Is.False);
            Assert.That(state.IsHeld(TouchControl.Fire), Is.False);
            Assert.That(state.IsHeld(TouchControl.Accelerate), Is.True);
            Assert.That(state.ActivePointerCount, Is.EqualTo(1));
        }

        [Test]
        public void TouchInputState_WhenCancelAll_ClearsHeldControls()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.SteerLeft, 1);
            state.Press(TouchControl.Accelerate, 2);
            state.Press(TouchControl.Fire, 3);

            state.CancelAll();

            Assert.That(state.IsHeld(TouchControl.SteerLeft), Is.False);
            Assert.That(state.IsHeld(TouchControl.Accelerate), Is.False);
            Assert.That(state.IsHeld(TouchControl.Fire), Is.False);
            Assert.That(state.ActivePointerCount, Is.EqualTo(0));
            Assert.That(state.Compose().Throttle, Is.EqualTo(0f));
        }

        [Test]
        public void TouchInputState_WhenCancelAll_ClearsPendingSpecialAndRecoverEdges()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Special, 1);
            state.Press(TouchControl.Recover, 2);

            state.CancelAll();
            var frame = state.Compose();

            Assert.That(frame.SpecialPressed, Is.False);
            Assert.That(frame.RecoverPressed, Is.False);
        }

        [Test]
        public void TouchInputState_WhenSpecialPressed_EdgeReportedOncePerCompose()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Special, 1);

            Assert.That(state.Compose().SpecialPressed, Is.True);
            Assert.That(state.Compose().SpecialPressed, Is.False);
            Assert.That(state.Compose().SpecialPressed, Is.False);
        }

        [Test]
        public void TouchInputState_WhenSpecialReleasedAndPressedAgain_EdgeReportedAgain()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Special, 1);
            Assert.That(state.Compose().SpecialPressed, Is.True);

            state.Release(TouchControl.Special, 1);
            state.Press(TouchControl.Special, 1);

            Assert.That(state.Compose().SpecialPressed, Is.True);
            Assert.That(state.Compose().SpecialPressed, Is.False);
        }

        [Test]
        public void TouchInputState_WhenTwoPointersPressHeldSpecial_EdgeNotRetriggered()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Special, 1);
            Assert.That(state.Compose().SpecialPressed, Is.True);

            state.Press(TouchControl.Special, 2);

            Assert.That(state.Compose().SpecialPressed, Is.False);
        }

        [Test]
        public void TouchInputState_WhenRecoverPressed_EdgeReportedOncePerCompose()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Recover, 1);

            Assert.That(state.Compose().RecoverPressed, Is.True);
            Assert.That(state.Compose().RecoverPressed, Is.False);
        }

        [Test]
        public void TouchInputState_WhenTwoPointersHoldOverlappingControls_PointerCountIsDistinct()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Fire, 1);
            state.Press(TouchControl.Special, 1);
            state.Press(TouchControl.Fire, 2);

            Assert.That(state.ActivePointerCount, Is.EqualTo(2));
        }

        [Test]
        public void TouchInputState_WhenComposed_FireHeldStaysTrueWhileHeld()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.Fire, 1);

            Assert.That(state.Compose().FireHeld, Is.True);
            Assert.That(state.Compose().FireHeld, Is.True);
        }
        // --- Analog steer stick ---

        [Test]
        public void TouchInputState_WhenStickSet_ComposesAnalogSteer()
        {
            var state = new TouchInputState();
            state.SetSteerStick(4, -0.4f);
            Assert.That(state.Compose().Steer, Is.EqualTo(-0.4f).Within(1e-5f));
            Assert.That(state.IsSteerStickActive, Is.True);
            Assert.That(state.ActivePointerCount, Is.EqualTo(1));
        }

        [Test]
        public void TouchInputState_StickOverridesSteerButtonsAndClamps()
        {
            var state = new TouchInputState();
            state.Press(TouchControl.SteerRight, 1);
            state.SetSteerStick(2, -3f);
            Assert.That(state.Compose().Steer, Is.EqualTo(-1f));
        }

        [Test]
        public void TouchInputState_StickIgnoresSecondFingerUntilReleased()
        {
            var state = new TouchInputState();
            state.SetSteerStick(1, 0.5f);
            state.SetSteerStick(2, -1f);
            Assert.That(state.Steer, Is.EqualTo(0.5f));
            state.ReleaseSteerStick(2); // not the owner: no effect
            Assert.That(state.Steer, Is.EqualTo(0.5f));
            state.ReleaseSteerStick(1);
            Assert.That(state.Steer, Is.EqualTo(0f));
            Assert.That(state.IsSteerStickActive, Is.False);
        }

        [Test]
        public void TouchInputState_CancelAll_ReleasesStick()
        {
            var state = new TouchInputState();
            state.SetSteerStick(-1, 0.7f);
            state.CancelAll();
            Assert.That(state.Compose().Steer, Is.EqualTo(0f));
            Assert.That(state.ActivePointerCount, Is.EqualTo(0));
        }

        // --- Stick throttle / brake (owner playtest: push the stick up to accelerate) ---

        [Test]
        public void TouchInputState_WhenStickPushedUp_ComposesAnalogThrottle()
        {
            var state = new TouchInputState();
            state.SetStick(1, 0f, 0.6f, 0f);

            var frame = state.Compose();

            Assert.That(frame.Throttle, Is.EqualTo(0.6f).Within(1e-5f));
            Assert.That(frame.Brake, Is.EqualTo(0f));
            Assert.That(state.StickThrottle, Is.EqualTo(0.6f).Within(1e-5f));
            Assert.That(state.StickBrake, Is.EqualTo(0f));
        }

        [Test]
        public void TouchInputState_WhenStickPulledDown_ComposesBrake()
        {
            var state = new TouchInputState();
            state.SetStick(1, 0f, 0f, 0.7f);

            var frame = state.Compose();

            Assert.That(frame.Brake, Is.EqualTo(0.7f).Within(1e-5f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));
            Assert.That(state.StickBrake, Is.EqualTo(0.7f).Within(1e-5f));
        }

        [Test]
        public void TouchInputState_WhenStickAxesCombineWithButtons_UsesMaxAndBrakeOverrides()
        {
            var state = new TouchInputState();

            // Stick throttle 0.4 + accelerate button -> full throttle.
            state.SetStick(1, 0f, 0.4f, 0f);
            state.Press(TouchControl.Accelerate, 2);
            Assert.That(state.Compose().Throttle, Is.EqualTo(1f));
            state.Release(TouchControl.Accelerate, 2);

            // Stick brake 0.5 + stick throttle 0.6 -> brake overrides throttle.
            state.SetStick(1, 0f, 0.6f, 0.5f);
            var frame = state.Compose();
            Assert.That(frame.Brake, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));

            // Stick brake 0.4 + accelerate button held -> brake still overrides throttle.
            state.SetStick(1, 0f, 0f, 0.4f);
            state.Press(TouchControl.Accelerate, 2);
            frame = state.Compose();
            Assert.That(frame.Brake, Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));
            state.Release(TouchControl.Accelerate, 2);

            // Stick brake 0.4 + brake button -> button's full brake wins by max.
            state.Press(TouchControl.Brake, 3);
            Assert.That(state.Compose().Brake, Is.EqualTo(1f));
        }

        [Test]
        public void TouchInputState_WhenStickReleased_ZeroesAllAxes()
        {
            var state = new TouchInputState();
            state.SetStick(4, 0.8f, 0.7f, 0.3f);

            state.ReleaseStick(4);

            var frame = state.Compose();
            Assert.That(state.IsSteerStickActive, Is.False);
            Assert.That(state.Steer, Is.EqualTo(0f));
            Assert.That(state.StickThrottle, Is.EqualTo(0f));
            Assert.That(state.StickBrake, Is.EqualTo(0f));
            Assert.That(frame.Steer, Is.EqualTo(0f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));
            Assert.That(frame.Brake, Is.EqualTo(0f));
        }

        [Test]
        public void TouchInputState_CancelAll_ZeroesStickThrottleAndBrake()
        {
            var state = new TouchInputState();
            state.SetStick(1, 0.5f, 0.8f, 0.4f);

            state.CancelAll();

            var frame = state.Compose();
            Assert.That(state.IsSteerStickActive, Is.False);
            Assert.That(state.StickThrottle, Is.EqualTo(0f));
            Assert.That(state.StickBrake, Is.EqualTo(0f));
            Assert.That(frame.Steer, Is.EqualTo(0f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));
            Assert.That(frame.Brake, Is.EqualTo(0f));
        }

        [Test]
        public void TouchInputState_WhenStickPointerCancelled_ZeroesAllAxes()
        {
            var state = new TouchInputState();
            state.SetStick(9, 0.5f, 0.8f, 0.4f);

            state.ReleasePointer(9);

            var frame = state.Compose();
            Assert.That(frame.Steer, Is.EqualTo(0f));
            Assert.That(frame.Throttle, Is.EqualTo(0f));
            Assert.That(frame.Brake, Is.EqualTo(0f));
        }

        [Test]
        public void SteerStickMath_EvaluateDrive_UsesSeparateBrakeDeadzone()
        {
            // Push up past the small steer deadzone -> analog throttle, no brake.
            SteerStickMath.EvaluateDrive(0.2f, 1f, 0.08f, 0.35f, 1.4f, out float throttle, out float brake);
            Assert.That(throttle, Is.GreaterThan(0f));
            Assert.That(throttle, Is.LessThan(1f));
            Assert.That(brake, Is.EqualTo(0f));

            // Small down drift (20% of radius) stays inside the 0.35 brake deadzone -> no brake.
            SteerStickMath.EvaluateDrive(-0.2f, 1f, 0.08f, 0.35f, 1.4f, out throttle, out brake);
            Assert.That(throttle, Is.EqualTo(0f));
            Assert.That(brake, Is.EqualTo(0f));

            // At the deadzone edge still no brake.
            SteerStickMath.EvaluateDrive(-0.35f, 1f, 0.08f, 0.35f, 1.4f, out throttle, out brake);
            Assert.That(brake, Is.EqualTo(0f));

            // Well past the deadzone -> brake, no throttle.
            SteerStickMath.EvaluateDrive(-1f, 1f, 0.08f, 0.35f, 1.4f, out throttle, out brake);
            Assert.That(throttle, Is.EqualTo(0f));
            Assert.That(brake, Is.EqualTo(1f).Within(1e-5f));

            // Mid-way into the brake zone is analog, between 0 and 1.
            SteerStickMath.EvaluateDrive(-65f, 130f, 0.08f, 0.35f, 1.4f, out throttle, out brake);
            float expected = (float)System.Math.Pow((0.5f - 0.35f) / 0.65f, 1.4f);
            Assert.That(brake, Is.EqualTo(expected).Within(1e-4f));

            // Invalid input is safe.
            SteerStickMath.EvaluateDrive(float.NaN, 1f, 0.08f, 0.35f, 1.4f, out throttle, out brake);
            Assert.That(throttle, Is.EqualTo(0f));
            Assert.That(brake, Is.EqualTo(0f));
        }

        [Test]
        public void SteerStickMath_DefaultThrottleDeadzone_IgnoresThumbWobbleWhileSteering()
        {
            // Round 5: 15% of radius up-drift while dragging sideways must stay at zero throttle.
            SteerStickMath.EvaluateDrive(
                0.15f, 1f, SteerStickMath.DefaultThrottleDeadzone, SteerStickMath.DefaultBrakeDeadzone,
                SteerStickMath.DefaultResponseExponent, out float throttle, out float brake);
            Assert.That(throttle, Is.EqualTo(0f));
            Assert.That(brake, Is.EqualTo(0f));

            // A deliberate push up past 20% still produces throttle.
            SteerStickMath.EvaluateDrive(
                0.25f, 1f, SteerStickMath.DefaultThrottleDeadzone, SteerStickMath.DefaultBrakeDeadzone,
                SteerStickMath.DefaultResponseExponent, out throttle, out brake);
            Assert.That(throttle, Is.GreaterThan(0f));
            Assert.That(brake, Is.EqualTo(0f));
        }

        [Test]
        public void SteerStickMath_AppliesDeadzoneCurveAndClamp()
        {
            Assert.That(SteerStickMath.Evaluate(5f, 100f, 0.08f, 1.4f), Is.EqualTo(0f));
            Assert.That(SteerStickMath.Evaluate(100f, 100f, 0.08f, 1.4f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(SteerStickMath.Evaluate(-250f, 100f, 0.08f, 1.4f), Is.EqualTo(-1f).Within(1e-5f));
            float half = SteerStickMath.Evaluate(54f, 100f, 0.08f, 1.4f); // t = 0.5 -> 0.5^1.4
            Assert.That(half, Is.EqualTo(0.3789f).Within(1e-3f));
            Assert.That(SteerStickMath.Evaluate(float.NaN, 100f, 0.08f, 1.4f), Is.EqualTo(0f));
            Assert.That(SteerStickMath.Evaluate(10f, 0f, 0.08f, 1.4f), Is.EqualTo(0f));
        }
    }
}
