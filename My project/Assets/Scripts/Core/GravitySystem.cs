using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // Coupled RK4 with step doubling. The test particle has no gravitational influence.
    public sealed class GravitySystem
    {
        public readonly List<CelestialBody> Bodies;
        public readonly List<DetachedStage> DetachedStages = new List<DetachedStage>();
        // Moves the waves of the sea.
        public double ElapsedSeconds { get; private set; }
        public DoubleVector2 TestPosition { get; private set; }
        public DoubleVector2 TestVelocity { get; private set; }
        public double MaxStepSeconds { get; set; } = 1800;
        public double RelativeTolerance { get; set; } = 1e-10;
        public double PositionToleranceMeters { get; set; } = 0.1;
        public double VelocityToleranceMetersPerSecond { get; set; } = 1e-6;
        private double nextStep;
        private IntegrationWorkspace integrationWorkspace;
        // Acceleration of the massless test body at seconds since the start of Advance.
        public Func<double, DoubleVector2> TestAcceleration { get; set; }
        public bool TestGravityEnabled { get; set; } = true;
        public double TestDragArea { get; set; }
        public double TestDragMassKg { get; set; } = 1;
        public void SetTestState(DoubleVector2 position, DoubleVector2 velocity)
        { TestPosition = position; TestVelocity = velocity; nextStep = 0; }
        public GravitySystem(IEnumerable<CelestialBody> bodies, DoubleVector2 position, DoubleVector2 velocity)
        { Bodies = new List<CelestialBody>(bodies); TestPosition = position; TestVelocity = velocity; }

        // Uniform-density sphere inside the surface: continuous and finite at the centre.
        public static DoubleVector2 Acceleration(DoubleVector2 displacement, double mu, double radius)
        {
            double r = displacement.Magnitude;
            double d = Math.Max(r, radius);
            return displacement * (mu / (d * d * d));
        }
        public DoubleVector2 GravityAt(DoubleVector2 position)
        {
            var a = DoubleVector2.Zero;
            foreach (var b in Bodies) a += Acceleration(b.Position - position, b.Mu, b.RadiusMeters);
            return a;
        }
        private struct State { public DoubleVector2 P, V; }
        private void Derivative(State[] s, double time, State[] d)
        {
            for (int i = 0; i < s.Length; i++)
            {
                d[i].P = s[i].V;
                d[i].V = DoubleVector2.Zero;
                for (int j = 0; j < Bodies.Count; j++)
                    if (i != j && (i != Bodies.Count || TestGravityEnabled)) d[i].V += Acceleration(s[j].P - s[i].P, Bodies[j].Mu, Bodies[j].RadiusMeters);
            }
            if (TestAcceleration != null) d[Bodies.Count].V += TestAcceleration(time);
            for (int j = 0; j < Bodies.Count; j++)
            {
                var body = Bodies[j];
                if (body.Name != "Earth" && body.Name != "Aarde") continue;
                if (TestDragArea > 0)
                    d[Bodies.Count].V += AtmosphericDrag(s[Bodies.Count].P, s[Bodies.Count].V, s[j].P, s[j].V,
                        body.RadiusMeters, body.RotationRateRadiansPerSecond, TestDragMassKg, TestDragArea);
                for (int k = 0; k < DetachedStages.Count; k++)
                {
                    var stage = DetachedStages[k];
                    if (stage.State != ContactState.Flying) continue;
                    int index = Bodies.Count + 1 + k;
                    d[index].V += AtmosphericDrag(s[index].P, s[index].V, s[j].P, s[j].V,
                        body.RadiusMeters, body.RotationRateRadiansPerSecond, stage.Stage.MassKg,
                        stage.Stage.DragCoefficient * stage.Stage.FrontalAreaSquareMeters);
                }
                break;
            }
        }
        // A shared atmosphere model keeps the flight and its prediction consistent.
        private static DoubleVector2 AtmosphericDrag(DoubleVector2 position, DoubleVector2 velocity,
            DoubleVector2 bodyPosition, DoubleVector2 bodyVelocity, double radius, double rotationRate,
            double mass, double dragArea)
        {
            var radial = position - bodyPosition;
            double altitude = radial.Magnitude - radius;
            if (altitude < 0 || altitude >= 100000 || dragArea <= 0 || mass <= 0) return DoubleVector2.Zero;
            var air = bodyVelocity + new DoubleVector2(-radial.Y, radial.X) * rotationRate;
            var relative = velocity - air;
            double speed = relative.Magnitude;
            if (speed <= 0) return DoubleVector2.Zero;
            double density = 1.225 * Math.Exp(-altitude / 8500);
            double acceleration = Math.Min(90, .5 * density * dragArea * speed * speed / mass);
            return relative * (-acceleration / speed);
        }
        private sealed class IntegrationWorkspace
        {
            public readonly State[] Current, A, B, C, D, Temp, Midpoint, Full, Half;
            public readonly DoubleVector2[] BodyStarts;
            public IntegrationWorkspace(int size, int bodyCount)
            {
                Current = new State[size];
                A = new State[size]; B = new State[size]; C = new State[size]; D = new State[size];
                Temp = new State[size]; Midpoint = new State[size]; Full = new State[size]; Half = new State[size];
                BodyStarts = new DoubleVector2[bodyCount];
            }
        }
        private static void Add(State[] a, State[] b, double h, State[] result)
        {
            for (int i = 0; i < result.Length; i++)
            { result[i].P = a[i].P + b[i].P * h; result[i].V = a[i].V + b[i].V * h; }
        }
        private void RK4(State[] s, double h, double time, State[] result, IntegrationWorkspace work)
        {
            Derivative(s, time, work.A);
            Add(s, work.A, h / 2, work.Temp); Derivative(work.Temp, time + h / 2, work.B);
            Add(s, work.B, h / 2, work.Temp); Derivative(work.Temp, time + h / 2, work.C);
            Add(s, work.C, h, work.Temp); Derivative(work.Temp, time + h, work.D);
            for (int i = 0; i < result.Length; i++)
            {
                result[i].P = s[i].P + (work.A[i].P + work.B[i].P * 2 + work.C[i].P * 2 + work.D[i].P) * (h / 6);
                result[i].V = s[i].V + (work.A[i].V + work.B[i].V * 2 + work.C[i].V * 2 + work.D[i].V) * (h / 6);
            }
        }
        public void Advance(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0 || MaxStepSeconds <= 0 || RelativeTolerance <= 0 || PositionToleranceMeters <= 0 || VelocityToleranceMetersPerSecond <= 0)
                throw new ArgumentOutOfRangeException("Invalid integration settings or duration");
            int stateCount = Bodies.Count + 1 + DetachedStages.Count;
            if (integrationWorkspace == null || integrationWorkspace.Current.Length != stateCount || integrationWorkspace.BodyStarts.Length != Bodies.Count)
                integrationWorkspace = new IntegrationWorkspace(stateCount, Bodies.Count);
            var work = integrationWorkspace;
            var s = work.Current;
            for (int i = 0; i < Bodies.Count; i++) { s[i].P = Bodies[i].Position; s[i].V = Bodies[i].Velocity; }
            s[Bodies.Count].P = TestPosition; s[Bodies.Count].V = TestVelocity;
            var starts = work.BodyStarts;
            for (int i = 0; i < Bodies.Count; i++) starts[i] = Bodies[i].Position;
            for (int i = 0; i < DetachedStages.Count; i++) { s[Bodies.Count + 1 + i].P = DetachedStages[i].Position; s[Bodies.Count + 1 + i].V = DetachedStages[i].Velocity; }
            double remaining = seconds, elapsed = 0;
            double h = nextStep > 0 ? Math.Min(nextStep, MaxStepSeconds) : MaxStepSeconds;
            while (remaining > 0)
            {
                h = Math.Min(h, remaining);
                RK4(s, h, elapsed, work.Full, work);
                RK4(s, h / 2, elapsed, work.Midpoint, work);
                RK4(work.Midpoint, h / 2, elapsed + h / 2, work.Half, work);
                var full = work.Full; var half = work.Half;
                double error = 0;
                for (int i = 0; i < s.Length; i++) {
                    double ep = (half[i].P - full[i].P).Magnitude / 15 / (PositionToleranceMeters + RelativeTolerance * Math.Max(s[i].P.Magnitude, half[i].P.Magnitude));
                    double ev = (half[i].V - full[i].V).Magnitude / 15 / (VelocityToleranceMetersPerSecond + RelativeTolerance * Math.Max(s[i].V.Magnitude, half[i].V.Magnitude));
                    error = Math.Max(error, Math.Max(ep, ev));
                }
                if (double.IsNaN(error) || double.IsInfinity(error)) throw new InvalidOperationException("Non-finite integration error");
                if (error <= 1) { Array.Copy(half, s, s.Length); remaining -= h; elapsed += h; }
                double factor = error == 0 ? 2 : Math.Max(0.2, Math.Min(2, 0.9 * Math.Pow(error, -0.2)));
                h = Math.Min(MaxStepSeconds, h * factor);
                if (h < 1e-9 && remaining > 1e-9) throw new InvalidOperationException("Integration step too small");
            }
            nextStep = h; ElapsedSeconds += seconds;
            for (int i = 0; i < Bodies.Count; i++) { Bodies[i].Position = s[i].P; Bodies[i].Velocity = s[i].V; Bodies[i].RotationRadians = (Bodies[i].RotationRadians + Bodies[i].RotationRateRadiansPerSecond * seconds) % (2 * Math.PI); }
            TestPosition = s[Bodies.Count].P; TestVelocity = s[Bodies.Count].V;
            for (int i = 0; i < DetachedStages.Count; i++)
                DetachedStages[i].UpdateAfterIntegration(s[Bodies.Count + 1 + i].P, s[Bodies.Count + 1 + i].V, Bodies, starts, seconds, ElapsedSeconds);
        }
        // A gravity-only prediction; it does not change the live simulation.
        public List<DoubleVector2> PredictTrajectoryRelativeTo(int referenceBodyIndex, int maxPoints = 180, double stepSeconds = 30)
        {
            if (referenceBodyIndex < 0 || referenceBodyIndex >= Bodies.Count || maxPoints < 2 || stepSeconds <= 0)
                throw new ArgumentOutOfRangeException();
            var copies = new List<CelestialBody>();
            foreach (var b in Bodies)
                copies.Add(new CelestialBody(b.Name, b.MassKg, b.RadiusMeters, b.Mu, b.RotationRateRadiansPerSecond, b.Position, b.Velocity));
            var prediction = new GravitySystem(copies, TestPosition, TestVelocity) { MaxStepSeconds = stepSeconds };
            var points = new List<DoubleVector2> { TestPosition - copies[referenceBodyIndex].Position };
            for (int i = 1; i < maxPoints; i++)
            {
                var start = prediction.TestPosition;
                var bodyStarts = new DoubleVector2[copies.Count];
                for (int j = 0; j < copies.Count; j++) bodyStarts[j] = copies[j].Position;
                prediction.Advance(stepSeconds);
                int hit = -1; double first = double.MaxValue;
                for (int j = 0; j < copies.Count; j++)
                {
                    if (CollisionManager.IntersectSurface(start - bodyStarts[j], prediction.TestPosition - copies[j].Position,
                        copies[j].RadiusMeters, out double fraction) && fraction < first)
                    { hit = j; first = fraction; }
                }
                if (hit >= 0)
                {
                    var relativeStart = start - bodyStarts[referenceBodyIndex];
                    var relativeEnd = prediction.TestPosition - copies[referenceBodyIndex].Position;
                    points.Add(relativeStart + (relativeEnd - relativeStart) * first);
                    break;
                }
                points.Add(prediction.TestPosition - copies[referenceBodyIndex].Position);
            }
            return points;
        }
        // Predict a coasting vehicle using a copy of the bodies and an approximate
        // rotating terrestrial atmosphere. No thrust is applied to the copy.
        public List<DoubleVector2> PredictCoastingTrajectory(int referenceBodyIndex, DoubleVector2 position,
            DoubleVector2 velocity, double massKg, double dragArea, int maxPoints = 241, OrbitPrediction details = null,
            Func<double, double, double, bool, double> parachuteDrag = null, bool? testGravityEnabled = null)
        {
            if (referenceBodyIndex < 0 || referenceBodyIndex >= Bodies.Count || !(massKg > 0) || dragArea < 0 || maxPoints < 2)
                throw new ArgumentOutOfRangeException();
            var copies = new List<CelestialBody>();
            foreach (var b in Bodies)
                copies.Add(new CelestialBody(b.Name, b.MassKg, b.RadiusMeters, b.Mu, b.RotationRateRadiansPerSecond, b.Position, b.Velocity));
            var prediction = new GravitySystem(copies, position, velocity)
            {
                MaxStepSeconds = 300,
                RelativeTolerance = 1e-13,
                PositionToleranceMeters = .05,
                VelocityToleranceMetersPerSecond = 1e-6,
                TestDragArea = dragArea,
                TestGravityEnabled = testGravityEnabled ?? TestGravityEnabled,
                TestDragMassKg = massKg
            };
            var reference = copies[referenceBodyIndex];
            var relativePosition = position - reference.Position;
            var relativeVelocity = velocity - reference.Velocity;
            double r = Math.Max(reference.RadiusMeters, relativePosition.Magnitude);
            double energy = relativeVelocity.Magnitude * relativeVelocity.Magnitude / 2 - reference.Mu / r;
            double period = energy < 0 ? 2 * Math.PI * Math.Sqrt(Math.Pow(-reference.Mu / (2 * energy), 3) / reference.Mu) : 604800;
            double horizon = Math.Max(3600, Math.Min(604800, period * 1.05));
            double sampleSeconds = horizon / (maxPoints - 1);
            var points = new List<DoubleVector2> { relativePosition };
            var bodyStarts = new DoubleVector2[copies.Count];
            double elapsed = 0;
            for (int i = 1; i < maxPoints; i++)
            {
                double remaining = sampleSeconds;
                while (remaining > 1e-8)
                {
                    var earth = copies[referenceBodyIndex];
                    var radial = prediction.TestPosition - earth.Position;
                    double altitude = radial.Magnitude - earth.RadiusMeters;
                    // The adaptive RK solver already controls its error. Smaller
                    // outer steps near the surface keep impact detection accurate.
                    double interval = dragArea <= 0 ? 300 : altitude < 20000 ? 1 : altitude < 60000 ? 4 : altitude < 130000 ? 8 : 300;
                    double dt = Math.Min(remaining, interval);
                    if (parachuteDrag != null && (earth.Name == "Aarde" || earth.Name == "Earth"))
                    {
                        var air = CollisionManager.SurfaceVelocity(earth, radial);
                        var relative = prediction.TestVelocity - air;
                        prediction.TestDragArea = parachuteDrag(dt, altitude, relative.Magnitude, CollisionManager.Dot(radial, relative) < 0);
                    }
                    var start = prediction.TestPosition;
                    for (int j = 0; j < copies.Count; j++) bodyStarts[j] = copies[j].Position;
                    prediction.Advance(dt);
                    if (details != null && !details.MoonEncounterSeconds.HasValue)
                        for (int j = 0; j < copies.Count; j++)
                            if ((copies[j].Name == "Maan" || copies[j].Name == "Moon") && j != referenceBodyIndex &&
                                (prediction.TestPosition - copies[j].Position).Magnitude <= 66100000)
                            { details.MoonEncounterSeconds = elapsed + dt; break; }
                    int hit = -1; double first = double.MaxValue;
                    for (int j = 0; j < copies.Count; j++)
                    {
                        if (CollisionManager.IntersectSurface(start - bodyStarts[j], prediction.TestPosition - copies[j].Position,
                            copies[j].RadiusMeters, out double fraction) && fraction < first)
                        { hit = j; first = fraction; }
                    }
                    if (hit >= 0)
                    {
                        var a = start - bodyStarts[referenceBodyIndex];
                        var b = prediction.TestPosition - earth.Position;
                        var impact = ToRotatingReferenceFrame(a + (b - a) * first,
                            reference.RotationRateRadiansPerSecond, elapsed + dt * first);
                        points.Add(impact);
                        if (details != null) { details.ImpactBody = copies[hit].Name; details.ImpactSeconds = elapsed + dt * first; details.ImpactPosition = impact; }
                        return points;
                    }
                    elapsed += dt;
                    remaining -= dt;
                }
                points.Add(ToRotatingReferenceFrame(prediction.TestPosition - reference.Position,
                    reference.RotationRateRadiansPerSecond, elapsed));
            }
            return points;
        }
        // Express future locations relative to the reference body's current surface.
        private static DoubleVector2 ToRotatingReferenceFrame(DoubleVector2 relativePosition, double rotationRate, double elapsed)
        {
            double angle = -rotationRate * elapsed;
            double c = Math.Cos(angle), s = Math.Sin(angle);
            return new DoubleVector2(relativePosition.X * c - relativePosition.Y * s,
                relativePosition.X * s + relativePosition.Y * c);
        }
        public static GravitySystem CreateSolarSystem(bool earthRotates = true)
        {
            // Mean distances and circular, coplanar initial conditions; no ephemeris epoch implied.
            const double g = 6.67430e-11, sunMu = 1.32712440041279419e20, earthMu = 3.98600435507e14, moonMu = 4.902800118e12;
            const double au = 149.6e9, lunarDistance = 384.4e6;
            double vEarthMoon = Math.Sqrt((sunMu + earthMu + moonMu) / au);
            double vMoon = Math.Sqrt((earthMu + moonMu) / lunarDistance);
            double ratio = moonMu / (earthMu + moonMu);
            var earthP = new DoubleVector2(au - ratio * lunarDistance, 0);
            var moonP = new DoubleVector2(au + (1 - ratio) * lunarDistance, 0);
            var earthV = new DoubleVector2(0, vEarthMoon - ratio * vMoon);
            var moonV = new DoubleVector2(0, vEarthMoon + (1 - ratio) * vMoon);
            var sunP = (earthP * earthMu + moonP * moonMu) * (-1 / sunMu);
            var sunV = (earthV * earthMu + moonV * moonMu) * (-1 / sunMu);
            var bodies = new[] {
                new CelestialBody("Zon", sunMu/g, 696e6, sunMu, 2*Math.PI/(609.1*3600), sunP, sunV),
                new CelestialBody("Aarde", earthMu/g, 6371e3, earthMu, earthRotates ? 2*Math.PI/86164.1 : 0, earthP, earthV),
                new CelestialBody("Maan", moonMu/g, 1737.5e3, moonMu, 2*Math.PI/(655.7*3600), moonP, moonV)
            };
            double altitude = 400e3, r = bodies[1].RadiusMeters + altitude;
            return new GravitySystem(bodies, earthP + new DoubleVector2(r, 0), earthV + new DoubleVector2(0, Math.Sqrt(earthMu / r)));
        }
    }
}

