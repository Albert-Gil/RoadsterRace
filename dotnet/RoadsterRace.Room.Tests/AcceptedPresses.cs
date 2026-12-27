using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Bots;

namespace RoadsterRace.Room.Tests
{
    /// <summary>
    /// Review finding F3: every press a room accepted, taken from the room and not from what it sent. A relay can be lost with all
    /// connections at once; then no bot can tell whether the state it returns to is right, but a replay of these presses can.
    /// </summary>
    internal sealed class AcceptedPresses
    {
        private readonly Dictionary<(int Seat, long Sequence), PendingPress> presses = new Dictionary<(int, long), PendingPress>();

        public IReadOnlyCollection<PendingPress> All => presses.Values;
        public void Forget(int seat, long sequence) => presses.Remove((seat, sequence));

        /// <summary>A room that notes what it accepts. It looks only at boundaries with a press, so a measurement does not notice it.</summary>
        internal sealed class Room : RaceRoom
        {
            private readonly AcceptedPresses accepted;
            public Room(RoomSetup setup, AcceptedPresses accepted) : base(setup) { this.accepted = accepted; }

            internal override void JudgeAndBootstrap(List<(int Connection, Press Press)> batch, List<Seat> joined)
            {
                base.JudgeAndBootstrap(batch, joined);
                if (batch.Count > 0) foreach (var press in Pending()) accepted.presses[(press.Seat, press.Sequence)] = press;
            }
        }

        /// <summary>Plays the race from its start with a compiler, queries and cars of its own. Returns each resumed state that differs.</summary>
        public List<string> Differences(IReadOnlyCollection<ResumedState> resumed, string circuit, IReadOnlyList<string> lines, int laps, int gridRotation)
        {
            var problems = new List<string>();
            if (resumed.Count == 0) return problems;
            var race = Fixtures.Scratch(circuit, lines, laps, gridRotation);
            // Seat by seat, Hop before Thrust (section 6), without the server's own comparison.
            var due = presses.Values.OrderBy(p => p.Seat).ThenBy(p => p.Ability == Ability.Hop ? 0 : 1).ToLookup(p => p.Tick);
            foreach (var states in resumed.GroupBy(r => r.Tick).OrderBy(g => g.Key))
            {
                while (race.Tick < states.Key && !race.Finished)
                {
                    foreach (var press in due[(long)race.Tick]) { if (press.Ability == Ability.Hop) race.PressHop(press.Seat); else race.PressThrust(press.Seat); }
                    race.Step();
                    race.DrainEvents();
                }
                string hash = race.Tick == states.Key ? race.Hash() : null;
                problems.AddRange(states.Where(s => s.Hash != hash).Select(s => $"bot {s.Bot}: resumed at tick {s.Tick} in another state than the accepted presses give"));
            }
            return problems;
        }
    }
}
