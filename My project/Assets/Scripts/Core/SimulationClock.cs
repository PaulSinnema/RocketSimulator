using System;

namespace RocketSim.Core
{
    public sealed class SimulationClock
    {
        private readonly double _fixedStepSeconds;
        private readonly int _maximumStepsPerFrame;
        private double _accumulatedSimulationSeconds;

        public double SimulationSpeed { get; set; } = 1.0;
        public double SimulationTimeSeconds { get; private set; }
        public double InterpolationAlpha => (_accumulatedSimulationSeconds % _fixedStepSeconds) / _fixedStepSeconds;

        public SimulationClock(double fixedStepSeconds, int maximumStepsPerFrame)
        {
            if (double.IsNaN(fixedStepSeconds) || double.IsInfinity(fixedStepSeconds) || fixedStepSeconds <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(fixedStepSeconds), "Fixed step must be finite and greater than zero.");
            }

            if (maximumStepsPerFrame <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumStepsPerFrame), "At least one simulation step must be allowed per frame.");
            }

            _fixedStepSeconds = fixedStepSeconds;
            _maximumStepsPerFrame = maximumStepsPerFrame;
        }

        // Discard only full unprocessed steps when lowering time warp; retain substep precision.
        public void DiscardPendingSteps() { _accumulatedSimulationSeconds %= _fixedStepSeconds; }

        public int Advance(double elapsedRealSeconds, Action<double> simulateStep, Func<bool> continueAfterStep = null)
        {
            if (simulateStep == null)
            {
                throw new ArgumentNullException(nameof(simulateStep));
            }

            if (double.IsNaN(elapsedRealSeconds) || double.IsInfinity(elapsedRealSeconds) || elapsedRealSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedRealSeconds), "Elapsed time must be finite and non-negative.");
            }

            if (double.IsNaN(SimulationSpeed) || double.IsInfinity(SimulationSpeed) || SimulationSpeed < 0.0)
            {
                throw new InvalidOperationException("Simulation speed must be finite and non-negative.");
            }

            _accumulatedSimulationSeconds += elapsedRealSeconds * SimulationSpeed;

            int steps = 0;
            while (_accumulatedSimulationSeconds >= _fixedStepSeconds && steps < _maximumStepsPerFrame)
            {
                simulateStep(_fixedStepSeconds);
                _accumulatedSimulationSeconds -= _fixedStepSeconds;
                SimulationTimeSeconds += _fixedStepSeconds;
                steps++;
                if (continueAfterStep != null && !continueAfterStep()) break;
            }

            return steps;
        }
    }
}

