using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Tournaments;

namespace RoadsterRace.Game.Session
{
    /// <summary>
    /// U3.3.3: the people on one device draw one after another, then all press Thrust, and race together. Every circuit, round
    /// and "New lines" starts a new one, so no line or readiness of an earlier race stays.
    /// </summary>
    public sealed class DrawingTurns
    {
        private readonly List<CompiledRoute> _lines = new List<CompiledRoute>();
        private readonly bool[] _ready;

        public int Humans { get; }
        /// <summary>The seat that draws now, or drew last.</summary>
        public int Turn => Math.Min(_lines.Count, Humans - 1);
        /// <summary>The accepted lines in seat order.</summary>
        public IReadOnlyList<CompiledRoute> Lines => _lines;
        public bool Complete => _lines.Count == Humans;

        public DrawingTurns(GameMode mode, int players)
        {
            if (mode == GameMode.Multiplayer && (players < 2 || players > Seats.Most)) throw new ArgumentOutOfRangeException(nameof(players));
            Humans = mode.Humans(players);
            _ready = new bool[Humans];
        }

        /// <summary>The line that the player of this turn confirmed. Returns the phase that follows its preview.</summary>
        public GamePhase Accept(CompiledRoute line)
        {
            if (Complete) throw new InvalidOperationException("Every line is confirmed.");
            _lines.Add(line ?? throw new ArgumentNullException(nameof(line)));
            // The next player must take the device before it shows anything of the earlier line.
            return !Complete ? GamePhase.Handoff : Humans > 1 ? GamePhase.Ready : GamePhase.Countdown;
        }

        /// <summary>A person pressed Thrust on the ready screen. True when this was the last one: the race starts.</summary>
        public bool Ready(int seat)
        {
            if (!Complete || seat < 0 || seat >= Humans || _ready[seat]) return false;
            _ready[seat] = true;
            return _ready.All(r => r);
        }

        public bool IsReady(int seat) => _ready[seat];

        /// <summary>The same lines once more: everybody gets ready again.</summary>
        public void Again() => Array.Clear(_ready, 0, _ready.Length);

        /// <summary>One race for all: the people in seat order, then the CPU drivers. A tournament sets its own race.</summary>
        public RaceSetup Race(TrackDefinition track, int laps, GameMode mode, Difficulty difficulty, int seed, Tournament tournament = null)
        {
            if (!Complete) throw new InvalidOperationException("Not every line is confirmed.");
            var lines = _lines.ToArray();
            return tournament != null ? tournament.NextRace(track, lines)
                : new RaceSetup(track, lines) { Rivals = mode.Racers(Humans) - Humans, Difficulty = difficulty, Seed = seed, Laps = laps };
        }
    }

    /// <summary>Where the people sit around the device, counterclockwise from the bottom left; 3 and 4 sit opposite.</summary>
    public static class Seats
    {
        public const int Most = 4;

        public static bool IsRight(int seat) => seat == 1 || seat == 2;
        /// <summary>The controls stand at the top and are turned, to be read from there.</summary>
        public static bool IsOpposite(int seat) => seat >= 2;
    }
}
