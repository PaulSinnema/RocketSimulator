using System;
using System.Collections.Generic;
namespace RocketSim.Core
{
    public enum ParachutePhase { Packed, Open }
    // Position is the base of the rocket. The rocket is massless to the celestial bodies.
    public sealed class RocketController
    {
        public GravitySystem System { get; }
        private readonly List<RocketStage> stages = new List<RocketStage>();
        private readonly RocketEngine idleEngine = new RocketEngine(1, 1);
        public IReadOnlyList<RocketStage> Stages => stages;
        public RocketEngine Engine => stages.Count > 0 ? stages[0].Engine : idleEngine;
        public double CapsuleMassKg { get; private set; }
        public double DryMassKg { get { double m = CapsuleMassKg; foreach (var stage in stages) m += stage.DryMassKg; return m; } }
        public double FuelKg => stages.Count > 0 ? stages[0].FuelKg : 0;
        public double MassKg { get { double m = CapsuleMassKg; foreach (var stage in stages) m += stage.MassKg; return m; } }
        // Matches the rendered capsule and stage lengths. Legacy single-stage tests
        // without a configured capsule retain their original point contact.
        public double TopLengthMeters { get; private set; } = 9;
        public double LengthMeters
        {
            get
            {
                if (CapsuleMassKg <= 0) return 0;
                double length = TopLengthMeters;
                for (int i = 0; i < stages.Count; i++) length += stages[i].LengthMeters > 0 ? stages[i].LengthMeters : i < stages.Count - 1 ? 37.2 : 13.8;
                return length;
            }
        }
        public double OrientationRadians { get; set; }
        public ContactState State { get; private set; }
        public double ImpactSpeedMetersPerSecond { get; private set; }
        public bool InfiniteFuel { get; set; }
        public bool NoDrag { get; set; }
        public bool NoDamage { get; set; }
        // Side boosters of the lowest stage, or null.
        public RocketStage Boosters => stages.Count > 0 ? stages[0].Boosters : null;
        public bool EnginesOn => Engine.Enabled || Boosters != null && Boosters.Engine.Enabled;
        public bool HasWorkingEngine => stages.Count > 0 && (CanFire(stages[0], CoreFuelKg) || Boosters != null && CanFire(Boosters, Boosters.FuelKg));
        private bool CanFire(RocketStage stage, double fuel) => stage.Engine.MaximumThrustNewtons > 1 && (fuel > 0 || InfiniteFuel);
        // With a fuel line the main engine can also use the fuel of the boosters.
        private bool Feeding => Boosters != null && stages[0].FuelLine && Boosters.FuelKg > 0;
        private double CoreFuelKg => stages.Count == 0 ? 0 : InfiniteFuel ? double.MaxValue : stages[0].FuelKg + (Feeding ? Boosters.FuelKg : 0);
        private double BoosterFuelKg => Boosters == null ? 0 : InfiniteFuel ? double.MaxValue : Boosters.FuelKg;
        public double CurrentThrust => stages.Count == 0 ? 0 : stages[0].EngineCount * Engine.Thrust(CoreFuelKg) + (Boosters != null ? Boosters.EngineCount * Boosters.Engine.Thrust(BoosterFuelKg) : 0);
        // Switches the main engine and the boosters together. Solid boosters burn until they are empty.
        public void SetEngines(bool on)
        {
            if (stages.Count == 0) return;
            if (!on) { if (!Engine.Solid) Engine.Enabled = false; if (Boosters != null && !Boosters.Engine.Solid) Boosters.Engine.Enabled = false; return; }
            Engine.Enabled = CanFire(stages[0], CoreFuelKg);
            if (Boosters != null) Boosters.Engine.Enabled = CanFire(Boosters, Boosters.FuelKg);
        }
        private void StopEngines() { Engine.Enabled = false; if (Boosters != null) Boosters.Engine.Enabled = false; }
        // Legs reach below the engine when they are out.
        public const double LegReach = 1.2, LegSpeedFactor = 1.7;
        public bool TopLegs { get; private set; }
        public int TopThrusters { get; private set; }
        public bool HasLegs => stages.Count > 0 ? stages[0].HasLegs : TopLegs;
        private bool legsOut;
        public bool LegsOut => legsOut && HasLegs;
        // How far something reaches below the bottom of the lowest stage.
        private double Reach => Math.Max(LegsOut ? LegReach : 0, Boosters != null ? -stages[0].BoosterBottom : 0);
        private double restHeight;
        public bool ToggleLegs()
        {
            if (!HasLegs || State != ContactState.Flying) return false;
            legsOut = !legsOut; return true;
        }
        public double LandingSpeedLimit => SafeLandingSpeedMetersPerSecond * (LegsOut ? LegSpeedFactor : 1);
        // Small thrusters: every pair pushes sideways, forwards or back, and helps with turning.
        public const double ThrusterNewtons = 60000, ThrusterSeconds = 120;
        public int Thrusters { get { int count = TopThrusters; foreach (var stage in stages) count += stage.Thrusters; return count; } }
        // Part of the gas that is left.
        public double ThrusterGas { get; private set; } = 1;
        // Wanted push to the right and to the nose, from -1 to 1.
        public double PushRight { get; set; }
        public double PushForward { get; set; }
        public bool ThrustersFiring => Thrusters > 0 && ThrusterGas > 0 && State == ContactState.Flying && (PushRight != 0 || PushForward != 0);
        public double TurnFactor => Thrusters > 0 && ThrusterGas > 0 ? 1 + .6 * Math.Min(3, Thrusters) : 1;
        public double MaxContactStepSeconds { get; set; } = 0.1;
        // Landing tolerance for the base; nose impacts still crash.
        public double SafeLandingSpeedMetersPerSecond { get; set; } = 12;
        // Gameplay heat load, not a thermodynamic or heat-shield model.
        public double HeatLoad { get; private set; }
        public double BurnUpHeatLoad { get; set; } = 3;
        public const double HeatShieldCapacity = 300;
        public double HeatShieldRemaining { get; private set; } = HeatShieldCapacity;
        public bool HasHeatShield { get; private set; } = true;
        public bool HasParachute { get; private set; } = true;
        public ParachutePhase ParachuteState { get; private set; }
        public bool ParachuteDeployed => ParachuteState != ParachutePhase.Packed;
        public double ParachuteInflation { get; private set; }
        public double ParachuteDragArea { get; private set; }
        public DoubleVector2 Position => System.TestPosition;
        public DoubleVector2 Velocity => System.TestVelocity;
        public const double HeatShieldSafeAngleDegrees = 30;
        public bool CanSteerCapsule => stages.Count == 0 && CapsuleMassKg > 0 && State == ContactState.Flying && !ParachuteDeployed;
        // The shield is at the base, opposite the nose. A zero angle means
        // that the shield faces the capsule's velocity relative to the air.
        public double HeatShieldAngleDegrees(CelestialBody body)
        {
            var radial = Position - body.Position;
            var relativeVelocity = Velocity - CollisionManager.SurfaceVelocity(body, radial);
            double speed = relativeVelocity.Magnitude;
            if (speed < .1) return double.NaN;
            var nose = new DoubleVector2(Math.Cos(OrientationRadians), Math.Sin(OrientationRadians));
            double alignment = -CollisionManager.Dot(nose, relativeVelocity) / speed;
            return Math.Acos(Math.Max(-1, Math.Min(1, alignment))) * 180 / Math.PI;
        }
        public bool TryRotate(double radians)
        {
            if (double.IsNaN(radians) || double.IsInfinity(radians)) throw new ArgumentOutOfRangeException(nameof(radians));
            if (State != ContactState.Flying || (stages.Count == 0 && !CanSteerCapsule)) return false;
            double next = OrientationRadians + radians;
            if (LengthMeters > 0 && radians != 0)
            {
                var startTip = Position + new DoubleVector2(Math.Cos(OrientationRadians), Math.Sin(OrientationRadians)) * LengthMeters;
                var endTip = Position + new DoubleVector2(Math.Cos(next), Math.Sin(next)) * LengthMeters;
                foreach (var body in System.Bodies)
                {
                    if (NoDamage) break;
                    if (!CollisionManager.IntersectSurface(startTip - body.Position, endTip - body.Position, body.RadiusMeters, out double fraction)) continue;
                    OrientationRadians = next; State = ContactState.Crashed; StopEngines();
                    contactBody = body;
                    var relative = startTip + (endTip - startTip) * fraction - body.Position;
                    surfaceDirection = relative / relative.Magnitude;
                    var surfacePoint = surfaceDirection * body.RadiusMeters;
                    ImpactSpeedMetersPerSecond = (Velocity - CollisionManager.SurfaceVelocity(body, surfacePoint)).Magnitude;
                    System.SetTestState(body.Position + surfacePoint, CollisionManager.SurfaceVelocity(body, surfacePoint));
                    return true;
                }
            }
            OrientationRadians = next;
            return true;
        }
        private CelestialBody contactBody;
        private WaterMotion water;
        // Radius of the body including the hill below the rocket.
        private double GroundRadius => contactBody.RadiusMeters + Terrain.Height(contactBody, surfaceDirection) + (State == ContactState.Crashed ? 0 : restHeight);
        public double HeightAboveGround(CelestialBody body) => HeightAbove(body) - Terrain.Height(body, Position - body.Position);
        private DoubleVector2 surfaceDirection;
        public RocketController(GravitySystem system, RocketEngine engine, double dryMassKg, double fuelKg,
            DoubleVector2 position, DoubleVector2 velocity, double orientationRadians, ContactState state = ContactState.Flying,
            CelestialBody surfaceBody = null)
        {
            if (system == null || engine == null || !(dryMassKg > 0) || fuelKg < 0) throw new ArgumentException("Invalid rocket parameters");
            System = system; stages.Add(new RocketStage(dryMassKg, fuelKg, 1, engine, 0, 0)); OrientationRadians = orientationRadians;
            State = state; contactBody = surfaceBody;
            if (state != ContactState.Flying && surfaceBody == null) throw new ArgumentException("A surface body is required for ground contact");
            if (surfaceBody != null) { var p = position - surfaceBody.Position; surfaceDirection = p / p.Magnitude; }
            system.SetTestState(position, velocity);
        }
        public static RocketController OnEarthSurface(GravitySystem system, double dryMassKg, double fuelKg, double thrust, double isp, double tangentialOffsetMeters = 40)
        {
            var earth = system.Bodies[1];
            double angle = -tangentialOffsetMeters / earth.RadiusMeters;
            var normal = new DoubleVector2(Math.Cos(angle), Math.Sin(angle));
            var relative = normal * earth.RadiusMeters;
            return new RocketController(system, new RocketEngine(thrust, isp), dryMassKg, fuelKg,
                earth.Position + relative, CollisionManager.SurfaceVelocity(earth, relative), angle,
                ContactState.Grounded, earth);
        }

        // Stages are ordered from the lowest stage to the capsule.
        public void ConfigureStages(double capsuleMassKg, IEnumerable<RocketStage> newStages)
        {
            if (!(capsuleMassKg > 0) || double.IsInfinity(capsuleMassKg) || newStages == null) throw new ArgumentException("Invalid capsule or stages");
            var replacement = new List<RocketStage>(newStages);
            if (replacement.Contains(null)) throw new ArgumentException("Invalid stage");
            stages.Clear(); stages.AddRange(replacement); CapsuleMassKg = capsuleMassKg;
            // Boosters that reach lower than the rocket stand on the platform.
            if (State != ContactState.Grounded) return;
            restHeight = Reach;
            System.SetTestState(contactBody.Position + surfaceDirection * GroundRadius, Velocity);
        }
        public void ConfigureTopLength(double length)
        {
            if (!(length > 0) || double.IsInfinity(length)) throw new ArgumentOutOfRangeException(nameof(length));
            TopLengthMeters = length;
        }
        public void ConfigureCapsuleSystems(bool heatShield, bool parachute)
        {
            HasHeatShield = heatShield; HasParachute = parachute;
            HeatShieldRemaining = heatShield ? HeatShieldCapacity : 0;
        }
        public void ConfigureTopParts(int thrusters, bool legs) { TopThrusters = thrusters; TopLegs = legs; }
        // Lets go of both side boosters; the left one comes first. Returns null without boosters.
        public DetachedStage[] SeparateBoosters(double speedMetersPerSecond)
        {
            var both = Boosters;
            if (both == null || State != ContactState.Flying) return null;
            var axis = new DoubleVector2(Math.Cos(OrientationRadians), Math.Sin(OrientationRadians)); var right = new DoubleVector2(axis.Y, -axis.X);
            var bottom = Position + axis * stages[0].BoosterBottom; var result = new DetachedStage[2];
            stages[0].Boosters = null;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var engine = new RocketEngine(both.Engine.MaximumThrustNewtons, both.Engine.SpecificImpulseSeconds, both.Engine.SeaLevelFactor, both.Engine.Solid);
                var one = new RocketStage(both.DryMassKg / 2, both.FuelKg / 2, 1, engine, both.DragCoefficient * 1.5, both.FrontalAreaSquareMeters / 2, both.LengthMeters);
                result[i] = new DetachedStage(one, bottom + right * (side * RocketLayout.SideOffset), Velocity + right * (side * speedMetersPerSecond) - axis, OrientationRadians - side * .03);
                System.DetachedStages.Add(result[i]);
            }
            return result;
        }
        public RocketStage SeparateStage()
        {
            if (stages.Count == 0 || State != ContactState.Flying) return null;
            var stage = stages[0]; StopEngines(); stages.RemoveAt(0); legsOut = false;
            return stage;
        }
        // Relative separation speed is shared according to mass, conserving momentum.
        public DetachedStage SeparateStage(double separationSpeedMetersPerSecond, double stageLengthMeters)
        {
            if (!(separationSpeedMetersPerSecond >= 0) || double.IsInfinity(separationSpeedMetersPerSecond) ||
                !(stageLengthMeters >= 0) || double.IsInfinity(stageLengthMeters))
                throw new ArgumentOutOfRangeException("Invalid separation parameters");
            if (stages.Count == 0 || State != ContactState.Flying || MassKg <= stages[0].MassKg) return null;
            var position = Position; var velocity = Velocity;
            var stage = SeparateStage();
            if (stage == null) return null;
            double upperMass = MassKg, detachedMass = stage.MassKg, totalMass = upperMass + detachedMass;
            var axis = new DoubleVector2(Math.Cos(OrientationRadians), Math.Sin(OrientationRadians));
            var upperVelocity = velocity + axis * (separationSpeedMetersPerSecond * detachedMass / totalMass);
            var detachedVelocity = velocity - axis * (separationSpeedMetersPerSecond * upperMass / totalMass);
            var detached = new DetachedStage(stage, position, detachedVelocity, OrientationRadians);
            System.SetTestState(position + axis * stageLengthMeters, upperVelocity);
            System.DetachedStages.Add(detached);
            return detached;
        }
        public double StageUpperMass(int index)
        {
            if (index < 0 || index >= stages.Count) throw new ArgumentOutOfRangeException(nameof(index));
            double mass = CapsuleMassKg;
            for (int i = index + 1; i < stages.Count; i++) mass += stages[i].MassKg;
            return mass;
        }
        public double HeightAbove(CelestialBody body) => (Position - body.Position).Magnitude - body.RadiusMeters;
        public void Advance(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0 || !(MaxContactStepSeconds > 0)) throw new ArgumentOutOfRangeException(nameof(seconds));
            double remaining = seconds;
            while (remaining > 1e-10)
            {
                // Substeps also bound movement through a surface during high-speed descent.
                double speed = 0, nearest = double.MaxValue;
                foreach (var b in System.Bodies) { double distance = (Position - b.Position).Magnitude - b.RadiusMeters; if (distance < nearest) { nearest = distance; speed = (Velocity - b.Velocity).Magnitude; } }
                double step = Math.Min(remaining, Math.Min(MaxContactStepSeconds, 500.0 / Math.Max(1, speed)));
                foreach (var detached in System.DetachedStages)
                    if (detached.State == ContactState.Flying)
                    {
                        double closest = double.MaxValue, detachedSpeed = 0;
                        foreach (var body in System.Bodies)
                        {
                            double distance = (detached.Position - body.Position).Magnitude - body.RadiusMeters;
                            if (distance < closest) { closest = distance; detachedSpeed = (detached.Velocity - body.Velocity).Magnitude; }
                        }
                        step = Math.Min(step, 500.0 / Math.Max(1, detachedSpeed));
                    }
                UpdateEngines();
                double coreFlow = InfiniteFuel || stages.Count == 0 ? 0 : stages[0].EngineCount * Engine.MassFlow(CoreFuelKg);
                double boosterFlow = InfiniteFuel || Boosters == null ? 0 : Boosters.EngineCount * Boosters.Engine.MassFlow(BoosterFuelKg);
                if (Feeding) { boosterFlow += coreFlow; coreFlow = 0; }
                if (coreFlow > 0) step = Math.Min(step, FuelKg / coreFlow);
                if (boosterFlow > 0) step = Math.Min(step, Boosters.FuelKg / boosterFlow);
                if (step <= 1e-12)
                {
                    // One of the tanks is empty.
                    if (coreFlow > 0 && FuelKg / coreFlow <= 1e-12) stages[0].Consume(FuelKg);
                    if (boosterFlow > 0 && Boosters.FuelKg / boosterFlow <= 1e-12) Boosters.Consume(Boosters.FuelKg);
                    continue;
                }
                Step(step, coreFlow, boosterFlow);
                remaining -= step;
            }
        }
        // Boosters follow the throttle; air pressure weakens vacuum engines.
        private void UpdateEngines()
        {
            if (stages.Count == 0) return;
            double pressure = 0;
            foreach (var body in System.Bodies) if (EarthSurface.IsEarth(body)) pressure = NoDrag ? 0 : Math.Exp(-Math.Max(0, HeightAbove(body)) / 7000);
            Engine.AirPressure = pressure;
            if (Boosters != null) { Boosters.Engine.AirPressure = pressure; Boosters.Engine.Throttle = Engine.Throttle; }
        }
        private void Step(double dt, double coreFlow, double boosterFlow)
        {
            double flow = coreFlow + boosterFlow;
            if (State == ContactState.BurnedUp) { System.TestAcceleration = null; System.Advance(dt); return; }
            double startOrientation = OrientationRadians;
            double thrust = CurrentThrust, mass0 = MassKg;
            var direction = new DoubleVector2(Math.Cos(OrientationRadians), Math.Sin(OrientationRadians));
            var push = new DoubleVector2(0, 0);
            if (ThrustersFiring)
            {
                push = (new DoubleVector2(direction.Y, -direction.X) * PushRight + direction * PushForward) * (Thrusters * ThrusterNewtons);
                if (!InfiniteFuel) ThrusterGas = Math.Max(0, ThrusterGas - dt / ThrusterSeconds);
            }
            if (State == ContactState.Grounded || State == ContactState.Landed)
            {
                var relative = surfaceDirection * GroundRadius;
                double gravity = System.TestGravityEnabled ? contactBody.Mu / (contactBody.RadiusMeters * contactBody.RadiusMeters) : 0;
                double centrifugal = contactBody.RotationRateRadiansPerSecond * contactBody.RotationRateRadiansPerSecond * contactBody.RadiusMeters;
                if (CollisionManager.Dot(direction, surfaceDirection) * thrust / mass0 > gravity - centrifugal)
                    State = ContactState.Flying;
            }
            if (State == ContactState.Floating)
            {
                double gravity = System.TestGravityEnabled ? contactBody.Mu / (contactBody.RadiusMeters * contactBody.RadiusMeters) : 0;
                if (CollisionManager.Dot(direction, water.Up) * thrust / mass0 > gravity) State = ContactState.Flying;
            }
            if (State == ContactState.Floating)
            {
                System.TestAcceleration = null;
                System.Advance(dt);
                water.Advance(dt, MassKg, System.ElapsedSeconds, System.TestGravityEnabled);
                OrientationRadians = water.OrientationRadians;
                System.SetTestState(water.Position, water.Velocity);
            }
            else if (State != ContactState.Flying)
            {
                System.TestAcceleration = null;
                System.Advance(dt);
                double a = contactBody.RotationRateRadiansPerSecond * dt, c = Math.Cos(a), s = Math.Sin(a);
                surfaceDirection = new DoubleVector2(surfaceDirection.X*c - surfaceDirection.Y*s, surfaceDirection.X*s + surfaceDirection.Y*c);
                if (State != ContactState.Crashed) OrientationRadians += a;
                var relative = surfaceDirection * GroundRadius;
                System.SetTestState(contactBody.Position + relative, CollisionManager.SurfaceVelocity(contactBody, relative));
            }
            else
            {
                double dragArea = stages.Count > 0 ? stages[0].DragCoefficient * stages[0].FrontalAreaSquareMeters : 50;
                if (Boosters != null) dragArea += Boosters.DragCoefficient * Boosters.FrontalAreaSquareMeters;
                if (!NoDrag && stages.Count > 0 && stages[0].StabilityStrength > 0)
                {
                    foreach (var body in System.Bodies)
                    {
                        if (body.Name != "Earth" && body.Name != "Aarde") continue;
                        var radial = Position - body.Position;
                        double altitude = radial.Magnitude - body.RadiusMeters;
                        var relative = Velocity - CollisionManager.SurfaceVelocity(body, radial);
                        if (altitude >= 0 && altitude < 100000 && relative.Magnitude > 30)
                        {
                            double target = Math.Atan2(relative.Y, relative.X);
                            double difference = Math.Atan2(Math.Sin(target - OrientationRadians), Math.Cos(target - OrientationRadians));
                            OrientationRadians += difference * (1 - Math.Exp(-stages[0].StabilityStrength * Math.Exp(-altitude / 15000) * dt));
                        }
                        break;
                    }
                }
                if (stages.Count == 0 && CapsuleMassKg > 0)
                {
                    foreach (var body in System.Bodies)
                    {
                        if (body.Name != "Aarde" && body.Name != "Earth") continue;
                        var radial = Position - body.Position;
                        double altitude = radial.Magnitude - body.RadiusMeters;
                        var airVelocity = CollisionManager.SurfaceVelocity(body, radial);
                        var relativeVelocity = Velocity - airVelocity;
                        double speed = relativeVelocity.Magnitude;
                        UpdateParachute(dt, altitude, speed, CollisionManager.Dot(radial, relativeVelocity) < 0);
                        dragArea += ParachuteDragArea;
                        if (!NoDrag && ParachuteDeployed && speed > .1)
                        {
                            // The canopy pulls on the nose opposite the air-relative velocity.
                            double target = Math.Atan2(-relativeVelocity.Y, -relativeVelocity.X);
                            double difference = Math.Atan2(Math.Sin(target - OrientationRadians), Math.Cos(target - OrientationRadians));
                            OrientationRadians += difference * (1 - Math.Exp(-3 * ParachuteInflation * dt));
                        }
                        break;
                    }
                }
                var start = Position; var bodyStarts = new DoubleVector2[System.Bodies.Count];
                for (int i = 0; i < bodyStarts.Length; i++) bodyStarts[i] = System.Bodies[i].Position;
                System.TestAcceleration = t => (direction * thrust + push) * (1 / Math.Max(DryMassKg, mass0 - flow*t));
                System.TestDragArea = NoDrag ? 0 : dragArea; System.TestDragMassKg = mass0;
                try { System.Advance(dt); }
                finally { System.TestAcceleration = null; System.TestDragArea = 0; }
                int hitIndex = -1; double hitFraction = double.MaxValue; bool noseHit = false;
                var startAxis = new DoubleVector2(Math.Cos(startOrientation), Math.Sin(startOrientation));
                var endAxis = new DoubleVector2(Math.Cos(OrientationRadians), Math.Sin(OrientationRadians));
                // The lowest point: the engine, the legs or a long booster.
                double reach = Reach;
                for (int i = 0; i < bodyStarts.Length; i++)
                {
                    var body = System.Bodies[i]; var startRel = start - bodyStarts[i] - startAxis * reach; var endRel = Position - body.Position - endAxis * reach;
                    if (Terrain.Hit(body, startRel, endRel, out double fraction) && fraction < hitFraction)
                    { hitIndex = i; hitFraction = fraction; noseHit = false; }
                    if (LengthMeters > 0 && Terrain.Hit(body, startRel + startAxis * (LengthMeters + reach), endRel + endAxis * (LengthMeters + reach), out double tipFraction) && tipFraction < hitFraction)
                    { hitIndex = i; hitFraction = tipFraction; noseHit = true; }
                }
                if (hitIndex >= 0)
                {
                    var body = System.Bodies[hitIndex];
                    var startRel = start - bodyStarts[hitIndex] - startAxis * reach; var endRel = Position - body.Position - endAxis * reach;
                    var impactRel = startRel + (endRel - startRel) * hitFraction;
                    if (noseHit) impactRel += (startAxis + (endAxis - startAxis) * hitFraction) * (LengthMeters + reach);
                    var normal = impactRel / impactRel.Magnitude;
                    var surfaceRel = normal * (body.RadiusMeters + Terrain.Height(body, normal));
                    var impactSpeed = Velocity - CollisionManager.SurfaceVelocity(body, surfaceRel);
                    ImpactSpeedMetersPerSecond = impactSpeed.Magnitude;
                    if (EarthSurface.IsWater(body, surfaceRel) && (NoDamage || ImpactSpeedMetersPerSecond <= SafeLandingSpeedMetersPerSecond * CollisionManager.WaterSpeedFactor))
                    {
                        State = ContactState.Floating; contactBody = body; StopEngines();
                        water = new WaterMotion(body, Position, Velocity, OrientationRadians, LengthMeters, WaterMotion.MassCenter(stages, CapsuleMassKg, TopLengthMeters));
                    }
                    else
                    {
                        State = NoDamage ? ContactState.Landed : noseHit ? ContactState.Crashed : CollisionManager.ClassifyImpact(impactSpeed, LandingSpeedLimit);
                        restHeight = State == ContactState.Landed ? reach : 0;
                        // Legs stand level with the slope.
                        if (LegsOut && State == ContactState.Landed) OrientationRadians = SlopeAngle(body, normal);
                        if (NoDamage && noseHit) OrientationRadians = Math.Atan2(normal.Y, normal.X);
                        contactBody = body; surfaceDirection = normal; StopEngines();
                        System.SetTestState(body.Position + surfaceRel + normal * restHeight, CollisionManager.SurfaceVelocity(body, surfaceRel));
                    }
                }
            }
            if (stages.Count > 0 && coreFlow > 0) stages[0].Consume(coreFlow * dt);
            if (Boosters != null && boosterFlow > 0) Boosters.Consume(boosterFlow * dt);
            if (!NoDamage && State == ContactState.Flying)
            {
                foreach (var body in System.Bodies)
                {
                    if (body.Name != "Aarde" && body.Name != "Earth") continue;
                    var radial = Position - body.Position;
                    var airVelocity = CollisionManager.SurfaceVelocity(body, radial);
                    double intensity = ReentryVisual.Intensity(radial.Magnitude - body.RadiusMeters, radial, Velocity - airVelocity);
                    double incomingHeat = intensity * dt;
                    if (stages.Count == 0 && CapsuleMassKg > 0 && HeatShieldRemaining > 0 &&
                        HeatShieldAngleDegrees(body) <= HeatShieldSafeAngleDegrees)
                    {
                        double absorbed = Math.Min(HeatShieldRemaining, incomingHeat);
                        HeatShieldRemaining -= absorbed; incomingHeat -= absorbed;
                    }
                    HeatLoad = Math.Max(0, HeatLoad + incomingHeat - (1 - intensity) * .05 * dt);
                    if (HeatLoad >= BurnUpHeatLoad)
                    {
                        HeatLoad = BurnUpHeatLoad;
                        State = ContactState.BurnedUp;
                        StopEngines();
                    }
                    break;
                }
            }
        }
        // Direction straight up from the ground between two feet.
        private static double SlopeAngle(CelestialBody body, DoubleVector2 normal)
        {
            const double foot = 4; var right = new DoubleVector2(normal.Y, -normal.X) * (foot / body.RadiusMeters);
            double slope = (Terrain.Height(body, normal + right) - Terrain.Height(body, normal - right)) / (2 * foot);
            return Math.Atan2(normal.Y, normal.X) + Math.Atan(slope);
        }
        private void UpdateParachute(double dt, double altitude, double speed, bool descending)
        {
            if (!HasParachute) return;
            if (ParachuteState == ParachutePhase.Packed)
            {
                if (!descending || altitude < 0 || altitude > 5000 || speed > 200) return;
                ParachuteState = ParachutePhase.Open;
            }
            ParachuteInflation = Math.Min(1, ParachuteInflation + dt / 6);
            ParachuteDragArea = 5500 * ParachuteInflation;
        }
        // Copy the scalar deployment state so forecasts can run the same sequence
        // without advancing or changing the live capsule.
        public Func<double, double, double, bool, double> CreateParachuteDragPrediction()
        {
            var copy = (RocketController)MemberwiseClone();
            return (dt, altitude, speed, descending) =>
            {
                copy.UpdateParachute(dt, altitude, speed, descending);
                return 50 + copy.ParachuteDragArea;
            };
        }
    }
}

