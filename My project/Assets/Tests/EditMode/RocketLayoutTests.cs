using System.Collections.Generic;
using NUnit.Framework;
using RocketSim.Core;
namespace RocketSim.Tests
{
    public class RocketLayoutTests
    {
        [Test] public void DefaultPartsStackWithoutGaps()
        {
            var d=RocketDesign.CreateDefault(); double y=0;
            foreach(var part in d.Parts)
            {
                if(RocketLayout.IsSide(part.Kind)) continue;
                Assert.That(part.Bottom,Is.EqualTo(y).Within(1e-9)); y=part.Top;
            }
            Assert.That(d.TotalHeight,Is.EqualTo(y).Within(1e-9));
        }
        [Test] public void NoseConeMatchesThePartBelow()
        {
            Assert.That(NoseWidth((PartKind.Tank,1),(PartKind.Nose,1)),Is.EqualTo(RocketLayout.BodyWidth));
            Assert.That(NoseWidth((PartKind.Capsule,0),(PartKind.Nose,1)),Is.EqualTo(RocketLayout.CapsuleTopWidth));
            Assert.That(NoseWidth((PartKind.Capsule,0),(PartKind.Parachute,0),(PartKind.Nose,2)),Is.EqualTo(RocketLayout.CapsuleTopWidth));
        }
        private static double NoseWidth(params (PartKind,int)[] items)
        {
            var parts=RocketLayout.Stack(items); RocketLayout.Fit(parts); return parts[parts.Count-1].Width;
        }
        [Test] public void OldRocketsAreMovedToTheSquares()
        {
            OldPart Old(PartKind kind, int value, double x, double bottom) => new OldPart { Kind=(int)kind, Value=value, X=x, Bottom=bottom };
            var parts=OldDesign.Convert(new List<OldPart> { Old(PartKind.Engine,2,0,0), Old(PartKind.Tank,3,0,5), Old(PartKind.Fins,1,0,5), Old(PartKind.SideSeparator,0,0,12), Old(PartKind.Separator,0,0,18),
                Old(PartKind.HeatShield,0,0,18.8), Old(PartKind.Capsule,2,0,19.3), Old(PartKind.Parachute,0,0,26.3), Old(PartKind.Engine,1,5.2,5), Old(PartKind.Tank,2,5.2,9) });
            for(int i=0;i<parts.Count;i++) for(int j=0;j<i;j++) Assert.That(parts[i].Overlaps(parts[j]),Is.False);
            var d=new RocketDesign(parts); Assert.That(d.Rocket.Count,Is.EqualTo(parts.Count)); Assert.That(parts.Count,Is.EqualTo(14));
            Assert.That(d.Stages[0].Sides.Count,Is.EqualTo(2)); Assert.That(d.Stages[0].Fins,Is.EqualTo(2)); Assert.That(d.CanSeparate(0),Is.True); Assert.That(d.Warnings(1),Is.Empty);
        }
        [Test] public void UnknownPartsAreRejected()
        {
            Assert.That(RocketLayout.Exists(PartKind.Tank,5),Is.True); Assert.That(RocketLayout.Exists(PartKind.Tank,6),Is.False);
            Assert.That(RocketLayout.Exists(PartKind.Fins,0),Is.False); Assert.That(RocketLayout.Exists((PartKind)20,0),Is.False);
        }
    }
}
