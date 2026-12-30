using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // A place on the rocket that can touch the ground, in metres beside the axis and above the bottom.
    public readonly struct TouchPoint
    {
        public readonly double X, Y;
        // The radius of a wheel; zero for a fixed corner.
        public readonly double Wheel;
        // Only there while the legs are out.
        public readonly bool Leg;
        public TouchPoint(double x, double y, double wheel = 0, bool leg = false) { X = x; Y = y; Wheel = wheel; Leg = leg; }
        public TouchPoint Moved(double x, double y) => new TouchPoint(X + x, Y + y, Wheel, Leg);
    }

    // Rocking, tipping over, sliding and driving of a rigid body on the ground.
    internal sealed class GroundMotion
    {
        private const double MaxStep = .0025, Stiffness = 300, Damping = 22, Grip = 40, Friction = .7, WheelFriction = .9, DriveSpeed = 14, DriveForce = 2.5;
        private readonly CelestialBody body;
        private readonly List<TouchPoint> points;
        private readonly double centerX, centerY, inertia;
        // Angle of the centre of mass around the body, its height, and the tilt to the right.
        private double angle, height, tilt, rise, drift, spin, quiet;

        public DoubleVector2 Position { get; private set; }
        public DoubleVector2 Velocity { get; private set; }
        public double OrientationRadians { get; private set; }
        public bool Settled { get; private set; }
        public bool Crashed { get; private set; }
        public double ImpactSpeed { get; private set; }
        // Distance over the ground, for the wheels.
        public double Travelled { get; private set; }

        public GroundMotion(CelestialBody body, DoubleVector2 basePosition, DoubleVector2 velocity, double orientation, List<TouchPoint> points, double centerX, double centerY, double size, double spin)
        {
            this.body = body; this.points = points; this.centerX = centerX; this.centerY = centerY; this.spin = spin; inertia = Math.Max(1, size * size / 12);
            var axis = new DoubleVector2(Math.Cos(orientation), Math.Sin(orientation));
            var center = basePosition - body.Position + axis * centerY + new DoubleVector2(axis.Y, -axis.X) * centerX;
            angle = Math.Atan2(center.Y, center.X); height = center.Magnitude - body.RadiusMeters; tilt = Math.Atan2(Math.Sin(angle - orientation), Math.Cos(angle - orientation));
            var relative = velocity - CollisionManager.SurfaceVelocity(body, center);
            if (relative.Magnitude > 25) relative *= 25 / relative.Magnitude;
            var up = Up; rise = CollisionManager.Dot(relative, up); drift = CollisionManager.Dot(relative, new DoubleVector2(up.Y, -up.X));
            UpdateState();
        }
        private DoubleVector2 Up => new DoubleVector2(Math.Cos(angle), Math.Sin(angle));
        private double Gravity => body.Mu / (body.RadiusMeters * body.RadiusMeters);

        // Nobody lands perfectly: a hit makes the body rock, but never so far that this alone tips it over.
        public void Rock() { hitSpeed = Math.Sqrt(rise * rise + drift * drift); }
        // Speed of a landing that still has to make the body rock.
        private double hitSpeed;
        private void Kick()
        {
            double speed = hitSpeed; hitSpeed = 0;
            double low = double.MaxValue, half = double.MaxValue;
            foreach (var point in points) low = Math.Min(low, point.Y - point.Wheel);
            foreach (var point in points) if (point.Y - point.Wheel < low + .3) half = Math.Min(half, Math.Abs(point.X - centerX));
            double up = Math.Max(.1, centerY - low), balance = Math.Atan2(half, up), reach = Math.Sqrt(half * half + up * up);
            if (speed < .5 || Math.Abs(tilt) > .3 * balance) return;
            double wanted = .55 * balance * Math.Min(1, speed / 4), energy = Gravity * reach * (Math.Cos(balance - wanted) - Math.Cos(balance));
            double kick = Math.Sqrt(Math.Max(0, 2 * energy / (inertia + reach * reach)));
            if (Math.Abs(tilt) > .002 ? tilt < 0 : drift < 0) kick = -kick;
            // The foot stays in place, so the centre moves along.
            spin += kick; drift += kick * up;
        }

        // Drive runs from -1 (left) to 1 (right). Contact above the speed limit destroys the body.
        public void Advance(double seconds, bool gravityOn, double drive, double speedLimit)
        {
            double gravity = gravityOn ? Gravity : 0; int count = points.Count; var level = new double[count]; var slope = new double[count];
            for (int i = 0; i < count; i++)
            {
                double x = Beside(points[i], out _), left = Ground(x - .3), right = Ground(x + .3);
                level[i] = (left + right) / 2; slope[i] = (right - left) / .6;
            }
            double moved = 0; bool touching = false;
            for (double left = seconds; left > 1e-9 && !Crashed; left -= MaxStep)
            {
                double dt = Math.Min(left, MaxStep), forceX = 0, forceY = -gravity, turning = 0;
                for (int i = 0; i < count; i++)
                {
                    var point = points[i]; double x = Beside(point, out double y), steep = slope[i], straight = 1 / Math.Sqrt(1 + steep * steep);
                    // The lowest place of a wheel is always straight below its middle.
                    y -= point.Wheel;
                    double deep = (level[i] + steep * moved - height - y) * straight;
                    if (deep <= 0) continue;
                    touching = true;
                    double speedX = drift + spin * y, speedY = rise - spin * x;
                    double normal = (speedY - speedX * steep) * straight, along = (speedX + speedY * steep) * straight;
                    if (-normal > speedLimit) { Crashed = true; ImpactSpeed = -normal; break; }
                    double push = Math.Max(0, Stiffness * deep - Damping * normal);
                    bool driving = point.Wheel > 0 && drive != 0; double most = push * (point.Wheel > 0 ? WheelFriction : Friction);
                    if (driving) most = Math.Min(most, DriveForce);
                    double grip = Math.Max(-most, Math.Min(most, Grip * ((driving ? drive * DriveSpeed : 0) - along)));
                    double fx = (grip - push * steep) * straight, fy = (push + grip * steep) * straight;
                    forceX += fx; forceY += fy; turning += y * fx - x * fy;
                }
                drift += forceX * dt; rise += forceY * dt; spin += turning / inertia * dt; spin *= Math.Exp(-.1 * dt);
                height += rise * dt; tilt += spin * dt; moved += drift * dt; angle += body.RotationRateRadiansPerSecond * dt - drift * dt / body.RadiusMeters;
            }
            // After the first bounce.
            if (hitSpeed > 0 && touching && Math.Abs(rise) < .4) Kick();
            Travelled += moved;
            quiet = drive == 0 && Math.Abs(drift) < .06 && Math.Abs(rise) < .06 && Math.Abs(spin) < .006 ? quiet + seconds : 0;
            Settled = quiet > .5;
            UpdateState();
        }
        // Place of a point from the centre of mass, along and above the ground.
        private double Beside(TouchPoint point, out double up)
        {
            double x = point.X - centerX, y = point.Y - centerY, sin = Math.Sin(tilt), cos = Math.Cos(tilt);
            up = y * cos - x * sin; return x * cos + y * sin;
        }
        private double Ground(double x) { double a = angle - x / body.RadiusMeters; return Terrain.Height(body, new DoubleVector2(Math.Cos(a), Math.Sin(a))); }

        private void UpdateState()
        {
            var up = Up; OrientationRadians = angle - tilt;
            var axis = new DoubleVector2(Math.Cos(OrientationRadians), Math.Sin(OrientationRadians)); var center = up * (body.RadiusMeters + height);
            Position = body.Position + center - axis * centerY - new DoubleVector2(axis.Y, -axis.X) * centerX;
            Velocity = CollisionManager.SurfaceVelocity(body, center) + up * rise + new DoubleVector2(up.Y, -up.X) * drift;
        }
    }
}
