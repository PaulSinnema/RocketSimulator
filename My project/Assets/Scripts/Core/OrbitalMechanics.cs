using System;

namespace RocketSim.Core
{
    // Instantaneous two-body elements: perturbations and drag change these over time.
    public sealed class OrbitalElements
    {
        public bool IsClosed { get; internal set; }
        public double Speed { get; internal set; }
        public double PeriapsisAltitude { get; internal set; }
        public double ApoapsisAltitude { get; internal set; }
        public double Period { get; internal set; }
        public double TimeToPeriapsis { get; internal set; }
        public double TimeToApoapsis { get; internal set; }
        public DoubleVector2 PeriapsisPosition { get; internal set; }
        public DoubleVector2 ApoapsisPosition { get; internal set; }
    }

    public static class OrbitalMechanics
    {
        public static OrbitalElements Calculate(CelestialBody body, DoubleVector2 position, DoubleVector2 velocity)
        {
            var r = position - body.Position; var v = velocity - body.Velocity;
            double radius = r.Magnitude, speed = v.Magnitude;
            if (radius <= 0) throw new ArgumentOutOfRangeException(nameof(position));
            double dot = CollisionManager.Dot(r, v), mu = body.Mu;
            var eccentricity = r * ((speed * speed - mu / radius) / mu) - v * (dot / mu);
            double e = eccentricity.Magnitude;
            double h = r.X * v.Y - r.Y * v.X;
            double p = h * h / mu;
            double energy = speed * speed / 2 - mu / radius;
            var axis = e > 1e-8 ? eccentricity / e : r / radius;
            var result = new OrbitalElements { Speed = speed, PeriapsisAltitude = p / (1 + e) - body.RadiusMeters,
                PeriapsisPosition = axis * (p / (1 + e)), TimeToPeriapsis = double.NaN, TimeToApoapsis = double.NaN };
            if (energy >= 0 || e >= 1 || Math.Abs(h) < 1e-8) return result;
            double a = -mu / (2 * energy), period = 2 * Math.PI * Math.Sqrt(a * a * a / mu);
            result.IsClosed = true; result.Period = period;
            result.ApoapsisAltitude = a * (1 + e) - body.RadiusMeters;
            result.ApoapsisPosition = axis * (-a * (1 + e));
            if (e < 1e-8) { result.TimeToPeriapsis = 0; result.TimeToApoapsis = period / 2; return result; }
            double cosE = Math.Max(-1, Math.Min(1, (1 - radius / a) / e));
            double sinE = dot / (e * Math.Sqrt(mu * a));
            double anomaly = Math.Atan2(sinE, cosE);
            double mean = anomaly - e * Math.Sin(anomaly);
            if (mean < 0) mean += 2 * Math.PI;
            double rate = 2 * Math.PI / period;
            result.TimeToPeriapsis = ((2 * Math.PI - mean) % (2 * Math.PI)) / rate;
            result.TimeToApoapsis = ((Math.PI - mean + 2 * Math.PI) % (2 * Math.PI)) / rate;
            return result;
        }
    }
}
