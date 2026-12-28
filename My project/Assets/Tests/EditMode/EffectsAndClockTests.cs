using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class EffectsAndClockTests
    {
        [Test] public void DiscardingBacklogPreservesFractionWithoutAdvancingSimulation()
        {
            var clock = new SimulationClock(.1, 1) { SimulationSpeed = 100 };
            clock.Advance(.105, _ => {});
            clock.DiscardPendingSteps();
            clock.SimulationSpeed = 0;
            Assert.That(clock.Advance(1, _ => Assert.Fail("Backlog should have been discarded")), Is.EqualTo(0));
            Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(.1).Within(1e-10));
        }
        [Test] public void ClockCanStopOnDeploymentBeforeProcessingWarpBacklog()
        {
            var clock = new SimulationClock(.1, 1000) { SimulationSpeed = 100 };
            int calls = 0;
            Assert.That(clock.Advance(1, _ => calls++, () => false), Is.EqualTo(1));
            Assert.That(calls, Is.EqualTo(1));
            clock.DiscardPendingSteps();
            Assert.That(clock.InterpolationAlpha, Is.InRange(0, 1));
            Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(.1).Within(1e-10));
        }
        [Test] public void InterpolationAlphaTracksFractionalSimulationStep()
        {
            var clock = new SimulationClock(.1, 8);
            Assert.That(clock.InterpolationAlpha, Is.Zero);
            clock.Advance(.025, _ => {});
            Assert.That(clock.InterpolationAlpha, Is.EqualTo(.25).Within(1e-10));
            clock.Advance(.075, _ => {});
            Assert.That(clock.InterpolationAlpha, Is.Zero.Within(1e-10));
        }
        [Test] public void InterpolationAlphaIgnoresWholeStepsLeftInBacklog()
        {
            var clock = new SimulationClock(.1, 1);
            clock.Advance(.35, _ => {});
            Assert.That(clock.InterpolationAlpha, Is.EqualTo(.5).Within(1e-10));
        }
        [Test] public void ReentryPlasmaFollowsTheLeadingSideOfTheVehicle()
        {
            var nose = ReentryVisual.LeadingOffset(new DoubleVector2(100, 0), 0, 40, 6);
            var baseSide = ReentryVisual.LeadingOffset(new DoubleVector2(-100, 0), 0, 40, 6);
            var side = ReentryVisual.LeadingOffset(new DoubleVector2(0, 100), 0, 40, 6);
            Assert.That(nose.X, Is.EqualTo(40).Within(1e-8));
            Assert.That(baseSide.X, Is.EqualTo(0).Within(1e-8));
            Assert.That(side.X, Is.EqualTo(20).Within(1e-8));
            Assert.That(side.Y, Is.EqualTo(3).Within(1e-8));
            Assert.That(ReentryVisual.ProjectedWidth(new DoubleVector2(100, 0), 0, 40, 6), Is.EqualTo(6).Within(1e-8));
            Assert.That(ReentryVisual.ProjectedWidth(new DoubleVector2(0, 100), 0, 40, 6), Is.EqualTo(40).Within(1e-8));
        }
        [Test] public void ReentryEffectRequiresAtmosphereFastMotionAndDescent()
        {
            var radial = new DoubleVector2(6400000, 0);
            Assert.That(ReentryVisual.Intensity(120000, radial, new DoubleVector2(-7500, 0)), Is.Zero);
            Assert.That(ReentryVisual.Intensity(50000, radial, new DoubleVector2(7500, 0)), Is.Zero);
            Assert.That(ReentryVisual.Intensity(50000, radial, new DoubleVector2(-100, 0)), Is.Zero);
            Assert.That(ReentryVisual.Intensity(50000, radial, new DoubleVector2(-7500, 0)), Is.GreaterThan(.1));
        }
        [Test] public void CanopyTrailsAirRelativeMotionAndUsesRadialFallback()
        {
            var velocity = new DoubleVector2(-30, 40);
            var radial = new DoubleVector2(1, 0);
            var direction = ReentryVisual.CanopyDirection(velocity, radial);
            Assert.That(CollisionManager.Dot(direction, velocity), Is.LessThan(0));
            Assert.That(ReentryVisual.CanopyDirection(DoubleVector2.Zero, radial).X, Is.EqualTo(1));
        }
        [Test] public void SustainedFastReentryBurnsVehicleAndStopsEngine()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, DoubleVector2.Zero, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 1000, 100,
                new DoubleVector2(6421000, 0), new DoubleVector2(-1000, 7500), 0);
            rocket.Engine.Enabled = true;
            rocket.Advance(16);
            Assert.That(rocket.State, Is.EqualTo(ContactState.BurnedUp));
            Assert.That(rocket.Engine.Enabled, Is.False);
            Assert.That(rocket.HeatLoad, Is.EqualTo(rocket.BurnUpHeatLoad));
            Assert.DoesNotThrow(() => rocket.Advance(1));
        }
        [Test] public void SlowDescentDoesNotBurnVehicle()
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, DoubleVector2.Zero, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 1000, 0,
                new DoubleVector2(6421000, 0), new DoubleVector2(-100, 0), 0);
            rocket.Advance(10);
            Assert.That(rocket.State, Is.EqualTo(ContactState.Flying));
            Assert.That(rocket.HeatLoad, Is.Zero);
        }
    }
}
