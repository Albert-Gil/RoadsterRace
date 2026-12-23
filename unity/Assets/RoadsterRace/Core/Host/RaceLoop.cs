using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Route;

namespace RoadsterRace.Core.Host
{
    /// <summary>Paused only in a <see cref="RaceSession"/>.</summary>
    public enum RacePhase { Countdown, Racing, Results, Paused }

    /// <summary>
    /// U2.2: back-to-back scripted races on one 60 Hz clock: a countdown, the race, a short results pause, the next race.
    /// Countdown and results are counted in the same ticks, so a phase always changes on a tick. A diagnostic: it builds each
    /// race on the calling thread, so a new race may take longer than a frame.
    /// </summary>
    public sealed class RaceLoop
    {
        public const int CountdownTicks = 180, ResultsTicks = 180;

        private readonly RaceScript _script;
        private readonly IReadOnlyList<ScriptedRace> _races;
        private readonly CompiledRoute[][] _routes;
        private readonly FixedStepClock _clock = new FixedStepClock();
        private int _left;

        public RaceHost Host { get; private set; }
        public RacePhase Phase { get; private set; }
        /// <summary>Races ended since the loop began.</summary>
        public int Completed { get; private set; }
        /// <summary>Whole seconds left in the countdown, 3 to 1.</summary>
        public int CountdownSeconds => Phase == RacePhase.Countdown ? (_left + 59) / 60 : 0;
        public double DroppedSeconds => _clock.DroppedSeconds;

        /// <summary>Raised after every simulated tick.</summary>
        public event Action<RaceHost> Stepped;
        /// <summary>Raised when a race ends, before its results show.</summary>
        public event Action<RaceHost> RaceEnded;

        public RaceLoop(RaceScript script, IReadOnlyList<ScriptedRace> races)
        {
            if (races.Count == 0) throw new ArgumentException("No race to run.");
            _script = script;
            _races = races;
            _routes = races.Select(race => RaceHost.Plan(script, race)).ToArray();
            Begin();
        }

        private void Begin()
        {
            int next = Completed % _races.Count;
            Host = new RaceHost(_script, _races[next], _routes[next]);
            Phase = RacePhase.Countdown;
            _left = CountdownTicks;
        }

        /// <summary>Runs the steps a frame of this length is due and returns how many ran.</summary>
        public int Advance(double seconds)
        {
            int steps = _clock.Advance(seconds);
            for (int i = 0; i < steps; i++) Step();
            return steps;
        }

        private void Step()
        {
            switch (Phase)
            {
                case RacePhase.Countdown:
                    if (--_left == 0) Phase = RacePhase.Racing;
                    break;
                case RacePhase.Racing:
                    Host.Step();
                    Stepped?.Invoke(Host);
                    if (!Host.Finished) break;
                    Completed++;
                    Phase = RacePhase.Results;
                    _left = ResultsTicks;
                    RaceEnded?.Invoke(Host);
                    break;
                default:
                    if (--_left == 0) Begin();
                    break;
            }
        }

        public CarPose Pose(int seat) => Host.Pose(seat, Phase == RacePhase.Racing ? _clock.Alpha : 1);
    }
}
