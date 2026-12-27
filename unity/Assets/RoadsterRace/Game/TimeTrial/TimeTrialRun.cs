using System;
using System.Threading.Tasks;
using RoadsterRace.Core.Host;

namespace RoadsterRace.Game.TimeTrial
{
    /// <summary>
    /// The recorder and the ghost of one Time Trial. It only reads the race: the ghost changes no result. Create it before the race
    /// starts. The first lap runs against the best lap known then; each later lap against the best at its start.
    /// </summary>
    public sealed class TimeTrialRun
    {
        private readonly RaceSession _session;
        private readonly LapStore _store;
        private readonly LapRecorder _recorder;
        private bool _ours, _unsaved;

        /// <summary>The fastest lap so far, also from earlier races; null when there is none.</summary>
        public LapRecord Best { get; private set; }
        /// <summary>A lap of this race is the new best.</summary>
        public bool NewBest { get; private set; }
        /// <summary>Show the ghost. The player's choice, which may change at any time.</summary>
        public bool ShowGhost { get; set; }

        public TimeTrialRun(RaceSession session, LapStore store, bool showGhost)
        {
            if (session.Plan.Routes.Count != 1) throw new ArgumentException("A Time Trial has one car.");
            _session = session;
            _store = store;
            ShowGhost = showGhost;
            string key = LapRecord.KeyOf(session.Plan.Track);
            Best = store.Best(key);
            _recorder = new LapRecorder(key);
            _recorder.Sample(session.Race.Cars[0].State);
            session.Stepped += Step;
        }

        private void Step(RaceSession session)
        {
            var lap = _recorder.Sample(session.Race.Cars[0].State);
            if (lap == null) return;
            if (Best != null && lap.Duration >= Best.Duration)
            {
                _recorder.Recycle(lap);
                return;
            }
            // The best lap changes only here, on the line, so the ghost never changes within a lap. One of the store stays with it.
            if (_ours) _recorder.Recycle(Best);
            Best = lap;
            _ours = _unsaved = NewBest = true;
        }

        /// <summary>The ghost's place now; false when there is none, it is switched off, or its lap is over.</summary>
        public bool Ghost(out ReplayFrame pose)
        {
            pose = default;
            var car = _session.Race.Cars[0].State;
            return ShowGhost && Best != null && Best.Pose(Math.Max(0, car.Time - car.LapStartedAt), out pose);
        }

        /// <summary>
        /// Stores a new best lap. Call it when the race pauses or ends and when the app goes to the background, never while racing:
        /// it allocates. Without a new lap it does nothing.
        /// </summary>
        public Task Save()
        {
            if (!_unsaved) return Task.CompletedTask;
            _unsaved = false;
            return _store.Save(Best);
        }
    }
}
