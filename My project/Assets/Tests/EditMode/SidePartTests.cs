using System;
using System.Collections.Generic;
using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class SidePartTests
    {
        private static BuildPart New(PartKind kind, int value, int column, int row) => new BuildPart { Kind = kind, Value = value, Column = column, Row = row };
        // Engine, tank of nine squares, separator and capsule.
        private static List<BuildPart> Core(params BuildPart[] extra)
        {
            var parts = RocketLayout.Stack((PartKind.Engine, 2), (PartKind.Tank, 3), (PartKind.Separator, 0), (PartKind.HeatShield, 0), (PartKind.Capsule, 0), (PartKind.Parachute, 0));
            parts.AddRange(extra); return parts;
        }
        // A booster on the right, and one on the left when wanted.
        private static RocketDesign WithBoosters(bool both, params BuildPart[] extra)
        {
            var parts = Core(extra);
            foreach (int column in both ? new[] { 4, -4 } : new[] { 4 })
            {
                parts.Add(New(PartKind.SideSeparator, 0, column > 0 ? 3 : -1, 7)); parts.Add(New(PartKind.Tank, 2, column, 5));
                parts.Add(New(PartKind.Engine, 1, column, 2)); parts.Add(New(PartKind.Nose, 1, column, 10));
            }
            return new RocketDesign(parts);
        }
        private static RocketController OnPad(RocketDesign d)
        {
            var r = RocketController.OnEarthSurface(GravitySystem.CreateSolarSystem(earthRotates: false), 100, 1, 1000, 300);
            r.ConfigureStages(d.TopMass, d.BuildStages(1)); r.ConfigureTopLength(d.TopHeight); r.ConfigureCapsuleSystems(d.HeatShield, d.Parachute); r.ConfigureTopParts(d.Top);
            return r;
        }
        private static void Launch(RocketController r) { r.Engine.Throttle = 1; r.SetEngines(true); }

        [Test] public void SidePiecesNeedNotBeSymmetric()
        {
            var plain = new RocketDesign(Core()); double booster = 2000 + 30000 + 1200 + 250 + 200;
            foreach (bool both in new[] { false, true })
            {
                var d = WithBoosters(both); int count = both ? 2 : 1;
                Assert.That(d.Stages[0].Sides.Count, Is.EqualTo(count)); Assert.That(d.Rocket.Count, Is.EqualTo(d.Parts.Count)); Assert.That(d.TotalHeight, Is.EqualTo(plain.TotalHeight).Within(1e-9));
                Assert.That(d.TotalMass(1) - plain.TotalMass(1), Is.EqualTo(count * booster).Within(1e-6));
                Assert.That(d.Stages[0].Sides[0].X, Is.EqualTo(6).Within(1e-9)); Assert.That(d.Stages[0].Sides[0].Parts.Count, Is.EqualTo(4));
            }
        }
        private static double Lean(RocketController r) => -r.OrientationRadians;
        [Test] public void EngineBesideTheMiddleTurnsTheRocket()
        {
            // Pushing on the right turns to the left, and the other way round; two equal boosters keep it straight.
            var both = OnPad(WithBoosters(true)); Launch(both); both.Advance(5); Assert.That(Math.Abs(Lean(both)), Is.LessThan(1e-5));
            var parts = Core(New(PartKind.SideSeparator, 0, 3, 7), New(PartKind.Tank, 0, 4, 7), New(PartKind.Engine, 3, 4, 3)); var d = new RocketDesign(parts);
            var right = OnPad(d); Launch(right); right.Advance(3); Assert.That(Lean(right), Is.LessThan(-.03));
        }
        [Test] public void HeavySideMakesTheRocketLeanThatWay()
        {
            foreach (int side in new[] { -1, 1 })
            {
                var d = new RocketDesign(Core(New(PartKind.SideSeparator, 0, side > 0 ? 3 : -1, 7), New(PartKind.Tank, 1, side > 0 ? 4 : -4, 6))); var r = OnPad(d); Launch(r); r.Advance(4);
                Assert.That(r.State, Is.EqualTo(ContactState.Flying)); Assert.That(Lean(r) * side, Is.GreaterThan(.03));
            }
        }
        [Test] public void NothingHoldsOnToANoseCone()
        {
            var parts = RocketLayout.Stack((PartKind.Engine, 1), (PartKind.Tank, 1), (PartKind.Nose, 2), (PartKind.Tank, 0)); parts.Add(New(PartKind.Fins, 1, 3, 6));
            var d = new RocketDesign(parts); Assert.That(d.Rocket.Count, Is.EqualTo(3)); Assert.That(d.Rocket.Exists(p => p.Kind == PartKind.Nose), Is.True);
        }
        [Test] public void OneSidedRocketFliesAndDropsItsBooster()
        {
            var r = OnPad(WithBoosters(false)); Launch(r); r.Advance(8); double mass = r.MassKg; var pieces = r.SeparateBoosters(3);
            Assert.That(pieces.Length, Is.EqualTo(1)); Assert.That(r.MassKg + pieces[0].Stage.MassKg, Is.EqualTo(mass).Within(1e-6)); Assert.That(r.State, Is.EqualTo(ContactState.Flying));
        }
        [Test] public void TwoSeparatorsHoldOnePiece()
        {
            var d = WithBoosters(false, New(PartKind.SideSeparator, 0, 3, 5));
            Assert.That(d.Stages[0].Sides.Count, Is.EqualTo(1)); Assert.That(d.Stages[0].Sides[0].Count(PartKind.SideSeparator), Is.EqualTo(2)); Assert.That(d.Stages[0].Has(PartKind.SideSeparator), Is.False);
        }
        [Test] public void OnlyChosenEnginesStart()
        {
            var d = WithBoosters(true); var r = OnPad(d); var section = d.Stages[0]; var chosen = new List<PlacedPart>();
            RocketDesign.ChooseEngines(section, r.Stages[0], chosen); Launch(r); Assert.That(r.EnginesOn, Is.False);
            chosen.Add(section.Sides[0].Engines[0]); RocketDesign.ChooseEngines(section, r.Stages[0], chosen); Launch(r); r.Advance(.1);
            Assert.That(r.CurrentThrust, Is.EqualTo(900000).Within(1));
            r.SetEngines(false); chosen.Add(section.Engines[0]); RocketDesign.ChooseEngines(section, r.Stages[0], chosen); Launch(r); r.Advance(.1);
            Assert.That(r.CurrentThrust, Is.EqualTo(2900000).Within(1));
        }
        [Test] public void EveryPartFliesOnce()
        {
            var d = WithBoosters(true, New(PartKind.FuelLine, 0, 3, 5), New(PartKind.Legs, 0, -1, 3), New(PartKind.Fins, 2, 7, 5)); int count = d.Top.Parts.Count;
            foreach (var stage in d.Stages) { count += stage.Parts.Count; foreach (var side in stage.Sides) count += side.Parts.Count; }
            Assert.That(count, Is.EqualTo(d.Rocket.Count)); Assert.That(count, Is.EqualTo(d.Parts.Count)); Assert.That(d.Stages[0].FuelLine, Is.True);
        }
        [Test] public void BoostersAddThrustAndFallAwayInPairs()
        {
            var r = OnPad(WithBoosters(true)); Launch(r); r.Advance(.1);
            Assert.That(r.CurrentThrust, Is.EqualTo(2000000 + 2 * 900000).Within(1)); r.Advance(8);
            Assert.That(r.State, Is.EqualTo(ContactState.Flying));
            double mass = r.MassKg; var both = r.SeparateBoosters(3);
            Assert.That(both.Length, Is.EqualTo(2)); Assert.That(r.MassKg + both[0].Stage.MassKg + both[1].Stage.MassKg, Is.EqualTo(mass).Within(1e-6));
            r.Advance(2); Assert.That((both[0].Position - both[1].Position).Magnitude, Is.GreaterThan(20));
            Assert.That(r.CurrentThrust, Is.EqualTo(2000000).Within(1)); Assert.That(r.SeparateBoosters(3), Is.Null);
        }
        [Test] public void FuelLineSavesTheFuelOfTheRocket()
        {
            var without = OnPad(WithBoosters(true)); var with = OnPad(WithBoosters(true, New(PartKind.FuelLine, 0, 3, 5)));
            foreach (var r in new[] { without, with }) { Launch(r); r.Advance(20); }
            Assert.That(with.FuelKg, Is.EqualTo(60000).Within(1e-6)); Assert.That(without.FuelKg, Is.LessThan(50000));
            Assert.That(with.MassKg, Is.EqualTo(without.MassKg + 50).Within(1));
            with.Advance(120); Assert.That(with.Boosters.FuelKg, Is.EqualTo(0)); Assert.That(with.FuelKg, Is.LessThan(60000));
        }
        [Test] public void LongBoosterStandsOnThePlatform()
        {
            var d = new RocketDesign(Core(New(PartKind.SideSeparator, 0, 3, 6), New(PartKind.Tank, 3, 4, 0), New(PartKind.Engine, 4, 4, -5))); Assert.That(d.Stages[0].Sides[0].Bottom, Is.LessThan(-3));
            var r = OnPad(d); r.Advance(1);
            Assert.That(r.HeightAbove(r.System.Bodies[1]), Is.EqualTo(-d.Stages[0].Sides[0].Bottom).Within(.01)); Assert.That(r.State, Is.EqualTo(ContactState.Grounded));
        }
        [Test] public void VacuumEngineIsWeakInTheAir()
        {
            var engine = new RocketEngine(700000, 460, .3) { Throttle = 1, Enabled = true };
            Assert.That(engine.Thrust(1), Is.EqualTo(700000)); double flow = engine.MassFlow(1); engine.AirPressure = 1;
            Assert.That(engine.Thrust(1), Is.EqualTo(210000).Within(1)); Assert.That(engine.MassFlow(1), Is.EqualTo(flow));
        }
        private static double FlatPlace(CelestialBody body)
        {
            double Height(double a) => Terrain.Height(body, new DoubleVector2(Math.Cos(a), Math.Sin(a))); double step = 6 / body.RadiusMeters;
            for (double a = body.RotationRadians + .01; ; a += step) if (Math.Abs(Height(a + step) - Height(a)) < .1 && Math.Abs(Height(a - step) - Height(a)) < .1) return a;
        }
        [Test] public void LegsAllowAHarderLanding()
        {
            foreach (bool legs in new[] { false, true })
            {
                var system = GravitySystem.CreateSolarSystem(earthRotates: false); var moon = system.Bodies[2]; double angle = FlatPlace(moon); var up = new DoubleVector2(Math.Cos(angle), Math.Sin(angle));
                var d = new RocketDesign(Core(New(PartKind.Legs, 0, 3, 3), New(PartKind.Legs, 0, -1, 3))); double ground = moon.RadiusMeters + Terrain.Height(moon, up);
                var r = new RocketController(system, new RocketEngine(1000, 300), 100, 0, moon.Position + up * (ground + 10), moon.Velocity - up * 16, angle);
                r.ConfigureStages(d.TopMass, d.BuildStages(1)); r.ConfigureTopLength(d.TopHeight);
                if (legs) Assert.That(r.ToggleLegs(), Is.True);
                r.Advance(20);
                Assert.That(r.State, Is.EqualTo(legs ? ContactState.Landed : ContactState.Crashed));
                if (legs) Assert.That(r.HeightAboveGround(moon), Is.EqualTo(RocketController.LegReach).Within(.4));
            }
        }
        private static RocketDesign Rover()
        {
            // A lying tank on four wheels with the capsule on top.
            var parts = RocketLayout.Stack((PartKind.Tank, 2)); RocketLayout.TurnRight(parts); parts[0].Column = 0; parts[0].Row = 1;
            parts.Add(New(PartKind.Wheel, 0, 0, 0)); parts.Add(New(PartKind.Wheel, 0, 4, 0)); parts.Add(New(PartKind.Capsule, 0, 1, 4));
            return new RocketDesign(parts);
        }
        [Test] public void FrameRoverWithCabinDrives()
        {
            // Two long frames next to each other, wheels below the ends and the cabin on top.
            var parts = new List<BuildPart> { New(PartKind.Frame, 1, 0, 1), New(PartKind.Frame, 0, 4, 1), New(PartKind.Wheel, 0, 0, 0), New(PartKind.Wheel, 0, 4, 0), New(PartKind.Cabin, 0, 1, 2) };
            var d = new RocketDesign(parts); Assert.That(d.Rocket.Count, Is.EqualTo(5)); Assert.That(d.HasCapsuleFrom(0), Is.True); Assert.That(d.TotalHeight, Is.EqualTo(4.5).Within(1e-9));
            var r = OnPad(d); var earth = r.System.Bodies[1]; double before = EarthSurface.Distance(earth, r.Position - earth.Position);
            r.Drive = -1; r.Advance(5); Assert.That(EarthSurface.Distance(earth, r.Position - earth.Position) - before, Is.LessThan(-12)); Assert.That(r.State, Is.EqualTo(ContactState.Landed));
            r.Drive = 0; r.Advance(15); Assert.That(r.Moving, Is.False);
        }
        [Test] public void LoosePartsStandBesideTheRocket()
        {
            // One group beside the rocket, and one above it that has to move aside.
            var d = new RocketDesign(Core(New(PartKind.Frame, 1, 6, 3), New(PartKind.Wheel, 0, 6, 2), New(PartKind.Tank, 2, 0, 40), New(PartKind.FuelLine, 0, 12, 0))); Assert.That(d.LoosePieces.Count, Is.EqualTo(3));
            var places = d.LoosePlaces(); Assert.That(places[0], Is.EqualTo((8 - 1.5) * 1.5).Within(1e-9));
            for (int i = 0; i < 3; i++)
                for (int j = -1; j < i; j++)
                {
                    double left = j < 0 ? -2.25 : places[j] + d.LoosePieces[j].Left, right = j < 0 ? 2.25 : places[j] + d.LoosePieces[j].Right;
                    Assert.That(places[i] + d.LoosePieces[i].Left >= right - .02 || places[i] + d.LoosePieces[i].Right <= left + .02, Is.True);
                }
            var r = OnPad(d); var loose = DetachedStage.OnGround(new RocketStage(100, 0, 1, 1, 1, .4, 1, 3), r.System.Bodies[1], -(40 + places[0]) / 6371000); r.System.DetachedStages.Add(loose);
            r.Advance(10); Assert.That(loose.State, Is.EqualTo(ContactState.Landed)); Assert.That((loose.Position - r.Position).Magnitude, Is.EqualTo(places[0]).Within(.1));
        }
        [Test] public void ComputerDrivesALooseRover()
        {
            var parts = Core(New(PartKind.Frame, 1, 8, 1), New(PartKind.Wheel, 0, 8, 0), New(PartKind.Wheel, 0, 11, 0), New(PartKind.Cabin, 0, 8, 2)); var d = new RocketDesign(parts); var r = OnPad(d); var earth = r.System.Bodies[1];
            var rover = DetachedStage.OnGround(new RocketStage(d.LoosePieces[0].DryMass, 0, 1, 1, 1, .4, 16, 4.5), earth, -(40 + d.LoosePlaces()[0]) / 6371000); r.System.DetachedStages.Add(rover); Assert.That(rover.CanDrive, Is.False);
            rover.MakeRover(d.LoosePieces[0]); Assert.That(rover.CanDrive, Is.True); r.Advance(1); double before = EarthSurface.Distance(earth, rover.Position - earth.Position);
            rover.Drive = 1; r.Advance(5); double driven = EarthSurface.Distance(earth, rover.Position - earth.Position) - before; Assert.That(driven, Is.GreaterThan(12)); Assert.That(rover.WheelDistance, Is.EqualTo(driven).Within(1)); Assert.That(rover.State, Is.EqualTo(ContactState.Landed));
            rover.Drive = 0; r.Advance(15); Assert.That(rover.Moving, Is.False); Assert.That(r.State, Is.EqualTo(ContactState.Grounded));
        }
        [Test] public void RoverIsReleasedOnTheMoon()
        {
            // A rover hangs beside the tank of a rocket that has landed on the moon.
            var d = new RocketDesign(Core(New(PartKind.SideSeparator, 0, 3, 8), New(PartKind.Frame, 1, 4, 8), New(PartKind.Wheel, 0, 4, 7), New(PartKind.Wheel, 0, 7, 7), New(PartKind.Cabin, 0, 4, 9), New(PartKind.Legs, 0, 3, 3), New(PartKind.Legs, 0, -1, 3)));
            var system = GravitySystem.CreateSolarSystem(earthRotates: false); var moon = system.Bodies[2]; double angle = FlatPlace(moon); var up = new DoubleVector2(Math.Cos(angle), Math.Sin(angle));
            var r = new RocketController(system, new RocketEngine(1000, 300), 100, 0, moon.Position + up * (moon.RadiusMeters + Terrain.Height(moon, up) + 3), moon.Velocity - up, angle); r.ConfigureStages(d.TopMass, d.BuildStages(0.001)); r.ConfigureTopLength(d.TopHeight); r.ConfigureTopParts(d.Top); r.ToggleLegs();
            r.Advance(60); Assert.That(r.State, Is.EqualTo(ContactState.Landed)); Assert.That(r.Moving, Is.False);
            var pieces = r.SeparateBoosters(1); Assert.That(pieces.Length, Is.EqualTo(1)); pieces[0].MakeRover(d.Stages[0].Sides[0]); r.Advance(40);
            Assert.That(pieces[0].State, Is.EqualTo(ContactState.Landed)); Assert.That(r.State, Is.EqualTo(ContactState.Landed)); var before = pieces[0].Position - moon.Position; pieces[0].Drive = 1; r.Advance(5); Assert.That((pieces[0].Position - moon.Position - before).Magnitude, Is.GreaterThan(8));
        }
        [Test] public void LegsLiftAStandingRocket()
        {
            var r = OnPad(new RocketDesign(Core(New(PartKind.Legs, 0, 3, 3), New(PartKind.Legs, 0, -1, 3)))); var earth = r.System.Bodies[1]; r.Advance(1);
            Assert.That(r.ToggleLegs(), Is.True); r.Advance(.5); Assert.That(r.HeightAboveGround(earth), Is.InRange(.3, .7)); r.Advance(3); Assert.That(r.HeightAboveGround(earth), Is.EqualTo(RocketController.LegReach).Within(1e-3));
            Assert.That(r.ToggleLegs(), Is.True); r.Advance(3); Assert.That(r.HeightAboveGround(earth), Is.EqualTo(0).Within(1e-3)); Assert.That(r.State, Is.EqualTo(ContactState.Grounded));
        }
        [Test] public void RoverDrives()
        {
            var d = Rover(); Assert.That(d.Rocket.Count, Is.EqualTo(4)); var r = OnPad(d); var earth = r.System.Bodies[1];
            Assert.That(r.HasWheels, Is.True); double before = EarthSurface.Distance(earth, r.Position - earth.Position);
            r.Drive = 1; r.Advance(6); Assert.That(EarthSurface.Distance(earth, r.Position - earth.Position) - before, Is.InRange(15, 80)); Assert.That(r.State, Is.EqualTo(ContactState.Landed));
            r.Drive = 0; r.Advance(15); Assert.That(r.Moving, Is.False);
            Assert.That(Math.Abs(r.HeightAboveGround(earth)), Is.LessThan(.3));
        }
    }
}
