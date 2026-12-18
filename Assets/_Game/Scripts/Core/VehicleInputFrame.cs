namespace RoadCombat.Core
{
    public readonly struct VehicleInputFrame
    {
        public float Steer { get; }
        public float Throttle { get; }
        public float Brake { get; }
        public bool HandbrakeHeld { get; }
        public bool FireHeld { get; }
        public bool SpecialPressed { get; }
        public bool RecoverPressed { get; }

        public VehicleInputFrame(
            float steer,
            float throttle,
            float brake,
            bool fireHeld,
            bool specialPressed,
            bool recoverPressed,
            bool handbrakeHeld = false)
        {
            Steer = ClampAxis(steer, -1f, 1f);
            Throttle = ClampAxis(throttle, -1f, 1f);
            Brake = ClampAxis(brake, 0f, 1f);
            HandbrakeHeld = handbrakeHeld;
            FireHeld = fireHeld;
            SpecialPressed = specialPressed;
            RecoverPressed = recoverPressed;
        }

        public static VehicleInputFrame Neutral => default;

        private static float ClampAxis(float value, float min, float max)
        {
            if (float.IsNaN(value)) return 0f;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
