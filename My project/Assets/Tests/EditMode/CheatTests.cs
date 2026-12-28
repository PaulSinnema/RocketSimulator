using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class CheatTests
    {
        private static RocketController Rocket(double altitude, double velocity, double fuel = 10)
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var system = new GravitySystem(new[] { earth }, DoubleVector2.Zero, DoubleVector2.Zero);
            var rocket = new RocketController(system, new RocketEngine(1000,300), 100, fuel, new DoubleVector2(6371000+altitude,0), new DoubleVector2(velocity,0), 0);
            rocket.ConfigureStages(100, new[] { new RocketStage(100,fuel,1,1000,300,.3,1) });
            return rocket;
        }
        [Test] public void InfiniteFuelPreservesFuelAndWorksWhenEmpty()
        {
            var rocket=Rocket(200000,0,0); rocket.InfiniteFuel=true;
            rocket.Engine.Enabled=true; rocket.Engine.Throttle=1;
            Assert.That(rocket.CurrentThrust,Is.GreaterThan(0));
            rocket.Advance(1);
            Assert.That(rocket.FuelKg,Is.Zero);
            Assert.That(rocket.Engine.Enabled,Is.True);
        }
        [Test] public void GravityCheatOnlyAffectsRocket()
        {
            var rocket=Rocket(200000,0); rocket.System.TestGravityEnabled=false;
            var velocity=rocket.Velocity; rocket.Advance(1);
            Assert.That((rocket.Velocity-velocity).Magnitude,Is.LessThan(1e-8));
            rocket.System.TestGravityEnabled=true; rocket.Advance(1);
            Assert.That(rocket.Velocity.X,Is.LessThan(-1));
        }
        [Test] public void NoDamageAllowsHardLanding()
        {
            var rocket=Rocket(1000,-500); rocket.NoDamage=true; rocket.Advance(3);
            Assert.That(rocket.State,Is.EqualTo(ContactState.Landed));
        }
        [Test] public void NoDragChangesAtmosphericMotion()
        {
            var normal=Rocket(10000,500); var cheat=Rocket(10000,500); cheat.NoDrag=true;
            normal.Advance(1); cheat.Advance(1);
            Assert.That(cheat.Velocity.X,Is.GreaterThan(normal.Velocity.X));
        }
    }
}
