using System;
using System.Diagnostics;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;

namespace RoadsterRace.Core.Host
{
    /// <summary>
    /// U2.2.1: runs one scripted race a tick at a time and keeps the last two car poses for display. The host reads the
    /// simulation and never writes to it: the only inputs are the recorded presses and the CPU drivers (U2.2.2).
    /// </summary>
    public sealed class RaceHost
    {
        /// <summary>A car that moved further than this in one tick (80 m/s is 1.4 m) was placed by a recovery.</summary>
        public const double SnapDistance = 2;

        private readonly CarPose[] _previous, _current;
        private readonly ComputerController _computers;
        private int _press;

        public ScriptedRace Script { get; }
        public LocalRace Race { get; }
        /// <summary>This race against its recording (U2.2.3).</summary>
        public RaceHashCheck Check { get; }

        /// <summary>The routes a race needs. Slow, so the caller plans before the countdown and may reuse them.</summary>
        public static CompiledRoute[] Plan(RaceScript script, ScriptedRace race)
        {
            var routes = new CompiledRoute[race.Cars];
            int humans = race.Lines.Count;
            for (int i = 0; i < humans; i++)
            {
                var human = script.Compiler.Compile(race.Lines[i]);
                if (!human.Ok) throw new InvalidOperationException($"{race.Id}: the line of seat {i} does not compile: {human.Message}");
                routes[i] = human.Route;
            }
            for (int i = humans; i < routes.Length; i++)
                routes[i] = ComputerPlanner.Plan(script.Compiler, race.Difficulty.Value, i - humans, race.Seed);
            return routes;
        }

        public RaceHost(RaceScript script, ScriptedRace race, CompiledRoute[] routes)
        {
            Script = race;
            Race = new LocalRace(routes, script.Track, script.Queries, race.Laps, race.GridRotation);
            if (race.Difficulty.HasValue) _computers = new ComputerController(Race);
            _previous = new CarPose[Race.Cars.Count];
            _current = new CarPose[Race.Cars.Count];
            for (int i = 0; i < _current.Length; i++) _previous[i] = _current[i] = Read(i, 0);
            Check = new RaceHashCheck(race, script.HashEvery);
            Check.Observe(Race, false);
        }

        public int Tick => (int)Race.Tick;
        /// <summary>Time the last <see cref="Step"/> spent in the simulation: presses, CPU drivers, race step and events.</summary>
        public double StepMicroseconds { get; private set; }
        /// <summary>Time the last <see cref="Step"/> spent hashing after the simulation; null on a tick without a hash.</summary>
        public double? HashMicroseconds { get; private set; }

        /// <summary>Every car finished, or the race ran to twice its recorded length (it no longer follows the recording).</summary>
        public bool Finished => Race.Finished || Tick >= 2 * Script.Ticks;

        /// <summary>One 60 Hz tick: the presses recorded for it, the CPU drivers (Q180 A order), then the simulation step.</summary>
        public void Step()
        {
            if (Finished) return;
            long start = Stopwatch.GetTimestamp();
            for (; _press < Script.Presses.Count && Script.Presses[_press].Tick <= Race.Tick; _press++)
            {
                var press = Script.Presses[_press];
                if (press.Ability == "hop") Race.PressHop(press.Seat);
                else Race.PressThrust(press.Seat);
            }
            _computers?.Step();
            Race.Step();
            Race.DrainEvents();
            StepMicroseconds = (Stopwatch.GetTimestamp() - start) * 1e6 / Stopwatch.Frequency;
            start = Stopwatch.GetTimestamp();
            HashMicroseconds = Check.Observe(Race, Finished) ? (Stopwatch.GetTimestamp() - start) * 1e6 / Stopwatch.Frequency : (double?)null;
            for (int i = 0; i < _current.Length; i++)
            {
                _previous[i] = _current[i];
                var state = Race.Cars[i].State;
                double dx = state.Position.X - _previous[i].X, dz = state.Position.Z - _previous[i].Z;
                double moved = Math.Sqrt(dx * dx + dz * dz);
                bool placed = moved > SnapDistance;
                _current[i] = Read(i, _previous[i].Distance + (placed ? 0 : (float)moved));
                if (placed) _previous[i] = _current[i];
            }
        }

        /// <summary>The pose to draw, <paramref name="alpha"/> of the way from the previous tick to the latest.</summary>
        public CarPose Pose(int seat, double alpha) => CarPose.Between(_previous[seat], _current[seat], (float)alpha);

        private CarPose Read(int seat, float distance)
        {
            var state = Race.Cars[seat].State;
            return new CarPose((float)state.Position.X, (float)state.Elevation, (float)state.Position.Z,
                (float)state.Heading, (float)state.Speed, distance);
        }
    }
}
