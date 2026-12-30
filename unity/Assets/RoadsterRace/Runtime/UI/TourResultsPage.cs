using System.Linq;
using RoadsterRace.Core.Rules;
using RoadsterRace.Game.Tournaments;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>UX-14.3: the points after a race of a tournament, and the champions after the last one. A counted race cannot be raced again.</summary>
    public sealed class TourResultsPage : ResultsPage
    {
        private Tournament Tour => App.Race.Tour.Active;
        private Series Series => Tour.Series;
        // The last race that counted. After the app was closed there is no race behind this page, but its result is saved.
        private int Last => Tour.Round-1;
        private Racer Racer(string seat) => App.Racers[Tour.Driver(seat)];

        protected override string Title => "Championship";
        protected override string Over => Tour.Complete ? (F.Short && F.Landscape && F.Large ? "Complete · " : "Tournament complete · ") + Series.Rounds.Count + " races" : "After race " + Tour.Round + " of " + Series.Rounds.Count;
        protected override string[] Tables => Tour.Complete ? new[] { "Standings","Race " + (Last+1),"All races" } : new[] { "Standings","Race " + (Last+1) };

        protected override void Winner(VisualElement parent)
        {
            var first = Series.Standings().Where(row => row.Rank == 1).ToArray();
            var racers = first.Select(row => Racer(row.Seat)).ToArray();
            bool shared = first.Length > 1;
            if (Tour.Complete) Hero(parent,racers,shared ? "Shared champions." : racers[0].Name + " wins the tour.");
            else Hero(parent,racers,"The title race continues.",shared ? "Shared lead on " + first[0].Points + " points" : racers[0].Name + " leads on " + first[0].Points + " points");
        }

        protected override void Facts(VisualElement parent)
        {
            if (!Tour.Complete) Rounds(parent,Tour,Tour.Round,"next");
            if (App.Race.Tour.SaveFailed) Notice(parent,"Progress could not be saved. Keep the app open.").style.flexShrink = 0;
        }

        protected override void Table(VisualElement parent)
        {
            var list = List(parent);
            var result = Series.Results[Last];
            if (Tab == 0)
            {
                var rows = Series.Standings().OrderBy(row => row.Rank).ThenBy(row => Tour.Driver(row.Seat)).ToArray();
                bool tight = Voting && F.Large && F.Short && F.Landscape;
                foreach (var row in rows)
                {
                    int won = result.Points[row.Seat];
                    Place(list,row.Seat == rows[0].Seat,row.Rank,rows.Count(other => other.Rank == row.Rank) > 1,Tour.Driver(row.Seat),Racer(row.Seat),
                        row.Points.ToString(),"pts","+" + won + (tight ? "" : " this race"),row.Points + " points, " + won + " from this race");
                }
            }
            else if (Tab == 1)
            {
                // Without a rank a car did not finish.
                var rows = result.Finishes.OrderBy(finish => finish.Rank ?? 9).ThenBy(finish => Tour.Driver(finish.Seat)).ToArray();
                foreach (var row in rows)
                {
                    string time = row.FinishTime.HasValue ? Words.Time(row.FinishTime.Value) : "–";
                    int won = result.Points[row.Seat], rank = row.Rank ?? rows.Length;
                    Place(list,row.Seat == rows[0].Seat,rank,rows.Count(other => other.Rank == row.Rank) > 1,Tour.Driver(row.Seat),Racer(row.Seat),time,null,"+" + won + " points",time + ", " + won + " points");
                }
            }
            else Splits(list,"Race",App.Racers,Series.Results.Select(race =>
            {
                string name = Venue.Of(Series.Rounds[race.Round].CircuitId).Name;
                return ((race.Round+1) + " " + name,"Race " + (race.Round+1) + ", " + name,Series.Seats.Select(seat => race.Points[seat].ToString()).ToArray(),new bool[Series.Seats.Count]);
            }));
            EndList();
        }

        protected override void Next(VisualElement parent)
        {
            float high = F.Short ? 54 : Look.Main, room = F.Landscape ? (F.Width-F.Left-F.Right)*.5f : F.Width-F.Left-F.Right;
            if (Tour.Complete)
            {
                const string again = "Race tournament again";
                Main(parent,again,again,App.ReplayTour,high,Fitted(again,F.Grown(F.Short ? 28 : 32,1.08f),room-104));
                return;
            }
            string name = Venue.Of(Series.Rounds[Tour.Round].CircuitId).Name;
            var next = Main(parent,"Next race","Next race, " + name,App.NextRace,high,F.Grown(F.Short ? 28 : 32,1.08f));
            var circuit = Caption(next,name,Color.white,15,F.Short ? 1 : 1.15f);
            circuit.Cut().style.marginLeft = StyleKeyword.Auto;
            circuit.style.paddingLeft = 8;
            circuit.style.marginRight = 14;
        }
    }
}
