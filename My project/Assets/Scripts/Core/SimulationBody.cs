using System;

namespace RocketSim.Core
{
    public sealed class SimulationBody
    {
        public DoubleVector2 PositionMeters { get; private set; }
        public DoubleVector2 VelocityMetersPerSecond { get; private set; }

        public SimulationBody(DoubleVector2 positionMeters, DoubleVector2 velocityMetersPerSecond)
        {
            PositionMeters = positionMeters;
            VelocityMetersPerSecond = velocityMetersPerSecond;
        }

        public void Advance(DoubleVector2 accelerationMetersPerSecondSquared, double deltaTimeSeconds)
        {
            if (double.IsNaN(deltaTimeSeconds) || double.IsInfinity(deltaTimeSeconds) || deltaTimeSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTimeSeconds), "Delta time must be finite and non-negative.");
            }

            VelocityMetersPerSecond += accelerationMetersPerSecondSquared * deltaTimeSeconds;
            PositionMeters += VelocityMetersPerSecond * deltaTimeSeconds;
        }
    }
}
