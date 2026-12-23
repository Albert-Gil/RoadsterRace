using System;
using System.Collections.Generic;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Simulation;

namespace RoadsterRace.Core.Host
{
    public enum Ability { Thrust, Hop }

    /// <summary>
    /// One race on the simulation, a tick at a time, with the last two car poses for display. Played races
    /// (<see cref="RaceSession"/>) and recorded ones (<see cref="RaceHost"/>) both run through it. It reads the simulation and
    /// never writes to it: the only inputs are the presses and the CPU drivers (U2.2.2).
    /// </summary>
    internal sealed class RaceDrive
    {
        private readonly CarPose[] _previous, _current;
        private readonly ComputerController _computers;

        public LocalRace Race { get; }

        /// <summary>Slow: allocates the starting row and samples the CPU drivers' grip.</summary>
        public RaceDrive(RacePlan plan)
        {
            Race = new LocalRace(plan.Routes, plan.Track, plan.Queries, plan.Laps, plan.GridRotation);
            if (plan.Humans < plan.Routes.Count) _computers = new ComputerController(Race);
            _previous = new CarPose[Race.Cars.Count];
            _current = new CarPose[Race.Cars.Count];
            for (int i = 0; i < _current.Length; i++) _previous[i] = _current[i] = Read(i, 0);
        }

        /// <summary>For the next step; false when the car has finished.</summary>
        public bool Press(int seat, Ability ability) => ability == Ability.Hop ? Race.PressHop(seat) : Race.PressThrust(seat);

        /// <summary>
        /// One 60 Hz tick after its presses: the CPU drivers (Q180 A order), then the simulation step. Returns the tick's
        /// events; the list is reused by the next step.
        /// </summary>
        public List<PlayerEvent> Step()
        {
            _computers?.Step();
            Race.Step();
            return Race.DrainEvents();
        }

        /// <summary>Reads the poses after a step.</summary>
        public void Follow()
        {
            for (int i = 0; i < _current.Length; i++)
            {
                _previous[i] = _current[i];
                var state = Race.Cars[i].State;
                double dx = state.Position.X - _previous[i].X, dz = state.Position.Z - _previous[i].Z;
                double moved = Math.Sqrt(dx * dx + dz * dz);
                bool placed = moved > RaceHost.SnapDistance;
                _current[i] = Read(i, _previous[i].Distance + (placed ? 0 : (float)moved));
                if (placed) _previous[i] = _current[i];
            }
        }

        /// <summary>The cars stand still: nothing is left to interpolate from.</summary>
        public void Settle() => Array.Copy(_current, _previous, _current.Length);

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
