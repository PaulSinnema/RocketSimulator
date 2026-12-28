using System;
namespace RocketSim.Core
{
    public sealed class RocketEngine
    {
        public const double StandardGravity = 9.80665;
        public double MaximumThrustNewtons { get; }
        public double SpecificImpulseSeconds { get; }
        // Part of the thrust that is left at sea level; low for vacuum engines.
        public double SeaLevelFactor { get; }
        // A solid engine always burns at full power.
        public bool Solid { get; }
        // Air around the nozzle, from 0 (space) to 1 (sea level).
        public double AirPressure { get; set; }
        private double throttle;
        public double Throttle { get => throttle; set => throttle = Math.Max(0, Math.Min(1, value)); }
        public bool Enabled { get; set; }
        private double Power => Solid ? 1 : throttle;
        public RocketEngine(double maximumThrustNewtons, double specificImpulseSeconds, double seaLevelFactor = 1, bool solid = false)
        {
            if (!(maximumThrustNewtons > 0) || !(specificImpulseSeconds > 0) || !(seaLevelFactor > 0)) throw new ArgumentOutOfRangeException("Engine parameters must be positive");
            MaximumThrustNewtons = maximumThrustNewtons; SpecificImpulseSeconds = specificImpulseSeconds; SeaLevelFactor = seaLevelFactor; Solid = solid;
        }
        public double Thrust(double fuelKg) => Enabled && fuelKg > 0 ? MaximumThrustNewtons * Power * (1 - (1 - SeaLevelFactor) * AirPressure) : 0;
        public double MassFlow(double fuelKg) => Enabled && fuelKg > 0 ? MaximumThrustNewtons * Power / (SpecificImpulseSeconds * StandardGravity) : 0;
    }
}
