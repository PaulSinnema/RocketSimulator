using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    public sealed class LunarTransferPlan
    {
        public string Error { get; internal set; }
        public bool Ready => Error == null;
        public bool EnoughFuel { get; internal set; }
        public double WaitSeconds { get; internal set; }
        public double FlightSeconds { get; internal set; }
        public double DeltaV { get; internal set; }
        public double BurnSeconds { get; internal set; }
        public double AvailableBurnSeconds { get; internal set; }
        public double ClosestApproachMeters { get; internal set; }
        public bool NumericallyVerified { get; internal set; }
        public DoubleVector2 BurnPoint { get; internal set; }
        public DoubleVector2 BurnDirection { get; internal set; }
        public DoubleVector2 ArrivalPoint { get; internal set; }
        public List<DoubleVector2> Path { get; } = new List<DoubleVector2>();
    }

    // Two-body Hohmann estimate with a circular approximation for the Moon.
    // This is a planning guide, not a numerically verified lunar encounter.
    public static class LunarTransferPlanner
    {
        private static double PositiveAngle(double angle)
        { double result = angle % (2 * Math.PI); return result < 0 ? result + 2 * Math.PI : result; }
        private static DoubleVector2 Rotate(DoubleVector2 p, double angle) =>
            new DoubleVector2(p.X * Math.Cos(angle) - p.Y * Math.Sin(angle), p.X * Math.Sin(angle) + p.Y * Math.Cos(angle));

        public static LunarTransferPlan Calculate(CelestialBody earth, CelestialBody moon,
            DoubleVector2 position, DoubleVector2 velocity, double massKg, RocketStage stage)
        {
            var result = new LunarTransferPlan();
            if (earth == null || moon == null || !(massKg > 0)) { result.Error = "Geen geldige raket of hemellichamen"; return result; }
            var r = position - earth.Position; var v = velocity - earth.Velocity;
            var moonR = moon.Position - earth.Position; var moonV = moon.Velocity - earth.Velocity;
            double radius = r.Magnitude, moonRadius = moonR.Magnitude;
            if (radius <= earth.RadiusMeters + 120000 || moonRadius <= radius * 2)
            { result.Error = "Ga eerst in een lage baan boven 120 km"; return result; }
            double mu = earth.Mu, speed2 = v.X * v.X + v.Y * v.Y;
            double h = r.X * v.Y - r.Y * v.X;
            var eccentricity = r * ((speed2 - mu / radius) / mu) - v * (CollisionManager.Dot(r, v) / mu);
            double periapsis = h * h / mu / (1 + eccentricity.Magnitude);
            if (eccentricity.Magnitude > .25 || Math.Abs(h) < 1 || periapsis <= earth.RadiusMeters + 100000)
            { result.Error = "Maak eerst een stabiele baan boven de atmosfeer"; return result; }
            double direction = Math.Sign(h), vehicleOmega = h / (radius * radius);
            double moonOmega = (moonR.X * moonV.Y - moonR.Y * moonV.X) / (moonRadius * moonRadius);
            double relativeOmega = vehicleOmega - moonOmega;
            if (Math.Abs(relativeOmega) < 1e-12) { result.Error = "Geen vertrekvenster gevonden"; return result; }
            double semiMajor = (radius + moonRadius) / 2;
            result.FlightSeconds = Math.PI * Math.Sqrt(semiMajor * semiMajor * semiMajor / mu);
            double craftAngle = Math.Atan2(r.Y, r.X), moonAngle = Math.Atan2(moonR.Y, moonR.X);
            double phase = moonAngle + moonOmega * result.FlightSeconds - craftAngle - direction * Math.PI;
            result.WaitSeconds = relativeOmega > 0 ? PositiveAngle(phase) / relativeOmega : PositiveAngle(-phase) / -relativeOmega;
            double burnAngle = craftAngle + vehicleOmega * result.WaitSeconds;
            var burnAxis = new DoubleVector2(Math.Cos(burnAngle), Math.Sin(burnAngle));
            var tangent = new DoubleVector2(-burnAxis.Y * direction, burnAxis.X * direction);
            result.BurnDirection = tangent;
            result.DeltaV = Math.Sqrt(mu * (2 / radius - 1 / semiMajor)) - Math.Sqrt(mu / radius);
            if (stage != null && stage.FuelKg > 0)
            {
                double exhaustVelocity = stage.Engine.SpecificImpulseSeconds * RocketEngine.StandardGravity;
                double fullThrust = stage.Engine.MaximumThrustNewtons * stage.EngineCount;
                double flow = fullThrust / exhaustVelocity;
                double fuelNeeded = massKg * (1 - Math.Exp(-result.DeltaV / exhaustVelocity));
                result.EnoughFuel = fuelNeeded <= stage.FuelKg;
                result.BurnSeconds = fuelNeeded / flow;
                result.AvailableBurnSeconds = stage.FuelKg / flow;
            }
            result.BurnPoint = Rotate(burnAxis * radius, -earth.RotationRateRadiansPerSecond * result.WaitSeconds);
            const int count = 240;
            double e = (moonRadius - radius) / (moonRadius + radius);
            for (int i = 0; i <= count; i++)
            {
                double anomaly = Math.PI * i / count;
                double elapsed = (anomaly - e * Math.Sin(anomaly)) * Math.Sqrt(semiMajor * semiMajor * semiMajor / mu);
                var ellipse = burnAxis * (semiMajor * (Math.Cos(anomaly) - e))
                    + tangent * (semiMajor * Math.Sqrt(1 - e * e) * Math.Sin(anomaly));
                result.Path.Add(Rotate(ellipse, -earth.RotationRateRadiansPerSecond * (result.WaitSeconds + elapsed)));
            }
            result.ArrivalPoint = result.Path[result.Path.Count - 1];
            return result;
        }
    }
}
