using System.Collections.Generic;

namespace RoadsterRace.Core.Rules
{
    /// <summary>NET-02.2c.2: src/core/points.ts (owner decision Q2).</summary>
    public static class Points
    {
        /// <summary>Local tournaments (2 to 4 drivers).</summary>
        public static readonly IReadOnlyList<int> LocalTournament = new[] { 10, 6, 4, 0 };
        /// <summary>Online Grand Prix and Weekend Cup (any room size).</summary>
        public static readonly IReadOnlyList<int> Position = new[] { 10, 6, 4, 3, 2, 1 };

        /// <summary>Points for a 1-based rank; no rank (DNF, withdrawn, sat out) or a rank past the table scores 0.</summary>
        public static int For(IReadOnlyList<int> table, int? rank) =>
            rank is int r && r >= 1 && r <= table.Count ? table[r - 1] : 0;
    }
}
