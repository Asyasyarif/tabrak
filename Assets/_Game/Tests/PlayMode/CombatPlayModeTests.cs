using System;
using System.Collections;
using NUnit.Framework;
using RoadCombat.Combat;
using RoadCombat.Core;
using RoadCombat.Gameplay.Input;
using RoadCombat.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using EntityId = RoadCombat.Core.EntityId;

namespace RoadCombat.Tests.PlayMode
{
    /// <summary>Test combat input adapter (non-consuming held state).</summary>
    public sealed class FakeCombatInput : MonoBehaviour, ICombatInputSource
    {
        public bool FireHeld;
        public bool SpecialHeld;

        public bool IsFireHeld => FireHeld;
        public bool IsSpecialHeld => SpecialHeld;
    }

    /// <summary>
    /// Combat slice PlayMode checks (plan §10.4 acceptance + owner round 13): holding fire damages
    /// and destroys a dummy, the dummy respawns; the MG fires 12 rounds/s straight from the muzzle
    /// socket (tracer starts at the barrel tip), never bends toward a locked off-axis target, and
    /// keeps firing for 60 s of held fire with a steer thumb and a drifting/extra pointer;
    /// Special fires exactly one rocket per press and respects cooldown, the rocket explodes with
    /// area damage; the HUD crosshair projects the gun-line aim point (not screen centre), hides
    /// behind the camera, tints on an enemy, kicks per shot and never blocks touches; sustained
    /// fire after warmup allocates no managed memory (GC.GetAllocatedBytesForCurrentThread delta)
    /// with pooled VFX counts unchanged.
    /// </summary>
    public class CombatPlayModeTests
    {
        private const float Dt = 1f / 60f;

        private sealed class CombatRig
        {
            public GameObject Ground;
            public GameObject Combat;
            public GameObject DummyObject;
            public GameObject WeaponObject;
            public GameObject MuzzleObject;
            public GameObject InputObject;
            public GameObject HudCanvas;
            public GameObject HudObject;
            public CombatVfxSystem Vfx;
            public TargetRegistry Registry;
            public VehicleWeapons Weapons;
            public TargetDummy Dummy;
            public FakeCombatInput Input;
            public Vector3 DummyHome;
        }

        private CombatRig activeRig;
        private float savedFixedDeltaTime;

        [SetUp]
        public void SetUp()
        {
            savedFixedDeltaTime = Time.fixedDeltaTime;
            activeRig = null;
        }

        [TearDown]
        public void TearDown()
        {
            DestroyActiveRig();
            Time.fixedDeltaTime = savedFixedDeltaTime;
        }

        private void DestroyActiveRig()
        {
            if (activeRig == null) return;
            DestroyObject(activeRig.WeaponObject);
            DestroyObject(activeRig.DummyObject);
            DestroyObject(activeRig.InputObject);
            DestroyObject(activeRig.Ground);
            DestroyObject(activeRig.Combat);
            DestroyObject(activeRig.MuzzleObject);
            DestroyObject(activeRig.HudObject);
            DestroyObject(activeRig.HudCanvas);
            activeRig = null;
        }

        private static void DestroyObject(GameObject go)
        {
            if (go != null) UnityEngine.Object.DestroyImmediate(go);
        }

        private CombatRig CreateRig(float dummyHealth, float respawnDelay = 4f, float specialCooldown = 6f)
        {
            var rig = new CombatRig();

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "CombatTestGround";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            rig.Ground = ground;

            var combat = new GameObject("CombatTest");
            rig.Combat = combat;
            rig.Registry = combat.AddComponent<TargetRegistry>();
            rig.Vfx = combat.AddComponent<CombatVfxSystem>();

            // Dummy at 12 m straight ahead of the weapon muzzle; spawn inactive so fields (maxHealth)
            // are set before Awake creates the HealthState.
            rig.DummyHome = new Vector3(0f, 0.56f, 12f);
            var dummyGo = new GameObject("TargetDummy");
            dummyGo.SetActive(false);
            dummyGo.transform.position = rig.DummyHome;
            var body = dummyGo.AddComponent<Rigidbody>();
            body.mass = 40f;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            var collider = dummyGo.AddComponent<CapsuleCollider>();
            collider.radius = 0.42f;
            collider.height = 1.12f;

            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var barrelCollider = barrel.GetComponent<Collider>();
            if (barrelCollider != null) UnityEngine.Object.DestroyImmediate(barrelCollider);
            barrel.transform.SetParent(dummyGo.transform, false);
            barrel.transform.localPosition = Vector3.zero;
            barrel.transform.localScale = new Vector3(0.84f, 0.56f, 0.84f);

            var dummy = dummyGo.AddComponent<TargetDummy>();
            dummy.targetId = 1;
            dummy.team = 1;
            dummy.maxHealth = dummyHealth;
            dummy.respawnDelay = respawnDelay;
            dummy.registry = rig.Registry;
            dummy.vfx = rig.Vfx;
            dummy.body = body;
            dummy.hitCollider = collider;
            dummy.visuals = new[] { barrel.GetComponent<Renderer>() };
            rig.DummyObject = dummyGo;
            rig.Dummy = dummy;
            dummyGo.SetActive(true);

            // Weapon rig at the real Raycast rest pose on flat ground (root y 0.8645) with the real
            // measured minigun barrel-tip socket: root-local (-0.2583, 0.2685, 2.0829) -> world
            // y 1.133 m. The dummy capsule top is 1.12 m, so a level gun line would fly over it;
            // the 1.5 deg downward gun pitch is what makes the straight (no auto-aim) line hit.
            var weaponGo = new GameObject("Weapons");
            weaponGo.transform.position = new Vector3(0f, 0.8645f, 0f);
            weaponGo.transform.rotation = Quaternion.identity;
            rig.WeaponObject = weaponGo;
            var weapons = weaponGo.AddComponent<VehicleWeapons>();
            weapons.autoTick = false;

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(weaponGo.transform, false);
            muzzle.transform.localPosition = new Vector3(-0.2583f, 0.2685f, 2.0829f);
            rig.MuzzleObject = muzzle;

            var inputGo = new GameObject("Input");
            rig.InputObject = inputGo;
            var input = inputGo.AddComponent<FakeCombatInput>();
            rig.Input = input;

            weapons.ownerRoot = weaponGo.transform;
            weapons.inputSourceBehaviour = input;
            weapons.muzzleA = muzzle.transform;
            weapons.rocketSocket = null; // rig launches the rocket from the muzzle socket fallback
            weapons.registry = rig.Registry;
            weapons.vfx = rig.Vfx;
            weapons.machineGun = MachineGunConfig.Default;
            RocketConfig rocket = RocketConfig.Default;
            rocket.cooldownSeconds = specialCooldown;
            weapons.rocket = rocket;
            weapons.targeting = TargetingConfig.Default;
            weapons.team = 0;
            weapons.ownerIdValue = 1;
            weapons.weaponsEnabled = true;
            weapons.specialUnlocked = true;
            weapons.Rebind();
            rig.Weapons = weapons;

            activeRig = rig;
            return rig;
        }

        private static void StepWeapons(CombatRig rig, int steps, float dt = Dt)
        {
            for (int i = 0; i < steps; i++)
            {
                rig.Weapons.Step(dt);
                rig.Vfx.Tick(dt);
            }
        }

        // ---------------------------------------------------------------- machine gun

        [UnityTest]
        public IEnumerator HoldingFire_DamagesAndDestroysDummy_ThenDummyRespawns()
        {
            CombatRig rig = CreateRig(dummyHealth: 60f, respawnDelay: 0.25f);
            yield return null; // Start(): dummy registers, VFX emitters created
            Physics.SyncTransforms();

            int hitEvents = 0;
            bool lastHitKilled = false;
            rig.Registry.Feedback.HitConfirmed += (point, killed) =>
            {
                hitEvents++;
                lastHitKilled = killed;
            };

            rig.Input.FireHeld = true;
            StepWeapons(rig, 3);
            Assert.That(rig.Weapons.ShotsFired, Is.GreaterThanOrEqualTo(1), "holding fire fires the machine gun");
            Assert.That(rig.Dummy.Health.Current, Is.LessThan(60f), "a hit damages the dummy");
            Assert.That(hitEvents, Is.GreaterThanOrEqualTo(1));

            // Owner round 13: 0.95 dmg / shot at 12 rounds/s -> 64 hits (63.2 required) = ~5.3 s.
            // Step 6 s of held fire.
            StepWeapons(rig, 360);
            Assert.That(rig.Weapons.ShotsFired, Is.GreaterThanOrEqualTo(64));
            Assert.That(rig.Dummy.IsDead, Is.True, "the dummy is destroyed by sustained fire");
            Assert.That(rig.Dummy.Health.Current, Is.EqualTo(0f));
            Assert.That(lastHitKilled, Is.True, "death is reported on the killing hit");
            Assert.That(rig.Dummy.RespawnCountdown, Is.GreaterThan(0f));
            Assert.That(hitEvents, Is.GreaterThanOrEqualTo(60));
            Assert.That(rig.Dummy.hitCollider.enabled, Is.False, "dead dummy collider is disabled");
            Assert.That(rig.Dummy.body.isKinematic, Is.True);

            // Hold fire a bit longer while dead: the dead dummy takes no further damage events.
            int hitsAtDeath = hitEvents;
            StepWeapons(rig, 60);
            Assert.That(hitEvents, Is.EqualTo(hitsAtDeath), "dead dummy cannot be hit again");

            rig.Input.FireHeld = false;
            yield return new WaitForSeconds(0.5f);

            Assert.That(rig.Dummy.IsDead, Is.False, "dummy respawns after the delay");
            Assert.That(rig.Dummy.RespawnCount, Is.EqualTo(1));
            Assert.That(rig.Dummy.Health.Current, Is.EqualTo(60f).Within(1e-3f));
            Assert.That(rig.Dummy.Stage, Is.EqualTo(DamageStage.Intact));
            Assert.That(rig.Dummy.hitCollider.enabled, Is.True);
            Assert.That(rig.Dummy.body.isKinematic, Is.False);
            Assert.That(Vector3.Distance(rig.Dummy.transform.position, rig.DummyHome), Is.LessThan(0.05f));
            Assert.That(rig.Dummy.body.linearVelocity.magnitude, Is.LessThan(0.1f));
        }

        [UnityTest]
        public IEnumerator Dummy_TakesDamageStageAndImpulse_ResetsOnRespawn()
        {
            CombatRig rig = CreateRig(dummyHealth: 60f, respawnDelay: 0.2f);
            yield return null;
            Physics.SyncTransforms();

            var hit = new DamageRequest(30f, new EntityId(1), 0, DamageType.MachineGun,
                rig.Dummy.AimPoint, Vector3.forward, 1f, 1);
            rig.Dummy.ApplyDamage(in hit);
            yield return new WaitForFixedUpdate();

            Assert.That(rig.Dummy.Health.Current, Is.EqualTo(30f).Within(1e-3f));
            Assert.That(rig.Dummy.Stage, Is.EqualTo(DamageStage.Wrecked), "30/60 = 0.50 -> Wrecked");
            Assert.That(rig.Dummy.transform.position.z, Is.GreaterThan(rig.DummyHome.z), "impulse pushes the Rigidbody");

            var killing = new DamageRequest(100f, new EntityId(1), 0, DamageType.MachineGun,
                rig.Dummy.AimPoint, Vector3.forward, 0f, 2);
            rig.Dummy.ApplyDamage(in killing);
            Assert.That(rig.Dummy.IsDead, Is.True);
            Assert.That(rig.Dummy.Health.Current, Is.EqualTo(0f));

            yield return new WaitForSeconds(0.4f);
            Assert.That(rig.Dummy.IsDead, Is.False);
            Assert.That(rig.Dummy.RespawnCount, Is.EqualTo(1));
            Assert.That(rig.Dummy.Health.Current, Is.EqualTo(60f).Within(1e-3f));
            Assert.That(rig.Dummy.Stage, Is.EqualTo(DamageStage.Intact));
            Assert.That(Vector3.Distance(rig.Dummy.transform.position, rig.DummyHome), Is.LessThan(0.05f));
        }

        // ---------------------------------------------------------------- special

        [UnityTest]
        public IEnumerator Special_FiresOneRocketPerPress_AndRespectsCooldown()
        {
            CombatRig rig = CreateRig(dummyHealth: 1000f, specialCooldown: 0.5f);
            yield return null;
            Physics.SyncTransforms();

            // First press: one activation, one rocket in flight.
            rig.Input.SpecialHeld = true;
            StepWeapons(rig, 1);
            Assert.That(rig.Weapons.SpecialActivations, Is.EqualTo(1));
            Assert.That(rig.Weapons.Rockets.ActiveCount, Is.EqualTo(1));

            // Holding the button does not re-fire (rising edge only), even past the cooldown.
            StepWeapons(rig, 40); // 0.67 s > 0.5 s cooldown
            Assert.That(rig.Weapons.SpecialActivations, Is.EqualTo(1), "holding must not repeat");
            Assert.That(rig.Weapons.Rockets.ActiveCount, Is.EqualTo(1));

            // Release + immediate press: cooldown is already elapsed -> second activation.
            rig.Input.SpecialHeld = false;
            StepWeapons(rig, 1);
            rig.Input.SpecialHeld = true;
            StepWeapons(rig, 1);
            Assert.That(rig.Weapons.SpecialActivations, Is.EqualTo(2));
            Assert.That(rig.Weapons.Rockets.ActiveCount, Is.EqualTo(2));

            // Fresh rig, cooldown still running: a second press is swallowed.
            DestroyActiveRig();
            CombatRig second = CreateRig(dummyHealth: 1000f, specialCooldown: 0.6f);
            yield return null;
            Physics.SyncTransforms();

            second.Input.SpecialHeld = true;
            StepWeapons(second, 1);
            Assert.That(second.Weapons.SpecialActivations, Is.EqualTo(1));
            second.Input.SpecialHeld = false;
            StepWeapons(second, 2);
            second.Input.SpecialHeld = true;
            StepWeapons(second, 1);
            Assert.That(second.Weapons.SpecialActivations, Is.EqualTo(1), "press during cooldown is rejected");
            Assert.That(second.Weapons.Rockets.ActiveCount, Is.EqualTo(1));

            // Wait out the cooldown, release and press again.
            second.Input.SpecialHeld = false;
            StepWeapons(second, 40); // 0.67 s > 0.6 s
            second.Input.SpecialHeld = true;
            StepWeapons(second, 1);
            Assert.That(second.Weapons.SpecialActivations, Is.EqualTo(2));
            Assert.That(second.Weapons.Rockets.ActiveCount, Is.EqualTo(2));

            // Let the rockets fly (FixedUpdate): both explode on the target and return to the pool.
            second.Input.SpecialHeld = false;
            yield return new WaitForSeconds(1.2f);
            Assert.That(second.Weapons.Rockets.ActiveCount, Is.EqualTo(0), "rockets return to the pool after exploding");
            Assert.That(second.Dummy.Health.Current, Is.LessThan(1000f), "rocket explosion damages the dummy");
        }

        [UnityTest]
        public IEnumerator SpecialRocket_HomingExplodesWithAreaDamageAndImpulse()
        {
            CombatRig rig = CreateRig(dummyHealth: 1000f);
            yield return null;
            Physics.SyncTransforms();

            rig.Input.SpecialHeld = true;
            StepWeapons(rig, 1);
            rig.Input.SpecialHeld = false;
            Assert.That(rig.Weapons.Rockets.ActiveCount, Is.EqualTo(1));

            float healthBefore = rig.Dummy.Health.Current;
            yield return new WaitForSeconds(1.2f);

            Assert.That(rig.Weapons.Rockets.ActiveCount, Is.EqualTo(0));
            float applied = healthBefore - rig.Dummy.Health.Current;
            Assert.That(applied, Is.GreaterThan(8f), "explosion deals area damage");
            Assert.That(applied, Is.LessThanOrEqualTo(22.5f), "explosion damage is capped at center damage");
            Assert.That(rig.Dummy.transform.position.z, Is.GreaterThan(rig.DummyHome.z), "explosion impulse shoves the dummy");
        }

        // ---------------------------------------------------------------- input adapter + HUD

        [UnityTest]
        public IEnumerator TouchAdapter_DoesNotConsumeVehicleInputEdges()
        {
            CombatRig rig = CreateRig(dummyHealth: 1000f);
            yield return null;
            Physics.SyncTransforms();

            // Replace the fake with the real TouchInputDriver -> TouchCombatInput adapter chain.
            DestroyObject(rig.InputObject);
            var driverGo = new GameObject("TouchInput");
            rig.InputObject = driverGo;
            var driver = driverGo.AddComponent<TouchInputDriver>();
            var adapter = driverGo.AddComponent<TouchCombatInput>();
            adapter.driver = driver;
            rig.Weapons.inputSourceBehaviour = adapter;
            rig.Weapons.Rebind();

            driver.Press(TouchControl.Special, 1);
            driver.Press(TouchControl.Fire, 2);

            // The vehicle samples first and consumes the Special latch exactly once.
            VehicleInputFrame frame1 = driver.Sample();
            VehicleInputFrame frame2 = driver.Sample();
            Assert.That(frame1.SpecialPressed, Is.True, "vehicle still sees the Special press");
            Assert.That(frame2.SpecialPressed, Is.False, "the latch is consumed by Sample()");

            Assert.That(adapter.IsSpecialHeld, Is.True, "combat reads non-consuming held state");
            Assert.That(adapter.IsFireHeld, Is.True);

            StepWeapons(rig, 1);
            Assert.That(rig.Weapons.SpecialActivations, Is.EqualTo(1), "one rocket from the special press");
            Assert.That(rig.Weapons.ShotsFired, Is.EqualTo(1), "machine gun fires while Fire is held");

            // Holding keeps firing the MG but never repeats the special.
            StepWeapons(rig, 30);
            Assert.That(rig.Weapons.SpecialActivations, Is.EqualTo(1));
            Assert.That(rig.Weapons.ShotsFired, Is.GreaterThan(1));

            driver.Release(TouchControl.Special, 1);
            driver.Release(TouchControl.Fire, 2);
            Assert.That(adapter.IsSpecialHeld, Is.False);
        }

        [UnityTest]
        public IEnumerator CombatHud_BuildsFromCode_AndUpdatesOnLockAndHit()
        {
            CombatRig rig = CreateRig(dummyHealth: 1000f);
            yield return null;
            Physics.SyncTransforms();

            var canvasGo = new GameObject("TouchCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rig.HudCanvas = canvasGo;

            var camGo = new GameObject("HudCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 3f, -6f);
            cam.transform.LookAt(new Vector3(0f, 0.6f, 12f));

            var hudGo = new GameObject("CombatHud", typeof(RectTransform));
            hudGo.transform.SetParent(canvasGo.transform, false);
            rig.HudObject = hudGo;
            var hud = hudGo.AddComponent<CombatHud>();
            hud.weapons = rig.Weapons;
            hud.worldCamera = cam;

            rig.Input.FireHeld = true;
            StepWeapons(rig, 3);
            yield return null; // Awake built the UI, LateUpdate ran a frame
            yield return null;

            Assert.That(hudGo.transform.childCount, Is.GreaterThanOrEqualTo(5), "HUD hierarchy was built");
            Assert.That(rig.Dummy.Health.Current, Is.LessThan(1000f), "hit events flowed to the HUD without errors");
            Assert.That(hud.ReticleVisible, Is.True, "crosshair is visible when the aim point is in front of the camera");
            Assert.That(hud.ReticleOnEnemy, Is.True, "crosshair tint tells the truth: gun line is on the enemy dummy");
            foreach (Graphic graphic in hudGo.GetComponentsInChildren<Graphic>(true))
            {
                Assert.That(graphic.raycastTarget, Is.False, "HUD graphic '" + graphic.name + "' must not block touch controls");
            }
            rig.Input.FireHeld = false;

            UnityEngine.Object.Destroy(camGo);
        }

        // ---------------------------------------------------------------- round 13: origin, no auto-aim, hold, HUD

        [UnityTest]
        public IEnumerator MachineGun_ShotOriginAndTracerStartAreTheMuzzleSocket()
        {
            CombatRig rig = CreateRig(dummyHealth: 100000f);
            yield return null;
            Physics.SyncTransforms();

            // Move the muzzle socket off the root axis so the origin is provably the socket.
            rig.MuzzleObject.transform.localPosition = new Vector3(0.25f, 0.4f, 0.9f);
            Physics.SyncTransforms();

            // Wall in front of the muzzle line: front face at z = 8 - 0.5 = 7.5.
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "ShotWall";
            wall.transform.position = new Vector3(0.25f, 2f, 8f);
            wall.transform.localScale = new Vector3(3f, 4f, 1f);
            Physics.SyncTransforms();

            rig.Input.FireHeld = true;
            rig.Weapons.Step(Dt);

            Vector3 muzzle = rig.MuzzleObject.transform.position;
            Assert.That(rig.Weapons.ShotsFired, Is.EqualTo(1));
            Assert.That((rig.Weapons.LastShotOrigin - muzzle).magnitude, Is.LessThan(1e-4f), "shot originates at the muzzle socket");
            Assert.That((rig.Vfx.LastTracerStart - muzzle).magnitude, Is.LessThan(1e-4f), "tracer starts at the barrel-tip socket");
            Assert.That(rig.Vfx.LastTracerEnd.z, Is.InRange(7.35f, 7.65f), "bullet hits the wall in front of the muzzle");
            Vector3 tracerVector = rig.Vfx.LastTracerEnd - muzzle;
            Assert.That(Vector3.Angle(rig.Weapons.GunLineDirection, tracerVector),
                Is.LessThanOrEqualTo(MachineGunConfig.Default.spreadDegrees + 0.05f), "tracer follows the pitched gun line");
            Assert.That(Mathf.Abs(rig.Vfx.LastTracerEnd.x - muzzle.x), Is.LessThan(0.15f), "ray travels along the muzzle line");
            Assert.That(rig.Vfx.LastTracerEnd.y, Is.LessThan(muzzle.y), "ray travels down the fixed 1.5 deg pitch");
            float shotAngle = Vector3.Angle(rig.Weapons.GunForward, rig.Weapons.LastShotDirection);
            Assert.That(shotAngle, Is.InRange(
                MachineGunConfig.Default.gunPitchDegrees - MachineGunConfig.Default.spreadDegrees - 0.05f,
                MachineGunConfig.Default.gunPitchDegrees + MachineGunConfig.Default.spreadDegrees + 0.05f),
                "direction is vehicle forward pitched down 1.5 deg + tiny spread");

            rig.Input.FireHeld = false;
            DestroyObject(wall);
        }

        [UnityTest]
        public IEnumerator MachineGun_PitchedGunLine_HitsStraightAheadDummyAt6_15_30m_AndAimPointLiesOnShotLine()
        {
            CombatRig rig = CreateRig(dummyHealth: 100000f);
            yield return null;
            Physics.SyncTransforms();

            MachineGunConfig gun = rig.Weapons.machineGun;
            gun.spreadDegrees = 0f;
            rig.Weapons.machineGun = gun;

            // The rig uses the real measured barrel-tip socket (world y 1.133 m). The 1.12 m dummy
            // capsule top is below it, so a level gun line would fly over every target below and
            // only the fixed downward pitch makes these straight-ahead hits possible.
            Assert.That(rig.Weapons.MuzzlePosition.y, Is.EqualTo(1.133f).Within(0.002f), "rig uses the real hood barrel-tip height");
            Assert.That(rig.Weapons.MuzzlePosition.y, Is.GreaterThan(1.12f), "level gun line would pass above the 1.12 m dummy capsule");
            Assert.That(rig.Weapons.GunLineDirection.y, Is.LessThan(0f), "gun line points down by the configured pitch");

            // Straight ahead of the measured barrel tip (the hood minigun sits 0.258 m left of the
            // car centreline), on flat ground at the dummy's resting capsule height.
            float muzzleX = rig.MuzzleObject.transform.position.x;
            float[] distances = { 6f, 15f, 30f };
            for (int i = 0; i < distances.Length; i++)
            {
                float distance = distances[i];
                rig.Dummy.transform.position = new Vector3(muzzleX, 0.56f, distance);
                rig.Dummy.body.linearVelocity = Vector3.zero;
                rig.Dummy.body.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();

                float healthBefore = rig.Dummy.Health.Current;
                int shotsBefore = rig.Weapons.ShotsFired;
                rig.Input.FireHeld = true;
                rig.Weapons.Step(Dt);
                rig.Vfx.Tick(Dt);
                rig.Input.FireHeld = false;

                Assert.That(rig.Weapons.ShotsFired, Is.EqualTo(shotsBefore + 1), "one shot fired at " + distance + " m");
                Assert.That(rig.Dummy.Health.Current, Is.LessThan(healthBefore), "dummy straight ahead at " + distance + " m is hit");

                // Crosshair aim point and shot line must agree exactly with spread 0.
                Vector3 shotDir = rig.Weapons.LastShotDirection;
                Vector3 toAim = rig.Weapons.AimPoint - rig.Weapons.LastShotOrigin;
                Vector3 perpendicular = toAim - Vector3.Dot(toAim, shotDir) * shotDir;
                Assert.That(perpendicular.magnitude, Is.LessThan(1e-3f), "crosshair aim point lies on the shot line at " + distance + " m");
                Assert.That(Vector3.Dot(toAim, shotDir), Is.GreaterThan(0f), "aim point is in front of the muzzle");
                Assert.That(rig.Weapons.AimHasHit, Is.True, "gun line hit the dummy at " + distance + " m");
                Assert.That(rig.Weapons.AimOnEnemy, Is.True, "crosshair is tinted on the dummy at " + distance + " m");

                // Let the 0.083 s fire interval elapse before the next distance.
                StepWeapons(rig, 6);
            }
        }

        [UnityTest]
        public IEnumerator MachineGun_DoesNotAutoAim_LockedOffAxisTargetTakesNoDamage()
        {
            CombatRig rig = CreateRig(dummyHealth: 1000f);
            yield return null;
            Physics.SyncTransforms();

            // Target 4 m to the right, 12 m ahead (~19.6 deg off the gun line): inside the 45 deg
            // rocket lock cone and range, so the old MG bent every bullet onto it.
            rig.Dummy.transform.position = new Vector3(4f, rig.DummyHome.y, rig.DummyHome.z);
            Physics.SyncTransforms();

            rig.Input.FireHeld = true;
            for (int i = 0; i < 2; i++)
            {
                rig.Weapons.Step(Dt);
                rig.Vfx.Tick(Dt);
            }
            Assert.That(rig.Weapons.HasLock, Is.True, "rocket lock-on still acquires the off-axis target");
            Assert.That(rig.Weapons.LockedTarget, Is.SameAs(rig.Dummy));

            for (int i = 0; i < 30; i++)
            {
                rig.Weapons.Step(Dt);
                rig.Vfx.Tick(Dt);
            }

            Assert.That(rig.Weapons.ShotsFired, Is.GreaterThanOrEqualTo(5));
            Assert.That(rig.Dummy.Health.Current, Is.EqualTo(1000f), "MG bullets go straight; they never bend to the lock");
            Assert.That(rig.Weapons.AimOnEnemy, Is.False, "gun line is not on the enemy");
            Vector3 expectedAim = rig.Weapons.MuzzlePosition + rig.Weapons.GunLineDirection * MachineGunConfig.Default.range;
            Assert.That((rig.Weapons.AimPoint - expectedAim).magnitude, Is.LessThan(0.001f), "aim point is the max-range point along the pitched gun line");
            rig.Input.FireHeld = false;
        }

        [UnityTest]
        public IEnumerator HeldFire_WithSteerThumbAndDriftingPointer_KeepsFiringFor60Seconds()
        {
            CombatRig rig = CreateRig(dummyHealth: 100000f);
            yield return null;
            Physics.SyncTransforms();

            // Real input path: TouchInputDriver -> TouchCombatInput -> VehicleWeapons, Fire pressed
            // through TouchControlButton (the uGUI adapter), steer thumb on the analog stick.
            DestroyObject(rig.InputObject);
            var driverGo = new GameObject("TouchInput");
            rig.InputObject = driverGo;
            var driver = driverGo.AddComponent<TouchInputDriver>();
            var adapter = driverGo.AddComponent<TouchCombatInput>();
            adapter.driver = driver;
            rig.Weapons.inputSourceBehaviour = adapter;
            rig.Weapons.Rebind();

            var eventSystemGo = new GameObject("EventSystem");
            var eventSystem = eventSystemGo.AddComponent<EventSystem>();
            var fireGo = new GameObject("FireButton");
            var fireButton = fireGo.AddComponent<TouchControlButton>();
            fireButton.driver = driver;
            fireButton.control = TouchControl.Fire;
            var pointer = new PointerEventData(eventSystem) { pointerId = 2 };

            // Other thumb owns the steer stick; a third finger taps Special and releases.
            driver.SetStick(1, 0.8f, 0.9f, 0f);
            fireButton.OnPointerDown(pointer);
            Assert.That(adapter.IsFireHeld, Is.True, "Fire is held after pointer down");
            driver.Press(TouchControl.Special, 3);
            driver.Release(TouchControl.Special, 3);
            driver.ReleaseStick(1);
            driver.SetStick(4, -0.5f, 1f, 0f);
            Assert.That(adapter.IsFireHeld, Is.True, "Fire hold survives the steer thumb moving and other pointers");

            // 60 s of held fire at the 60 Hz fixed step.
            int shotsAtHalf = 0;
            for (int i = 0; i < 3600; i++)
            {
                rig.Weapons.Step(Dt);
                rig.Vfx.Tick(Dt);
                if (i == 3539) shotsAtHalf = rig.Weapons.ShotsFired;
            }

            Assert.That(rig.Weapons.ShotsFired, Is.InRange(700, 730), "held Fire keeps firing about 12 rounds/s for 60 s");
            Assert.That(rig.Weapons.ShotsFired - shotsAtHalf, Is.GreaterThanOrEqualTo(10), "still firing in the final second");
            Assert.That(adapter.IsFireHeld, Is.True);

            int beforeRelease = rig.Weapons.ShotsFired;
            fireButton.OnPointerUp(pointer);
            Assert.That(adapter.IsFireHeld, Is.False, "lifting the pointer releases Fire");
            for (int i = 0; i < 30; i++)
            {
                rig.Weapons.Step(Dt);
                rig.Vfx.Tick(Dt);
            }
            Assert.That(rig.Weapons.ShotsFired, Is.EqualTo(beforeRelease), "release stops the machine gun");

            DestroyObject(eventSystemGo);
            DestroyObject(fireGo);
        }

        [UnityTest]
        public IEnumerator CombatHud_ReticleProjectsAimPoint_NotScreenCentre_TintsKicksAndHidesBehindCamera()
        {
            CombatRig rig = CreateRig(dummyHealth: 100000f);
            yield return null;
            Physics.SyncTransforms();

            var canvasGo = new GameObject("TouchCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rig.HudCanvas = canvasGo;

            var camGo = new GameObject("HudCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.transform.position = new Vector3(-8f, 4f, -6f);
            cam.transform.LookAt(new Vector3(8f, 0.5f, 20f));

            var hudGo = new GameObject("CombatHud", typeof(RectTransform));
            hudGo.transform.SetParent(canvasGo.transform, false);
            rig.HudObject = hudGo;
            var hud = hudGo.AddComponent<CombatHud>();
            hud.weapons = rig.Weapons;
            hud.worldCamera = cam;
            hud.aimSharpness = 1000f; // effectively instant so the assertion is exact
            hud.kickSeconds = 2f;

            rig.Input.FireHeld = true;
            rig.Weapons.Step(Dt);
            yield return null;
            yield return null;
            yield return null;

            Vector3 viewport = cam.WorldToViewportPoint(rig.Weapons.AimPoint);
            Assert.That(viewport.z, Is.GreaterThan(0.02f));
            var expectedScreen = new Vector2(viewport.x * Screen.width, viewport.y * Screen.height);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)hudGo.transform, expectedScreen, null, out Vector2 expectedLocal);

            Assert.That(hud.ReticleVisible, Is.True);
            Assert.That((hud.ReticleAnchoredPosition - expectedLocal).magnitude, Is.LessThan(4f),
                "reticle sits on the projected gun-line aim point");
            Assert.That(hud.ReticleAnchoredPosition.magnitude, Is.GreaterThan(40f), "reticle is not a fixed screen-centre dot");
            Assert.That(hud.ReticleOnEnemy, Is.True, "reticle is tinted because the gun line hits the enemy dummy");
            Assert.That(hud.ReticleScale, Is.GreaterThan(1.02f), "crosshair kicks when a shot is fired");
            rig.Input.FireHeld = false;

            // Camera turned away: the aim point is behind the camera, the reticle hides.
            cam.transform.rotation = Quaternion.LookRotation(cam.transform.position - rig.Weapons.AimPoint);
            yield return null;
            yield return null;
            Assert.That(hud.ReticleVisible, Is.False, "reticle hides when the aim point is behind the camera");

            UnityEngine.Object.Destroy(camGo);
        }

        [UnityTest]
        public IEnumerator HeldFire_HoldsStraightRecoilAndVariesAudioOnlyOnAcceptedShots()
        {
            CombatRig rig = CreateRig(100000f);
            var view = new GameObject("TestChase");
            view.transform.SetParent(rig.Combat.transform);
            CameraRig camera = view.AddComponent<CameraRig>();
            camera.target = rig.WeaponObject.transform;
            camera.BindCombatRegistry(rig.Registry);
            yield return null;
            yield return null;
            camera.SetShakeLevel(CameraRig.ShakeLevel.Low);
            Vector3 origin = view.transform.position;
            Quaternion rest = view.transform.rotation;
            int pulses = 0;
            rig.Registry.Feedback.ShotFired += (owner, kind) =>
            {
                Assert.That(owner, Is.EqualTo(camera.target));
                Assert.That(kind, Is.EqualTo(ShotKind.MachineGun));
                pulses++;
            };
            rig.Input.FireHeld = true;
            rig.Weapons.Step(Dt);
            yield return null;
            Vector3 delta = Quaternion.Inverse(rest) * (view.transform.position - origin);
            Assert.That(delta.z, Is.EqualTo(-0.0015f).Within(0.00005f));
            Assert.That(Mathf.Abs(delta.x) + Mathf.Abs(delta.y), Is.LessThan(0.00005f));
            Assert.That(Quaternion.Angle(rest, view.transform.rotation), Is.LessThan(0.01f));
            Assert.That(camera.ShakeTrauma, Is.Zero);
            StepWeapons(rig, 20);
            Assert.That(pulses, Is.EqualTo(rig.Weapons.ShotsFired));
            Assert.That(pulses, Is.GreaterThanOrEqualTo(4));
            yield return null;
            Assert.That(Vector3.Distance(origin, view.transform.position), Is.EqualTo(0.0015f).Within(0.00005f));
            camera.SetShakeLevel(CameraRig.ShakeLevel.Off);
            camera.AddShake(origin, 1f);
            StepWeapons(rig, 6);
            yield return null;
            Assert.That(camera.ShakeTrauma, Is.Zero);
            Assert.That(Vector3.Distance(origin, view.transform.position), Is.LessThan(0.00005f));
            Assert.That(Quaternion.Angle(rest, view.transform.rotation), Is.LessThan(0.01f));
            var voices = rig.Vfx.transform.Find("VfxPoolRoot").GetComponents<AudioSource>();
            Assert.That(voices.Length, Is.EqualTo(4));
            foreach (var voice in voices)
            {
                Assert.That(voice.playOnAwake, Is.False);
                Assert.That(voice.pitch, Is.InRange(0.969f, 1.031f));
                Assert.That(voice.clip, Is.Not.Null);
            }
            Assert.That(voices[0].pitch, Is.Not.EqualTo(voices[1].pitch));
            var flash = rig.MuzzleObject.transform.Find("MuzzleFlashRig/MuzzleFlash_0").GetComponent<ParticleSystem>();
            Assert.That(flash.main.loop, Is.False);
            Assert.That(flash.main.playOnAwake, Is.False);
        }

        [UnityTest]
        public IEnumerator Marks_FollowHitSurfaceRecycleAndExpire()
        {
            CombatRig rig = CreateRig(1000f);
            var pool = new GameObject("TestMarkPool");
            pool.transform.SetParent(rig.Combat.transform);
            pool.SetActive(false);
            var fx = pool.AddComponent<CombatVfxSystem>();
            var mark = new GameObject("TestMark");
            mark.transform.SetParent(rig.Combat.transform);
            fx.bulletHolePrefab = mark;
            pool.SetActive(true);
            yield return null;
            Physics.SyncTransforms();
            Collider wall = rig.Dummy.hitCollider;
            Assert.That(wall.Raycast(new Ray(wall.bounds.center - Vector3.forward * 3f, Vector3.forward),
                out RaycastHit hit, 4f), Is.True);
            int before = fx.PooledObjectCount;
            for (int i = 0; i < 50; i++) fx.MarkHit(in hit);
            Transform first = pool.transform.Find("VfxPoolRoot/TestMark(Clone)");
            Assert.That(Vector3.Dot(-first.forward, hit.normal), Is.GreaterThan(0.999f));
            Assert.That(Vector3.Distance(first.position, hit.point), Is.EqualTo(0.004f).Within(0.001f));
            Vector3 start = first.position;
            wall.transform.position += Vector3.right;
            fx.Tick(Dt);
            Assert.That(Vector3.Distance(first.position, start + Vector3.right), Is.LessThan(0.001f));
            fx.Tick(5f);
            Assert.That(first.gameObject.activeSelf, Is.False);
            Assert.That(fx.PooledObjectCount, Is.EqualTo(before));
        }

        // ---------------------------------------------------------------- allocations

        [UnityTest]
        public IEnumerator SustainedFire_AfterWarmup_DoesNotAllocateManagedMemory()
        {
            CombatRig rig = CreateRig(dummyHealth: 100000f);
            yield return null;
            Physics.SyncTransforms();

            rig.Vfx.autoTick = false;
            rig.Weapons.autoTick = false;

            // Warmup: 2 s of held fire = 24 shots (pooled VFX, flash/shells/smoke, hit parsing and
            // tracers all touched once; the muzzle flash rig is attached during Rebind/Awake).
            rig.Input.FireHeld = true;
            StepWeapons(rig, 120);
            Assert.That(rig.Weapons.ShotsFired, Is.GreaterThanOrEqualTo(20));
            Assert.That(rig.Dummy.Health.Current, Is.LessThan(100000f), "warmup shots hit the dummy");

            int vfxPoolBefore = rig.Vfx.PooledObjectCount;

            // Sustained fire: 8 s (480 fixed steps) = 96 shots at 12 rounds/s.
            const int measuredSteps = 480;
            long bytesBefore = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < measuredSteps; i++)
            {
                rig.Weapons.Step(Dt);
                rig.Vfx.Tick(Dt);
            }
            long bytesAfter = GC.GetAllocatedBytesForCurrentThread();
            long delta = bytesAfter - bytesBefore;

            Debug.Log("[RoadCombat.Combat.GC] steps=" + measuredSteps
                + " shots=" + rig.Weapons.ShotsFired
                + " allocatedBytes=" + delta
                + " vfxPool=" + rig.Vfx.PooledObjectCount);

            Assert.That(rig.Weapons.ShotsFired, Is.GreaterThanOrEqualTo(110), "sustained fire kept shooting at 12 rounds/s");
            Assert.That(rig.Dummy.Health.Current, Is.LessThan(100000f - 80f));
            Assert.That(rig.Vfx.PooledObjectCount, Is.EqualTo(vfxPoolBefore), "VFX pool does not grow");
            Assert.That(delta, Is.EqualTo(0L), "no managed allocation during sustained fire after warmup");
        }
    }
}
