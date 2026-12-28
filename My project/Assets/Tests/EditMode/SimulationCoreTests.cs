using NUnit.Framework;
using RocketSim.Core;

namespace RocketSim.Tests
{
    public sealed class SimulationCoreTests
    {
        [Test]
        public void BodyAdvancesInMetersWithoutUnityTypes()
        {
            var body = new SimulationBody(DoubleVector2.Zero, new DoubleVector2(2.0, 0.0));

            body.Advance(new DoubleVector2(0.0, 0.0), 3.0);

            Assert.That(body.PositionMeters.X, Is.EqualTo(6.0).Within(1e-12));
            Assert.That(body.VelocityMetersPerSecond.X, Is.EqualTo(2.0).Within(1e-12));
        }

        [Test]
        public void ChangingRenderOriginDoesNotChangePhysicalPosition()
        {
            var body = new SimulationBody(
                new DoubleVector2(1.0e12, -2.0e12),
                DoubleVector2.Zero);
            var floatingOrigin = new FloatingOrigin2D();

            floatingOrigin.SetOrigin(new DoubleVector2(1.0e12 - 25.0, -2.0e12 + 10.0));
            DoubleVector2 relativePosition = floatingOrigin.ToRelativePosition(body.PositionMeters);

            Assert.That(relativePosition.X, Is.EqualTo(25.0).Within(1e-6));
            Assert.That(relativePosition.Y, Is.EqualTo(-10.0).Within(1e-6));
            Assert.That(body.PositionMeters.X, Is.EqualTo(1.0e12));
            Assert.That(body.PositionMeters.Y, Is.EqualTo(-2.0e12));
        }

        [Test]
        public void ClockRunsFixedStepsAndTracksSimulationTime()
        {
            var clock = new SimulationClock(0.1, 8);
            int stepCount = 0;

            int steps = clock.Advance(0.25, _ => stepCount++);

            Assert.That(steps, Is.EqualTo(2));
            Assert.That(stepCount, Is.EqualTo(2));
            Assert.That(clock.SimulationTimeSeconds, Is.EqualTo(0.2).Within(1e-12));
        }
    }
}
