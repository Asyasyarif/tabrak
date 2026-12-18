using RoadCombat.Core;

namespace RoadCombat.Gameplay.Input
{
    public sealed class InputLatch
    {
        private bool _special;
        private bool _recover;

        public void LatchSpecial() => _special = true;

        public void LatchRecover() => _recover = true;

        public void Clear()
        {
            _special = false;
            _recover = false;
        }

        public VehicleInputFrame Consume(float steer, float throttle, float brake, bool fireHeld, bool handbrakeHeld = false)
        {
            var frame = new VehicleInputFrame(steer, throttle, brake, fireHeld, _special, _recover, handbrakeHeld);
            _special = false;
            _recover = false;
            return frame;
        }
    }
}
