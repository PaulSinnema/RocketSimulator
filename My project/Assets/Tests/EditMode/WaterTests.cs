using System;
using System.Collections.Generic;
using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class WaterTests
    {
        private static RocketController Drop(double kilometers, double speed, RocketDesign design, double tilt = 0)
        {
            var system = GravitySystem.CreateSolarSystem(earthRotates: false); var earth = system.Bodies[1];
            double angle = earth.RotationRadians - kilometers * 1000 / earth.RadiusMeters;
            var up = new DoubleVector2(Math.Cos(angle), Math.Sin(angle));
            var r = new RocketController(system, new RocketEngine(1000, 300), 100, 0, earth.Position + up * (earth.RadiusMeters + 1), earth.Velocity - up * speed, angle - tilt);
            r.ConfigureStages(design.TopMass, design.BuildStages(1)); r.ConfigureTopLength(design.TopHeight); r.ConfigureCapsuleSystems(false, false);
            return r;
        }
        private static double Tilt(RocketController r)
        {
            var up = r.Position - r.System.Bodies[1].Position;
            return Math.Acos(Math.Max(-1, Math.Min(1, (up.X * Math.Cos(r.OrientationRadians) + up.Y * Math.Sin(r.OrientationRadians)) / up.Magnitude)));
        }
        private static RocketDesign Capsule => new RocketDesign(RocketLayout.Stack((PartKind.HeatShield, 0), (PartKind.Capsule, 0)));

        [Test] public void LaunchPadIsOnLandAndOceanIsNearby()
        {
            Assert.That(EarthSurface.At(0), Is.EqualTo(Ground.Grass)); Assert.That(EarthSurface.At(40), Is.EqualTo(Ground.Grass));
            Assert.That(EarthSurface.At(10000), Is.EqualTo(Ground.Ocean)); Assert.That(EarthSurface.At(6e6), Is.EqualTo(Ground.Desert));
            Assert.That(EarthSurface.CoastDistance(4100), Is.EqualTo(100).Within(1e-6)); Assert.That(EarthSurface.CoastDistance(4300), Is.EqualTo(-100).Within(1e-6));
            Assert.That(EarthSurface.Sand(0, 300), Is.EqualTo(0)); Assert.That(EarthSurface.Sand(6e6, 300), Is.EqualTo(1)); Assert.That(EarthSurface.Sand(4000, 300), Is.InRange(.2, 1));
        }
        [Test] public void CapsuleFloatsUprightAndComesToRest()
        {
            var r = Drop(1000, 8, Capsule); r.Advance(60);
            Assert.That(r.State, Is.EqualTo(ContactState.Floating));
            Assert.That(r.HeightAbove(r.System.Bodies[1]), Is.InRange(-4, .5));
            Assert.That((r.Velocity - r.System.Bodies[1].Velocity).Magnitude, Is.LessThan(3));
            for (int i = 0; i < 40; i++) { r.Advance(1); Assert.That(Tilt(r), Is.LessThan(.6)); }
        }
        [Test] public void TallRocketTipsOver()
        {
            var r = Drop(1000, 5, RocketDesign.CreateDefault()); r.Advance(90);
            Assert.That(r.State, Is.EqualTo(ContactState.Floating));
            Assert.That(Tilt(r), Is.InRange(1.2, 1.9));
        }
        [Test] public void WaterIsSofterThanLandButNotSafeAtHighSpeed()
        {
            var land = Drop(1, 18, Capsule); land.Advance(1); Assert.That(land.State, Is.EqualTo(ContactState.Crashed));
            var sea = Drop(1000, 18, Capsule); sea.Advance(1); Assert.That(sea.State, Is.EqualTo(ContactState.Floating));
            var hard = Drop(1000, 60, Capsule); hard.Advance(1); Assert.That(hard.State, Is.EqualTo(ContactState.Crashed));
        }
        [Test] public void HeavyPartSinks()
        {
            var body = GravitySystem.CreateSolarSystem(false).Bodies[1];
            double angle = body.RotationRadians - .1; var up = new DoubleVector2(Math.Cos(angle), Math.Sin(angle));
            var motion = new WaterMotion(body, body.Position + up * body.RadiusMeters, body.Velocity, angle, 3, .5);
            for (int i = 1; i <= 60; i++) motion.Advance(1, 300000, i);
            Assert.That((motion.Position - body.Position).Magnitude, Is.LessThan(body.RadiusMeters - 30));
        }
        [Test] public void RocketCanTakeOffFromWater()
        {
            var r = Drop(1000, 2, new RocketDesign(RocketLayout.Stack((PartKind.Engine, 3), (PartKind.Tank, 0), (PartKind.Capsule, 0)))); r.Advance(.6);
            Assert.That(r.State, Is.EqualTo(ContactState.Floating));
            r.Engine.Throttle = 1; r.Engine.Enabled = true; r.Advance(3);
            Assert.That(r.State, Is.EqualTo(ContactState.Flying)); Assert.That(r.HeightAbove(r.System.Bodies[1]), Is.GreaterThan(20));
        }
        [Test] public void FallenRocketLiftsItsNoseAndTakesOff()
        {
            LiftsOff(new RocketDesign(RocketLayout.Stack((PartKind.Engine, 3), (PartKind.Tank, 0), (PartKind.Capsule, 0)))); LiftsOff(RocketDesign.CreateDefault());
        }
        private static void LiftsOff(RocketDesign design)
        {
            var r = Drop(1000, 2, design, 1.4); r.Advance(20); Assert.That(r.State, Is.EqualTo(ContactState.Floating));
            r.Engine.Throttle = 1; r.SetEngines(true); r.Advance(15);
            Assert.That(r.State, Is.EqualTo(ContactState.Flying)); Assert.That(r.HeightAbove(r.System.Bodies[1]), Is.GreaterThan(50));
        }
        [Test] public void NothingSinksThroughTheSeaFloor()
        {
            // Too heavy to float, upright and lying down.
            var body = GravitySystem.CreateSolarSystem(false).Bodies[1];
            foreach (double tilt in new[] { 0, .8, 1.5 })
            {
                double place = 4400, angle = body.RotationRadians - place / body.RadiusMeters; var up = new DoubleVector2(Math.Cos(angle), Math.Sin(angle));
                var motion = new WaterMotion(body, body.Position + up * body.RadiusMeters, body.Velocity, angle - tilt, 20, .5);
                for (int i = 1; i <= 120; i++)
                {
                    motion.Advance(1, 3000000, i);
                    foreach (double along in new[] { 0.0, 20 })
                    {
                        var end = motion.Position - body.Position + new DoubleVector2(Math.Cos(motion.OrientationRadians), Math.Sin(motion.OrientationRadians)) * along;
                        Assert.That(end.Magnitude - body.RadiusMeters + Terrain.SeaDepth(EarthSurface.Distance(body, end)), Is.GreaterThan(-.5));
                    }
                }
                Assert.That((motion.Velocity - body.Velocity).Magnitude, Is.LessThan(.3));
            }
        }
        [Test] public void FloatingRocketRidesTheWaves()
        {
            var r = Drop(1000, 2, Capsule); r.Advance(30); var earth = r.System.Bodies[1]; double lowest = 1e9, highest = -1e9, most = 0;
            for (int i = 0; i < 300; i++)
            {
                r.Advance(.1); double height = r.HeightAbove(earth), wave = SeaWaves.Height(EarthSurface.Distance(earth, r.Position - earth.Position), r.System.ElapsedSeconds);
                lowest = Math.Min(lowest, height); highest = Math.Max(highest, height); most = Math.Max(most, Math.Abs(height - wave + 2.7));
            }
            Assert.That(highest - lowest, Is.InRange(.8, 4)); Assert.That(most, Is.LessThan(1.7));
        }
        [Test] public void RunsAgroundInShallowWater()
        {
            var r = Drop(4.205, 1, RocketDesign.CreateDefault()); r.Advance(120);
            Assert.That(r.State, Is.EqualTo(ContactState.Floating)); Assert.That((r.Velocity - r.System.Bodies[1].Velocity).Magnitude, Is.LessThan(1.5));
            Assert.That(r.HeightAbove(r.System.Bodies[1]), Is.InRange(-4, 4));
        }
        [Test] public void DetachedStageFloats()
        {
            var r = Drop(1000, 0, RocketDesign.CreateDefault());
            r.System.SetTestState(r.Position + (r.Position - r.System.Bodies[1].Position) * 1e-6, r.Velocity);
            var stage = r.SeparateStage(2, 40.8); r.Advance(30);
            Assert.That(stage.State, Is.EqualTo(ContactState.Floating));
        }
    }
}
