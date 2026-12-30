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
        // A piece with wheels and a computer is a rover: it can land on its wheels and be driven.
        private const double RoverSafeSpeed = 12;
        private List<TouchPoint> touch;
        private double centerX, centerY, size, rest;
        private GroundMotion ground;
        public bool CanDrive => touch != null && (State == ContactState.Landed || State == ContactState.Flying);
        // Wanted driving direction, from -1 (left) to 1 (right).
        public double Drive { get; set; }
        public double WheelDistance { get; private set; }
        public bool Moving => ground != null;
        public void MakeRover(RocketPiece piece)
        {
            if (!piece.Has(PartKind.Wheel) || !piece.Has(PartKind.Cabin)) return;
            touch = piece.TouchPoints().FindAll(p => !p.Leg); centerX = piece.CenterX; centerY = piece.CenterY; double wide = piece.Right - piece.Left; size = Math.Sqrt(piece.Height * piece.Height + wide * wide);
        }
        private void StartMoving()
        {
            // No wheel or corner may start below the ground.
            var axis = new DoubleVector2(Math.Cos(OrientationRadians), Math.Sin(OrientationRadians)); var right = new DoubleVector2(axis.Y, -axis.X); double deep = 0;
            foreach (var point in touch)
            {
                var place = Position - contact.Position + axis * point.Y + right * point.X;
                deep = Math.Max(deep, contact.RadiusMeters + Terrain.Height(contact, place * (1 / place.Magnitude)) + point.Wheel - place.Magnitude);
            }
            ground = new GroundMotion(contact, Position + surfaceDirection * deep, Velocity, OrientationRadians, touch, centerX, centerY, size, 0);
        }
        private void MoveOverGround(double seconds)
        {
            double before = ground.Travelled; ground.Advance(seconds, true, Drive, 20); WheelDistance += ground.Travelled - before;
            Position = ground.Position; Velocity = ground.Velocity; OrientationRadians = ground.OrientationRadians;
            var relative = Position - contact.Position; surfaceDirection = relative / relative.Magnitude;
            if (ground.Crashed) { State = ContactState.Crashed; ground = null; rest = 0; return; }
            if (EarthSurface.IsWater(contact, relative))
            {
                State = ContactState.Floating; ground = null;
                water = new WaterMotion(contact, Position, Velocity, OrientationRadians, Stage.LengthMeters, WaterMotion.MassCenter(new[] { Stage }, 0, 0)); return;
            }
            if (!ground.Settled) return;
            rest = relative.Magnitude - contact.RadiusMeters - Terrain.Height(contact, surfaceDirection); ground = null;
        }

        public DetachedStage(RocketStage stage, DoubleVector2 position, DoubleVector2 velocity, double orientationRadians)
        {
            Stage = stage ?? throw new ArgumentNullException(nameof(stage));
            Position = position; Velocity = velocity; OrientationRadians = orientationRadians;
        }

        // Stands still on the ground, in the given direction from the middle of the body.
        public static DetachedStage OnGround(RocketStage stage, CelestialBody body, double angle)
        {
            var up = new DoubleVector2(Math.Cos(angle), Math.Sin(angle)); var relative = up * (body.RadiusMeters + Terrain.Height(body, up));
            return new DetachedStage(stage, body.Position + relative, CollisionManager.SurfaceVelocity(body, relative), angle) { State = ContactState.Landed, contact = body, surfaceDirection = up };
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
            if (ground != null) { MoveOverGround(seconds); return; }
            if (contact != null)
            {
                double a = contact.RotationRateRadiansPerSecond * seconds;
                double c = Math.Cos(a), s = Math.Sin(a);
                surfaceDirection = new DoubleVector2(surfaceDirection.X * c - surfaceDirection.Y * s, surfaceDirection.X * s + surfaceDirection.Y * c);
                var relative = surfaceDirection * (contact.RadiusMeters + Terrain.Height(contact, surfaceDirection) + rest);
                Position = contact.Position + relative; Velocity = CollisionManager.SurfaceVelocity(contact, relative);
                if (CanDrive && Drive != 0) StartMoving();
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
                State = ImpactSpeedMetersPerSecond <= (touch != null ? RoverSafeSpeed : 5) ? ContactState.Landed : ContactState.Crashed;
                if (touch != null && State == ContactState.Landed) { Position = body.Position + relative; Velocity = velocity; StartMoving(); return; }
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
