using NUnit.Framework;
using RoadCombat.Vehicles;
using UnityEditor;
using UnityEngine;

namespace RoadCombat.Tests.EditMode
{
    /// <summary>
    /// Round 11 brake/reverse light state logic (VehicleLightLogic): brake while moving forward,
    /// reverse once rolling backward under reverse drive, coasting/static hold off, and the
    /// hysteresis around the brake-to-reverse handover.
    /// </summary>
    public class VehicleLightLogicTests
    {
        private static VehicleLightState Evaluate(
            float brake, float throttle, float speed, VehicleLightState previous = default)
        {
            return VehicleLightLogic.Evaluate(brake, throttle, speed, previous);
        }

        [Test]
        public void Evaluate_BrakeWhileMovingForward_SetsBrakingOnly()
        {
            VehicleLightState state = Evaluate(1f, 0f, 10f);
            Assert.That(state.Braking, Is.True);
            Assert.That(state.Reversing, Is.False);

            VehicleLightState justAboveHandover = Evaluate(1f, 0f, VehicleLightLogic.StationarySpeed + 0.01f);
            Assert.That(justAboveHandover.Braking, Is.True);
            Assert.That(justAboveHandover.Reversing, Is.False);
        }

        [Test]
        public void Evaluate_BrakeFromRest_DoesNotSetBrakeLightAndReversesOnlyOnceMovingBackward()
        {
            VehicleLightState atRest = Evaluate(1f, 0f, 0f);
            Assert.That(atRest.Braking, Is.False, "brake force is not applied at rest (reverse drive takes over)");
            Assert.That(atRest.Reversing, Is.False, "not reversing until the car actually rolls backward");

            VehicleLightState rollingForwardSlow = Evaluate(1f, 0f, 0.5f);
            Assert.That(rollingForwardSlow.Braking, Is.False);
            Assert.That(rollingForwardSlow.Reversing, Is.False);

            VehicleLightState nearlyStoppedBackward = Evaluate(1f, 0f, -0.02f);
            Assert.That(nearlyStoppedBackward.Reversing, Is.False,
                "reverse light must wait for ReverseEnterSpeed (" + VehicleLightLogic.ReverseEnterSpeed + " m/s)");

            VehicleLightState reversing = Evaluate(1f, 0f, -0.2f);
            Assert.That(reversing.Braking, Is.False);
            Assert.That(reversing.Reversing, Is.True);
        }

        [Test]
        public void Evaluate_BrakeHysteresis_KeepsBrakeLightWhileStillRollingForwardAfterHandover()
        {
            // Braking was on while moving forward; the controller hands over to reverse below
            // StationarySpeed, but the car still rolls forward -> brake light stays on (hysteresis).
            var wasBraking = new VehicleLightState { Braking = true };
            VehicleLightState stillRolling = Evaluate(1f, 0f, 0.5f, wasBraking);
            Assert.That(stillRolling.Braking, Is.True);
            Assert.That(stillRolling.Reversing, Is.False);

            // Without the previous braking state the same input/speed does not light the brake.
            VehicleLightState fresh = Evaluate(1f, 0f, 0.5f);
            Assert.That(fresh.Braking, Is.False);
            Assert.That(fresh.Reversing, Is.False);

            // Below BrakeHoldSpeed the brake light clears; reverse still waits for -0.05 m/s.
            VehicleLightState almostStopped = Evaluate(1f, 0f, 0.1f, wasBraking);
            Assert.That(almostStopped.Braking, Is.False);
            Assert.That(almostStopped.Reversing, Is.False);

            // Once the car actually rolls backward the reverse light takes over, brake light off.
            VehicleLightState reversing = Evaluate(1f, 0f, -0.1f, wasBraking);
            Assert.That(reversing.Braking, Is.False);
            Assert.That(reversing.Reversing, Is.True);
        }

        [Test]
        public void Evaluate_BrakeAtHandoverSpeed_DoesNotSetEitherLight()
        {
            VehicleLightState atHandover = Evaluate(1f, 0f, VehicleLightLogic.StationarySpeed);
            Assert.That(atHandover.Braking, Is.False);
            Assert.That(atHandover.Reversing, Is.False);
        }

        [Test]
        public void Evaluate_ReverseHysteresis_StaysOnUntilClearlyMovingForwardAgain()
        {
            var wasReversing = new VehicleLightState { Reversing = true };
            VehicleLightState slightForwardBounce = Evaluate(1f, 0f, 0.1f, wasReversing);
            Assert.That(slightForwardBounce.Reversing, Is.True, "reverse light stays on below ReverseHoldSpeed (0.2 m/s)");
            Assert.That(slightForwardBounce.Braking, Is.False);

            VehicleLightState clearlyForward = Evaluate(1f, 0f, 0.3f, wasReversing);
            Assert.That(clearlyForward.Reversing, Is.False);
            Assert.That(clearlyForward.Braking, Is.False);

            VehicleLightState released = Evaluate(0f, 0f, -1f, wasReversing);
            Assert.That(released.Reversing, Is.False, "releasing the input turns the reverse light off");
            Assert.That(released.Braking, Is.False);
        }

        [Test]
        public void Evaluate_ThrottleReverseInput_SetsReversingOnlyWhenMovingBackward()
        {
            VehicleLightState atRest = Evaluate(0f, -1f, 0f);
            Assert.That(atRest.Reversing, Is.False);
            Assert.That(atRest.Braking, Is.False);

            VehicleLightState movingForward = Evaluate(0f, -1f, 4f);
            Assert.That(movingForward.Reversing, Is.False);
            Assert.That(movingForward.Braking, Is.False);

            VehicleLightState reversing = Evaluate(0f, -1f, -0.5f);
            Assert.That(reversing.Reversing, Is.True);
            Assert.That(reversing.Braking, Is.False);
        }

        [Test]
        public void Evaluate_CoastingAndThrottleForward_ClearBothLights()
        {
            var wasBraking = new VehicleLightState { Braking = true };
            var wasReversing = new VehicleLightState { Reversing = true };

            VehicleLightState coasting = Evaluate(0f, 0f, 8f, wasBraking);
            Assert.That(coasting.Braking, Is.False);
            Assert.That(coasting.Reversing, Is.False);

            VehicleLightState coastingBackward = Evaluate(0f, 0f, -8f, wasReversing);
            Assert.That(coastingBackward.Braking, Is.False);
            Assert.That(coastingBackward.Reversing, Is.False);

            VehicleLightState throttleForward = Evaluate(0f, 1f, 8f, wasBraking);
            Assert.That(throttleForward.Braking, Is.False);
            Assert.That(throttleForward.Reversing, Is.False);
        }

        [Test]
        public void Evaluate_StaticHold_ClearsBothLights()
        {
            var held = new VehicleLightState { Braking = true, Reversing = true };
            VehicleLightState staticHold = Evaluate(0f, 0f, 0.1f, held);
            Assert.That(staticHold.Braking, Is.False);
            Assert.That(staticHold.Reversing, Is.False);

            VehicleLightState atRest = Evaluate(0f, 0f, 0f, held);
            Assert.That(atRest.Braking, Is.False);
            Assert.That(atRest.Reversing, Is.False);
        }

        [Test]
        public void Evaluate_BrakeAndReverseFlagsAreNeverTrueTogether()
        {
            var previousStates = new[]
            {
                default(VehicleLightState),
                new VehicleLightState { Braking = true },
                new VehicleLightState { Reversing = true },
                new VehicleLightState { Braking = true, Reversing = true },
            };
            for (float speed = -10f; speed <= 10f; speed += 0.05f)
            {
                foreach (VehicleLightState previous in previousStates)
                {
                    for (float brake = 0f; brake <= 1f; brake += 1f)
                    {
                        for (float throttle = -1f; throttle <= 1f; throttle += 1f)
                        {
                            if (brake == 0f && throttle == 0f) continue;
                            VehicleLightState state = Evaluate(brake, throttle, speed, previous);
                            Assert.That(state.Braking && state.Reversing, Is.False,
                                "brake and reverse lights must never be on together (speed=" + speed
                                + ", brake=" + brake + ", throttle=" + throttle + ")");
                        }
                    }
                }
            }
        }

        [Test]
        public void Evaluate_InvalidInput_ReturnsBothOff()
        {
            var on = new VehicleLightState { Braking = true, Reversing = true };
            Assert.That(Evaluate(float.NaN, 0f, 10f, on).Braking, Is.False);
            Assert.That(Evaluate(1f, float.PositiveInfinity, 10f, on).Reversing, Is.False);
            Assert.That(Evaluate(1f, 0f, float.NaN, on).Braking, Is.False);
            Assert.That(Evaluate(1f, 0f, float.NegativeInfinity, on).Reversing, Is.False);
        }
    }

    /// <summary>
    /// Round 11: the lamp materials must carry the _EMISSION keyword on the asset (not just at
    /// runtime) so URP keeps the emission shader variant in the iOS build (shader_feature variants
    /// are only kept when a material in the build references the keyword). The generated lamp
    /// meshes must face rearward (-Z) and sit behind the tail-light lens (Body mesh local space).
    /// </summary>
    public class VehicleLightAssetTests
    {
        [Test]
        public void LampMaterials_ExistWithEmissionKeywordEnabledOnUrpLit()
        {
            foreach (string name in new[] { "TailLights", "ReverseLights" })
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/" + name + ".mat");
                Assert.That(material, Is.Not.Null, name + ".mat must exist (VehicleSpikeSceneBuilder.BuildLampAssets)");
                Assert.That(material.shader, Is.Not.Null, name + " must have a shader");
                Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"), name + " shader");
                Assert.That(material.HasProperty("_EmissionColor"), Is.True, name + " _EmissionColor");
                Assert.That(material.IsKeywordEnabled("_EMISSION"), Is.True,
                    name + " must serialise _EMISSION on the material asset so the emission variant is in the build");
            }

            Material tail = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/TailLights.mat");
            Assert.That(tail.GetColor("_EmissionColor").r, Is.GreaterThan(0.05f), "TailLights starts at dim red tail level");
            Assert.That(tail.GetColor("_EmissionColor").g, Is.LessThan(0.1f), "TailLights idle emission is red");

            Material reverse = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/ReverseLights.mat");
            // Unity 6.7 URP keeps _EMISSION only when the material's emission colour is non-black and
            // RealtimeDirectEmission is set; VehicleLights sets the real off/on emission at runtime.
            Assert.That(reverse.GetColor("_EmissionColor").maxColorComponent, Is.GreaterThan(0.005f),
                "ReverseLights asset emission must stay non-black so URP keeps the emission variant");
            Assert.That(reverse.GetColor("_EmissionColor").maxColorComponent, Is.LessThan(0.1f),
                "ReverseLights asset emission starts near-off");
            Assert.That((tail.globalIlluminationFlags & MaterialGlobalIlluminationFlags.RealtimeDirectEmission),
                Is.Not.EqualTo(MaterialGlobalIlluminationFlags.None),
                "TailLights must carry RealtimeDirectEmission so URP serialises the _EMISSION keyword");
            Assert.That((reverse.globalIlluminationFlags & MaterialGlobalIlluminationFlags.RealtimeDirectEmission),
                Is.Not.EqualTo(MaterialGlobalIlluminationFlags.None),
                "ReverseLights must carry RealtimeDirectEmission so URP serialises the _EMISSION keyword");
        }

        [Test]
        public void LampMeshes_FaceRearwardAndCoverTheTailLightArea()
        {
            Mesh tail = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Vehicles/WastelandCoupe_TailLights.asset");
            Assert.That(tail, Is.Not.Null, "tail lamp mesh asset must exist");
            Assert.That(tail.vertexCount, Is.GreaterThanOrEqualTo(16), "four lamp strips");
            Assert.That(tail.bounds.min.z, Is.LessThan(-2.0f), "tail lamps sit at the rear (-Z)");
            Assert.That(tail.bounds.max.z, Is.LessThan(-2.0f), "tail lamps sit at the rear (-Z)");
            Assert.That(tail.bounds.min.y, Is.EqualTo(0.797f).Within(0.01f), "tail lamp bottom height");
            Assert.That(tail.bounds.max.y, Is.EqualTo(0.881f).Within(0.01f), "tail lamp top height");
            Assert.That(tail.bounds.min.x, Is.LessThan(-0.65f), "left tail lamp");
            Assert.That(tail.bounds.max.x, Is.GreaterThan(0.70f), "right tail lamp");
            foreach (Vector3 normal in tail.normals)
            {
                Assert.That(normal.z, Is.LessThan(-0.5f), "tail lamp normals must face rearward (-Z)");
            }

            Mesh reverse = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Vehicles/WastelandCoupe_ReverseLights.asset");
            Assert.That(reverse, Is.Not.Null, "reverse lamp mesh asset must exist");
            Assert.That(reverse.vertexCount, Is.GreaterThanOrEqualTo(8), "two reverse quads");
            Assert.That(reverse.bounds.min.z, Is.LessThan(-2.0f), "reverse lamps sit at the rear (-Z)");
            Assert.That(reverse.bounds.min.y, Is.EqualTo(0.805f).Within(0.01f), "reverse lamp bottom height");
            Assert.That(reverse.bounds.max.y, Is.EqualTo(0.873f).Within(0.01f), "reverse lamp top height");
            foreach (Vector3 normal in reverse.normals)
            {
                Assert.That(normal.z, Is.LessThan(-0.5f), "reverse lamp normals must face rearward (-Z)");
            }

            // Placement vs the actual FBX mesh: the `RearLights` material slot (the hidden lamp
            // housings behind the Glass lens) must sit at the same rear (-Z) end and height as the
            // overlay strips (mapping verified: Body mesh local +Z = nose, rear = -Z).
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Vehicles/WastelandCoupe.fbx");
            Assert.That(model, Is.Not.Null, "WastelandCoupe.fbx must load");
            Transform bodyNode = null;
            foreach (Transform node in model.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == "Body") { bodyNode = node; break; }
            }
            Assert.That(bodyNode, Is.Not.Null, "FBX Body node must exist");
            Mesh bodyMesh = bodyNode.GetComponent<MeshFilter>().sharedMesh;
            Material[] bodyMaterials = bodyNode.GetComponent<MeshRenderer>().sharedMaterials;
            int rearLightsSlot = System.Array.FindIndex(bodyMaterials, m => m != null && m.name == "RearLights");
            Assert.That(rearLightsSlot, Is.GreaterThanOrEqualTo(0), "FBX Body must have a RearLights material slot");
            Bounds rearLights = bodyMesh.GetSubMesh(rearLightsSlot).bounds;
            Assert.That(rearLights.max.z, Is.LessThan(-1.9f),
                "the FBX RearLights slot must be at the rear (-Z) where the lamp overlays are placed (bounds " + rearLights + ")");
            Assert.That(tail.bounds.min.z, Is.LessThan(rearLights.max.z + 0.05f),
                "tail overlays must sit at/behind the RearLights housing depth");
            Assert.That(tail.bounds.max.z, Is.GreaterThan(rearLights.min.z - 0.1f),
                "tail overlays must overlap the RearLights housing depth");
            Assert.That(tail.bounds.min.y, Is.LessThan(rearLights.max.y), "tail overlay below the top of the RearLights housing");
            Assert.That(tail.bounds.max.y, Is.GreaterThan(rearLights.min.y), "tail overlay above the bottom of the RearLights housing");
            Assert.That(tail.bounds.min.x, Is.GreaterThanOrEqualTo(rearLights.min.x - 0.02f),
                "tail overlay must not overhang the left housing");
            Assert.That(tail.bounds.min.x, Is.LessThanOrEqualTo(rearLights.min.x + 0.10f),
                "tail overlay must cover the left lens");
            Assert.That(tail.bounds.max.x, Is.LessThanOrEqualTo(rearLights.max.x + 0.02f),
                "tail overlay must not overhang the right housing");
            Assert.That(tail.bounds.max.x, Is.GreaterThanOrEqualTo(rearLights.max.x - 0.10f),
                "tail overlay must cover the right lens");
        }
    }
}
