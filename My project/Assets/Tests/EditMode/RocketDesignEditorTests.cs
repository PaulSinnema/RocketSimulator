using System;
using System.Collections.Generic;
using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class RocketDesignEditorTests
    {
        private static List<BuildPart> New(PartKind kind, int value, int column, int row) => new List<BuildPart> { new BuildPart { Kind = kind, Value = value, Column = column, Row = row } };
        [Test] public void PartsThatTouchAreAttachedAnywhereOnTheGrid()
        {
            var e = new RocketDesignEditor(new List<BuildPart>());
            e.Place(New(PartKind.Engine, 1, 30, 7)); e.Place(New(PartKind.Tank, 3, 30, 10)); e.Place(New(PartKind.Fins, 1, 29, 10));
            e.Place(New(PartKind.Separator, 0, 30, 19)); e.Place(New(PartKind.Capsule, 0, 30, 20));
            // This one leaves a square open.
            e.Place(New(PartKind.Tank, 0, 34, 10));
            var design = new RocketDesign(e.Parts);
            Assert.That(design.Rocket.Count, Is.EqualTo(5)); Assert.That(design.Stages[0].Fins, Is.EqualTo(1)); Assert.That(design.CanSeparate(0), Is.True);
            Assert.That(design.Top.Has(PartKind.Capsule), Is.True); Assert.That(e.Parts.Find(p => p.Kind == PartKind.Fins).Mirror, Is.True);
        }
        [Test] public void PartsNeverOverlap()
        {
            var e = new RocketDesignEditor(RocketDesign.CreateDefault().Parts); int top = 0; foreach (var p in e.Parts) top = Math.Max(top, p.EndRow);
            var nose = New(PartKind.Nose, 1, 0, top - 1); Assert.That(e.Place(nose), Is.True);
            Assert.That(nose[0].Row, Is.EqualTo(top)); Assert.That(nose[0].Column, Is.EqualTo(0));
            Assert.That(e.Place(New(PartKind.Tank, 0, 0, 12)), Is.True);
            for (int i = 0; i < e.Parts.Count; i++) for (int j = 0; j < i; j++) Assert.That(e.Parts[i].Overlaps(e.Parts[j]), Is.False);
        }
        [Test] public void FourTurnsBringEverythingBack()
        {
            var parts = RocketDesign.CreateDefault().Parts; var before = RocketDesignEditor.CopyOf(parts);
            for (int i = 0; i < 4; i++) RocketDesignEditor.Turn(parts);
            for (int i = 0; i < parts.Count; i++)
            {
                Assert.That(parts[i].Rotation, Is.EqualTo(0)); Assert.That(parts[i].Column - parts[0].Column, Is.EqualTo(before[i].Column - before[0].Column));
                Assert.That(parts[i].Row - parts[0].Row, Is.EqualTo(before[i].Row - before[0].Row)); Assert.That(Math.Abs(parts[i].Row - before[i].Row), Is.LessThan(3));
            }
        }
        [Test] public void TakingAPartLeavesTheOthersInPlace()
        {
            var e = new RocketDesignEditor(RocketDesign.CreateDefault().Parts); var separator = e.Parts.Find(p => p.Kind == PartKind.Separator);
            e.Take(new[] { separator });
            var design = new RocketDesign(e.Parts); Assert.That(design.Stages.Count, Is.EqualTo(1)); Assert.That(design.Rocket.Count, Is.LessThan(e.Parts.Count));
        }
    }
}
