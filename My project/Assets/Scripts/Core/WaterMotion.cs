using System;

namespace RocketSim.Core
{
    // Floating of a round body, slice by slice: buoyancy on the waves, water resistance, tipping over and the sea floor.
    public sealed class WaterMotion
    {
        private const double Density = 1000, Diameter = 4.5, MaxStep = .02, LeastImmersed = .36;
        private const int Along = 14;
        // Across the round section: place and share of the volume.
        private static readonly double[] Side = { -.4, -.2, 0, .2, .4 }, Share = { .149, .227, .248, .227, .149 };
        private readonly CelestialBody body;
        private readonly double length, centerOfMass;
        // Angle of the centre of mass around the earth, its height, and the tilt to the right.
        private double angle, height, tilt, rise, spin, drift;

        public DoubleVector2 Position { get; private set; }
        public DoubleVector2 Velocity { get; private set; }
        public double OrientationRadians { get; private set; }
        public double SubmergedPart { get; private set; }
        // Tilt to the right and the speed of turning.
        public double Tilt => Math.Atan2(Math.Sin(tilt), Math.Cos(tilt));
        public double Spin => spin;
        public DoubleVector2 Up => new DoubleVector2(Math.Cos(angle), Math.Sin(angle));

        // centerOfMass is the part of the length below the centre of mass.
        public WaterMotion(CelestialBody body, DoubleVector2 basePosition, DoubleVector2 velocity, double orientation, double length, double centerOfMass)
        {
            this.body = body; this.length = Math.Max(1, length); this.centerOfMass = this.length * centerOfMass;
            var center = basePosition - body.Position + new DoubleVector2(Math.Cos(orientation), Math.Sin(orientation)) * this.centerOfMass;
            angle = Math.Atan2(center.Y, center.X); height = center.Magnitude - body.RadiusMeters;
            tilt = Math.Atan2(Math.Sin(angle - orientation), Math.Cos(angle - orientation));
            // Nothing hits the water perfectly straight.
            if (Math.Abs(tilt) < .03) tilt = tilt < 0 ? -.03 : .03;
            var relative = velocity - CollisionManager.SurfaceVelocity(body, center);
            var up = Up; rise = CollisionManager.Dot(relative, up); drift = CollisionManager.Dot(relative, new DoubleVector2(up.Y, -up.X));
            UpdateState();
        }

        // Centre of mass as part of the length: engines and the heat shield are heavy at the bottom, fuel lies halfway.
        public static double MassCenter(System.Collections.Generic.IReadOnlyList<RocketStage> stages, double topMass, double topLength)
        {
            double low = 0, moment = 0, mass = 0;
            foreach (var stage in stages)
            {
                moment += stage.DryMassKg * (low + .33 * stage.LengthMeters) + stage.FuelKg * (low + .5 * stage.LengthMeters) + (stage.Boosters?.MassKg ?? 0) * (low + .4 * stage.LengthMeters); mass += stage.MassKg;
                low += stage.LengthMeters;
            }
            moment += topMass * (low + .19 * topLength); mass += topMass;
            return Math.Max(.05, Math.Min(.9, moment / Math.Max(1, mass) / Math.Max(1, low + topLength)));
        }

        // seaTime is the time of the waves at the end of this step. Thrust is the force beside and along the axis; torque turns to the right.
        public void Advance(double seconds, double mass, double seaTime, bool gravityOn = true, DoubleVector2 thrust = default, double torque = 0)
        {
            double gravity = gravityOn ? body.Mu / (body.RadiusMeters * body.RadiusMeters) : 0, slice = length / Along, area = Math.PI / 4 * Diameter * Diameter;
            // Light bodies partly fill with water, so they lie in the sea and not on top of it.
            double buoyant = Math.Min(Density * area * length, mass / LeastImmersed);
            double place = EarthSurface.Distance(body, Up);
            for (double left = seconds; left > 1e-9; left -= MaxStep)
            {
                double dt = Math.Min(left, MaxStep), sin = Math.Sin(tilt), cos = Math.Cos(tilt), time = seaTime - left, strength = SeaWaves.Strength(place);
                double cell = Math.Max(slice * Math.Abs(cos), Diameter / Side.Length * Math.Abs(sin)), wet = 0, forceX = thrust.X * cos + thrust.Y * sin, forceY = -mass * gravity + thrust.Y * cos - thrust.X * sin, turning = torque, slowing = 0, slowingTurn = 0;
                for (int i = 0; i < Along; i++)
                {
                    double s = slice * (i + .5) - centerOfMass, x = s * sin, y = s * cos, under = 0, offset = 0;
                    double level = strength * SeaWaves.Height(place + x, time); var wave = SeaWaves.Motion(place + x, time);
                    for (int j = 0; j < Side.Length; j++)
                    {
                        double w = Diameter * Side[j], part = Share[j] * Math.Max(0, Math.Min(1, .5 + (level - height - y + w * sin) / cell));
                        under += part; offset += part * w * cos;
                    }
                    wet += under / Along;
                    // Buoyancy, pushed aside by the slope of a wave.
                    double push = buoyant * gravity * under / Along, pushX = -push * strength * wave.Slope;
                    forceX += pushX; forceY += push; turning += pushX * y - push * x - push * offset;

                    // Resistance is high sideways and low along the body; the flat ends brake too.
                    double velocityX = drift + spin * y, velocityY = rise - spin * x - strength * wave.Rise;
                    double along = velocityX * sin + velocityY * cos, across = velocityX * cos - velocityY * sin, displaced = Density * area * slice;
                    double brakeAcross = under * (.55 * Density * Diameter * slice * Math.Abs(across) + .3 * displaced);
                    double brakeAlong = under * (.012 * Density * Math.PI * Diameter * slice * Math.Abs(along) + .12 * displaced);
                    if (i == 0 || i == Along - 1) brakeAlong += under * .3 * Density * area * Math.Abs(along);
                    double brakeX = -brakeAlong * along * sin - brakeAcross * across * cos, brakeY = -brakeAlong * along * cos + brakeAcross * across * sin;
                    forceX += brakeX; forceY += brakeY; turning += brakeX * y - brakeY * x;
                    slowing += Math.Max(brakeAlong, brakeAcross); slowingTurn += brakeAcross * s * s;
                }
                // The four corners stand firmly on the sea floor.
                for (int corner = 0; corner < 4; corner++)
                {
                    double end = (corner < 2 ? 0 : length) - centerOfMass, beside = corner % 2 == 0 ? -Diameter / 2 : Diameter / 2, x = end * sin + beside * cos, y = end * cos - beside * sin;
                    double deep = -Terrain.SeaDepth(place + x) - height - y; if (deep <= 0) continue;
                    double push = mass * Math.Max(0, 60 * Math.Min(1, deep) - 6 * (rise - spin * x)), rub = -mass * 3 * (drift + spin * y);
                    forceX += rub; forceY += push; turning += rub * y - push * x;
                    slowing += mass * 6; slowingTurn += mass * 6 * (x * x + y * y);
                }
                // Water that moves along with the body counts as extra mass.
                double carried = .6 * Density * area * length * wet, inertia = mass * (length * length / 12 + Diameter * Diameter / 16) + carried * length * length / 14;
                double massX = mass + carried * (cos * cos + .15 * sin * sin), massY = mass + carried * (sin * sin + .15 * cos * cos);
                // Dividing by the resistance keeps hard impacts stable.
                drift += forceX / massX * dt / (1 + slowing / massX * dt); rise += forceY / massY * dt / (1 + slowing / massY * dt);
                spin += turning / inertia * dt / (1 + slowingTurn / inertia * dt); spin *= Math.Exp(-.25 * wet * dt);
                height += rise * dt; tilt += spin * dt;
                double next = angle - drift * dt / body.RadiusMeters + body.RotationRateRadiansPerSecond * dt;
                // Never slide onto dry land.
                if (EarthSurface.CoastDistance(place + drift * dt) < 0) { angle = next; place += drift * dt; } else { angle += body.RotationRateRadiansPerSecond * dt; drift = 0; }
                SubmergedPart = wet;
            }
            UpdateState();
        }

        private void UpdateState()
        {
            var up = Up; var right = new DoubleVector2(up.Y, -up.X);
            OrientationRadians = angle - tilt;
            var axis = new DoubleVector2(Math.Cos(OrientationRadians), Math.Sin(OrientationRadians));
            var center = up * (body.RadiusMeters + height);
            Position = body.Position + center - axis * centerOfMass;
            Velocity = CollisionManager.SurfaceVelocity(body, center) + up * rise + right * drift;
        }
    }
}
