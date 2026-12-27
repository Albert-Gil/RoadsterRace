using System;
using System.Collections.Generic;
using RoadsterRace.Core.State;

namespace RoadsterRace.Game.TimeTrial
{
    /// <summary>
    /// Records the laps of one car, 30 frames a second, from the state after every tick. The crossing of the line falls between two
    /// ticks: it ends one lap and starts the next. Give a lap that is no longer needed back with <see cref="Recycle"/>.
    /// </summary>
    public sealed class LapRecorder
    {
        private const double Interval = 1 / 30.0 - 1e-8;
        private readonly string _key;
        private readonly Stack<LapRecord> _spare = new Stack<LapRecord>(4);
        private LapRecord _lap;
        private ReplayFrame _previous;
        private bool _started;
        private int _completed;
        private double _startedAt;

        /// <summary>With a lap being recorded and two spare ones, nothing is allocated while at most one finished lap is kept.</summary>
        public LapRecorder(string key)
        {
            _key = key;
            _lap = new LapRecord(key);
            _spare.Push(new LapRecord(key));
            _spare.Push(new LapRecord(key));
        }

        /// <summary>Call it once before the first tick and then after every tick. Returns a lap when this tick completed it, otherwise null.</summary>
        public LapRecord Sample(RaceState s)
        {
            var current = new ReplayFrame { T = s.Time, X = s.Position.X, Z = s.Position.Z, Y = s.Elevation, Heading = s.Heading, Thrust = s.Time < s.ThrustUntil };
            if (!_started)
            {
                _started = true;
                _previous = current;
                Add(current, 0);
                return null;
            }
            LapRecord finished = null;
            if (s.LapTimes.Length > _completed)
            {
                double duration = s.LapTimes[_completed], end = _startedAt + duration;
                var crossing = LapRecord.Between(_previous, current, end);
                crossing.Thrust = current.Thrust;
                Add(crossing, duration);
                finished = _lap;
                finished.Duration = duration;
                _completed++;
                _startedAt = end;
                _lap = _spare.Count > 0 ? _spare.Pop() : new LapRecord(_key);
                Add(crossing, 0);
            }
            if (!s.Finished && current.T - _startedAt - _lap[_lap.Count - 1].T >= Interval) Add(current, current.T - _startedAt);
            _previous = current;
            return finished;
        }

        /// <summary>The buffer of a lap that nobody reads any more, for a later one.</summary>
        public void Recycle(LapRecord lap)
        {
            lap.Clear();
            _spare.Push(lap);
        }

        private void Add(ReplayFrame frame, double time)
        {
            frame.T = time;
            _lap.Add(frame);
        }
    }
}
