using System;
using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class RocketTests
    {
        [Test] public void SurfaceVelocityIncludesEarthOrbitAndRotation()
        {
            var s = GravitySystem.CreateSolarSystem(); var r = RocketController.OnEarthSurface(s, 20000, 300000, 5000000, 380);
            var earth = s.Bodies[1]; var offset = r.Position - earth.Position;
            Assert.That((r.Velocity - CollisionManager.SurfaceVelocity(earth, offset)).Magnitude, Is.LessThan(1e-8));
            Assert.That((r.Velocity-earth.Velocity).Magnitude, Is.EqualTo(earth.RotationRateRadiansPerSecond*earth.RadiusMeters).Within(.01));
        }
        [Test] public void ThrustGreaterThanWeightLiftsOffAndConsumesFuel()
        {
            var s = GravitySystem.CreateSolarSystem(); var r = RocketController.OnEarthSurface(s, 20000, 300000, 5000000, 380);
            r.Engine.Throttle = 1; r.Engine.Enabled = true; r.Advance(3);
            Assert.That(r.State, Is.EqualTo(ContactState.Flying));
            Assert.That(r.HeightAbove(s.Bodies[1]), Is.GreaterThan(1));
            Assert.That(r.FuelKg, Is.EqualTo(300000 - 3*5000000/(380*RocketEngine.StandardGravity)).Within(.01));
        }
        [Test] public void TooLittleThrustRemainsOnSurfaceAndEngineCanBeTurnedOff()
        {
            var s = GravitySystem.CreateSolarSystem(); var r = RocketController.OnEarthSurface(s, 20000, 300000, 5000000, 380);
            r.Engine.Throttle = .1; r.Engine.Enabled = true; r.Advance(2);
            Assert.That(r.State, Is.EqualTo(ContactState.Grounded));
            Assert.That(Math.Abs(r.HeightAbove(s.Bodies[1])), Is.LessThan(.01));
            r.Engine.Enabled = false; double fuel = r.FuelKg; r.Advance(1);
            Assert.That(r.FuelKg, Is.EqualTo(fuel).Within(1e-8));
        }
        [Test] public void FuelExhaustionStopsEngineAtDryMass()
        {
            var s = GravitySystem.CreateSolarSystem(); var r = RocketController.OnEarthSurface(s, 20000, 1, 1000000, 300);
            r.Engine.Throttle = 1; r.Engine.Enabled = true; r.Advance(1);
            Assert.That(r.FuelKg, Is.Zero); Assert.That(r.Engine.Enabled, Is.False); Assert.That(r.MassKg, Is.EqualTo(20000));
        }
        [Test] public void FastSurfaceImpactCrashes()
        {
            const double mu=3.98600435507e14, radius=6371000;
            var earth = new CelestialBody("Earth", 5.972e24, radius, mu, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var s = new GravitySystem(new[]{earth}, DoubleVector2.Zero, DoubleVector2.Zero);
            var r = new RocketController(s, new RocketEngine(1e6, 300), 1000, 0, new DoubleVector2(radius+1000,0), new DoubleVector2(-500,0), 0);
            r.Advance(3); Assert.That(r.State, Is.EqualTo(ContactState.Crashed));
        }
        [Test] public void BaseLandingToleratesModerateSpeedButStillCrashesAboveLimit()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            foreach (var example in new[] { (speed: 8.0, expected: ContactState.Landed), (speed: 20.0, expected: ContactState.Crashed) })
            {
                var position = new DoubleVector2(earth.RadiusMeters + .1, 0);
                var velocity = new DoubleVector2(-example.speed, 0);
                var system = new GravitySystem(new[] { earth }, position, velocity);
                var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, velocity, 0);
                rocket.Advance(.1);
                Assert.That(rocket.State, Is.EqualTo(example.expected));
            }
        }

        [Test] public void FlameParticleDeflectsAlongGroundAndStaysAboveIt()
        {
            var position = new DoubleVector2(1, -5);
            var velocity = new DoubleVector2(0, -100);
            Assert.That(CollisionManager.DeflectPlumeFromGround(ref position, ref velocity,
                new DoubleVector2(0, 1), 2, .5, true), Is.True);
            Assert.That(position.Y, Is.EqualTo(-1.5).Within(1e-9));
            Assert.That(velocity.X, Is.GreaterThan(60));
            Assert.That(velocity.Y, Is.GreaterThanOrEqualTo(0));
        }
        [Test] public void FlameParticleAboveGroundKeepsItsPath()
        {
            var position = new DoubleVector2(0, -1);
            var velocity = new DoubleVector2(0, -30);
            Assert.That(CollisionManager.DeflectPlumeFromGround(ref position, ref velocity,
                new DoubleVector2(0, 1), 10, .5, false), Is.False);
            Assert.That(position.Y, Is.EqualTo(-1));
            Assert.That(velocity.Y, Is.EqualTo(-30));
        }
        [Test] public void FlameParticleDeflectsFromSlopedGround()
        {
            var position = new DoubleVector2(-2, -2);
            var velocity = new DoubleVector2(-20, -20);
            var normal = new DoubleVector2(1, 1) / Math.Sqrt(2);
            Assert.That(CollisionManager.DeflectPlumeFromGround(ref position, ref velocity, normal, 1, .2, false), Is.True);
            Assert.That(1 + CollisionManager.Dot(position, normal), Is.EqualTo(.2).Within(1e-9));
            Assert.That(CollisionManager.Dot(velocity, normal), Is.GreaterThanOrEqualTo(0));
        }
        [Test] public void LowSpeedContactLandsOnMovingSurface()
        {
            const double mu=3.98600435507e14, radius=6371000, omega=7.292115e-5;
            var earth = new CelestialBody("Earth", 5.972e24, radius, mu, omega, DoubleVector2.Zero, DoubleVector2.Zero);
            var s = new GravitySystem(new[]{earth}, DoubleVector2.Zero, DoubleVector2.Zero);
            var relative = new DoubleVector2(radius + .3, 0);
            var velocity = CollisionManager.SurfaceVelocity(earth, relative) + new DoubleVector2(-1,0);
            var r = new RocketController(s, new RocketEngine(1e6, 300), 1000, 0, relative, velocity, 0);
            r.Advance(.2); Assert.That(r.State, Is.EqualTo(ContactState.Landed));
            Assert.That((r.Velocity - CollisionManager.SurfaceVelocity(earth, r.Position-earth.Position)).Magnitude, Is.LessThan(1e-8));
        }
        [Test] public void ThrottleIsClampedAndThrustStopsWhenDisabled()
        {
            var e = new RocketEngine(1000, 300); e.Throttle = 2; e.Enabled = true;
            Assert.That(e.Thrust(10), Is.EqualTo(1000));
            e.Throttle = -.1; Assert.That(e.Thrust(10), Is.Zero);
            e.Throttle = 1; e.Enabled = false; Assert.That(e.Thrust(10), Is.Zero);
        }
        [Test] public void CoastInCircularOrbitRemainsStable()
        {
            const double mu=3.98600435507e14, radius=6371000, orbit=6771000;
            var earth = new CelestialBody("Earth", 5.972e24, radius, mu, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var s = new GravitySystem(new[]{earth}, DoubleVector2.Zero, DoubleVector2.Zero);
            var r = new RocketController(s, new RocketEngine(1e6, 300), 1000, 0, new DoubleVector2(orbit,0), new DoubleVector2(0,Math.Sqrt(mu/orbit)), 0);
            r.MaxContactStepSeconds = 2;
            r.Advance(2*Math.PI*Math.Sqrt(orbit*orbit*orbit/mu));
            Assert.That((r.Position-new DoubleVector2(orbit,0)).Magnitude/orbit, Is.LessThan(.01));
            Assert.That(r.State, Is.EqualTo(ContactState.Flying));
        }
    }
}

