using System.Globalization;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;

namespace RoadsterRace.Core.Host
{
    /// <summary>
    /// U2.2.3: compares a race with its recording while it runs: the state hash at tick 0, every
    /// <see cref="RaceScript.HashEvery"/> ticks and at the final tick. The hash covers the version 1 comparison data
    /// (<see cref="LocalRace.Snapshot"/>), which leaves out the CPU pace limits. The final one alone decides the race, because a
    /// difference that changed how a car drives stays in its state; the others say when it began.
    /// </summary>
    public sealed class RaceHashCheck
    {
        private readonly ScriptedRace _race;
        private readonly int _every;
        private ulong _latest;
        private bool _ended;

        internal RaceHashCheck(ScriptedRace race, int every)
        {
            _race = race;
            _every = every;
        }

        /// <summary>Recorded hashes compared so far.</summary>
        public int Compared { get; private set; }
        /// <summary>The first compared tick that differed (the difference began after the one before), or null.</summary>
        public int? FirstMismatchTick { get; private set; }
        /// <summary>The whole race ran and every recorded hash matched.</summary>
        public bool Matches => _ended && !FirstMismatchTick.HasValue && Compared == _race.Hashes.Count;
        /// <summary>The hash of the last compared state, as 16 lowercase hex characters.</summary>
        public string Hash => Hex(_latest);
        public string ExpectedHash => Hex(_race.Hashes[_race.Hashes.Count - 1]);

        /// <summary>True when this tick was hashed.</summary>
        internal bool Observe(LocalRace race, bool ended)
        {
            int tick = (int)race.Tick;
            _ended = ended;
            bool recorded = tick == _race.Ticks || tick < _race.Ticks && tick % _every == 0;
            if (!recorded && !ended) return false;
            _latest = StateHash.Compute(race.Snapshot());
            bool same = recorded && ended == (tick == _race.Ticks)
                && _latest == _race.Hashes[tick == _race.Ticks ? _race.Hashes.Count - 1 : tick / _every];
            if (recorded) Compared++;
            if (!same && !FirstMismatchTick.HasValue) FirstMismatchTick = tick;
            return true;
        }

        private static string Hex(ulong hash) => hash.ToString("x16", CultureInfo.InvariantCulture);
    }
}
