using System;
using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class TerrainTests
    {
        private static RocketController At(int bodyIndex, double meters, double height, double sideways, double down)
        {
            var system = GravitySystem.CreateSolarSystem(earthRotates: false); var body = system.Bodies[bodyIndex];
            double angle = body.RotationRadians - meters / body.RadiusMeters; var up = new DoubleVector2(Math.Cos(angle), Math.Sin(angle)); var right = new DoubleVector2(up.Y, -up.X);
            var place = up * (body.RadiusMeters + height);
            var r = new RocketController(system, new RocketEngine(1000, 300), 100, 0, body.Position + place, CollisionManager.SurfaceVelocity(body, place) + right * sideways - up * down, angle);
            var d = new RocketDesign(RocketLayout.Stack((PartKind.HeatShield, 0), (PartKind.Capsule, 0)));
            r.ConfigureStages(d.TopMass, d.BuildStages(1)); r.ConfigureTopLength(d.TopHeight); r.ConfigureCapsuleSystems(false, false);
            return r;
        }
        [Test] public void PadCoastAndSeaAreFlatButLandHasHills()
        {
            Assert.That(Terrain.EarthHeight(0), Is.EqualTo(0)); Assert.That(Terrain.EarthHeight(40), Is.EqualTo(0)); Assert.That(Terrain.EarthHeight(1e6), Is.EqualTo(0));
            double grass = 0, desert = 0, moon = 0, steepest = 0;
            for (double s = 0; s < 40000; s += 10)
            {
                grass = Math.Max(grass, Terrain.EarthHeight(-s)); desert = Math.Max(desert, Terrain.EarthHeight(6e6 + s)); moon = Math.Max(moon, Terrain.MoonHeight(s));
                steepest = Math.Max(steepest, Math.Abs(Terrain.EarthHeight(-s) - Terrain.EarthHeight(-s - 10)) / 10);
                Assert.That(Terrain.MoonHeight(s), Is.GreaterThan(0));
            }
            Assert.That(grass, Is.InRange(130, 280)); Assert.That(desert, Is.InRange(45, 95)); Assert.That(moon, Is.InRange(180, 330)); Assert.That(steepest, Is.LessThan(1.1));
        }
        [Test] public void CoastSlopesSmoothlyIntoTheSea()
        {
            double Surface(double s) => Terrain.EarthHeight(s) - Terrain.SeaDepth(s);
            Assert.That(Surface(4200), Is.EqualTo(0).Within(.01)); Assert.That(Surface(4100), Is.GreaterThan(1)); Assert.That(Surface(4400), Is.LessThan(-5));
            for (double s = 3000; s < 6000; s += 5) Assert.That(Math.Abs(Surface(s + 5) - Surface(s)), Is.LessThan(2));
        }
        [Test] public void RocketLandsOnEarthAndMoonHills() { Land(1); Land(2); }
        private static void Land(int index)
        {
            double place = -8000; Func<double, double> height = index == 1 ? Terrain.EarthHeight : (Func<double, double>)Terrain.MoonHeight;
            var r = At(index, place, height(place) + 3, 0, 1); var body = r.System.Bodies[index];
            r.Advance(40);
            Assert.That(r.State, Is.EqualTo(ContactState.Landed));
            Assert.That(r.HeightAboveGround(body), Is.EqualTo(0).Within(.05)); Assert.That(r.HeightAbove(body), Is.GreaterThan(1));
            r.Advance(5); Assert.That(r.HeightAboveGround(body), Is.EqualTo(0).Within(.05));
        }
        [Test] public void FlyingIntoAHillCrashes()
        {
            // Fly level, below the height of the highest hill ahead.
            var r = At(1, -3000, Terrain.EarthHeight(-3000) + 4, -300, -4); r.NoDrag = true; r.Advance(40);
            Assert.That(r.State, Is.EqualTo(ContactState.Crashed));
        }
    }
}
