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
                if(part.Kind==PartKind.Fins) continue;
                Assert.That(part.Bottom,Is.EqualTo(y).Within(1e-9)); y+=part.Height;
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
        [Test] public void UnknownPartsAreRejected()
        {
            Assert.That(RocketLayout.Exists(PartKind.Tank,5),Is.True); Assert.That(RocketLayout.Exists(PartKind.Tank,6),Is.False);
            Assert.That(RocketLayout.Exists(PartKind.Fins,0),Is.False); Assert.That(RocketLayout.Exists((PartKind)20,0),Is.False);
        }
    }
}
