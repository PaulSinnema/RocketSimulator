using System.Collections.Generic;
using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class RocketDesignEditorTests
    {
        private static BuildPart New(PartKind kind, int value, double x, double bottom) => new BuildPart { Kind = kind, Value = value, X = x, Bottom = bottom };
        private static RocketDesignEditor Default() => new RocketDesignEditor(RocketDesign.CreateDefault().Parts);
        private static void Drop(RocketDesignEditor e, BuildPart part)
        {
            var parts = new List<BuildPart> { part };
            e.Place(parts, e.FindSnap(parts, part.Bottom + part.Height / 2, 1.5));
        }
        [Test] public void RocketCanBeBuiltAnywhereFromAnEmptyGrid()
        {
            var e = new RocketDesignEditor(new List<BuildPart>());
            Drop(e, New(PartKind.Engine, 1, 50, 12));
            Drop(e, New(PartKind.Tank, 3, 50.8, 16.7));
            Drop(e, New(PartKind.Fins, 1, 49.5, 16.5));
            Drop(e, New(PartKind.Separator, 0, 49.4, 28.5));
            Drop(e, New(PartKind.Capsule, 0, 50.3, 30.5));
            var design = new RocketDesign(e.Parts);
            Assert.That(design.Rocket.Count, Is.EqualTo(5));
            Assert.That(design.Stages[0].Fins, Is.EqualTo(1));
            Assert.That(design.CanSeparate(0), Is.True);
            Assert.That(design.Top.Has(PartKind.Capsule), Is.True);
        }
        [Test] public void InsertedTankMovesUpperPartsAndTakingItClosesTheGap()
        {
            var e = Default(); double height = RocketDesign.CreateDefault().TotalHeight;
            var tank = New(PartKind.Tank, 0, .5, 38.6);
            Drop(e, tank);
            Assert.That(new RocketDesign(e.Parts).TotalHeight, Is.EqualTo(height + 3).Within(1e-9));
            Assert.That(new RocketDesign(e.Parts).Stages[0].Fuel, Is.EqualTo(227000));
            e.Take(tank);
            Assert.That(new RocketDesign(e.Parts).TotalHeight, Is.EqualTo(height).Within(1e-9));
        }
        [Test] public void SeparatorMakesTheStages()
        {
            var e = Default();
            e.Take(e.Parts.Find(p => p.Kind == PartKind.Separator));
            Assert.That(new RocketDesign(e.Parts).Stages.Count, Is.EqualTo(1));
        }
        [Test] public void SeparatorJoinsThePartAboveBeforeLaunch()
        {
            var e = Default(); double height = RocketDesign.CreateDefault().TotalHeight;
            var upper = e.TakeStack(e.Parts[0]).FindAll(p => p.Bottom > 40);
            var lower = Default().Parts.FindAll(p => p.Bottom < 40.5);
            foreach (var part in upper) { part.X += 1; part.Bottom += 5; }
            e = new RocketDesignEditor(lower); e.Parts.AddRange(upper);
            Assert.That(new RocketDesign(e.Parts).TotalHeight, Is.LessThan(height));
            e.JoinSeparators();
            Assert.That(new RocketDesign(e.Parts).TotalHeight, Is.EqualTo(height).Within(1e-9));
        }
        [Test] public void PartBesideTheRocketStaysLoose()
        {
            var e = Default(); int count = e.Parts.Count;
            Drop(e, New(PartKind.Tank, 2, 8, 10));
            Assert.That(e.Parts.Count, Is.EqualTo(count + 1));
            Assert.That(new RocketDesign(e.Parts).Rocket.Count, Is.EqualTo(count));
        }
        [Test] public void WholeRocketMovesTogetherWithFins()
        {
            var e = Default(); int count = e.Parts.Count;
            var all = e.TakeStack(e.Parts[3]);
            Assert.That(all.Count, Is.EqualTo(count)); Assert.That(e.Parts, Is.Empty);
            foreach (var part in all) part.X += 30;
            e.Place(all, null);
            Assert.That(new RocketDesign(e.Parts).Warnings(1), Is.Empty);
        }
        [Test] public void SeveralSelectedPartsMoveTogetherAndSnapAgain()
        {
            var e = Default(); double height = RocketDesign.CreateDefault().TotalHeight; int count = e.Parts.Count;
            var top = e.Parts.FindAll(p => p.Kind == PartKind.Capsule || p.Kind == PartKind.Parachute || p.Kind == PartKind.HeatShield);
            var loose = New(PartKind.Tank, 1, 20, 5); e.Parts.Add(loose); top.Add(loose);
            var taken = e.TakeParts(top, top.Find(p => p.Kind == PartKind.Capsule));
            Assert.That(taken.Count, Is.EqualTo(4)); Assert.That(e.Parts.Count, Is.EqualTo(count - 3));
            foreach (var part in taken) { part.X += .7; part.Bottom += .9; }
            e.Place(taken, e.FindSnap(taken, taken[0].Bottom + 3, 1.5));
            Assert.That(new RocketDesign(e.Parts).TotalHeight, Is.EqualTo(height).Within(1e-9));
            Assert.That(loose.X, Is.EqualTo(20).Within(1e-9)); Assert.That(loose.Bottom, Is.EqualTo(5).Within(1e-9));
        }
        [Test] public void SelectionWithGapsClosesTheRocket()
        {
            var e = Default(); double height = RocketDesign.CreateDefault().TotalHeight;
            var separators = e.Parts.FindAll(p => p.Kind == PartKind.Separator);
            e.TakeParts(separators, separators[0]);
            Assert.That(new RocketDesign(e.Parts).TotalHeight, Is.EqualTo(height - 1.6).Within(1e-9));
        }
        [Test] public void FinsStayAtTheLowestTank()
        {
            var e = Default();
            Drop(e, New(PartKind.Tank, 0, 0, 6));
            var fins = e.Parts.Find(p => p.Kind == PartKind.Fins);
            Assert.That(fins.Bottom, Is.EqualTo(6).Within(1e-9));
            Assert.That(new RocketDesign(e.Parts).Stages[0].Fins, Is.EqualTo(1));
        }
    }
}
