using System.Linq;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Vehicle;
using RoadsterRace.Game.Session;

namespace RoadsterRace.Game.Progression
{
    /// <summary>
    /// U3.5.1.1: the medals that the people in one race earn. It only reads the race. A clean lap is noted while racing, without memory
    /// and without a file; <see cref="Save"/> stores it when the race pauses or ends. Create it before the race starts.
    /// </summary>
    public sealed class RaceMedals
    {
        private readonly RaceSession _session;
        private readonly MedalStore _store;
        private readonly GameMode _mode;
        private readonly Difficulty? _difficulty;
        private LapSummary _lap;
        private bool _unsaved, _finished;

        /// <summary>A person has driven a clean lap in this race.</summary>
        public bool CleanLap { get; private set; }

        /// <param name="difficulty">Of the CPU drivers; null without them.</param>
        public RaceMedals(RaceSession session, MedalStore store, GameMode mode, Difficulty? difficulty)
        {
            _session = session;
            _store = store;
            _mode = mode;
            _difficulty = difficulty;
            session.Happened += Follow;
        }

        private void Follow(PlayerEvent e)
        {
            if (CleanLap || e.Player >= _session.Plan.Humans || !(e.Event.Lap is LapSummary lap) || !MedalCollection.IsClean(lap)) return;
            _lap = lap;
            CleanLap = _unsaved = true;
        }

        /// <summary>Not while racing: it may write a file. Does nothing without a new medal to look at.</summary>
        public void Save()
        {
            bool finish = !_finished && _session.Phase == RacePhase.Results;
            if (!_unsaved && !finish) return;
            _store.Record(new ProgressEvidence
            {
                TrackId = _session.Plan.Track.Id, Human = true, Source = MedalCollection.SourceOf(_mode, false, false), Mode = _mode, Difficulty = _difficulty,
                Lap = _unsaved ? _lap : (LapSummary?)null, Finished = finish,
                // Only a person who races alone against CPU drivers can win the third medal, and that is always the first seat.
                Rank = finish ? _session.Standings.Standings().First(s => s.Player == 0).Rank : (int?)null,
            });
            _finished |= finish;
            _unsaved = false;
        }
    }
}
