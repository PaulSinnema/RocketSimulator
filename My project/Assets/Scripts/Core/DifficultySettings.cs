using System;

namespace RocketSim.Core
{
    public enum GameDifficulty { Easy, Medium, Hard }

    public readonly struct DifficultySettings
    {
        public readonly double FuelMultiplier, SafeLandingSpeed, HeatLimit;
        private DifficultySettings(double fuelMultiplier, double safeLandingSpeed, double heatLimit)
        { FuelMultiplier = fuelMultiplier; SafeLandingSpeed = safeLandingSpeed; HeatLimit = heatLimit; }
        public static DifficultySettings For(GameDifficulty difficulty)
        {
            switch (difficulty)
            {
                case GameDifficulty.Easy: return new DifficultySettings(1.25, 20, 6);
                case GameDifficulty.Medium: return new DifficultySettings(1, 12, 3);
                case GameDifficulty.Hard: return new DifficultySettings(.85, 7, 1.5);
                default: throw new ArgumentOutOfRangeException(nameof(difficulty));
            }
        }
    }
}
