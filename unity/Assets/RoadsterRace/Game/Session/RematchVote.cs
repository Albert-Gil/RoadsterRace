using System;
using System.Linq;
using RoadsterRace.Game.Tournaments;

namespace RoadsterRace.Game.Session
{
    /// <summary>What a player wants after a race.</summary>
    public enum RematchChoice { SameLines, NewLines, Home }

    /// <summary>
    /// The vote of the people on one device after a race (src/core/rematch-vote.ts). Nothing happens until all have voted. Then
    /// one vote for Home takes everybody home, otherwise one for new lines has everybody draw again.
    /// </summary>
    public sealed class RematchVote
    {
        private readonly RematchChoice?[] _votes;
        private readonly bool _tournament;

        /// <summary>Null until everybody has voted.</summary>
        public RematchChoice? Outcome { get; private set; }
        public int Seats => _votes.Length;

        private RematchVote(int seats, bool tournament)
        {
            _votes = new RematchChoice?[seats];
            _tournament = tournament;
        }

        /// <summary>The vote for these results, or null when one player decides alone or a tournament has rounds left.</summary>
        public static RematchVote For(GameMode mode, int players, Tournament tournament = null) =>
            mode == GameMode.Multiplayer && players > 1 && (tournament == null || tournament.Complete) ? new RematchVote(players, tournament != null) : null;

        /// <summary>After a tournament, SameLines means the whole championship again, always with new lines.</summary>
        public bool Offers(RematchChoice choice) => choice != RematchChoice.NewLines || !_tournament;

        public RematchChoice? Of(int seat) => _votes[seat];

        /// <summary>A vote can be changed until the last one is in.</summary>
        public bool Cast(int seat, RematchChoice choice)
        {
            if (Outcome.HasValue || seat < 0 || seat >= _votes.Length || !Offers(choice)) return false;
            _votes[seat] = choice;
            Outcome = Resolve(_votes);
            return true;
        }

        public static RematchChoice? Resolve(RematchChoice?[] votes)
        {
            if (votes.Length == 0 || votes.Any(v => !v.HasValue)) return null;
            return votes.Contains(RematchChoice.Home) ? RematchChoice.Home : votes.Contains(RematchChoice.NewLines) ? RematchChoice.NewLines : RematchChoice.SameLines;
        }
    }
}
