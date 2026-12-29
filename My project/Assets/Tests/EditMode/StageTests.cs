using System;
using NUnit.Framework;
using RocketSim.Core;

namespace RocketSim.Tests
{
    public class StageTests
    {
        [Test] public void MultipleEnginesConsumeFuelAndPartialFinalStepStopsThem()
        {
            var stage = new RocketStage(100, 10, 2, 980.665, 100, .3, 1);
            stage.Engine.Enabled = true; stage.Engine.Throttle = 1;
            Assert.That(stage.Burn(2), Is.EqualTo(2).Within(1e-10));
            Assert.That(stage.FuelKg, Is.EqualTo(6).Within(1e-10));
            Assert.That(stage.Burn(5), Is.EqualTo(3).Within(1e-10));
            Assert.That(stage.FuelKg, Is.Zero);
            Assert.That(stage.Engine.Enabled, Is.False);
        }

        [Test] public void DeltaVIncludesUpperStagesAndCapsule()
        {
            var lower = new RocketStage(100, 200, 1, 1000, 300, .3, 1);
            var upper = new RocketStage(50, 50, 1, 1000, 300, .3, 1);
            var system = GravitySystem.CreateSolarSystem();
            var rocket = RocketController.OnEarthSurface(system, 100, 1, 1000, 300);
            rocket.ConfigureStages(100, new[] { lower, upper });
            Assert.That(rocket.MassKg, Is.EqualTo(500));
            Assert.That(lower.RemainingDeltaV(rocket.StageUpperMass(0)), Is.EqualTo(300 * RocketEngine.StandardGravity * Math.Log(500.0 / 300)).Within(1e-9));
        }

        [Test] public void SeparationPreservesMassAndDetachedStageFallsAndCollides()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, DoubleVector2.Zero, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, new DoubleVector2(6372000, 0), new DoubleVector2(-500, 0), 0);
            rocket.ConfigureStages(100, new[] { new RocketStage(100, 10, 1, 1000, 300, .3, 1) });
            double before = rocket.MassKg;
            var stage = rocket.SeparateStage();
            var detached = new DetachedStage(stage, rocket.Position, rocket.Velocity, rocket.OrientationRadians);
            system.DetachedStages.Add(detached);
            Assert.That(rocket.MassKg + stage.MassKg, Is.EqualTo(before));
            rocket.Advance(3);
            Assert.That(detached.State, Is.EqualTo(ContactState.Crashed));
            Assert.That((detached.Position - earth.Position).Magnitude, Is.EqualTo(earth.RadiusMeters).Within(.01));
        }

        [Test] public void DetachedStageFollowsGravityIndependently()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, new DoubleVector2(7000000, 0), DoubleVector2.Zero);
            var stage = new DetachedStage(new RocketStage(100, 0, 1, 1000, 300, .3, 1), new DoubleVector2(7000000, 0), DoubleVector2.Zero, 0);
            system.DetachedStages.Add(stage);
            system.Advance(10);
            Assert.That(stage.Position.X, Is.LessThan(7000000));
            Assert.That(stage.Velocity.X, Is.LessThan(0));
            Assert.That(stage.State, Is.EqualTo(ContactState.Flying));
            Assert.That((stage.Position - system.TestPosition).Magnitude, Is.LessThan(1e-6));
        }

        [Test] public void SeparationImpulseConservesMomentumAndCreatesRelativeSpeed()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var initialVelocity = new DoubleVector2(120, 400);
            var system = new GravitySystem(new[] { earth }, DoubleVector2.Zero, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0,
                new DoubleVector2(7000000, 0), initialVelocity, 0);
            rocket.ConfigureStages(100, new[] { new RocketStage(200, 50, 1, 1000, 300, .3, 1) });
            var detached = rocket.SeparateStage(2, 20);
            var momentum = rocket.Velocity * rocket.MassKg + detached.Velocity * detached.Stage.MassKg;
            Assert.That((momentum - initialVelocity * 350).Magnitude, Is.LessThan(1e-8));
            Assert.That((rocket.Velocity - detached.Velocity).Magnitude, Is.EqualTo(2).Within(1e-10));
            Assert.That((rocket.Position - detached.Position).Magnitude, Is.EqualTo(20).Within(1e-8));
            Assert.That(system.DetachedStages.Count, Is.EqualTo(1));
        }

        [Test] public void CapsuleParachuteOpensDuringSafeDescentAndSlowsLanding()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, DoubleVector2.Zero, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0,
                new DoubleVector2(6371290, 0), new DoubleVector2(-100, 0), 0);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            rocket.Advance(10);
            Assert.That(rocket.ParachuteDeployed, Is.True);
            Assert.That(rocket.ParachuteState, Is.EqualTo(ParachutePhase.Open));
            Assert.That(rocket.ParachuteInflation, Is.EqualTo(1).Within(1e-8));
            Assert.That(rocket.Velocity.Magnitude, Is.LessThan(10));
            rocket.Advance(800);
            Assert.That(rocket.State, Is.EqualTo(ContactState.Landed));
        }

        [Test] public void ParachuteStaysHalfFoldedUntilTheGroundIsNear()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, DoubleVector2.Zero, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, new DoubleVector2(6376000, 0), new DoubleVector2(-100, 0), 0);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            double time = 0; bool reefed = false;
            while (rocket.State == ContactState.Flying && time < 600)
            {
                rocket.Advance(.5); time += .5;
                double height = rocket.HeightAbove(earth);
                if (height > 500 && height < 2000) { reefed = true; Assert.That(rocket.ParachuteInflation, Is.LessThan(.2)); }
            }
            Assert.That(reefed, Is.True); Assert.That(rocket.State, Is.EqualTo(ContactState.Landed));
            // From five kilometres to the ground in less than four minutes.
            Assert.That(time, Is.LessThan(240));
        }

        [Test] public void ParachuteTurnsCapsuleNoseAgainstAirflow()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var p = new DoubleVector2(earth.RadiusMeters + 1500, 0);
            var system = new GravitySystem(new[] { earth }, p, new DoubleVector2(-80, 0));
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, p, new DoubleVector2(-80, 0), Math.PI / 2);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            rocket.Advance(5);
            Assert.That(rocket.ParachuteDeployed, Is.True);
            Assert.That(Math.Abs(rocket.OrientationRadians), Is.LessThan(.05));
        }

        [Test] public void ParachuteWaitsUntilDescentIsSlowEnough()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, DoubleVector2.Zero, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0,
                new DoubleVector2(6375000, 0), new DoubleVector2(-300, 0), 0);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            rocket.Advance(.1);
            Assert.That(rocket.ParachuteDeployed, Is.False);
        }

        [Test] public void ParachuteRemainsPackedWhileAscendingOrWithStageAttached()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, DoubleVector2.Zero, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0,
                new DoubleVector2(6374000, 0), new DoubleVector2(-20, 0), 0);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.Advance(.1);
            Assert.That(rocket.ParachuteDeployed, Is.False);
            rocket.SeparateStage(0, 0);
            system.SetTestState(rocket.Position, new DoubleVector2(20, 0));
            rocket.Advance(.1);
            Assert.That(rocket.ParachuteDeployed, Is.False);
        }

        [Test] public void DetachedStageBurnsDuringFastReentry()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(6421000, 0);
            var velocity = new DoubleVector2(-1000, 7500);
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, velocity, Math.Atan2(-velocity.Y, -velocity.X));
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            var detached = rocket.SeparateStage(0, 0);
            rocket.Advance(5);
            Assert.That(detached.State, Is.EqualTo(ContactState.BurnedUp));
            Assert.That(detached.HeatLoad, Is.EqualTo(DetachedStage.BurnUpHeatLoad));
            Assert.That(rocket.State, Is.EqualTo(ContactState.Flying));
            Assert.That(rocket.HeatShieldRemaining, Is.LessThan(RocketController.HeatShieldCapacity));
            Assert.That(rocket.HeatLoad, Is.Zero);
        }

        [Test] public void HeatShieldAndAtmosphericDragSlowCapsule()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(6421000, 0);
            var velocity = new DoubleVector2(-1000, 7500);
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, velocity, Math.Atan2(-velocity.Y, -velocity.X));
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            rocket.Advance(10);
            Assert.That(rocket.State, Is.EqualTo(ContactState.Flying));
            Assert.That(rocket.Velocity.Magnitude, Is.LessThan(velocity.Magnitude - 100));
            Assert.That(rocket.HeatShieldRemaining, Is.GreaterThan(0));
        }

        [Test] public void ShieldedCapsuleCanReachParachuteDeploymentAfterReentry()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(6421000, 0);
            var velocity = new DoubleVector2(-200, 7500);
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, velocity, Math.Atan2(-velocity.Y, -velocity.X));
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            for (int i = 0; i < 500 && rocket.State == ContactState.Flying && !rocket.ParachuteDeployed; i++)
            {
                rocket.OrientationRadians = Math.Atan2(-rocket.Velocity.Y, -rocket.Velocity.X);
                rocket.Advance(1);
            }
            Assert.That(rocket.State, Is.EqualTo(ContactState.Flying));
            Assert.That(rocket.ParachuteDeployed, Is.True);
        }

        [Test] public void HeatShieldCanBeExhaustedBySustainedHeating()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(6421000, 0);
            var velocity = new DoubleVector2(-1000, 7500);
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, velocity, Math.Atan2(-velocity.Y, -velocity.X));
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            for (int i = 0; i < 3100 && rocket.State == ContactState.Flying; i++)
            {
                system.SetTestState(position, velocity);
                rocket.Advance(.1);
            }
            Assert.That(rocket.HeatShieldRemaining, Is.Zero.Within(1e-8));
            Assert.That(rocket.State, Is.EqualTo(ContactState.BurnedUp));
        }

        [Test] public void CapsuleCanSteerInSpaceAndAtmosphereWithoutAutomaticRotation()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(6571000, 0);
            var system = new GravitySystem(new[] { earth }, position, new DoubleVector2(-500, 0));
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, new DoubleVector2(-500, 0), 0);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            Assert.That(rocket.CanSteerCapsule, Is.True);
            Assert.That(rocket.TryRotate(Math.PI), Is.True);
            system.SetTestState(new DoubleVector2(6421000, 0), new DoubleVector2(-500, 0));
            Assert.That(rocket.CanSteerCapsule, Is.True);
            Assert.That(rocket.TryRotate(.5), Is.True);
            double angle = rocket.OrientationRadians;
            rocket.Advance(1);
            Assert.That(rocket.OrientationRadians, Is.EqualTo(angle).Within(1e-9));
        }
        [Test] public void ShieldProtectsOnlyWhenFacingIncomingAir()
        {
            foreach (bool aligned in new[] { true, false })
            {
                var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
                var position = new DoubleVector2(6421000, 0);
                var velocity = new DoubleVector2(-1000, 7500);
                var system = new GravitySystem(new[] { earth }, position, velocity);
                double angle = Math.Atan2(-velocity.Y, -velocity.X) + (aligned ? 0 : Math.PI / 2);
                var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, velocity, angle);
                rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
                rocket.SeparateStage(0, 0);
                rocket.Advance(1);
                if (aligned)
                {
                    Assert.That(rocket.HeatShieldRemaining, Is.LessThan(RocketController.HeatShieldCapacity));
                    Assert.That(rocket.HeatLoad, Is.Zero);
                }
                else
                {
                    Assert.That(rocket.HeatShieldRemaining, Is.EqualTo(RocketController.HeatShieldCapacity));
                    Assert.That(rocket.HeatLoad, Is.GreaterThan(0));
                }
            }
        }
        [Test] public void ShieldProtectionUsesThirtyDegreeTolerance()
        {
            foreach (double offsetDegrees in new[] { 29.0, 32.0 })
            {
                var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
                var position = new DoubleVector2(6421000, 0);
                var velocity = new DoubleVector2(-1000, 7500);
                var system = new GravitySystem(new[] { earth }, position, velocity);
                double angle = Math.Atan2(-velocity.Y, -velocity.X) + offsetDegrees * Math.PI / 180;
                var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, velocity, angle);
                rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
                rocket.SeparateStage(0, 0);
                rocket.Advance(.1);
                if (offsetDegrees < 30) Assert.That(rocket.HeatLoad, Is.Zero);
                else Assert.That(rocket.HeatLoad, Is.GreaterThan(0));
            }
        }
        [Test] public void ShieldAngleUsesVelocityRelativeToRotatingAir()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, .0001, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(6421000, 0);
            var air = CollisionManager.SurfaceVelocity(earth, position);
            var velocity = air + new DoubleVector2(-1000, 0);
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, velocity, 0);
            Assert.That(rocket.HeatShieldAngleDegrees(earth), Is.EqualTo(0).Within(1e-8));
            rocket.OrientationRadians = Math.PI / 2;
            Assert.That(rocket.HeatShieldAngleDegrees(earth), Is.EqualTo(90).Within(1e-8));
        }

        [Test] public void LandedCapsuleCannotBeManuallyTurned()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, new DoubleVector2(6374000, 0), DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0,
                new DoubleVector2(6374000, 0), new DoubleVector2(-100, 0), 0);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            rocket.Advance(800);
            Assert.That(rocket.State, Is.EqualTo(ContactState.Landed));
            double orientation = rocket.OrientationRadians;
            Assert.That(rocket.TryRotate(1), Is.False);
            Assert.That(rocket.OrientationRadians, Is.EqualTo(orientation));
        }

        [Test] public void NoseContactCrashesEvenAtLowSpeed()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(6371009.05, 0);
            var system = new GravitySystem(new[] { earth }, position, new DoubleVector2(-1, 0));
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, new DoubleVector2(-1, 0), Math.PI);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            rocket.Advance(.3);
            Assert.That(rocket.State, Is.EqualTo(ContactState.Crashed));
        }

        [Test] public void RocketOnTheGroundCannotBeTurned()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(6371000, 0);
            var system = new GravitySystem(new[] { earth }, position, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, DoubleVector2.Zero, 0, ContactState.Grounded, earth);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            Assert.That(rocket.TryRotate(Math.PI), Is.False);
            Assert.That(rocket.State, Is.EqualTo(ContactState.Grounded));
        }

        [Test] public void NoseCollisionStoresImpactPointAtSurface()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(6371001, 0);
            var system = new GravitySystem(new[] { earth }, position, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, DoubleVector2.Zero, Math.PI / 2);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.TryRotate(Math.PI / 2);
            Assert.That(rocket.State, Is.EqualTo(ContactState.Crashed));
            Assert.That((rocket.Position - earth.Position).Magnitude, Is.EqualTo(earth.RadiusMeters).Within(1e-6));
            Assert.That(Math.Abs(rocket.Position.Y), Is.GreaterThan(.1));
        }

        [Test] public void UprightSlowBaseContactStillLands()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(6371000.3, 0);
            var system = new GravitySystem(new[] { earth }, position, new DoubleVector2(-1, 0));
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, new DoubleVector2(-1, 0), 0);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.Advance(.2);
            Assert.That(rocket.State, Is.EqualTo(ContactState.Landed));
        }
    }
}
