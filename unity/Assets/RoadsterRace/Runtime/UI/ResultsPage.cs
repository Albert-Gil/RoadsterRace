using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>UX-14.3: who won, the table, what next. White is first place, the red edge is the player.</summary>
    public sealed class ResultsPage : Page
    {
        private readonly struct Row
        {
            public readonly int Car, Rank, Hundredths;
            public readonly double[] Laps;
            public Row(int car, int rank, int hundredths, double[] laps) { Car = car; Rank = rank; Hundredths = hundredths; Laps = laps; }
        }

        /// <summary>
        /// The page ignores touches that begin in its first moments: a thumb still taps a pad as the race ends, and Restart lies where the
        /// pads were (OI-26, Q267 A).
        /// </summary>
        private const float DeafSeconds = .5f;

        private int _tab, _updates;
        private float _shown = -1;
        private Row[] _rows;

        public override string Name => "results";
        public bool Deaf => _shown < 0 || Time.unscaledTime-_shown < DeafSeconds;

        /// <summary>The time counts from the first frame after the page was built, so a slow one takes nothing from it.</summary>
        public override void Update()
        {
            if (_shown < 0 && _updates++ > 0) _shown = Time.unscaledTime;
        }

        protected override void Build()
        {
            // Before any button hears of it. What counts is when the touch begins, not when it is lifted.
            View.RegisterCallback<PointerDownEvent>(down => { if (Deaf) down.StopImmediatePropagation(); },TrickleDown.TrickleDown);
            var session = App.Race.Session;
            var cars = session.Race.Cars;
            var times = cars.Select(car => (int)RaceStandings.Hundredths(car.State.FinishTime ?? car.State.Time)).ToArray();
            _rows = times.Select((time,i) => new Row(i,1+times.Count(other => other < time),time,cars[i].State.LapTimes)).OrderBy(row => row.Rank).ThenBy(row => row.Car).ToArray();
            string over = Venue.Newport.Name + " · " + Words.Laps(session.Plan.Laps);
            if (F.Landscape)
            {
                float gap = F.Short ? 18 : 24, wide = F.Width-F.Left-F.Right-gap;
                Inside(true,gap);
                var hero = Box(Safe,false,8);
                hero.style.width = wide*(F.Short ? .41f : .43f);
                hero.style.flexShrink = 0;
                Band(hero,"Results",over).style.marginRight = StyleKeyword.Auto;
                Winner(hero);
                var rows = Box(Safe,false,F.Short ? 7 : 9);
                rows.Fill();
                var top = Box(rows,true,Look.Gap);
                top.style.flexShrink = 0;
                Tabs(top).Fill();
                HomeButton(top);
                Table(rows);
                Next(rows);
                return;
            }
            Inside(false,F.Short ? 8 : 10);
            var head = Head(Safe);
            Band(head,"Results",over);
            HomeButton(head);
            Winner(Safe);
            Tabs(Safe).style.flexShrink = 0;
            Table(Safe);
            Next(Safe);
        }

        private void Winner(VisualElement parent)
        {
            var winners = _rows.Where(row => row.Rank == 1).ToArray();
            var first = App.Racers[winners[0].Car];
            var winner = Box(parent);
            winner.Fill();
            bool land = F.Landscape;
            var podium = Podium(winner,first.Paint,winners.Length > 1 ? "" : "1",74,18,400,460,land ? 14 : 0,land ? 20 : F.Right,land);
            podium.style.marginLeft = -F.Left;
            podium.style.marginRight = land ? -12 : -F.Right;
            podium.style.marginTop = BandHeight-HeadRow-(land || F.Short ? 8 : 10);
            string text = winners.Length > 1 ? "A shared victory." : first.Name + " takes it.";
            var words = Display(winner,text,F.Grown(F.Short ? 30 : Look.Title,1.1f));
            words.style.marginTop = 4;
            words.style.flexShrink = 0;
            words.style.overflow = Overflow.Hidden;
            words.style.textOverflow = TextOverflow.Ellipsis;
            Item(UiKind.Text,words,text);
        }

        private VisualElement Tabs(VisualElement parent)
        {
            var names = new[] { "Result","Lap times" };
            return Choice(parent,names,names,() => _tab,tab => { _tab = tab; App.Repaint(); },44,F.Grown(15,1.2f));
        }

        private void Table(VisualElement parent)
        {
            var list = List(parent);
            if (_tab == 0) foreach (var row in _rows) Standing(list,row); else Laps(list);
            EndList();
            if (_tab == 0) return;
            var legend = Box(parent,true,7);
            legend.style.alignItems = Align.Center;
            legend.style.flexShrink = 0;
            var mark = Box(legend);
            mark.style.width = 16; mark.style.height = 12;
            mark.style.backgroundColor = Look.White;
            mark.Border(0,Color.clear,2);
            Caption(legend,"Fastest lap of the race");
        }

        private void Standing(VisualElement list, Row row)
        {
            var racer = App.Racers[row.Car];
            bool first = row.Rank == 1, tie = _rows.Count(other => other.Rank == row.Rank) > 1;
            Color ink = first ? Look.Ink : Look.Text, small = first ? Look.InkSoft : Look.Muted;
            var place = Box(list,true,10);
            place.style.height = F.Short ? 46 : F.Landscape ? 50 : 54;
            place.style.flexShrink = 0;
            place.style.alignItems = Align.Center;
            place.style.paddingLeft = 12; place.style.paddingRight = 14;
            place.style.backgroundColor = first ? Look.White : Look.Panel;
            place.Border(0,Color.clear,6);
            if (row.Car == 0) { place.style.borderLeftWidth = 6; place.style.borderLeftColor = Look.Red; place.style.paddingLeft = 6; }
            if (row.Car != _rows[0].Car) place.style.marginTop = 5;
            var rank = Display(place,row.Rank + (tie ? "=" : ""),F.Grown(28,1.1f),ink);
            rank.style.width = 34; rank.style.flexShrink = 0;
            rank.style.unityTextAlign = TextAnchor.UpperCenter;
            Chip(place,row.Car+1,racer.Paint);
            Write(place,racer.Name,F.Grown(17,1.2f),ink).Cut();
            if (racer.Cpu)
            {
                var cpu = Caption(place,"CPU",small,11,1.2f);
                cpu.Border(1,small,3);
                cpu.style.paddingLeft = cpu.style.paddingRight = 4;
                cpu.style.height = StyleKeyword.Auto;
                cpu.style.flexShrink = 0;
            }
            var end = Box(place);
            end.style.marginLeft = StyleKeyword.Auto;
            end.style.flexShrink = 0;
            end.style.alignItems = Align.FlexEnd;
            string time = Words.Time(row.Hundredths/100.0), gap = first ? tie ? "Shared 1st" : "Winner" : "+" + Two(row.Hundredths-_rows[0].Hundredths) + " s";
            Display(end,time,F.Grown(23,1.15f),ink);
            Caption(end,gap,small,Look.Caption,F.Short ? 1.1f : 1.25f);
            Item(UiKind.Text,place,Words.Place(row.Rank) + (tie ? ", shared" : "") + ", " + racer.Name + (racer.Cpu ? ", CPU" : ""),null,() => time + ", " + gap);
        }

        private static string Two(int hundredths) => hundredths/100 + "." + (hundredths%100).ToString("00");

        private void Laps(VisualElement list)
        {
            var cars = _rows.OrderBy(row => row.Car).ToArray();
            double best = cars.SelectMany(car => car.Laps).DefaultIfEmpty(0).Min();
            VisualElement Line(Color? back)
            {
                var line = Box(list,true);
                line.style.alignItems = Align.Center;
                line.style.flexShrink = 0;
                line.Border(0,Color.clear,4);
                if (back.HasValue) { line.style.backgroundColor = back.Value; line.style.marginTop = 3; line.style.height = F.Short ? 30 : F.Landscape ? 32 : F.Grown(36,1.1f); }
                return line;
            }
            void Cell(VisualElement line, VisualElement cell) { cell.Fill(); cell.Centred(); line.Add(cell); }
            var top = Line(null);
            var corner = Caption(top,"Lap",null,Look.Caption,1.15f);
            corner.style.width = 34;
            corner.style.unityTextAlign = TextAnchor.UpperCenter;
            foreach (var car in cars)
            {
                var cell = new VisualElement { pickingMode = PickingMode.Ignore };
                Chip(cell,car.Car+1,App.Racers[car.Car].Paint);
                var name = Caption(cell,App.Racers[car.Car].Name,null,Look.Caption,1.15f).Cut();
                name.style.maxWidth = Length.Percent(96);
                name.style.marginTop = 2;
                Cell(top,cell);
            }
            int laps = cars.Max(car => car.Laps.Length);
            for (int lap = 0; lap < laps; lap++)
            {
                var line = Line(Look.Panel);
                var number = Display(line,(lap+1).ToString(),F.Grown(20,1.1f));
                number.style.width = 34;
                number.style.unityTextAlign = TextAnchor.UpperCenter;
                var said = new List<string>();
                foreach (var car in cars)
                {
                    string time = lap < car.Laps.Length ? Words.Time(car.Laps[lap]) : "–";
                    bool fastest = lap < car.Laps.Length && Words.Time(best) == time;
                    var cell = new VisualElement { pickingMode = PickingMode.Ignore };
                    if (fastest) { cell.style.backgroundColor = Look.White; cell.Border(0,Color.clear,4); }
                    cell.style.alignSelf = Align.Stretch;
                    Write(cell,time,F.Grown(15,1.12f),fastest ? Look.Ink : Look.Text);
                    Cell(line,cell);
                    said.Add(App.Racers[car.Car].Name + " " + time + (fastest ? ", fastest lap" : ""));
                }
                Item(UiKind.Text,line,"Lap " + (lap+1) + ": " + string.Join("; ",said));
            }
        }

        private void Next(VisualElement parent)
        {
            var next = Box(parent,true);
            next.style.flexShrink = 0;
            if (F.Landscape) { next.style.marginTop = StyleKeyword.Auto; next.style.paddingTop = F.Short ? 7 : 9; }
            float high = F.Short ? 54 : Look.Main;
            Func<bool> free = () => !App.Race.Preparing;
            var draw = Plate(next,"Draw new lines","Draw new lines",App.BeginDrawing,high,F.Grown(F.Short || F.Width < 400 ? 19 : 22,1.08f),true,"draw",null,free);
            draw.style.width = Length.Percent(43);
            draw.style.flexShrink = 0;
            draw.style.paddingRight = 14;
            var label = draw.Q<Label>();
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.height = StyleKeyword.Auto;
            label.style.flexShrink = 1;
            var main = Main(next,"Restart","Restart with the same lines",() => { App.Race.Restart(); App.Refresh(); },high,F.Grown(F.Short ? 28 : 32,1.08f),free);
            main.Fill();
            main.style.marginLeft = -9;
        }
    }
}
