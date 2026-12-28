using System;
using NUnit.Framework;
using RocketSim.Core;

namespace RocketSim.Tests
{
    public class DifficultyTests
    {
        [Test] public void DifficultyLevelsKeepMediumAndOrderTheAssistance()
        {
            var easy = DifficultySettings.For(GameDifficulty.Easy);
            var medium = DifficultySettings.For(GameDifficulty.Medium);
            var hard = DifficultySettings.For(GameDifficulty.Hard);
            Assert.That(medium.FuelMultiplier, Is.EqualTo(1));
            Assert.That(medium.SafeLandingSpeed, Is.EqualTo(12));
            Assert.That(medium.HeatLimit, Is.EqualTo(3));
            Assert.That(easy.FuelMultiplier, Is.GreaterThan(medium.FuelMultiplier));
            Assert.That(hard.FuelMultiplier, Is.LessThan(medium.FuelMultiplier));
            Assert.That(easy.SafeLandingSpeed, Is.GreaterThan(medium.SafeLandingSpeed));
            Assert.That(hard.SafeLandingSpeed, Is.LessThan(medium.SafeLandingSpeed));
            Assert.That(easy.HeatLimit, Is.GreaterThan(medium.HeatLimit));
            Assert.That(hard.HeatLimit, Is.LessThan(medium.HeatLimit));
        }

        [Test] public void TheSameLandingIsSafeOnEasyAndCrashesOnHard()
        {
            Assert.That(Land(GameDifficulty.Easy), Is.EqualTo(ContactState.Landed));
            Assert.That(Land(GameDifficulty.Hard), Is.EqualTo(ContactState.Crashed));
        }

        private static ContactState Land(GameDifficulty difficulty)
        {
            var earth = new CelestialBody("Earth", 5.972e24, 6371000, 3.986e14, 0, DoubleVector2.Zero, DoubleVector2.Zero);
            var position = new DoubleVector2(earth.RadiusMeters + 2, 0);
            var velocity = new DoubleVector2(-10, 0);
            var system = new GravitySystem(new[] { earth }, position, velocity);
            var rocket = new RocketController(system, new RocketEngine(1000, 300), 100, 0, position, velocity, 0);
            rocket.SafeLandingSpeedMetersPerSecond = DifficultySettings.For(difficulty).SafeLandingSpeed;
            rocket.Advance(.5);
            return rocket.State;
        }
    }
}
