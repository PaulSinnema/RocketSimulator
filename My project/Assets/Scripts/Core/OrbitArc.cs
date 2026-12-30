using System;

namespace RocketSim.Core
{
    // The part above the surface of a closed orbit without air or engine, from Start to End.
    public sealed class OrbitArc
    {
        private readonly DoubleVector2 axis, perpendicular;
        private readonly double half, narrow, eccentricity;
        public double Start { get; }
        public double End { get; }

        private OrbitArc(DoubleVector2 axis, double half, double narrow, double eccentricity, double start)
        {
            this.axis = axis; perpendicular = new DoubleVector2(-axis.Y, axis.X); this.half = half; this.narrow = narrow; this.eccentricity = eccentricity;
            Start = start; End = 2 * Math.PI - start;
        }
        // Place from the middle of the body. The value is the eccentric anomaly, which also suits a flight straight up.
        public DoubleVector2 Point(double value) => axis * (half * (Math.Cos(value) - eccentricity)) + perpendicular * (narrow * Math.Sin(value));

        // Null when the orbit never comes back or stays under the ground.
        public static OrbitArc Create(DoubleVector2 position, DoubleVector2 velocity, double mu, double bodyRadius)
        {
            double radius = position.Magnitude, square = velocity.Magnitude * velocity.Magnitude, energy = square / 2 - mu / radius;
            if (radius <= 0 || energy >= 0) return null;
            double half = mu / (-2 * energy), spin = position.X * velocity.Y - position.Y * velocity.X;
            var vector = position * ((square - mu / radius) / mu) - velocity * (CollisionManager.Dot(position, velocity) / mu);
            double e = vector.Magnitude; var axis = e > 1e-8 ? vector / e : position / radius;
            double limit = e > 1e-8 ? (1 - bodyRadius / half) / e : half > bodyRadius ? 1 : -1;
            if (limit <= -1) return null;
            return new OrbitArc(axis, half, Math.Abs(spin) * Math.Sqrt(half / mu), e, limit >= 1 ? 0 : Math.Acos(limit));
        }
    }
}
