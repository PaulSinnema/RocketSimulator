using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    public sealed class DetachedStage
    {
        public RocketStage Stage { get; }
        public DoubleVector2 Position { get; private set; }
        public DoubleVector2 Velocity { get; private set; }
        public double OrientationRadians { get; private set; }
        public ContactState State { get; private set; } = ContactState.Flying;
        public double ImpactSpeedMetersPerSecond { get; private set; }
        public double HeatLoad { get; private set; }
        public const double BurnUpHeatLoad = 3;
        private const double WaterSafeSpeed = 25;
        private CelestialBody contact;
        private WaterMotion water;
        private DoubleVector2 surfaceDirection;

        public DetachedStage(RocketStage stage, DoubleVector2 position, DoubleVector2 velocity, double orientationRadians)
        {
            Stage = stage ?? throw new ArgumentNullException(nameof(stage));
            Position = position; Velocity = velocity; OrientationRadians = orientationRadians;
        }

        internal void UpdateAfterIntegration(DoubleVector2 position, DoubleVector2 velocity,
            IList<CelestialBody> bodies, DoubleVector2[] starts, double seconds, double seaTime)
        {
            if (State == ContactState.BurnedUp) return;
            if (water != null)
            {
                water.Advance(seconds, Stage.MassKg, seaTime);
                Position = water.Position; Velocity = water.Velocity; OrientationRadians = water.OrientationRadians;
                return;
            }
            if (contact != null)
            {
                double a = contact.RotationRateRadiansPerSecond * seconds;
                double c = Math.Cos(a), s = Math.Sin(a);
                surfaceDirection = new DoubleVector2(surfaceDirection.X * c - surfaceDirection.Y * s, surfaceDirection.X * s + surfaceDirection.Y * c);
                var relative = surfaceDirection * (contact.RadiusMeters + Terrain.Height(contact, surfaceDirection));
                Position = contact.Position + relative; Velocity = CollisionManager.SurfaceVelocity(contact, relative);
                return;
            }
            for (int i = 0; i < bodies.Count; i++)
            {
                var body = bodies[i]; var start = Position - starts[i]; var end = position - body.Position;
                if (!Terrain.Hit(body, start, end, out double fraction)) continue;
                var impact = start + (end - start) * fraction;
                surfaceDirection = impact / impact.Magnitude; contact = body;
                var relative = surfaceDirection * (body.RadiusMeters + Terrain.Height(body, surfaceDirection));
                ImpactSpeedMetersPerSecond = (velocity - CollisionManager.SurfaceVelocity(body, relative)).Magnitude;
                if (EarthSurface.IsWater(body, relative) && ImpactSpeedMetersPerSecond <= WaterSafeSpeed)
                {
                    State = ContactState.Floating;
                    water = new WaterMotion(body, position, velocity, OrientationRadians, Stage.LengthMeters, WaterMotion.MassCenter(new[] { Stage }, 0, 0));
                    Position = water.Position; Velocity = water.Velocity;
                    return;
                }
                State = CollisionManager.ClassifyImpact(velocity - CollisionManager.SurfaceVelocity(body, relative));
                Position = body.Position + relative; Velocity = CollisionManager.SurfaceVelocity(body, relative);
                return;
            }
            Position = position; Velocity = velocity;
            foreach (var body in bodies)
            {
                if (body.Name != "Aarde" && body.Name != "Earth") continue;
                var radial = Position - body.Position;
                var airVelocity = CollisionManager.SurfaceVelocity(body, radial);
                double intensity = ReentryVisual.Intensity(radial.Magnitude - body.RadiusMeters, radial, Velocity - airVelocity);
                HeatLoad = Math.Max(0, HeatLoad + (intensity - (1 - intensity) * .05) * seconds);
                if (HeatLoad >= BurnUpHeatLoad) { HeatLoad = BurnUpHeatLoad; State = ContactState.BurnedUp; }
                break;
            }
        }
    }
}
