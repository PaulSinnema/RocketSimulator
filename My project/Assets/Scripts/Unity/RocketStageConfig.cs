using UnityEngine;

namespace RocketSim.Unity
{
    [CreateAssetMenu(menuName = "Rocket Simulator/Rocket Stage", fileName = "RocketStage")]
    public sealed class RocketStageConfig : ScriptableObject
    {
        [Min(0f)]
        public double dryMassKg = 1000.0;

        [Min(0f)]
        public double propellantMassKg = 5000.0;

        [Min(0f)]
        public double dragCoefficient = 0.3;

        [Min(0f)]
        public double frontalAreaSquareMeters = 1.0;

        public RocketEngineConfig engine;
    }
}
