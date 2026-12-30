using System;
namespace RocketSim.Core
{
    public enum ContactState { Grounded, Flying, Landed, Crashed, BurnedUp, Floating }
    public static class CollisionManager
    {
        public static double Dot(DoubleVector2 a, DoubleVector2 b) => a.X*b.X + a.Y*b.Y;
        public static DoubleVector2 SurfaceVelocity(CelestialBody body, DoubleVector2 relativePosition) =>
            body.Velocity + new DoubleVector2(-relativePosition.Y, relativePosition.X) * body.RotationRateRadiansPerSecond;
        public static bool IntersectSurface(DoubleVector2 start, DoubleVector2 end, double radius, out double fraction)
        {
            var delta = end - start;
            double a = Dot(delta, delta), b = 2 * Dot(start, delta), c = Dot(start, start) - radius * radius;
            fraction = 0;
            if (c <= 0) return Dot(start, delta) < 0;
            if (a == 0) return false;
            double disc = b*b - 4*a*c;
            if (disc < 0) return false;
            double t = (-b - Math.Sqrt(disc))/(2*a);
            if (t < 0 || t > 1) return false;
            fraction = t; return true;
        }
        // Water is softer than land.
        public const double WaterSpeedFactor = 2;
        public static ContactState ClassifyImpact(DoubleVector2 relativeVelocity, double safeSpeed = 5) =>
            relativeVelocity.Magnitude <= safeSpeed ? ContactState.Landed : ContactState.Crashed;
    }
}
