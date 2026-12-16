using NUnit.Framework;
using RoadCombat.Gameplay.Input;

namespace RoadCombat.Tests.EditMode
{
    public class TouchInputStateTests
    {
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
    }
}
