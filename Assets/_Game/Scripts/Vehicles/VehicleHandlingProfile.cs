using UnityEngine;

namespace RoadCombat.Vehicles
{
    [CreateAssetMenu(menuName = "RoadCombat/Handling Profile")]
    public sealed class VehicleHandlingProfile : ScriptableObject
    {
        public DriveSettings driveSettings = new DriveSettings();
        public float dragArea = 0.7f;
        public AnimationCurve engine = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        public AnimationCurve steering = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        public float inertiaScale = 1f;
        public float visualFootprintFraction = 0.7f;
        public float visualDroopSpeed = 2.5f;
        public float visualCompressSpeed = 12f;
        public float mass = 1200f;
        public float suspensionRestLength = 0.48f;
        public float springStiffness = 26000f;
        public float bumpDamper = 1800f;
        public float reboundDamper = 1300f;
        public float bumpStopZoneFraction = 0.45f;
        public float bumpStopStiffness = 250000f;
        public float bumpZoneDamper = 50000f;
        public float maxSpringForce = 250000f;
        public float engineForcePerWheel = 2400f;
        public float brakeForcePerWheel = 9000f;
        public float maxSteerAngle = 32f;
        public float steerResponsePerSecond = 3.5f;
        public float steerReturnPerSecond = 6f;
        public float lateralGrip = 1.8f;
        public float rearGripMultiplier = 1.1f;
        public float peakSlipAngle = 7f;
        public float slideGripFraction = 0.8f;
        public float maxCorneringAccel = 16f;
        public float steerSlipAllowance = 6f;
        public float rollInfluence = 0.4f;
        public float antiRollStiffness = 20000f;
        public float airUprightStrength = 8f;
        public float airUprightDeadbandDegrees = 30f;
        public float airUprightRampDegrees = 5f;
        public float airAngularDamping = 0.5f;
        public float airSafetyDamping = 3f;
        public float partialContactAngularDamping = 0.8f;
        public float maxAirAngularAccel = 12f;
        public float airRiseGravityMultiplier = 1.15f;
        public float airFallGravityMultiplier = 1.55f;
        public float airGravityApexBlend = 0.75f;
        public float maxFallSpeed = 22f;
        public float fallSpeedSoftZone = 4f;
        public float touchdownGripRampSeconds = 0.15f;
        public float touchdownGripStartFraction = 0.6f;
        public float landingTelemetrySeconds = 2f;
        public float landingBounceSpeedThreshold = 0.4f;
        public float rollingResistance = 2.5f;
        public float staticHoldSpeed = 0.75f;
        public bool useTyreRelaxation = true;
        public float lateralRelaxationLength = 0.3f;
        public float longitudinalRelaxationLength = 0.05f;
        public float relaxationMinSpeed = 0.5f;
        public float maxSpeedKmh = 100f;
        public float recoverCooldownSeconds = 1f;
        public Vector3 centerOfMass = new Vector3(0f, -0.2f, 0f);
        public float driftMinSpeed = 8f;
        public float driftRearGrip = 0.46f;
        public float driftReleaseSeconds = 0.36f;
        public float recoveryDelay = 1.5f;
        public float reverseSpeedKmh = 32f;

        private static bool Within(float value, float min, float max) => value >= min && value <= max;

        private static bool ValidCurve(AnimationCurve curve)
        {
            if (curve == null || curve.length < 2) return false;
            for (int i = 0; i < curve.length; i++)
                if (!Within(curve[i].value, 0f, 1f) || !Within(curve[i].time, 0f, 1f)) return false;
            return true;
        }

        public bool IsValid()
        {
            return driveSettings != null && driveSettings.IsValid() && Within(dragArea, 0f, 20f)
                && ValidCurve(engine) && ValidCurve(steering) && Within(inertiaScale, 0.25f, 4f)
                && centerOfMass.sqrMagnitude < 9f
                && mass * 9.81f < 4f * suspensionRestLength * springStiffness
                && Within(visualFootprintFraction, 0f, 1f)
                && Within(visualDroopSpeed, 0f, 100f)
                && Within(visualCompressSpeed, 0f, 100f)
                && Within(mass, 300f, 4000f)
                && Within(suspensionRestLength, 0.05f, 2f)
                && Within(springStiffness, 0.01f, 1000000f)
                && Within(bumpDamper, 0.01f, 1000000f)
                && Within(reboundDamper, 0.01f, 1000000f)
                && Within(bumpStopZoneFraction, 0f, 1f)
                && Within(bumpStopStiffness, 0f, 1000000f)
                && Within(bumpZoneDamper, 0f, 1000000f)
                && Within(maxSpringForce, 0.01f, 1000000f)
                && Within(engineForcePerWheel, 0.01f, 1000000f)
                && Within(brakeForcePerWheel, 0.01f, 1000000f)
                && Within(maxSteerAngle, 0.01f, 100f)
                && Within(steerResponsePerSecond, 0.01f, 100f)
                && Within(steerReturnPerSecond, 0.01f, 100f)
                && Within(lateralGrip, 0.01f, 100f)
                && Within(rearGripMultiplier, 0.01f, 100f)
                && Within(peakSlipAngle, 0.01f, 100f)
                && Within(slideGripFraction, 0f, 1f)
                && Within(maxCorneringAccel, 0f, 100f)
                && Within(steerSlipAllowance, 0f, 100f)
                && Within(rollInfluence, 0f, 1f)
                && Within(antiRollStiffness, 0f, 1000000f)
                && Within(airUprightStrength, 0f, 100f)
                && Within(airUprightDeadbandDegrees, 0f, 100f)
                && Within(airUprightRampDegrees, 0f, 100f)
                && Within(airAngularDamping, 0f, 100f)
                && Within(airSafetyDamping, 0f, 100f)
                && Within(partialContactAngularDamping, 0f, 100f)
                && Within(maxAirAngularAccel, 0f, 100f)
                && Within(airRiseGravityMultiplier, 0f, 100f)
                && Within(airFallGravityMultiplier, 0f, 100f)
                && Within(airGravityApexBlend, 0f, 100f)
                && Within(maxFallSpeed, 0f, 100f)
                && Within(fallSpeedSoftZone, 0f, 100f)
                && Within(touchdownGripRampSeconds, 0f, 100f)
                && Within(touchdownGripStartFraction, 0f, 1f)
                && Within(landingTelemetrySeconds, 0f, 100f)
                && Within(landingBounceSpeedThreshold, 0f, 100f)
                && Within(rollingResistance, 0f, 100f)
                && Within(staticHoldSpeed, 0f, 100f)
                && Within(lateralRelaxationLength, 0.01f, 100f)
                && Within(longitudinalRelaxationLength, 0.01f, 100f)
                && Within(relaxationMinSpeed, 0f, 100f)
                && Within(maxSpeedKmh, 10f, 240f)
                && Within(recoverCooldownSeconds, 0.01f, 100f)
                && Within(driftMinSpeed, 0.01f, 100f)
                && Within(driftRearGrip, 0f, 1f)
                && Within(driftReleaseSeconds, 0.01f, 100f)
                && Within(recoveryDelay, 0.01f, 100f)
                && Within(reverseSpeedKmh, 0.01f, 100f);
        }

        public bool TryApply(RaycastVehicle car)
        {
            if (car == null || !IsValid()) return false;
            car.SetCurves(engine, steering);
            car.driveSettings = driveSettings.DeepCopy();
            car.dragArea = dragArea;
            car.visualFootprintFraction = visualFootprintFraction;
            car.visualDroopSpeed = visualDroopSpeed;
            car.visualCompressSpeed = visualCompressSpeed;
            car.mass = mass;
            car.suspensionRestLength = suspensionRestLength;
            car.springStiffness = springStiffness;
            car.bumpDamper = bumpDamper;
            car.reboundDamper = reboundDamper;
            car.bumpStopZoneFraction = bumpStopZoneFraction;
            car.bumpStopStiffness = bumpStopStiffness;
            car.bumpZoneDamper = bumpZoneDamper;
            car.maxSpringForce = maxSpringForce;
            car.engineForcePerWheel = engineForcePerWheel;
            car.brakeForcePerWheel = brakeForcePerWheel;
            car.maxSteerAngle = maxSteerAngle;
            car.steerResponsePerSecond = steerResponsePerSecond;
            car.steerReturnPerSecond = steerReturnPerSecond;
            car.lateralGrip = lateralGrip;
            car.rearGripMultiplier = rearGripMultiplier;
            car.peakSlipAngle = peakSlipAngle;
            car.slideGripFraction = slideGripFraction;
            car.maxCorneringAccel = maxCorneringAccel;
            car.steerSlipAllowance = steerSlipAllowance;
            car.rollInfluence = rollInfluence;
            car.antiRollStiffness = antiRollStiffness;
            car.airUprightStrength = airUprightStrength;
            car.airUprightDeadbandDegrees = airUprightDeadbandDegrees;
            car.airUprightRampDegrees = airUprightRampDegrees;
            car.airAngularDamping = airAngularDamping;
            car.airSafetyDamping = airSafetyDamping;
            car.partialContactAngularDamping = partialContactAngularDamping;
            car.maxAirAngularAccel = maxAirAngularAccel;
            car.airRiseGravityMultiplier = airRiseGravityMultiplier;
            car.airFallGravityMultiplier = airFallGravityMultiplier;
            car.airGravityApexBlend = airGravityApexBlend;
            car.maxFallSpeed = maxFallSpeed;
            car.fallSpeedSoftZone = fallSpeedSoftZone;
            car.touchdownGripRampSeconds = touchdownGripRampSeconds;
            car.touchdownGripStartFraction = touchdownGripStartFraction;
            car.landingTelemetrySeconds = landingTelemetrySeconds;
            car.landingBounceSpeedThreshold = landingBounceSpeedThreshold;
            car.rollingResistance = rollingResistance;
            car.staticHoldSpeed = staticHoldSpeed;
            car.useTyreRelaxation = useTyreRelaxation;
            car.lateralRelaxationLength = lateralRelaxationLength;
            car.longitudinalRelaxationLength = longitudinalRelaxationLength;
            car.relaxationMinSpeed = relaxationMinSpeed;
            car.maxSpeedKmh = maxSpeedKmh;
            car.recoverCooldownSeconds = recoverCooldownSeconds;
            car.centerOfMass = centerOfMass;
            car.driftMinSpeed = driftMinSpeed;
            car.driftRearGrip = driftRearGrip;
            car.driftReleaseSeconds = driftReleaseSeconds;
            car.recoveryDelay = recoveryDelay;
            car.reverseSpeedKmh = reverseSpeedKmh;
            return true;
        }
    }
}
