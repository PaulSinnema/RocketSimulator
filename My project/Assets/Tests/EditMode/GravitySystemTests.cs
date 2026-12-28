using System;
using NUnit.Framework;
using RocketSim.Core;

namespace RocketSim.Tests
{
    public class GravitySystemTests
    {
        [Test] public void NumericalLunarTransferReachesMovingMoonWithFiniteBurn()
        {
            var system = GravitySystem.CreateSolarSystem(earthRotates: false);
            var earth = system.Bodies[1]; var moon = system.Bodies[2];
            double radius = earth.RadiusMeters + 400000, mass = 68000;
            var position = earth.Position + new DoubleVector2(radius, 0);
            var velocity = earth.Velocity + new DoubleVector2(0, Math.Sqrt(earth.Mu / radius));
            var stage = new RocketStage(3000, 60000, 1, 900000, 380, .3, 6);
            var result = LunarTransferSolver.Calculate(system, 1, 2, position, velocity, mass, stage);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.NumericallyVerified, Is.True);
            Assert.That(result.ClosestApproachMeters, Is.LessThan(moon.RadiusMeters + 2500000));
            Assert.That(result.Path.Count, Is.GreaterThan(100));
            system.SetTestState(position, velocity);
            system.MaxStepSeconds = 1800; system.RelativeTolerance = 1e-11;
            system.PositionToleranceMeters = 1; system.VelocityToleranceMetersPerSecond = 1e-5;
            system.Advance(result.WaitSeconds - result.BurnSeconds / 2);
            double thrust = stage.Engine.MaximumThrustNewtons * stage.EngineCount;
            double flow = thrust / (stage.Engine.SpecificImpulseSeconds * RocketEngine.StandardGravity);
            system.TestAcceleration = t => result.BurnDirection * (thrust / (mass - flow * t));
            system.Advance(result.BurnSeconds);
            system.TestAcceleration = null;
            system.Advance(result.FlightSeconds - result.BurnSeconds / 2);
            Assert.That((system.TestPosition - moon.Position).Magnitude, Is.LessThan(moon.RadiusMeters + 2500000));
            Assert.That((system.TestPosition - earth.Position - result.ArrivalPoint).Magnitude, Is.LessThan(100000));
        }
        [Test] public void LunarTransferCanBeCalculatedInSmallSteps()
        {
            var system = GravitySystem.CreateSolarSystem(earthRotates: false); var earth = system.Bodies[1]; double radius = earth.RadiusMeters + 400000;
            var stage = new RocketStage(3000, 60000, 1, 900000, 380, .3, 6); LunarTransferPlan found = null; int steps = 0;
            foreach (var plan in LunarTransferSolver.Steps(system, 1, 2, earth.Position + new DoubleVector2(radius, 0), earth.Velocity + new DoubleVector2(0, Math.Sqrt(earth.Mu / radius)), 68000, stage))
            { Assert.That(found, Is.Null); found = plan; steps++; }
            Assert.That(found.NumericallyVerified, Is.True); Assert.That(steps, Is.GreaterThan(300));
        }
        [Test] public void NumericalLunarTransferFindsRouteFromSlightlyEllipticalOrbit()
        {
            var system = GravitySystem.CreateSolarSystem(earthRotates: false);
            var earth = system.Bodies[1];
            double radius = earth.RadiusMeters + 800000;
            var position = earth.Position + new DoubleVector2(radius, 0);
            var velocity = earth.Velocity + new DoubleVector2(0, Math.Sqrt(earth.Mu / radius * 1.05));
            var stage = new RocketStage(3000, 60000, 1, 900000, 380, .3, 6);
            var result = LunarTransferSolver.Calculate(system, 1, 2, position, velocity, 68000, stage);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.NumericallyVerified, Is.True);
            Assert.That(result.ClosestApproachMeters, Is.LessThan(system.Bodies[2].RadiusMeters + 2500000));
        }
        [Test] public void LunarTransferUsesPhaseAndFuelForCircularParkingOrbit()
        {
            const double mu = 3.98600435507e14, radius = 6771e3, moonRadius = 384400e3;
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, mu, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var moon = new CelestialBody("Moon", 7.34e22, 1737e3, 4.9e12, 0,
                new DoubleVector2(moonRadius, 0), new DoubleVector2(0, Math.Sqrt(mu / moonRadius)));
            var stage = new RocketStage(1000, 9000, 1, 200000, 350, 0, 0);
            var plan = LunarTransferPlanner.Calculate(earth, moon, new DoubleVector2(radius, 0),
                new DoubleVector2(0, Math.Sqrt(mu / radius)), 10000, stage);
            Assert.That(plan.Ready, Is.True);
            Assert.That(plan.EnoughFuel, Is.True);
            Assert.That(plan.DeltaV, Is.InRange(3000, 3300));
            Assert.That(plan.Path[0].Magnitude, Is.EqualTo(radius).Within(.01));
            Assert.That(plan.ArrivalPoint.Magnitude, Is.EqualTo(moonRadius).Within(.1));
            double moonAngle = Math.Sqrt(mu / moonRadius) / moonRadius * (plan.WaitSeconds + plan.FlightSeconds);
            var predictedMoon = new DoubleVector2(Math.Cos(moonAngle), Math.Sin(moonAngle)) * moonRadius;
            Assert.That((plan.ArrivalPoint - predictedMoon).Magnitude, Is.LessThan(.01));
            Assert.That(plan.BurnSeconds, Is.GreaterThan(0));
            var retrograde = LunarTransferPlanner.Calculate(earth, moon, new DoubleVector2(radius, 0),
                new DoubleVector2(0, -Math.Sqrt(mu / radius)), 10000, stage);
            double retroMoonAngle = Math.Sqrt(mu / moonRadius) / moonRadius * (retrograde.WaitSeconds + retrograde.FlightSeconds);
            var retroMoon = new DoubleVector2(Math.Cos(retroMoonAngle), Math.Sin(retroMoonAngle)) * moonRadius;
            Assert.That(retrograde.Ready, Is.True);
            Assert.That((retrograde.ArrivalPoint - retroMoon).Magnitude, Is.LessThan(.01));
        }
        [Test] public void LunarTransferRejectsLaunchAndReportsInsufficientFuel()
        {
            const double mu = 3.98600435507e14, radius = 6771e3, moonRadius = 384400e3;
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, mu, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var moon = new CelestialBody("Moon", 7.34e22, 1737e3, 4.9e12, 0, new DoubleVector2(moonRadius, 0), new DoubleVector2(0, 1020));
            var stage = new RocketStage(1000, 10, 1, 200000, 350, 0, 0);
            var low = LunarTransferPlanner.Calculate(earth, moon, new DoubleVector2(earth.RadiusMeters + 1000, 0), DoubleVector2.Zero, 1010, stage);
            Assert.That(low.Ready, Is.False);
            var orbit = LunarTransferPlanner.Calculate(earth, moon, new DoubleVector2(radius, 0), new DoubleVector2(0, Math.Sqrt(mu / radius)), 1010, stage);
            Assert.That(orbit.Ready, Is.True);
            Assert.That(orbit.EnoughFuel, Is.False);
        }
        [Test] public void OrbitalElementsReportEllipseAndOpenEscape()
        {
            const double mu = 3.986e14, periapsis = 7e6, apoapsis = 12e6;
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, mu, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var p = new DoubleVector2(periapsis, 0);
            double a = (periapsis + apoapsis) / 2;
            var bound = OrbitalMechanics.Calculate(earth, p, new DoubleVector2(0, Math.Sqrt(mu * (2 / periapsis - 1 / a))));
            Assert.That(bound.IsClosed, Is.True);
            Assert.That(bound.ApoapsisAltitude, Is.EqualTo(apoapsis - earth.RadiusMeters).Within(.01));
            Assert.That(bound.PeriapsisAltitude, Is.EqualTo(periapsis - earth.RadiusMeters).Within(.01));
            Assert.That(bound.TimeToApoapsis, Is.EqualTo(bound.Period / 2).Within(.01));
            var escape = OrbitalMechanics.Calculate(earth, p, new DoubleVector2(0, Math.Sqrt(2 * mu / periapsis) * 1.1));
            Assert.That(escape.IsClosed, Is.False);
        }
        [Test] public void PredictionReportsImpactTimeAndSurfaceWithoutMutatingLiveState()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var p = new DoubleVector2(earth.RadiusMeters + 1000, 0);
            var v = new DoubleVector2(-100, 0);
            var system = new GravitySystem(new[] { earth }, p, v);
            var prediction = OrbitPredictor.Predict(system, 0, p, v, 1000, 10);
            Assert.That(prediction.ImpactBody, Is.EqualTo("Earth"));
            Assert.That(prediction.ImpactSeconds, Is.GreaterThan(0));
            Assert.That(prediction.ImpactPosition.Magnitude, Is.EqualTo(earth.RadiusMeters).Within(1));
            Assert.That((system.TestPosition - p).Magnitude, Is.Zero);
        }
        [Test] public void CapsulePredictionUsesCopiedParachuteSequence()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var p = new DoubleVector2(earth.RadiusMeters + 3000, 0);
            var v = new DoubleVector2(-100, 0);
            var system = new GravitySystem(new[] { earth }, p, v);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, p, v, 0);
            rocket.ConfigureStages(5000, new[] { new RocketStage(100, 0, 1, 1000, 300, .3, 1) });
            rocket.SeparateStage(0, 0);
            var result = OrbitPredictor.Predict(system, 0, p, v, rocket.MassKg, 50, 241, rocket.CreateParachuteDragPrediction());
            Assert.That(rocket.ParachuteDeployed, Is.False);
            Assert.That(result.ImpactBody, Is.EqualTo("Earth"));
            double elapsed = 0;
            while (rocket.State == ContactState.Flying && elapsed < 1500) { rocket.Advance(.5); elapsed += .5; }
            Assert.That(rocket.State, Is.EqualTo(ContactState.Landed));
            Assert.That(result.ImpactSeconds, Is.EqualTo(elapsed).Within(20));
        }
        [Test] public void CircularOrbitReturnsAndConservesEnergyAndAngularMomentum()
        {
            const double mu = 3.98600435507e14, r = 7e6;
            double v = Math.Sqrt(mu/r), period = 2*Math.PI*Math.Sqrt(r*r*r/mu);
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, mu, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, new DoubleVector2(r, 0), new DoubleVector2(0, v));
            system.MaxStepSeconds = 60;
            double e0 = v*v/2-mu/r, l0 = r*v;
            system.Advance(period);
            var p = system.TestPosition; var vel = system.TestVelocity;
            double energy = vel.Magnitude*vel.Magnitude/2-mu/p.Magnitude, momentum = p.X*vel.Y-p.Y*vel.X;
            Assert.That((p-new DoubleVector2(r,0)).Magnitude/r, Is.LessThan(0.01));
            Assert.That(Math.Abs((energy-e0)/e0), Is.LessThan(1e-8));
            Assert.That(Math.Abs((momentum-l0)/l0), Is.LessThan(1e-8));
        }
        [Test] public void TrajectoryPredictionPreservesStateAndTracksOrbit()
        {
            const double mu = 3.98600435507e14, radius = 7e6;
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, mu, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(radius, 0);
            var velocity = new DoubleVector2(0, Math.Sqrt(mu / radius));
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var path = system.PredictTrajectoryRelativeTo(0, 100, 30);
            Assert.That(path.Count, Is.EqualTo(100));
            Assert.That(Math.Abs(path[99].Magnitude - radius), Is.LessThan(10));
            Assert.That((system.TestPosition - position).Magnitude, Is.EqualTo(0));
            Assert.That((system.TestVelocity - velocity).Magnitude, Is.EqualTo(0));
        }
        [Test] public void TrajectoryPredictionStopsAtGround()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, new DoubleVector2(6372000, 0), new DoubleVector2(-100, 0));
            var path = system.PredictTrajectoryRelativeTo(0, 100, 1);
            Assert.That(path.Count, Is.LessThan(100));
            Assert.That(path[path.Count - 1].Magnitude, Is.EqualTo(earth.RadiusMeters).Within(.1));
        }
        [Test] public void CoastingPredictionClosesAnOrbitAndDoesNotMutateTheSystem()
        {
            const double mu = 3.98600435507e14, radius = 7e6;
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, mu, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(radius, 0);
            var velocity = new DoubleVector2(0, Math.Sqrt(mu / radius));
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var path = system.PredictCoastingTrajectory(0, position, velocity, 1000, 0);
            Assert.That(path.Count, Is.EqualTo(241));
            Assert.That((path[228] - path[0]).Magnitude, Is.LessThan(radius * .02));
            Assert.That((system.TestPosition - position).Magnitude, Is.EqualTo(0));
            Assert.That((system.TestVelocity - velocity).Magnitude, Is.EqualTo(0));
        }
        [Test] public void CoastingPredictionUsesTheRotatingEarthReferenceFrame()
        {
            const double mu = 3.98600435507e14, radius = 7e6, rotation = 2 * Math.PI / 86164.1;
            var position = new DoubleVector2(radius, 0);
            var velocity = new DoubleVector2(0, Math.Sqrt(mu / radius));
            var stationary = new CelestialBody("Earth", 5.972e24, 6371e3, mu, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var rotating = new CelestialBody("Earth", 5.972e24, 6371e3, mu, rotation, DoubleVector2.Zero, DoubleVector2.Zero);
            var inertial = new GravitySystem(new[] { stationary }, position, velocity).PredictCoastingTrajectory(0, position, velocity, 1000, 0);
            var ground = new GravitySystem(new[] { rotating }, position, velocity).PredictCoastingTrajectory(0, position, velocity, 1000, 0);
            double period = 2 * Math.PI * Math.Sqrt(radius * radius * radius / mu);
            double angle = -rotation * (period * 1.05 * 100 / 240);
            var expected = new DoubleVector2(inertial[100].X * Math.Cos(angle) - inertial[100].Y * Math.Sin(angle),
                inertial[100].X * Math.Sin(angle) + inertial[100].Y * Math.Cos(angle));
            Assert.That((ground[100] - expected).Magnitude, Is.LessThan(.01));
            Assert.That((ground[0] - position).Magnitude, Is.EqualTo(0));
        }
        [Test] public void DetailedPredictionMatchesAnEllipticalOrbit()
        {
            const double mu = 3.98600435507e14, periapsis = 6.8e6, apoapsis = 12e6;
            double semiMajor = (periapsis + apoapsis) / 2;
            double eccentricity = (apoapsis - periapsis) / (apoapsis + periapsis);
            double semilatus = semiMajor * (1 - eccentricity * eccentricity);
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, mu, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(periapsis, 0);
            var velocity = new DoubleVector2(0, Math.Sqrt(mu * (2 / periapsis - 1 / semiMajor)));
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var path = system.PredictCoastingTrajectory(0, position, velocity, 1000, 0, 481);
            Assert.That(path.Count, Is.EqualTo(481));
            double maxError = 0;
            foreach (var point in path)
            {
                double radius = point.Magnitude;
                double expected = semilatus / (1 + eccentricity * point.X / radius);
                maxError = Math.Max(maxError, Math.Abs(radius - expected));
            }
            Assert.That(maxError, Is.LessThan(10));
        }
        [Test] public void CoastingPredictionIncludesAtmosphericDrag()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(earth.RadiusMeters + 30000, 0);
            var velocity = new DoubleVector2(100, 1000);
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var vacuum = system.PredictCoastingTrajectory(0, position, velocity, 1000, 0);
            var atmosphere = system.PredictCoastingTrajectory(0, position, velocity, 1000, 100);
            Assert.That((vacuum[1] - atmosphere[1]).Magnitude, Is.GreaterThan(100));
            Assert.That((system.TestPosition - position).Magnitude, Is.EqualTo(0));
        }
        [Test] public void PredictedCoastMatchesFlyingStageWithDrag()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(earth.RadiusMeters + 30000, 0);
            var velocity = new DoubleVector2(100, 300);
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 900, 0, position, velocity, 0);
            rocket.ConfigureStages(100, new[] { new RocketStage(900, 0, 1, 1000, 300, .5, 20) });
            var path = system.PredictCoastingTrajectory(0, position, velocity, rocket.MassKg, 10);
            rocket.Advance(15);
            Assert.That((path[1] - (rocket.Position - earth.Position)).Magnitude, Is.LessThan(5));
        }
        [Test] public void FasterPredictionStillMatchesAtmosphericDescent()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(earth.RadiusMeters + 80000, 0);
            var velocity = new DoubleVector2(-1200, 3000);
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 900, 0, position, velocity, 0);
            rocket.ConfigureStages(100, new[] { new RocketStage(900, 0, 1, 1000, 300, .5, 20) });
            var path = system.PredictCoastingTrajectory(0, position, velocity, rocket.MassKg, 10);
            rocket.Advance(15);
            Assert.That((path[1] - (rocket.Position - earth.Position)).Magnitude, Is.LessThan(10));
        }
        [Test] public void PredictedCoastMatchesDetachedStageWithDrag()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371e3, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(earth.RadiusMeters + 30000, 0);
            var velocity = new DoubleVector2(100, 300);
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var stage = new RocketStage(1000, 0, 1, 1000, 300, .5, 20);
            var detached = new DetachedStage(stage, position, velocity, 0);
            system.DetachedStages.Add(detached);
            var path = system.PredictCoastingTrajectory(0, position, velocity, stage.MassKg, 10);
            for (int i = 0; i < 150; i++) system.Advance(.1);
            Assert.That((path[1] - (detached.Position - earth.Position)).Magnitude, Is.LessThan(5));
        }
        [Test] public void EarthRotationCanBeDisabledWithoutStoppingItsOrbit()
        {
            var system = GravitySystem.CreateSolarSystem(earthRotates: false);
            var earth = system.Bodies[1];
            var initialPosition = earth.Position;
            var radial = new DoubleVector2(earth.RadiusMeters, 0);
            Assert.That(earth.RotationRateRadiansPerSecond, Is.Zero);
            Assert.That((CollisionManager.SurfaceVelocity(earth, radial) - earth.Velocity).Magnitude, Is.Zero);
            system.Advance(60);
            Assert.That(earth.RotationRadians, Is.Zero);
            Assert.That((earth.Position - initialPosition).Magnitude, Is.GreaterThan(1000));
        }
        [Test] public void GravityIsFiniteAndContinuousAtSurface()
        {
            Assert.That(GravitySystem.Acceleration(DoubleVector2.Zero, 1, 2).Magnitude, Is.EqualTo(0));
            Assert.That(GravitySystem.Acceleration(new DoubleVector2(2, 0), 1, 2).X, Is.EqualTo(0.25).Within(1e-12));
        }
        [Test] public void EarthAndMoonRemainBoundOverOneYear()
        {
            var s = GravitySystem.CreateSolarSystem();
            // Avoid an expensive near-Earth test-particle orbit in this celestial-body check.
            var b = s.Bodies;
            var celestialOnly = new GravitySystem(b, b[0].Position, b[0].Velocity);
            celestialOnly.MaxStepSeconds = 3600;
            double previousAngle = 0, totalAngle = 0;
            for (int day = 0; day < 365; day++) {
                celestialOnly.Advance(86400);
                double earthSun = (b[1].Position-b[0].Position).Magnitude;
                double moonEarth = (b[2].Position-b[1].Position).Magnitude;
                Assert.That(earthSun, Is.InRange(1.45e11, 1.55e11));
                Assert.That(moonEarth, Is.InRange(3.0e8, 4.7e8));
                var relative = b[2].Position - b[1].Position;
                double angle = Math.Atan2(relative.Y, relative.X), change = angle - previousAngle;
                if (change < -Math.PI) change += 2 * Math.PI;
                if (change > Math.PI) change -= 2 * Math.PI;
                totalAngle += change; previousAngle = angle;
            }
            double lunarPeriodDays = 365 * 2 * Math.PI / totalAngle;
            Assert.That(lunarPeriodDays, Is.InRange(26.0, 29.0));
            Assert.That((b[1].Position-new DoubleVector2(149.6e9, 0)).Magnitude, Is.LessThan(1e10));
        }
    }
}

