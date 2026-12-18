using UnityEngine;

namespace RoadCombat.Vehicles
{
    public enum DifferentialMode { Open, TractionBrake, LimitedSlip }

    [System.Serializable]
    public sealed class DriveSettings
    {
        [Range(0f, 1f)] public float abs = 1f;
        [Range(0f, 1f)] public float steeringAssist = 1f;
        [Range(0f, 1f)] public float driftAssist = 1f;
        [Range(0f, 1f)] public float rearBias = 0.5f;
        [Range(0f, 1f)] public float tractionControl = 0.8f;
        [Range(0f, 1f)] public float differentialStrength = 0.75f;
        [Range(0f, 1f)] public float driftBias = 0.8f;
        public DifferentialMode differential = DifferentialMode.LimitedSlip;
        [Range(1f, 5f)] public float wheelMass = 4f;
        public float reflectedMass = 10f;
        public float peakSlip = 0.12f;
        // Normalised slip angle from zero to peak. The profile's slide fraction
        // sets the post-peak floor; this curve shapes the initial response.
        public AnimationCurve lateralResponse = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        public AnimationCurve slidingGrip = AnimationCurve.Linear(0f, 1f, 1f, 0.75f);

        public DriveSettings DeepCopy()
        {
            var copy = (DriveSettings)MemberwiseClone();
            copy.lateralResponse = new AnimationCurve(lateralResponse.keys);
            copy.slidingGrip = new AnimationCurve(slidingGrip.keys);
            return copy;
        }

        private static bool Unit(float value) => value >= 0f && value <= 1f;

        private static bool ValidGrip(AnimationCurve curve)
        {
            if (curve == null || curve.length < 2) return false;
            for (int i = 0; i < curve.length; i++)
                if (!Unit(curve[i].time) || !Unit(curve[i].value)) return false;
            return true;
        }

        public bool IsValid() => Unit(abs) && Unit(steeringAssist) && Unit(driftAssist)
            && Unit(tractionControl) && Unit(driftBias) && Unit(rearBias) && Unit(differentialStrength)
            && (uint)differential <= (uint)DifferentialMode.LimitedSlip
            && wheelMass >= 1f && wheelMass <= 5f && reflectedMass >= 0f
            && reflectedMass <= 100f && peakSlip >= 0.01f && peakSlip <= 1f
            && ValidGrip(slidingGrip) && ValidGrip(lateralResponse);
    }

    // Forces are expressed at the tread in N. Use Solve before tyre relaxation, then
    // Commit the actual road force after relaxation and combined traction limiting.
    public sealed class VehicleDrivetrain
    {
        private struct Wheel
        {
            public bool initialized, lifted, locked, braking, coast;
            public float omega, slip, radius, speed, inverseMassStep, demand, torqueShare;
        }

        private readonly Wheel[] wheels = new Wheel[4];
        private DriveSettings settings;
        private float dt, ratio, speedLimit;
        public float PowerFraction { get; private set; } = 1f;
        public int Gear { get; private set; } = 1;
        public float AngularSpeed(int i) => wheels[i].omega;
        public float SlipRatio(int i) => wheels[i].slip;

        public void Reset()
        {
            PowerFraction = 1f;
            Gear = 1;
            System.Array.Clear(wheels, 0, wheels.Length);
        }

        public void BeginStep(DriveSettings tuning, float roadSpeed, float maxSpeed, int grounded, float deltaTime,
            float drift = 0f, bool burnout = false)
        {
            settings = tuning;
            dt = Mathf.Max(0.0001f, deltaTime);
            speedLimit = Mathf.Max(1f, maxSpeed);
            // Snapshot both sides of each axle before any wheel advances.
            float cut = 0f;
            for (int i = 0; i < wheels.Length; i++)
            {
                ref Wheel w = ref wheels[i];
                float bias = Mathf.Lerp(settings.rearBias, 1f, drift * settings.driftBias);
                float share = 2f * (i < 2 ? 1f - bias : bias);
                w.torqueShare = share * DifferentialShare(w, wheels[i ^ 1]);
                if (share > 0f && !w.braking && !w.locked && w.slip * w.demand > 0f)
                    cut = Mathf.Max(cut, Mathf.Clamp01((Mathf.Abs(w.slip) - settings.peakSlip) / settings.peakSlip));
            }
            float target = 1f - cut * settings.tractionControl;
            PowerFraction = burnout ? 1f : Mathf.Min(target, PowerFraction + dt * 2f);
            float fraction = roadSpeed / speedLimit;
            if (grounded > 0)
            {
                if (fraction > 0.72f) Gear = 3;
                else if (fraction < 0.32f) Gear = 1;
                else if (fraction > 0.38f && fraction < 0.66f) Gear = 2;
                else if (Gear == 1 && fraction > 0.38f) Gear = 2;
                else if (Gear == 3 && fraction < 0.66f) Gear = 2;
            }
            ratio = Gear == 1 ? 1f : Gear == 2 ? 0.85f : 0.72f;
        }

        private float DifferentialShare(Wheel wheel, Wheel mate)
        {
            // With an unloaded partner, an open axle cannot sustain drive torque.
            // Traction braking supplies reaction torque. A limited slip clutch
            // instead depends on the excess wheel speed across the axle.
            float difference = Mathf.Abs(mate.omega) - Mathf.Abs(wheel.omega);
            float lockAmount = Mathf.Clamp01((Mathf.Abs(difference) - 4f) / 12f);
            if (mate.lifted)
            {
                if (settings.differential == DifferentialMode.Open) return 0f;
                if (settings.differential == DifferentialMode.TractionBrake) return settings.differentialStrength;
                return lockAmount * settings.differentialStrength;
            }
            if (settings.differential == DifferentialMode.Open) return 1f;
            if (settings.differential == DifferentialMode.TractionBrake)
                return 1f + settings.differentialStrength * Mathf.Clamp((Mathf.Abs(mate.slip)
                    - Mathf.Abs(wheel.slip)) / settings.peakSlip, -1f, 1f);
            return 1f + Mathf.Sign(difference) * lockAmount * settings.differentialStrength;
        }

        public void SetContact(int i, bool touching)
        {
            wheels[i].lifted = !touching;
            if (!touching) wheels[i].slip = 0f;
        }

        // A fully airborne car keeps wheel momentum. A single unloaded wheel
        // on a driven axle can spin up against the mate still on the road.
        public void FreeSpin(int i, float radius, float request)
        {
            ref Wheel w = ref wheels[i];
            if (wheels[i ^ 1].lifted || request == 0f) return;
            float bias = i < 2 ? 1f - settings.rearBias : settings.rearBias;
            float torque = request * radius * 2f * bias * ratio * PowerFraction;
            if (settings.differential == DifferentialMode.TractionBrake)
            {
                torque *= 1f - settings.differentialStrength;
                w.omega = Mathf.MoveTowards(w.omega, wheels[i ^ 1].omega, dt * 180f * settings.differentialStrength);
            }
            float inertia = (0.5f * settings.wheelMass + settings.reflectedMass * ratio * ratio) * radius * radius;
            float cap = speedLimit * 1.1f / radius;
            w.omega = Mathf.Clamp(w.omega + torque * dt / inertia, -cap, cap);
            w.initialized = true;
        }

        public float Solve(int i, float speed, float radius, float sprungMass, float grip,
            float request, bool serviceBrake, bool coasting, bool handbrake, bool burnout = false)
        {
            ref Wheel w = ref wheels[i];
            w.radius = Mathf.Max(radius, 0.01f);
            if (!w.initialized) w.omega = speed / w.radius;
            w.initialized = true;
            w.lifted = false;
            w.speed = speed;
            // I/r² for a solid disc plus the engine inertia reflected through the gears.
            float mass = 0.5f * settings.wheelMass + settings.reflectedMass * ratio * ratio;
            w.inverseMassStep = dt / mass;
            float surface = w.omega * w.radius;
            float slip = (surface - speed) / Mathf.Max(1f, Mathf.Abs(speed));
            float excess = Mathf.Clamp01((Mathf.Abs(slip) - settings.peakSlip) / (1f - Mathf.Min(0.99f, settings.peakSlip)));
            float limit = Mathf.Max(0f, grip) * Mathf.Clamp01(settings.slidingGrip.Evaluate(excess));
            w.locked = i >= 2 && handbrake;
            w.braking = serviceBrake;
            w.coast = coasting || (serviceBrake && i >= 2);
            w.demand = request;
            if (w.locked)
                return Mathf.Clamp(-speed * sprungMass / dt, -limit, limit);
            if (burnout)
            {
                // Front brakes hold the chassis while the driven rear tyres slide.
                if (i < 2) return Mathf.Clamp(request, -limit, limit);
                w.demand = request;
                limit = Mathf.Min(limit, Mathf.Abs(request) * 0.65f);
            }
            if (serviceBrake)
            {
                // Release pressure before lock, leaving a lateral budget for steering.
                if (i >= 2) return 0f;
                float pressure = Mathf.Clamp(request, -limit * 0.95f, limit * 0.95f);
                if (slip * Mathf.Sign(speed) < -settings.peakSlip) pressure *= 0.5f;
                w.demand = Mathf.Lerp(request, pressure, settings.abs);
            }
            if (w.coast) return Mathf.Clamp(request, -limit, limit);
            if (!serviceBrake && !burnout)
            {
                float limiter = Mathf.Clamp01((1.1f - Mathf.Abs(surface) / speedLimit) * 10f);
                w.demand *= ratio * limiter * w.torqueShare * PowerFraction;
            }
            // Solve the coupled no-slip impulse implicitly so a light wheel cannot
            // alternate spin direction at low speed. Excess torque stays in the wheel.
            float rolling = (w.demand + (surface - speed) / w.inverseMassStep)
                / (1f + mass / Mathf.Max(1f, sprungMass));
            return Mathf.Clamp(rolling, -limit, limit);
        }

        public void Commit(int i, float roadForce)
        {
            ref Wheel w = ref wheels[i];
            float surface = w.omega * w.radius + (w.demand - roadForce) * w.inverseMassStep;
            if (w.coast) surface = w.speed;
            if (w.locked || (w.braking && surface * w.speed < 0f)) surface = 0f;
            float bound = Mathf.Max(Mathf.Abs(w.speed), speedLimit * 1.1f);
            surface = Mathf.Clamp(surface, -bound, bound);
            w.omega = surface / w.radius;
            w.slip = (surface - w.speed) / Mathf.Max(1f, Mathf.Abs(w.speed));
        }
    }
}
