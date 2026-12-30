using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// UX-14.3, what the results of all modes share: who is first, the table, what next. White is first place, the red edge is a player
    /// who races alone. When several people decide together, their vote takes the place of the buttons, and Home is one of its choices.
    /// </summary>
    public abstract class ResultsPage : Page
    {
        /// <summary>
        /// The page ignores touches that begin in its first moments: a thumb still taps a pad as the race ends, and Restart lies where the
        /// pads were (OI-26, Q267 A).
        /// </summary>
        private const float DeafSeconds = .5f;

        private int _updates;
        private float _shown = -1;

        protected int Tab { get; private set; }
        protected bool Voting => App.Vote != null;
        private bool Tight => Voting && F.Short && F.Landscape && F.Large;

        public override string Name => "results";
        public override bool Deaf => App.Phase == GamePhase.Results && (_shown < 0 || Time.unscaledTime-_shown < DeafSeconds);

        /// <summary>The time counts from the first frame after the page was built, so a slow one takes nothing from it.</summary>
        public override void Update()
        {
            if (_shown < 0 && _updates++ > 0) _shown = Time.unscaledTime;
        }

        protected abstract string Title { get; }
        protected abstract string Over { get; }
        /// <summary>The names of the tables; none when there is only one.</summary>
        protected virtual string[] Tables => Array.Empty<string>();
        protected abstract void Winner(VisualElement parent);
        /// <summary>What stands between the winner and the table.</summary>
        protected virtual void Facts(VisualElement parent) { }
        protected abstract void Table(VisualElement parent);
        protected abstract void Next(VisualElement parent);

        protected override void Build()
        {
            if (F.Landscape) Sideways(); else Upright();
        }

        private void Upright()
        {
            Inside(false,F.Short ? 8 : 10);
            var head = Head(Safe);
            Band(head,Title,Over);
            if (!Voting) HomeButton(head);
            Winner(Safe);
            Facts(Safe);
            Tabs(Safe);
            Table(Safe);
            if (Voting) Ballot(Safe); else Next(Safe);
        }

        /// <summary>The winner on the left, the rest on the right; during a vote the table moves to the left.</summary>
        private void Sideways()
        {
            float gap = F.Short ? 18 : 24, wide = F.Width-F.Left-F.Right-gap;
            Inside(true,gap);
            var hero = Box(Safe,false,8);
            hero.style.width = wide*(Voting ? .47f : F.Short ? .41f : .43f);
            hero.style.flexShrink = 0;
            Band(hero,Title,Over).style.marginRight = StyleKeyword.Auto;
            Winner(hero);
            var rows = Box(Safe,false,F.Short ? 7 : 9);
            rows.Fill();
            if (Voting)
            {
                Tabs(hero);
                Table(hero);
                rows.style.justifyContent = Justify.Center;
                Facts(rows);
                Ballot(rows);
                return;
            }
            var top = Box(rows,true,Look.Gap);
            top.style.flexShrink = 0;
            top.style.justifyContent = Justify.FlexEnd;
            Tabs(top);
            HomeButton(top);
            Facts(rows);
            Table(rows);
            var next = Box(rows);
            next.style.flexShrink = 0;
            next.style.marginTop = StyleKeyword.Auto;
            next.style.paddingTop = F.Short ? 7 : 9;
            Next(next);
        }

        private void Tabs(VisualElement parent)
        {
            var names = Tables;
            if (names.Length == 0) return;
            var tabs = Choice(parent,names,names,() => Tab,tab => { Tab = tab; App.Repaint(); },44,F.Grown(15,1.2f));
            if (F.Landscape && !Voting) tabs.Fill(); else tabs.style.flexShrink = 0;
        }

        // ---- The winner

        /// <summary>The car of the first, or of two who share the place, over a headline and what belongs to it.</summary>
        protected void Hero(VisualElement parent, Racer[] first, string headline, string note = null, string time = null)
        {
            bool land = F.Landscape;
            var winner = Box(parent);
            winner.Fill();
            var podium = Podium(winner,first[0].Paint,time != null ? "" : "1",74,18,400,460,land ? 14 : 0,land ? 20 : F.Right,land,first.Length > 1 ? first[1].Paint : null);
            podium.style.marginLeft = -F.Left;
            podium.style.marginRight = land ? -12 : -F.Right;
            podium.style.marginTop = BandHeight-HeadRow-(land || F.Short ? 8 : 10);
            float size = F.Grown(F.Short ? 30 : Look.Title,1.1f), wide = F.Width-F.Left-F.Right;
            if (land) wide = (wide-(F.Short ? 18 : 24))*(Voting ? .47f : F.Short ? .41f : .43f);
            // A long name first makes the line smaller; the longest one is cut.
            var words = Display(winner,headline,Mathf.Max(size*.72f,Fitted(headline,size,wide)));
            words.style.marginTop = 4;
            words.Cut().style.flexShrink = 0;
            Item(UiKind.Text,words,headline);
            // The picture gives way to a long table, the words do not.
            winner.style.minHeight = size*1.25f+4+(note != null ? F.Grown(Look.Caption)*1.4f : 0)+(time != null ? F.Grown(F.Short ? 54 : 70,1.1f)*1.2f : 0);
            if (note == null) return;
            var below = Box(winner);
            below.style.flexShrink = 0;
            Caption(below,note,Look.Soft).Cut();
            if (time != null) Display(below,time,F.Grown(F.Short ? 54 : 70,1.1f)).style.marginTop = 2;
            Item(UiKind.Text,below,note,null,time == null ? (Func<string>)null : () => time);
        }

        // ---- Tables

        /// <summary>One driver in the order of the table: his place, his name, and at the right a number with a few words.</summary>
        protected void Place(VisualElement list, bool top, int rank, bool shared, int car, Racer racer, string number, string unit, string words, string spoken)
        {
            bool first = rank == 1, slim = Voting;
            Color ink = first ? Look.Ink : Look.Text, small = first ? Look.InkSoft : Look.Muted;
            var place = Box(list,true,slim && F.Short ? 7 : 10);
            place.style.height = slim ? Tight ? 32 : F.Short ? 34 : F.Landscape ? 38 : 40 : F.Short ? 46 : F.Landscape ? 50 : 54;
            place.style.flexShrink = 0;
            place.style.alignItems = Align.Center;
            place.style.paddingLeft = slim && F.Short ? 6 : 12; place.style.paddingRight = 14;
            place.style.backgroundColor = first ? Look.White : Look.Panel;
            place.Border(0,Color.clear,6);
            if (App.Humans == 1 && car == 0) { place.style.borderLeftWidth = 6; place.style.borderLeftColor = Look.Red; place.style.paddingLeft = 6; }
            if (!top) place.style.marginTop = Tight ? 3 : slim ? 4 : 5;
            var order = Display(place,rank + (shared ? "=" : ""),F.Grown(slim ? 23 : 28,1.1f),ink);
            order.style.width = slim && F.Short ? 28 : 34; order.style.flexShrink = 0;
            order.style.unityTextAlign = TextAnchor.UpperCenter;
            Chip(place,car+1,racer.Paint);
            Write(place,racer.Name,F.Grown(17,1.2f),ink).Cut();
            if (racer.Cpu)
            {
                var cpu = Caption(place,"CPU",small,11,1.2f);
                cpu.Border(1,small,3);
                cpu.style.paddingLeft = cpu.style.paddingRight = 4;
                cpu.style.height = StyleKeyword.Auto;
                cpu.style.flexShrink = 0;
            }
            var end = Box(place,slim);
            end.style.marginLeft = StyleKeyword.Auto;
            end.style.flexShrink = 0;
            end.style.alignItems = slim ? Align.Center : Align.FlexEnd;
            var value = Box(end,true);
            value.style.alignItems = Align.FlexEnd;
            Display(value,number,F.Grown(23,1.15f),ink);
            if (unit != null)
            {
                var mark = Display(value,unit,F.Grown(14,1.15f),ink);
                mark.style.marginLeft = 4;
                mark.style.marginBottom = 2;
            }
            var said = Caption(end,words,small,Look.Caption,F.Short ? 1.1f : 1.25f);
            if (slim)
            {
                said.style.marginLeft = 8;
                said.style.minWidth = 58;
                said.style.unityTextAlign = TextAnchor.MiddleRight;
            }
            Item(UiKind.Text,place,Words.Place(rank) + (shared ? ", shared" : "") + ", " + racer.Name + (racer.Cpu ? ", CPU" : ""),null,() => spoken);
        }

        /// <summary>One line for each lap or race, one column for each driver.</summary>
        protected void Splits(VisualElement list, string corner, Racer[] racers, IEnumerable<(string Name, string Spoken, string[] Cells, bool[] Best)> rows)
        {
            bool laps = corner == "Lap", tight = F.Short || F.Landscape;
            VisualElement Line(Color? back)
            {
                var line = Box(list,true);
                line.style.alignItems = Align.Center;
                line.style.flexShrink = 0;
                line.Border(0,Color.clear,4);
                if (back.HasValue) { line.style.backgroundColor = back.Value; line.style.marginTop = 3; line.style.height = F.Short ? F.Landscape ? 28 : 30 : F.Landscape ? 32 : F.Grown(36,1.1f); }
                return line;
            }
            void Cell(VisualElement line, VisualElement cell) { cell.Fill(); cell.Centred(); line.Add(cell); }
            void Name(VisualElement line, Label name)
            {
                if (laps) { name.style.width = 34; name.style.unityTextAlign = TextAnchor.UpperCenter; return; }
                name.Fill(2.6f);
                name.Cut().style.paddingLeft = 10;
            }
            var top = Line(null);
            Name(top,Caption(top,corner,null,Look.Caption,1.15f));
            for (int i = 0; i < racers.Length; i++)
            {
                var cell = new VisualElement { pickingMode = PickingMode.Ignore };
                cell.style.flexDirection = tight ? FlexDirection.Row : FlexDirection.Column;
                if (tight) Chip(cell,i+1,racers[i].Paint,24,20,15); else Chip(cell,i+1,racers[i].Paint);
                // Beside the names of the races there is room for the numbers only.
                if (laps || !tight)
                {
                    var name = Caption(cell,racers[i].Name,null,Look.Caption,1.15f).Cut();
                    name.style.maxWidth = Length.Percent(tight ? 62 : 96);
                    if (tight) name.style.marginLeft = 4; else name.style.marginTop = 2;
                }
                Cell(top,cell);
            }
            foreach (var (name,spoken,cells,best) in rows)
            {
                var line = Line(Look.Panel);
                Name(line,laps ? Display(line,name,F.Grown(20,1.1f)) : Write(line,name,F.Grown(F.Short ? 14 : 15,F.Short ? 1 : 1.12f)));
                var said = new List<string>();
                for (int i = 0; i < cells.Length; i++)
                {
                    var cell = new VisualElement { pickingMode = PickingMode.Ignore };
                    if (best[i]) { cell.style.backgroundColor = Look.White; cell.Border(0,Color.clear,4); }
                    cell.style.alignSelf = Align.Stretch;
                    Write(cell,cells[i],F.Grown(15,F.Short && F.Landscape ? 1.05f : 1.12f),best[i] ? Look.Ink : Look.Text);
                    Cell(line,cell);
                    said.Add(racers[i].Name + " " + cells[i] + (best[i] ? ", fastest lap" : ""));
                }
                Item(UiKind.Text,line,spoken + ": " + string.Join("; ",said));
            }
        }

        // ---- What next

        /// <summary>A smaller choice beside the red button.</summary>
        internal void Again(VisualElement parent, string icon, string text, string spoken, Action press, string main, string mainSpoken, Action go)
        {
            var next = Box(parent,true);
            next.style.flexShrink = 0;
            float high = F.Short ? 54 : Look.Main;
            Func<bool> free = () => !App.Race.Preparing;
            var plate = Plate(next,text,spoken,press,high,F.Grown(F.Short || F.Width < 400 ? 19 : 22,1.08f),true,icon,null,free);
            // A long name of the red button needs more of the row.
            bool longer = main.Length > 8;
            plate.style.width = Length.Percent(longer ? 36 : 43);
            plate.style.flexShrink = 0;
            plate.style.paddingRight = 14;
            var label = plate.Q<Label>();
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.height = StyleKeyword.Auto;
            label.style.flexShrink = 1;
            var red = Main(next,main,mainSpoken,go,high,longer ? Mathf.Min(F.Grown(F.Short ? 28 : 32,1.08f),F.Landscape ? 30 : F.Width*.074f) : F.Grown(F.Short ? 28 : 32,1.08f),free);
            red.Fill();
            red.style.marginLeft = -9;
        }

        /// <summary>A row for everybody. A choice can be changed until the last one is in.</summary>
        private void Ballot(VisualElement parent)
        {
            var vote = App.Vote;
            bool tour = !vote.Offers(RematchChoice.NewLines);
            var choices = tour ? new[] { RematchChoice.SameLines,RematchChoice.Home } : new[] { RematchChoice.SameLines,RematchChoice.NewLines,RematchChoice.Home };
            var names = tour ? new[] { "Replay championship","Home" } : new[] { "Race again","New lines","Home" };
            // Home is known by its picture where there is room for it.
            var icons = F.Short || F.Large ? null : tour ? new[] { null,"home" } : new[] { null,null,"home" };
            string title = tour ? "Play the championship again?" : "Next race?";

            var ballot = Box(parent,false,5);
            ballot.style.flexShrink = 0;
            var ask = Box(ballot,!tour);
            ask.style.justifyContent = Justify.SpaceBetween;
            if (!tour) ask.style.alignItems = Align.FlexEnd;
            float room = F.Width-F.Left-F.Right;
            Item(UiKind.Header,Display(ask,title,Fitted(title,F.Grown(24,1.1f),F.Landscape ? room*.5f : room)),title);
            var waiting = Caption(ask,"",null,Look.Caption,F.Short ? 1.15f : 1.25f);
            string Waiting()
            {
                var open = Enumerable.Range(0,vote.Seats).Where(seat => !vote.Of(seat).HasValue).Select(seat => (seat+1).ToString()).ToArray();
                return open.Length == 0 ? "Everyone has chosen" : "Waiting for player" + (open.Length > 1 ? "s " : " ") + string.Join(", ",open);
            }
            OnRefresh(() => waiting.text = Waiting());
            Item(UiKind.Text,waiting,"Votes",null,Waiting);

            for (int i = 0; i < vote.Seats; i++)
            {
                int seat = i;
                var voter = Box(ballot,true,7);
                voter.style.alignItems = Align.Center;
                Chip(voter,seat+1,App.Racers[seat].Paint);
                var name = Write(voter,App.Racers[seat].Name,F.Grown(14,1.15f)).Cut();
                name.style.width = 62;
                name.style.flexShrink = 0;
                var plates = Choice(voter,names,names.Select(choice => "Player " + (seat+1) + ": " + choice).ToArray(),() => vote.Of(seat).HasValue ? Array.IndexOf(choices,vote.Of(seat).Value) : -1,
                    choice => App.Cast(seat,choices[choice]),F.Short ? 44 : 46,F.Grown(14,1.12f),false,icons);
                plates.Fill();
                if (tour) plates[0].Fill(1.7f);
            }
        }
    }

    /// <summary>A single race of Solo Race or Multiplayer.</summary>
    public sealed class RaceResultsPage : ResultsPage
    {
        private (int Car, int Rank, int Hundredths, double[] Laps)[] _rows;

        protected override string Title => "Results";
        protected override string Over => App.Venue.Name + " · " + Words.Laps(App.Race.Session.Plan.Laps);
        protected override string[] Tables => new[] { "Result","Lap times" };

        protected override void Build()
        {
            var cars = App.Race.Session.Race.Cars;
            var times = cars.Select(car => (int)RaceStandings.Hundredths(car.State.FinishTime ?? car.State.Time)).ToArray();
            _rows = times.Select((time,i) => (Car: i,Rank: 1+times.Count(other => other < time),Hundredths: time,Laps: cars[i].State.LapTimes)).OrderBy(row => row.Rank).ThenBy(row => row.Car).ToArray();
            base.Build();
        }

        protected override void Winner(VisualElement parent)
        {
            var first = _rows.Where(row => row.Rank == 1).Select(row => App.Racers[row.Car]).ToArray();
            Hero(parent,first,first.Length > 1 ? "A shared victory." : first[0].Name + " takes it.");
        }

        protected override void Table(VisualElement parent)
        {
            var list = List(parent);
            if (Tab == 0) foreach (var row in _rows) Standing(list,row); else Laps(list);
            EndList();
            if (Tab == 0) return;
            var legend = Box(parent,true,7);
            legend.style.alignItems = Align.Center;
            legend.style.flexShrink = 0;
            var mark = Box(legend);
            mark.style.width = 16; mark.style.height = 12;
            mark.style.backgroundColor = Look.White;
            mark.Border(0,Color.clear,2);
            Caption(legend,"Fastest lap of the race");
        }

        private void Standing(VisualElement list, (int Car, int Rank, int Hundredths, double[] Laps) row)
        {
            bool shared = _rows.Count(other => other.Rank == row.Rank) > 1;
            int behind = row.Hundredths-_rows[0].Hundredths;
            string time = Words.Time(row.Hundredths/100.0), gap = row.Rank > 1 ? "+" + behind/100 + "." + (behind%100).ToString("00") + " s" : shared ? "Shared 1st" : "Winner";
            Place(list,row.Car == _rows[0].Car,row.Rank,shared,row.Car,App.Racers[row.Car],time,null,gap,time + ", " + gap);
        }

        private void Laps(VisualElement list)
        {
            var cars = _rows.OrderBy(row => row.Car).ToArray();
            string best = Words.Time(cars.SelectMany(car => car.Laps).DefaultIfEmpty(0).Min());
            Splits(list,"Lap",App.Racers,Enumerable.Range(0,cars.Max(car => car.Laps.Length)).Select(lap =>
            {
                var times = cars.Select(car => lap < car.Laps.Length ? Words.Time(car.Laps[lap]) : "–").ToArray();
                return ((lap+1).ToString(),"Lap " + (lap+1),times,times.Select(time => time == best).ToArray());
            }));
        }

        protected override void Next(VisualElement parent) =>
            Again(parent,"draw","Draw new lines","Draw new lines",App.BeginDrawing,"Restart","Restart with the same lines",App.RestartRace);
    }

    /// <summary>Time Trial: the fastest lap is the result.</summary>
    public sealed class TrialResultsPage : ResultsPage
    {
        protected override string Title => "Results";
        protected override string Over => App.Venue.Name + " · " + Words.Laps(App.Race.Session.Plan.Laps);
        private double[] Laps => App.Race.Session.Race.Cars[0].State.LapTimes;

        protected override void Winner(VisualElement parent) =>
            Hero(parent,App.Racers,App.Race.Trial.NewBest ? "Personal best lap." : "Time trial complete.",App.Racers[0].Name + " · fastest lap",Words.Time(Laps.Min()));

        protected override void Table(VisualElement parent)
        {
            var laps = Laps;
            string best = Words.Time(laps.Min());
            // Up to three laps stand below each other, more of them in threes.
            bool few = laps.Length < 4;
            VisualElement row = null;
            var cells = Box(parent,false,5);
            cells.style.flexShrink = 0;
            for (int i = 0; i < laps.Length; i++)
            {
                if (few || i%3 == 0) row = Box(cells,true,5);
                bool first = Words.Time(laps[i]) == best;
                var cell = Box(row,few);
                cell.Fill();
                cell.style.height = few ? F.Short ? 44 : 48 : F.Short ? 50 : 56;
                cell.style.paddingLeft = cell.style.paddingRight = few ? 14 : 10;
                if (few) { cell.style.alignItems = Align.Center; cell.style.justifyContent = Justify.SpaceBetween; } else cell.style.justifyContent = Justify.Center;
                cell.style.backgroundColor = first ? Look.White : Look.Panel;
                cell.Border(0,Color.clear,6);
                string name = "Lap " + (i+1), time = Words.Time(laps[i]);
                Caption(cell,name,first ? Look.InkSoft : Look.Muted,few ? 16 : Look.Caption,1.2f);
                Display(cell,time,F.Grown(24,1.1f),first ? Look.Ink : Look.Text);
                Item(UiKind.Text,cell,name,null,() => time + (first ? ", fastest lap" : ""));
            }
            // The last row may have gaps, but its cells are as wide as the others.
            for (int i = laps.Length; !few && i%3 != 0; i++) Box(row).Fill();

            var sums = Box(parent,true);
            sums.style.flexShrink = 0;
            sums.style.justifyContent = Justify.SpaceBetween;
            int bursts = (int)App.Race.Session.Race.Cars[0].State.ThrustCount;
            void Sum(string before, string value, string after, string spoken)
            {
                var sum = Box(sums,true,4);
                float size = F.Grown(F.Short ? 14 : 15,F.Short ? 1.12f : F.Width < 400 ? 1.04f : 1.15f);
                if (before != null) Write(sum,before,size,Look.Muted).style.unityFontDefinition = Look.Regular;
                Write(sum,value,size);
                if (after != null) Write(sum,after,size,Look.Muted).style.unityFontDefinition = Look.Regular;
                Item(UiKind.Text,sum,spoken,null,() => value);
            }
            Sum("Total",Words.Time(laps.Sum()),null,"Total");
            Sum(null,bursts.ToString(),bursts == 1 ? "thrust burst" : "thrust bursts","Thrust bursts");
            Sum("Best lap",Words.Time(App.Race.Trial.Best.Duration),null,"Best lap");
        }

        protected override void Next(VisualElement parent) =>
            Again(parent,"draw","Draw new lines","Draw new lines",App.BeginDrawing,"Restart","Restart with the same lines",App.RestartRace);
    }

    /// <summary>The end of the tutorial: the player knows enough for a race.</summary>
    public sealed class TutorialDonePage : ResultsPage
    {
        protected override string Title => "Tutorial";
        protected override string Over => App.Venue.Name + " · " + Words.Laps(App.Race.Session.Plan.Laps);

        protected override void Winner(VisualElement parent) =>
            Hero(parent,App.Racers,"You’re ready to race.",App.Racers[0].Name + " · your lap",Words.Time(App.Race.Session.Race.Cars[0].State.LapTimes[0]));

        protected override void Table(VisualElement parent)
        {
            var words = Paragraph(parent,Coach.Done,F.Short ? 15 : 17,Look.Soft);
            words.style.flexShrink = 0;
            // It leads to the buttons.
            words.style.marginTop = StyleKeyword.Auto;
            words.style.marginBottom = 14;
            words.style.paddingTop = 8;
            Item(UiKind.Text,words,Coach.Done);
        }

        protected override void Next(VisualElement parent) =>
            Again(parent,"restart","Try again","Try the tutorial again",App.OpenTutorial,"Solo Race","Solo Race",() => App.GoSetup(GameMode.SoloRace));
    }
}
