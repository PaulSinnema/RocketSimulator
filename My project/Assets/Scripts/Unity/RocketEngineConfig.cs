using UnityEngine;

namespace RocketSim.Unity
{
    [CreateAssetMenu(menuName = "Rocket Simulator/Rocket Engine", fileName = "RocketEngine")]
    public sealed class RocketEngineConfig : ScriptableObject
    {
        [Min(0f)]
        public double maximumThrustNewtons = 100000.0;

        [Min(0f)]
        public double specificImpulseSeconds = 300.0;

        [Min(1f)]
        public int engineCount = 1;
    }
}
