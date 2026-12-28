using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // Targets a point on the Earth-facing side of the moving Moon using the
    // same coupled gravity integrator as flight, including a finite burn.
    // The work is cut into small steps, because a browser has no threads.
    public static class LunarTransferSolver
    {
        private sealed class Trial
        {
            // Without a result this start is not possible.
            public bool Valid;
            public DoubleVector2 Error, BurnPoint, BurnDirection, ArrivalPoint;
            public double MoonDistance, BurnSeconds;
            public bool Impact;
            public readonly List<DoubleVector2> Points = new List<DoubleVector2>();
        }
        private static GravitySystem Copy(GravitySystem source, DoubleVector2 p, DoubleVector2 v)
        {
            var bodies = new List<CelestialBody>();
            foreach (var b in source.Bodies)
                bodies.Add(new CelestialBody(b.Name, b.MassKg, b.RadiusMeters, b.Mu, b.RotationRateRadiansPerSecond, b.Position, b.Velocity));
            return new GravitySystem(bodies, p, v) { MaxStepSeconds = 1800, RelativeTolerance = 1e-11,
                PositionToleranceMeters = 1, VelocityToleranceMetersPerSecond = 1e-5 };
        }
        private static DoubleVector2 MapPoint(DoubleVector2 relative, double earthRotation, double elapsed)
        {
            double a = -earthRotation * elapsed, c = Math.Cos(a), s = Math.Sin(a);
            return new DoubleVector2(relative.X * c - relative.Y * s, relative.X * s + relative.Y * c);
        }
        // One small step at a time; the integrator chooses its own steps inside each part.
        private static IEnumerable<int> Advance(GravitySystem sim, double seconds)
        {
            const double part = 14400;
            for (double left = seconds; left > 0; left -= part) { sim.Advance(Math.Min(part, left)); yield return 0; }
        }
        private static IEnumerable<int> Evaluate(Trial trial, GravitySystem source, int earthIndex, int moonIndex, DoubleVector2 position,
            DoubleVector2 velocity, double mass, RocketStage stage, double wait, double deltaV, double flight, bool collect)
        {
            var sim = Copy(source, position, velocity);
            var earth = sim.Bodies[earthIndex]; var moon = sim.Bodies[moonIndex];
            double ve = stage.Engine.SpecificImpulseSeconds * RocketEngine.StandardGravity;
            double thrust = stage.Engine.MaximumThrustNewtons * stage.EngineCount, flow = thrust / ve;
            double fuel = mass * (1 - Math.Exp(-deltaV / ve));
            double burn = fuel / flow;
            if (wait < burn / 2 || fuel > stage.FuelKg || deltaV <= 0 || flight <= burn / 2) yield break;
            double start = wait - burn / 2;
            trial.BurnSeconds = burn;
            if (collect)
            {
                const int coastSamples = 80;
                trial.Points.Add(sim.TestPosition - earth.Position);
                for (int i = 1; i <= coastSamples; i++)
                {
                    sim.Advance(start / coastSamples);
                    trial.Points.Add(MapPoint(sim.TestPosition - earth.Position, earth.RotationRateRadiansPerSecond, start * i / coastSamples));
                    yield return 0;
                }
            }
            else foreach (int step in Advance(sim, start)) yield return step;
            var relativeVelocity = sim.TestVelocity - earth.Velocity;
            if (relativeVelocity.Magnitude < 1) yield break;
            var burnDirection = relativeVelocity / relativeVelocity.Magnitude;
            trial.BurnDirection = burnDirection;
            trial.BurnPoint = MapPoint(sim.TestPosition - earth.Position, earth.RotationRateRadiansPerSecond, start);
            sim.TestAcceleration = t => burnDirection * (thrust / (mass - flow * t));
            sim.Advance(burn); sim.TestAcceleration = null;
            yield return 0;
            if (collect) trial.Points.Add(MapPoint(sim.TestPosition - earth.Position, earth.RotationRateRadiansPerSecond, start + burn));
            double coast = flight - burn / 2;
            double closest = (sim.TestPosition - moon.Position).Magnitude;
            if (collect)
            {
                const int samples = 240;
                for (int i = 1; i <= samples; i++)
                {
                    var previous = sim.TestPosition;
                    var earthStart = earth.Position; var moonStart = moon.Position;
                    sim.Advance(coast / samples);
                    if (CollisionManager.IntersectSurface(previous - earthStart, sim.TestPosition - earth.Position, earth.RadiusMeters, out _) ||
                        CollisionManager.IntersectSurface(previous - moonStart, sim.TestPosition - moon.Position, moon.RadiusMeters, out _)) trial.Impact = true;
                    closest = Math.Min(closest, (sim.TestPosition - moon.Position).Magnitude);
                    trial.Points.Add(MapPoint(sim.TestPosition - earth.Position, earth.RotationRateRadiansPerSecond,
                        start + burn + coast * i / samples));
                    yield return 0;
                }
            }
            else foreach (int step in Advance(sim, coast)) yield return step;
            var moonRelative = moon.Position - earth.Position;
            var offset = moonRelative / moonRelative.Magnitude * (moon.RadiusMeters + 1500000);
            trial.Error = sim.TestPosition - (moon.Position - offset);
            trial.MoonDistance = collect ? Math.Min(closest, (sim.TestPosition - moon.Position).Magnitude) : (sim.TestPosition - moon.Position).Magnitude;
            trial.ArrivalPoint = MapPoint(sim.TestPosition - earth.Position, earth.RotationRateRadiansPerSecond, wait + flight);
            trial.Valid = true;
        }
        // Calculates everything at once.
        public static LunarTransferPlan Calculate(GravitySystem source, int earthIndex, int moonIndex,
            DoubleVector2 position, DoubleVector2 velocity, double mass, RocketStage stage)
        {
            LunarTransferPlan result = null;
            foreach (var plan in Steps(source, earthIndex, moonIndex, position, velocity, mass, stage)) result = plan;
            return result;
        }
        // Gives null after every small step and the plan at the end.
        public static IEnumerable<LunarTransferPlan> Steps(GravitySystem source, int earthIndex, int moonIndex,
            DoubleVector2 position, DoubleVector2 velocity, double mass, RocketStage stage)
        {
            var earth = source.Bodies[earthIndex]; var moon = source.Bodies[moonIndex];
            var plan = LunarTransferPlanner.Calculate(earth, moon, position, velocity, mass, stage);
            if (!plan.Ready || !plan.EnoughFuel || stage == null) { yield return plan; yield break; }
            double moonRadius = (moon.Position - earth.Position).Magnitude;
            var moonR = moon.Position - earth.Position; var moonV = moon.Velocity - earth.Velocity;
            var craftR = position - earth.Position; var craftV = velocity - earth.Velocity;
            double moonOmega = (moonR.X * moonV.Y - moonR.Y * moonV.X) / (moonRadius * moonRadius);
            double craftOmega = (craftR.X * craftV.Y - craftR.Y * craftV.X) / (craftR.Magnitude * craftR.Magnitude);
            double flight = plan.FlightSeconds * .8;
            double wait = plan.WaitSeconds + moonOmega * (flight - plan.FlightSeconds) / (craftOmega - moonOmega);
            double synodic = 2 * Math.PI / Math.Abs(craftOmega - moonOmega);
            wait = (wait % synodic + synodic) % synodic;
            if (wait < plan.BurnSeconds / 2 + 20) wait += synodic;
            double initialWait = wait, initialDv = plan.DeltaV + 100;
            double bestWait = wait, bestDv = initialDv;
            Trial best = null;
            for (int seed = 0; seed < 8 && (best == null || best.Error.Magnitude >= 500000); seed++)
            {
              wait = initialWait + (seed / 2) * synodic / 4;
              double dv = initialDv + (seed % 2 == 0 ? 0 : 140);
              for (int i = 0; i < 12; i++)
              {
                var current = new Trial();
                foreach (int step in Evaluate(current, source, earthIndex, moonIndex, position, velocity, mass, stage, wait, dv, flight, false)) yield return null;
                if (!current.Valid) break;
                if (best == null || current.Error.Magnitude < best.Error.Magnitude)
                { best = current; bestWait = wait; bestDv = dv; }
                if (current.Error.Magnitude < 500000) break;
                var byWait = new Trial();
                foreach (int step in Evaluate(byWait, source, earthIndex, moonIndex, position, velocity, mass, stage, wait + 10, dv, flight, false)) yield return null;
                var byDv = new Trial();
                foreach (int step in Evaluate(byDv, source, earthIndex, moonIndex, position, velocity, mass, stage, wait, dv + 1, flight, false)) yield return null;
                if (!byWait.Valid || !byDv.Valid) break;
                var a = (byWait.Error - current.Error) / 10; var b = byDv.Error - current.Error;
                double det = a.X * b.Y - a.Y * b.X;
                if (Math.Abs(det) < 1e-6) break;
                double dw = (-current.Error.X * b.Y + current.Error.Y * b.X) / det;
                double ddv = (-a.X * current.Error.Y + a.Y * current.Error.X) / det;
                dw = Math.Max(-600, Math.Min(600, dw)); ddv = Math.Max(-150, Math.Min(150, ddv));
                bool improved = false;
                for (double scale = 1; scale >= .125; scale *= .5)
                {
                    double nextWait = wait + dw * scale, nextDv = dv + ddv * scale;
                    var next = new Trial();
                    foreach (int step in Evaluate(next, source, earthIndex, moonIndex, position, velocity, mass, stage, nextWait, nextDv, flight, false)) yield return null;
                    if (next.Valid && next.Error.Magnitude < current.Error.Magnitude)
                    { wait = nextWait; dv = nextDv; improved = true; break; }
                }
                if (!improved) break;
              }
            }
            if (best == null || best.Error.Magnitude >= 500000)
            { plan.Error = "Geen betrouwbare maanroute gevonden; pas de baan aan."; yield return plan; yield break; }
            wait = bestWait;
            best = new Trial();
            foreach (int step in Evaluate(best, source, earthIndex, moonIndex, position, velocity, mass, stage, wait, bestDv, flight, true)) yield return null;
            if (!best.Valid || best.Impact || best.MoonDistance > moon.RadiusMeters + 2500000)
            { plan.Error = "Geen veilige maanpassage gevonden; pas de baan aan."; yield return plan; yield break; }
            plan.NumericallyVerified = true; plan.WaitSeconds = wait; plan.FlightSeconds = flight;
            plan.DeltaV = bestDv; plan.BurnSeconds = best.BurnSeconds; plan.BurnPoint = best.BurnPoint;
            plan.BurnDirection = best.BurnDirection; plan.ArrivalPoint = best.ArrivalPoint;
            plan.ClosestApproachMeters = best.MoonDistance; plan.Path.Clear(); plan.Path.AddRange(best.Points);
            yield return plan;
        }
    }
}
