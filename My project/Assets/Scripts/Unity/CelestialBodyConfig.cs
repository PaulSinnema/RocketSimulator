using UnityEngine;

namespace RocketSim.Unity
{
    [CreateAssetMenu(menuName = "Rocket Simulator/Celestial Body", fileName = "CelestialBody")]
    public sealed class CelestialBodyConfig : ScriptableObject
    {
        [Min(0f)]
        public double massKg = 5.972e24;

        [Min(0f)]
        public double radiusMeters = 6.371e6;

        public double rotationPeriodSeconds = 86164.1;
    }
}
