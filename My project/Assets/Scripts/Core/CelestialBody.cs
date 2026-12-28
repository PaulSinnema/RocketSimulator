using System;

namespace RocketSim.Core
{
    public sealed class CelestialBody
    {
        public string Name { get; }
        public double MassKg { get; }
        public double RadiusMeters { get; }
        public double Mu { get; }
        public double RotationRateRadiansPerSecond { get; }
        public DoubleVector2 Position { get; internal set; }
        public DoubleVector2 Velocity { get; internal set; }
        public double RotationRadians { get; internal set; }

        public CelestialBody(string name, double massKg, double radiusMeters, double mu, double rotationRate, DoubleVector2 position, DoubleVector2 velocity)
        {
            if (massKg <= 0 || radiusMeters <= 0 || mu <= 0) throw new ArgumentOutOfRangeException("Body parameters must be positive.");
            Name = name; MassKg = massKg; RadiusMeters = radiusMeters; Mu = mu;
            RotationRateRadiansPerSecond = rotationRate; Position = position; Velocity = velocity;
        }
    }
}
