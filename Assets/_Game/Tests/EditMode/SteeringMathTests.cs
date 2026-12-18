using NUnit.Framework;
using RoadCombat.Vehicles;
using UnityEngine;

namespace RoadCombat.Tests.EditMode
{
    public sealed class SteeringMathTests
    {
        [Test]
        public void AxlesShareOneTurningCentreEvenBehindThePivot()
        {
            float Wheel(float x, float z) =>
                SteeringMath.AckermannAngle(30f, 3f, new Vector3(x, 0f, z), -1f);

            Assert.That(Wheel(1, 2), Is.GreaterThan(Wheel(-1, 2)));
            Assert.That(Wheel(1, -1), Is.Zero);
            Assert.That(Wheel(1, -4), Is.EqualTo(-Wheel(1, 2)).Within(0.001f));
            float innerRadius = 3f / Mathf.Tan(Wheel(1, 2) * Mathf.Deg2Rad);
            float outerRadius = 3f / Mathf.Tan(Wheel(-1, 2) * Mathf.Deg2Rad);
            Assert.That(outerRadius - innerRadius, Is.EqualTo(2f).Within(0.001f));
        }

        [Test]
        public void GripAssistFadesWithYawAndReleasesImmediatelyForCounterSteering()
        {
            float Lock(float yaw, bool counter, float height = 0.35f) =>
                SteeringMath.AssistedAngle(1f, 20f, yaw, 3f, 16f, 32f, 6f, 1.6f, height, counter);

            Assert.That(Lock(0f, false), Is.GreaterThan(Lock(0.8f, false)));
            Assert.That(Lock(0f, true), Is.EqualTo(Lock(0.8f, false)).Within(0.001f));
            Assert.That(Lock(-0.8f, false), Is.EqualTo(Lock(0f, true)).Within(0.001f));
            Assert.That(Lock(0f, false, 1.6f), Is.LessThan(Lock(0f, true)));
        }
    }
}
