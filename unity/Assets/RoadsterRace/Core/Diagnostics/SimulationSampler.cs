using System.Collections.Generic;

namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>One simulated race that ended during a run (U2.2.2).</summary>
    public sealed class SimulatedRace
    {
        public string Id;
        /// <summary>Null without CPU drivers.</summary>
        public string Difficulty;
        public int Ticks;
        public int RecordedTicks;
        /// <summary>U2.2.3: the final state hash here and in the recording, and whether every compared hash matched.</summary>
        public string Hash, ExpectedHash;
        public bool Match;
        public int HashesCompared;
        /// <summary>The first compared tick that differed; null when none did.</summary>
        public int? FirstMismatchTick;
        /// <summary>Race seconds per seat; null for a car that did not finish.</summary>
        public double?[] FinishTimes;
    }

    public sealed class SimulationSummary
    {
        /// <summary>Microseconds per 60 Hz tick.</summary>
        public SeriesSummary Step;
        /// <summary>Microseconds per state hash of the self-check (U2.2.3).</summary>
        public SeriesSummary Hash;
        public double DroppedMs;
        public IReadOnlyList<SimulatedRace> Races;
    }

    /// <summary>The simulation's own cost and results in one run (U2.2.2).</summary>
    public sealed class SimulationSampler
    {
        private readonly SampleSeries _steps = new SampleSeries();
        private readonly SampleSeries _hashes = new SampleSeries();
        private readonly List<SimulatedRace> _races = new List<SimulatedRace>();
        private double _droppedMs;

        public void Step(double microseconds) => _steps.Add(microseconds);
        public void Hash(double microseconds) => _hashes.Add(microseconds);
        public void Dropped(double milliseconds) => _droppedMs += milliseconds;
        public void Race(SimulatedRace race) => _races.Add(race);

        /// <summary>Null when nothing was simulated.</summary>
        public SimulationSummary Summary() => _steps.Total == 0 && _races.Count == 0 ? null
            : new SimulationSummary { Step = _steps.Summary(), Hash = _hashes.Summary(), DroppedMs = _droppedMs, Races = _races.ToArray() };
    }
}
