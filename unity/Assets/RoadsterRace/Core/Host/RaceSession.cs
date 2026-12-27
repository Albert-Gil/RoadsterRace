using System;
using System.Collections.Generic;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;

namespace RoadsterRace.Core.Host
{
    /// <summary>
    /// U3.1.3: one played race on the 60 Hz clock: countdown, race, pause and results. It ends only when every car has
    /// finished. The frame rate and pauses never change the result: the simulation sees whole ticks and the presses made for
    /// them. A tick allocates no managed memory (Q216 A). Build it on a <see cref="RaceWorker"/>; then use it from one thread.
    /// </summary>
    public sealed class RaceSession
    {
        public const int CountdownTicks = 180;

        private readonly struct Planned
        {
            public readonly int Tick, Seat;
            public readonly Ability Ability;

            public Planned(int tick, int seat, Ability ability)
            {
                Tick = tick;
                Seat = seat;
                Ability = ability;
            }
        }

        private readonly RaceDrive _drive;
        private readonly FixedStepClock _clock = new FixedStepClock();
        // The presses for the next tick, two per person: the simulation too keeps one of each.
        private readonly bool[] _pressed;
        private readonly List<Planned> _planned = new List<Planned>(64);
        private int _left = CountdownTicks;
        private double _dropped;

        public RacePlan Plan { get; }
        public LocalRace Race => _drive.Race;
        /// <summary>
        /// The places, also during the race. Creating them projects every line onto the circuit, too slow for a frame, so it is part of
        /// building the race; reading them with Fill then allocates nothing.
        /// </summary>
        public RaceStandings Standings { get; }
        public RacePhase Phase { get; private set; }
        /// <summary>The tutorial has frozen the race after its latest tick (<see cref="Hold"/>). The phase stays Racing.</summary>
        public bool Held { get; private set; }
        /// <summary>Ticks raced so far.</summary>
        public int Tick => (int)Race.Tick;
        /// <summary>Whole seconds left in the countdown, 3 to 1.</summary>
        public int CountdownSeconds => Phase == RacePhase.Countdown ? (_left + 59) / 60 : 0;
        public double DroppedSeconds => _dropped + _clock.DroppedSeconds;

        /// <summary>
        /// Every event, right after its tick and before the next one: a frame can run several ticks. <see cref="Phase"/> is
        /// already Results for the events of the last tick.
        /// </summary>
        public event Action<PlayerEvent> Happened;
        /// <summary>After every raced tick and its events.</summary>
        public event Action<RaceSession> Stepped;

        public RaceSession(RacePlan plan)
        {
            Plan = plan;
            _drive = new RaceDrive(plan);
            Standings = new RaceStandings(Race);
            _pressed = new bool[plan.Humans * 2];
        }

        /// <summary>A person's press, for the next tick. False when it cannot count: not racing, a CPU car or a finished one.</summary>
        public bool Press(int seat, Ability ability)
        {
            if (Phase != RacePhase.Racing || Held || !CanPress(seat)) return false;
            _pressed[seat * 2 + (int)ability] = true;
            return true;
        }

        /// <summary>
        /// A press planned for a tick, from a recording for example; it is applied before that tick's step. Unlike
        /// <see cref="Press(int, Ability)"/> it is accepted in any phase and kept through a pause. False for a tick already run.
        /// </summary>
        public bool Press(int tick, int seat, Ability ability)
        {
            if (tick < Tick || !CanPress(seat)) return false;
            _planned.Add(new Planned(tick, seat, ability));
            return true;
        }

        private bool CanPress(int seat) => seat >= 0 && seat < Plan.Humans && !Race.Cars[seat].State.Finished;

        /// <summary>Freezes the countdown or the race. As on the web, a press that has not reached a tick is dropped.</summary>
        public bool Pause()
        {
            if (Phase != RacePhase.Countdown && Phase != RacePhase.Racing) return false;
            Array.Clear(_pressed, 0, _pressed.Length);
            Phase = RacePhase.Paused;
            return true;
        }

        /// <summary>
        /// Freezes the race right after the current tick, also between two ticks of one frame, until <see cref="Release"/>. Unlike
        /// a pause it ends without a countdown. A pause may come on top; after its countdown the race is still held.
        /// </summary>
        public bool Hold()
        {
            if (Phase != RacePhase.Racing || Held) return false;
            Array.Clear(_pressed, 0, _pressed.Length);
            _drive.Settle();
            return Held = true;
        }

        /// <summary>Ends <see cref="Hold"/> with this press and runs its tick at once, so that the ability answers without delay.</summary>
        public bool Release(int seat, Ability ability)
        {
            if (!Held || Phase != RacePhase.Racing || !CanPress(seat)) return false;
            Held = false;
            RestartClock();
            _pressed[seat * 2 + (int)ability] = true;
            Step();
            return true;
        }

        private void RestartClock()
        {
            _dropped = DroppedSeconds;
            _clock.Reset();
        }

        /// <summary>Goes on with a full new countdown.</summary>
        public bool Resume()
        {
            if (Phase != RacePhase.Paused) return false;
            RestartClock();
            _drive.Settle();
            _left = CountdownTicks;
            Phase = RacePhase.Countdown;
            return true;
        }

        /// <summary>Runs the ticks a frame of this length is due, up to a pause, a hold or the end, and returns how many ran.</summary>
        public int Advance(double seconds)
        {
            if (Phase != RacePhase.Countdown && (Phase != RacePhase.Racing || Held)) return 0;
            int due = _clock.Advance(seconds), ran = 0;
            for (; ran < due; ran++)
            {
                if (Phase == RacePhase.Racing)
                {
                    if (Held) break;
                    Step();
                }
                else if (Phase != RacePhase.Countdown) break;
                else if (--_left == 0) Phase = RacePhase.Racing;
            }
            return ran;
        }

        private void Step()
        {
            int tick = Tick, kept = 0;
            for (int i = 0; i < _planned.Count; i++)
            {
                var press = _planned[i];
                if (press.Tick == tick) _drive.Press(press.Seat, press.Ability);
                else _planned[kept++] = press;
            }
            _planned.RemoveRange(kept, _planned.Count - kept);
            for (int i = 0; i < _pressed.Length; i++)
            {
                if (_pressed[i]) _drive.Press(i / 2, (Ability)(i % 2));
                _pressed[i] = false;
            }
            var events = _drive.Step();
            _drive.Follow();
            if (Race.Finished) Phase = RacePhase.Results;
            if (Happened != null)
                for (int i = 0; i < events.Count; i++) Happened(events[i]);
            Stepped?.Invoke(this);
        }

        /// <summary>The pose to draw now.</summary>
        public CarPose Pose(int seat) => _drive.Pose(seat, Phase == RacePhase.Racing ? _clock.Alpha : 1);
    }
}
