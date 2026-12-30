using System.Linq;
using RoadsterRace.Game.Tournaments;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>What the screens say about a tournament.</summary>
    internal static class Tours
    {
        /// <summary>The place in <see cref="Tournament.Drivers"/> of a seat in the points table.</summary>
        public static int Driver(this Tournament tour, string seat)
        {
            for (int i = 0; i < tour.Series.Seats.Count; i++) if (tour.Series.Seats[i] == seat) return i;
            return 0;
        }

        /// <summary>"Alber leads on 26 points"</summary>
        public static string Lead(this Tournament tour)
        {
            if (tour.Round == 0) return "No race finished yet";
            var first = tour.Series.Standings().Where(row => row.Rank == 1).ToArray();
            string points = " on " + first[0].Points + " points", name = tour.Drivers[tour.Driver(first[0].Seat)].Name;
            return tour.Complete ? first.Length > 1 ? "Shared champions" + points : name + " wins the tour" + points : (first.Length > 1 ? "Shared lead" : name + " leads") + points;
        }
    }
}
