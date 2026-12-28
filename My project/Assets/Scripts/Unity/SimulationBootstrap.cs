using UnityEngine;

namespace RocketSim.Unity
{
    public static class SimulationBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartDemoIfNeeded()
        {
            if (Object.FindObjectOfType<SimulationManager>() != null)
            {
                return;
            }

            new GameObject("Simulation Manager").AddComponent<SimulationManager>();
        }
    }
}
