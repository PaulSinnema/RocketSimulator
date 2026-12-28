using System;
namespace RocketSim.Core
{
    // Dimensionless reentry intensity shared by the visual effect and gameplay heating.
    public static class ReentryVisual
    {
        // The canopy trails the capsule, opposite its velocity relative to the air.
        public static DoubleVector2 CanopyDirection(DoubleVector2 relativeVelocity, DoubleVector2 radialPosition) =>
            relativeVelocity.Magnitude > .1 ? relativeVelocity * -1 : radialPosition;

        // Position of the leading part of a rectangular vehicle in the airflow.
        // Its position is the base, and orientation points along the vehicle toward the nose.
        public static DoubleVector2 LeadingOffset(DoubleVector2 relativeVelocity, double orientationRadians,
            double lengthMeters, double widthMeters)
        {
            var axis = new DoubleVector2(Math.Cos(orientationRadians), Math.Sin(orientationRadians));
            var side = new DoubleVector2(-axis.Y, axis.X);
            double speed = relativeVelocity.Magnitude;
            if (speed <= 1e-9) return axis * (lengthMeters * .5);
            var direction = relativeVelocity / speed;
            double along = CollisionManager.Dot(direction, axis);
            double across = CollisionManager.Dot(direction, side);
            // Weight the side offset smoothly so near-parallel flow stays centered.
            return axis * (lengthMeters * .5 + along * lengthMeters * .5)
                + side * (widthMeters * .5 * across);
        }
        public static double ProjectedWidth(DoubleVector2 relativeVelocity, double orientationRadians,
            double lengthMeters, double widthMeters)
        {
            double speed = relativeVelocity.Magnitude;
            if (speed <= 1e-9) return widthMeters;
            var axis = new DoubleVector2(Math.Cos(orientationRadians), Math.Sin(orientationRadians));
            var side = new DoubleVector2(-axis.Y, axis.X);
            var direction = relativeVelocity / speed;
            return Math.Abs(CollisionManager.Dot(direction, axis)) * widthMeters
                + Math.Abs(CollisionManager.Dot(direction, side)) * lengthMeters;
        }
        public static double Intensity(double altitudeMeters, DoubleVector2 radialPosition, DoubleVector2 relativeVelocity)
        {
            double radius = radialPosition.Magnitude, speed = relativeVelocity.Magnitude;
            if (!(radius > 0) || altitudeMeters < 0 || altitudeMeters >= 100000 || speed <= 1000 ||
                CollisionManager.Dot(radialPosition, relativeVelocity) >= 0) return 0;
            double value = 4000 * Math.Exp(-altitudeMeters / 7500) * Math.Pow(speed / 7500, 3);
            return Math.Max(0, Math.Min(1, value));
        }
    }
}
