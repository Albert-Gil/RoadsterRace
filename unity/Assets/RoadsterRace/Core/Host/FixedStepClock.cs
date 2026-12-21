using System;

namespace RoadsterRace.Core.Host
{
    /// <summary>
    /// U2.2.1: turns frame times into whole 60 Hz steps. The simulation only ever sees whole steps, so the frame rate can
    /// change when a step runs but never what it computes. After a long frame at most <see cref="MaxSteps"/> steps run and
    /// the rest of that time is dropped: the race then takes longer on the wall clock, with the same result.
    /// </summary>
    public sealed class FixedStepClock
    {
        public const double StepSeconds = 1.0 / 60;
        /// <summary>100 ms: real time is kept down to 10 frames per second.</summary>
        public const int MaxSteps = 6;
        // A 60 Hz display reports frames a hair short of a step; without this the step would slip to the next frame.
        private const double Slack = 1e-6;

        private double _pending;

        /// <summary>Time discarded after long frames since the last reset.</summary>
        public double DroppedSeconds { get; private set; }

        /// <summary>How far the display is between the previous step (0) and the latest one (1).</summary>
        public double Alpha => Math.Max(0, Math.Min(1, _pending / StepSeconds));

        /// <summary>Adds a frame's time and returns the steps to run now.</summary>
        public int Advance(double seconds)
        {
            if (!(seconds > 0) || double.IsInfinity(seconds)) return 0;
            _pending += seconds;
            int steps = 0;
            while (steps < MaxSteps && _pending + Slack >= StepSeconds)
            {
                _pending -= StepSeconds;
                steps++;
            }
            if (_pending + Slack >= StepSeconds)
            {
                double keep = _pending % StepSeconds;
                DroppedSeconds += _pending - keep;
                _pending = keep;
            }
            return steps;
        }

        public void Reset()
        {
            _pending = 0;
            DroppedSeconds = 0;
        }
    }
}
