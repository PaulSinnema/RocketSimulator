using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    // The part of all side pieces together that belongs to one of them.
    internal readonly struct SideShare
    {
        public readonly double X, Bottom, Length, DryMassKg, FuelPart, DragCoefficient;
        public SideShare(double x, double bottom, double length, double dryMassKg, double fuelPart, double dragCoefficient)
        { X = x; Bottom = bottom; Length = length; DryMassKg = dryMassKg; FuelPart = fuelPart; DragCoefficient = dragCoefficient; }
    }

    // Runtime state for a stage; thrust is specified per engine.
    public sealed class RocketStage
    {
        public double DryMassKg { get; }
        public double FuelKg { get; private set; }
        public int EngineCount { get; }
        public RocketEngine Engine { get; private set; }
        // Whether one of the engines of this stage was chosen; without that it cannot be started.
        public bool Armed { get; private set; } = true;
        public double DragCoefficient { get; }
        public double FrontalAreaSquareMeters { get; }
        public double LengthMeters { get; }
        public double StabilityStrength { get; }
        // Direction of the thrust (right, forward); shorter when engines work against each other.
        public DoubleVector2 Push { get; internal set; } = new DoubleVector2(0, 1);
        // Turning force to the right per newton of thrust, in metres around the bottom of the axis.
        internal double Twist { get; set; }
        // The same for thrust turned a quarter to the right; together they give the force of a swivelled engine.
        internal double Lever { get; set; }
        internal List<SideShare> SidePieces { get; } = new List<SideShare>();
        // All side pieces together, or null.
        public RocketStage Boosters { get; internal set; }
        // The engine takes the fuel of the boosters first.
        public bool FuelLine { get; internal set; }
        // Height of the bottom of the boosters above the bottom of this stage; negative when they reach lower.
        public double BoosterBottom { get; internal set; }
        // Places that can touch the ground; null for a stage without a design.
        internal List<TouchPoint> Touch { get; set; }
        internal double CenterX { get; set; }
        public bool HasLegs { get; internal set; }
        public double MassKg => DryMassKg + FuelKg + (Boosters?.MassKg ?? 0);
        public double ThrustNewtons => EngineCount * Engine.Thrust(FuelKg);
        public double MassFlowKgPerSecond => EngineCount * Engine.MassFlow(FuelKg);

        public RocketStage(double dryMassKg, double fuelKg, int engineCount, double thrustPerEngine,
            double specificImpulseSeconds, double dragCoefficient, double frontalAreaSquareMeters, double lengthMeters = 0, double stabilityStrength = 0)
            : this(dryMassKg, fuelKg, engineCount, new RocketEngine(thrustPerEngine, specificImpulseSeconds), dragCoefficient, frontalAreaSquareMeters, lengthMeters, stabilityStrength)
        { }

        public RocketStage(double dryMassKg, double fuelKg, int engineCount, RocketEngine engine,
            double dragCoefficient, double frontalAreaSquareMeters, double lengthMeters = 0, double stabilityStrength = 0)
        {
            if (!(dryMassKg > 0) || double.IsInfinity(dryMassKg) || !(fuelKg >= 0) || double.IsInfinity(fuelKg) || engineCount < 1 ||
                !(dragCoefficient >= 0) || double.IsInfinity(dragCoefficient) || !(frontalAreaSquareMeters >= 0) || double.IsInfinity(frontalAreaSquareMeters) ||
                !(lengthMeters >= 0) || double.IsInfinity(lengthMeters) || !(stabilityStrength >= 0) || double.IsInfinity(stabilityStrength) ||
                engine == null || double.IsInfinity(engine.MaximumThrustNewtons) || double.IsInfinity(engine.SpecificImpulseSeconds))
                throw new ArgumentOutOfRangeException("Invalid stage parameters");
            DryMassKg = dryMassKg; FuelKg = fuelKg; EngineCount = engineCount;
            DragCoefficient = dragCoefficient; FrontalAreaSquareMeters = frontalAreaSquareMeters;
            LengthMeters = lengthMeters; StabilityStrength = stabilityStrength;
            Engine = engine;
        }

        // Returns the actual burn duration, including a partial final step.
        public double Burn(double seconds)
        {
            if (!(seconds >= 0) || double.IsInfinity(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            double flow = MassFlowKgPerSecond;
            if (flow <= 0) return 0;
            double duration = Math.Min(seconds, FuelKg / flow);
            FuelKg = Math.Max(0, FuelKg - flow * duration);
            if (duration < seconds || FuelKg <= 0) { FuelKg = 0; Engine.Enabled = false; }
            return duration;
        }

        // Uses only the chosen engines. Null when none was chosen; the stage then keeps the values of all its engines.
        internal void Choose(RocketEngine chosen, DoubleVector2 push, double twist, double lever)
        {
            Armed = chosen != null;
            if (!Armed) { Engine.Enabled = false; return; }
            chosen.Enabled = Engine.Enabled; chosen.Throttle = Engine.Throttle; chosen.AirPressure = Engine.AirPressure;
            Engine = chosen; Push = push; Twist = twist; Lever = lever;
        }

        internal void Consume(double amount)
        {
            FuelKg = Math.Max(0, FuelKg - amount);
            if (FuelKg <= 1e-9) { FuelKg = 0; Engine.Enabled = false; }
        }

        public double RemainingDeltaV(double upperMassKg)
        {
            if (!(upperMassKg >= 0) || double.IsInfinity(upperMassKg)) throw new ArgumentOutOfRangeException(nameof(upperMassKg));
            double fuel = FuelKg + (Boosters?.FuelKg ?? 0), exhaust = Engine.SpecificImpulseSeconds;
            // Without a main engine only the boosters push.
            if (Boosters != null && Engine.MaximumThrustNewtons <= 1) exhaust = Boosters.Engine.SpecificImpulseSeconds;
            return exhaust * RocketEngine.StandardGravity * Math.Log((upperMassKg + MassKg) / (upperMassKg + MassKg - fuel));
        }
    }
}
