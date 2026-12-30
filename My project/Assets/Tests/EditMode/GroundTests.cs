using System;
using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class GroundTests
    {
        private static RocketController Drop(double height, double tilt, double speed, double sideways, params (PartKind, int)[] parts)
        {
            var system = GravitySystem.CreateSolarSystem(earthRotates: false); var earth = system.Bodies[1]; double angle = 100 / earth.RadiusMeters; var up = new DoubleVector2(Math.Cos(angle), Math.Sin(angle));
            var d = new RocketDesign(RocketLayout.Stack(parts));
            var r = new RocketController(system, new RocketEngine(1000, 300), 100, 0, earth.Position + up * (earth.RadiusMeters + height), earth.Velocity - up * speed + new DoubleVector2(up.Y, -up.X) * sideways, angle - tilt);
            r.ConfigureStages(d.TopMass, d.BuildStages(1)); r.ConfigureTopLength(d.TopHeight); r.ConfigureCapsuleSystems(false, false); r.ConfigureTopParts(d.Top);
            return r;
        }
        private static double Tilt(RocketController r)
        {
            var up = r.Position - r.System.Bodies[1].Position; double a = Math.Atan2(up.Y, up.X) - r.OrientationRadians; return Math.Abs(Math.Atan2(Math.Sin(a), Math.Cos(a)));
        }
        [Test] public void LandedRocketRocksAndThenStandsStraight()
        {
            foreach (var parts in new[] { new[] { (PartKind.HeatShield, 0), (PartKind.Capsule, 0) }, new[] { (PartKind.Engine, 2), (PartKind.Tank, 3), (PartKind.Capsule, 0) } })
            {
                var r = Drop(3, .01, 4, 0, parts); double most = 0, time = 0;
                while ((r.Moving || r.State == ContactState.Flying) && time < 120) { r.Advance(.1); time += .1; most = Math.Max(most, Tilt(r)); }
                Assert.That(r.State, Is.EqualTo(ContactState.Landed)); Assert.That(most, Is.GreaterThan(.02)); Assert.That(Tilt(r), Is.LessThan(.01)); Assert.That(time, Is.InRange(1.5, 60));
                Assert.That(Math.Abs(r.HeightAboveGround(r.System.Bodies[1])), Is.LessThan(.1));
            }
        }
        [Test] public void TiltedRocketFallsOver()
        {
            var tall = Drop(3, .35, 3, 0, (PartKind.Engine, 2), (PartKind.Tank, 3), (PartKind.Capsule, 0)); tall.Advance(30);
            Assert.That(tall.State, Is.EqualTo(ContactState.Crashed));
            var capsule = Drop(3, 1.25, 3, 0, (PartKind.Capsule, 0)); capsule.Advance(40);
            Assert.That(capsule.State, Is.EqualTo(ContactState.Landed)); Assert.That(Tilt(capsule), Is.GreaterThan(1));
        }
        [Test] public void RocketTurnsAroundItsMiddle()
        {
            var r = Drop(3000, 0, 0, 0, (PartKind.Engine, 2), (PartKind.Tank, 3), (PartKind.Capsule, 0)); double half = r.LengthMeters / 2;
            DoubleVector2 Middle() => r.Position + new DoubleVector2(Math.Cos(r.OrientationRadians), Math.Sin(r.OrientationRadians)) * half;
            var before = Middle(); var bottom = r.Position; r.TryRotate(1.2);
            Assert.That((Middle() - before).Magnitude, Is.LessThan(1e-4)); Assert.That((r.Position - bottom).Magnitude, Is.GreaterThan(half));
        }
        [Test] public void RocketWithoutCapsuleTakesOff()
        {
            var system = GravitySystem.CreateSolarSystem(earthRotates: false); var d = new RocketDesign(RocketLayout.Stack((PartKind.Engine, 2), (PartKind.Tank, 3)));
            var r = RocketController.OnEarthSurface(system, 100, 1, 1000, 300); r.ConfigureStages(d.TopMass, d.BuildStages(1)); r.ConfigureTopLength(d.TopHeight); r.ConfigureTopParts(d.Top);
            r.Engine.Throttle = 1; r.SetEngines(true); r.Advance(10); r.SetEngines(false); r.Advance(1); Assert.That(r.CurrentThrust, Is.Zero);
            r.SetEngines(true); r.Advance(1); Assert.That(r.CurrentThrust, Is.GreaterThan(1e6)); Assert.That(r.HeightAbove(system.Bodies[1]), Is.GreaterThan(500));
        }
        [Test] public void OrbitLineRunsThroughTheRocket()
        {
            const double mu = 3.986e14, radius = 6371000; double circle = Math.Sqrt(mu / 6671000);
            // Straight up, a normal ascent, and an orbit.
            foreach (var v in new[] { new DoubleVector2(900, 0), new DoubleVector2(900, 2500), new DoubleVector2(100, circle) })
            {
                var place = new DoubleVector2(v.Y > 7000 ? 6671000 : radius + 20000, 0); var arc = OrbitArc.Create(place, v, mu, radius); double nearest = double.MaxValue;
                for (int i = 0; i <= 20000; i++) { var point = arc.Point(arc.Start + (arc.End - arc.Start) * i / 20000); nearest = Math.Min(nearest, (point - place).Magnitude); Assert.That(point.Magnitude, Is.GreaterThan(radius - 1)); }
                Assert.That(nearest, Is.LessThan(2500)); Assert.That(v.Y > 7000 ? arc.Start == 0 : arc.Start > 0, Is.True);
            }
        }
    }
}
