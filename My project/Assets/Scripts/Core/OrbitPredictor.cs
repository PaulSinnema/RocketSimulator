using System;
using System.Collections.Generic;

namespace RocketSim.Core
{
    public sealed class OrbitPrediction
    {
        // Points are relative to the reference body's present surface frame.
        public List<DoubleVector2> Points { get; internal set; } = new List<DoubleVector2>();
        public string ImpactBody { get; internal set; }
        public double ImpactSeconds { get; internal set; }
        public DoubleVector2 ImpactPosition { get; internal set; }
        public double? MoonEncounterSeconds { get; internal set; }
    }

    public static class OrbitPredictor
    {
        public static OrbitPrediction Predict(GravitySystem system, int referenceBodyIndex,
            DoubleVector2 position, DoubleVector2 velocity, double massKg, double dragArea, int maxPoints = 241,
            Func<double, double, double, bool, double> parachuteDrag = null, bool? testGravityEnabled = null)
        {
            if (system == null) throw new ArgumentNullException(nameof(system));
            var result = new OrbitPrediction();
            result.Points = system.PredictCoastingTrajectory(referenceBodyIndex, position, velocity, massKg, dragArea, maxPoints, result, parachuteDrag, testGravityEnabled);
            return result;
        }
    }
}
