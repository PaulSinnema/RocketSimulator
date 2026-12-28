using System;
using System.Collections.Generic;
using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class SidePartTests
    {
        private static BuildPart New(PartKind kind, int value, double x, double bottom) => new BuildPart { Kind = kind, Value = value, X = x, Bottom = bottom };
        private static bool Drop(RocketDesignEditor e, BuildPart part)
        {
            var parts = new List<BuildPart> { part }; var place = e.FindSnap(parts, part.Bottom + part.Height / 2, 1.5);
            e.Place(parts, place); return place != null;
        }
        // Engine, tank of 13 m, separator and capsule, with a side separator halfway the tank.
        private static RocketDesignEditor Core(params (PartKind, int)[] extra)
        {
            var e = new RocketDesignEditor(RocketLayout.Stack((PartKind.Engine, 2), (PartKind.Tank, 3), (PartKind.Separator, 0), (PartKind.HeatShield, 0), (PartKind.Capsule, 0), (PartKind.Parachute, 0)));
            Assert.That(Drop(e, New(PartKind.SideSeparator, 0, .4, 11)), Is.True);
            foreach (var (kind, value) in extra) Assert.That(Drop(e, New(kind, value, .3, 7)), Is.True);
            return e;
        }
        private static RocketDesign WithBoosters(int engine, params (PartKind, int)[] extra)
        {
            var e = Core(extra);
            Assert.That(Drop(e, New(PartKind.Tank, 2, 5.5, 7)), Is.True);
            Assert.That(Drop(e, New(PartKind.Engine, engine, 5, 3)), Is.True);
            // The nose is dropped on the other side, but belongs to the same booster.
            Assert.That(Drop(e, New(PartKind.Nose, 1, -5.4, 15.3)), Is.True);
            return new RocketDesign(e.Parts);
        }
        private static RocketController OnPad(RocketDesign d)
        {
            var r = RocketController.OnEarthSurface(GravitySystem.CreateSolarSystem(earthRotates: false), 100, 1, 1000, 300);
            r.ConfigureStages(d.TopMass, d.BuildStages(1)); r.ConfigureTopLength(d.TopHeight); r.ConfigureCapsuleSystems(d.HeatShield, d.Parachute); r.ConfigureTopParts(d.Top.Thrusters, d.Top.Has(PartKind.Legs));
            return r;
        }
        private static void Launch(RocketController r) { r.Engine.Throttle = 1; r.SetEngines(true); }

        [Test] public void BoosterClicksOnEitherSideAndCountsTwice()
        {
            var plain = new RocketDesign(Core().Parts); var d = WithBoosters(1);
            Assert.That(d.Stages[0].Booster.Parts.Count, Is.EqualTo(3)); Assert.That(d.Stages[0].Booster.Engine, Is.EqualTo(1));
            Assert.That(d.Rocket.Count, Is.EqualTo(d.Parts.Count)); Assert.That(d.TotalHeight, Is.EqualTo(plain.TotalHeight).Within(1e-9));
            Assert.That(d.TotalMass(1) - plain.TotalMass(1), Is.EqualTo(2 * (2000 + 30000 + 1200 + 250)).Within(1e-6));
            Assert.That(d.Warnings(1), Has.Count.EqualTo(0));
            Assert.That(new RocketDesignEditor(d.Parts).Mirrors().Count, Is.EqualTo(3));
        }
        [Test] public void CapsuleCannotHangAside()
        {
            var e = new RocketDesignEditor(Core().Parts); e.Take(e.Parts.Find(p => p.Kind == PartKind.Capsule));
            Assert.That(Drop(e, New(PartKind.Capsule, 0, 5.3, 8)), Is.False);
        }
        [Test] public void SidePartsMoveWithTheRocket()
        {
            var d = WithBoosters(1, (PartKind.Legs, 0)); var e = new RocketDesignEditor(d.Parts); int count = e.Parts.Count;
            var all = e.TakeStack(e.Parts.Find(p => p.Kind == PartKind.Capsule));
            Assert.That(all.Count, Is.EqualTo(count));
            foreach (var part in all) { part.X -= 40; part.Bottom += 7; }
            e.Place(all, null);
            Assert.That(new RocketDesign(e.Parts).Stages[0].Booster, Is.Not.Null);
            // An extra tank below moves the separator and the booster up together.
            Drop(e, New(PartKind.Tank, 0, -40, 12)); Assert.That(new RocketDesign(e.Parts).Stages[0].Booster, Is.Not.Null);
        }
        [Test] public void BoostersAddThrustAndFallAwayInPairs()
        {
            var d = WithBoosters(1); var r = OnPad(d); Launch(r); r.Advance(.1);
            Assert.That(r.CurrentThrust, Is.EqualTo(2000000 + 2 * 900000).Within(1)); r.Advance(8);
            Assert.That(r.State, Is.EqualTo(ContactState.Flying));
            double mass = r.MassKg; var both = r.SeparateBoosters(3);
            Assert.That(both.Length, Is.EqualTo(2)); Assert.That(r.MassKg + both[0].Stage.MassKg + both[1].Stage.MassKg, Is.EqualTo(mass).Within(1e-6));
            r.Advance(2); Assert.That((both[0].Position - both[1].Position).Magnitude, Is.GreaterThan(18));
            Assert.That(r.CurrentThrust, Is.EqualTo(2000000).Within(1)); Assert.That(r.SeparateBoosters(3), Is.Null);
        }
        [Test] public void FuelLineSavesTheFuelOfTheRocket()
        {
            var without = OnPad(WithBoosters(1)); var with = OnPad(WithBoosters(1, (PartKind.FuelLine, 0)));
            foreach (var r in new[] { without, with }) { Launch(r); r.Advance(20); }
            Assert.That(with.FuelKg, Is.EqualTo(60000).Within(1e-6)); Assert.That(without.FuelKg, Is.LessThan(50000));
            Assert.That(with.MassKg, Is.EqualTo(without.MassKg + 100).Within(1));
            with.Advance(120); Assert.That(with.Boosters.FuelKg, Is.EqualTo(0)); Assert.That(with.FuelKg, Is.LessThan(60000));
        }
        [Test] public void SolidBoosterBurnsUntilItIsEmpty()
        {
            var e = Core(); Assert.That(Drop(e, New(PartKind.Engine, 6, 5.3, 1)), Is.True);
            var r = OnPad(new RocketDesign(e.Parts)); Launch(r); r.Advance(3); r.Engine.Throttle = 0; r.SetEngines(false); r.Advance(.1);
            Assert.That(r.Engine.Enabled, Is.False); Assert.That(r.CurrentThrust, Is.EqualTo(5200000).Within(1));
            r.Advance(100); Assert.That(r.Boosters.FuelKg, Is.EqualTo(0)); Assert.That(r.CurrentThrust, Is.EqualTo(0));
        }
        [Test] public void LongBoosterStandsOnThePlatform()
        {
            var e = Core(); Drop(e, New(PartKind.Tank, 3, 5.2, 0)); Drop(e, New(PartKind.Engine, 4, 5.2, -7));
            var d = new RocketDesign(e.Parts); Assert.That(d.Stages[0].Booster.Bottom, Is.LessThan(-3));
            var r = OnPad(d); r.Advance(1);
            Assert.That(r.HeightAbove(r.System.Bodies[1]), Is.EqualTo(-d.Stages[0].Booster.Bottom).Within(.01)); Assert.That(r.State, Is.EqualTo(ContactState.Grounded));
        }
        [Test] public void VacuumEngineIsWeakInTheAir()
        {
            var engine = new RocketEngine(700000, 460, .3) { Throttle = 1, Enabled = true };
            Assert.That(engine.Thrust(1), Is.EqualTo(700000)); double flow = engine.MassFlow(1); engine.AirPressure = 1;
            Assert.That(engine.Thrust(1), Is.EqualTo(210000).Within(1)); Assert.That(engine.MassFlow(1), Is.EqualTo(flow));
        }
        [Test] public void LegsAllowAHarderLanding()
        {
            foreach (bool legs in new[] { false, true })
            {
                var system = GravitySystem.CreateSolarSystem(earthRotates: false); var moon = system.Bodies[2]; double angle = moon.RotationRadians + .01; var up = new DoubleVector2(Math.Cos(angle), Math.Sin(angle));
                var e = Core((PartKind.Legs, 0)); var d = new RocketDesign(e.Parts); double ground = moon.RadiusMeters + Terrain.Height(moon, up);
                var r = new RocketController(system, new RocketEngine(1000, 300), 100, 0, moon.Position + up * (ground + 10), moon.Velocity - up * 16, angle);
                r.ConfigureStages(d.TopMass, d.BuildStages(1)); r.ConfigureTopLength(d.TopHeight);
                if (legs) Assert.That(r.ToggleLegs(), Is.True);
                r.Advance(3);
                Assert.That(r.State, Is.EqualTo(legs ? ContactState.Landed : ContactState.Crashed));
                if (legs) Assert.That(r.HeightAboveGround(moon), Is.EqualTo(RocketController.LegReach).Within(.3));
            }
        }
        [Test] public void ThrustersPushAndUseGas()
        {
            var system = GravitySystem.CreateSolarSystem(); var d = new RocketDesign(Core((PartKind.Thruster, 0)).Parts); Assert.That(d.Stages[0].Thrusters, Is.EqualTo(1));
            var r = new RocketController(system, new RocketEngine(1000, 300), 100, 1, system.Bodies[1].Position + new DoubleVector2(9000000, 0), system.Bodies[1].Velocity, 0);
            r.ConfigureStages(d.TopMass, d.BuildStages(1)); r.ConfigureTopLength(d.TopHeight);
            Assert.That(r.TurnFactor, Is.GreaterThan(1)); r.PushRight = 1; double before = r.Velocity.Y; r.Advance(10);
            Assert.That(r.Velocity.Y - before, Is.LessThan(-3)); Assert.That(r.ThrusterGas, Is.InRange(.9, .93));
            r.Advance(130); Assert.That(r.ThrusterGas, Is.EqualTo(0)); Assert.That(r.ThrustersFiring, Is.False);
        }
    }
}
