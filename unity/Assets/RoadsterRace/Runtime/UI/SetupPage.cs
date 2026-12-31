using System;
using System.Linq;
using RoadsterRace.Core.Computer;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// UX-14.2 race setup for Solo Race, Multiplayer and Time Trial: one screen without scrolling. The start button never moves. When a
    /// new tournament would replace a saved one, the question about it stands over the page.
    /// </summary>
    public sealed class SetupPage : Page
    {
        private static readonly string[] Levels = { "Easy", "Normal", "Hard" }, Views = { "Auto", "By sector", "Whole circuit" },
            Formats = { "Single race", "Tournament" }, Crews = { "2 players", "3 players", "4 players" };
        private float _gap;
        private int _number;

        private bool Trial => App.Mode == GameMode.TimeTrial;
        private bool Friends => App.Mode == GameMode.Multiplayer;
        private bool Touring => App.Touring && !Trial;

        public override string Name => "setup";

        protected override void Build()
        {
            _number = 0;
            _gap = F.Large ? F.Short ? 5 : 9 : F.Short && !F.Landscape ? 8 : 12;
            if (F.Landscape) Sideways(); else Upright();
            if (App.Phase != GamePhase.TourReplace) return;
            var ask = Ask("Continue the rivalry?","Resume your championship, or replace it with the new setup.");
            Main(ask,"Resume","Resume tournament",App.ResumeTour);
            Answer(ask,"Discard and start new",App.StartTour);
            Answer(ask,"Back",App.Return);
        }

        private void Upright()
        {
            Inside(false,_gap);
            var hero = Box(Safe,false,F.Short && !F.Large ? 13 : 20);
            hero.Fill();
            var art = Art(hero);
            art.Place(-F.Left,60,-F.Right,0);
            var head = Head(hero);
            Band(head,App.ModeName,"Race setup");
            Tools(head);
            Format(hero);
            Course(hero);
            var rows = Box(Safe,false,_gap);
            rows.style.flexShrink = 0;
            Rows(rows);
        }

        private void Sideways()
        {
            float share = F.Short ? .385f : .43f, wide = F.Width-F.Left-F.Right;
            var art = Art(View);
            art.Place(0,0,null,0);
            art.style.width = F.Left+wide*share+12;
            Inside(true,F.Large ? _gap : 24);
            var hero = Box(Safe,false,F.Large ? 16 : 12);
            hero.style.width = wide*share;
            hero.style.flexShrink = 0;
            Band(hero,App.ModeName,"Race setup").style.marginRight = 22;
            Format(hero);
            Course(hero);
            var rows = Box(Safe,false,6);
            rows.Fill();
            var tools = Box(rows,true,Look.Gap);
            tools.style.justifyContent = Justify.FlexEnd;
            Tools(tools);
            Rows(rows);
        }

        private void Tools(VisualElement parent)
        {
            Round(parent,"gear","Settings",App.OpenSettings);
            HomeButton(parent);
        }

        // The circuit's picture, darkened where the header and the name stand.
        private VisualElement Art(VisualElement parent)
        {
            bool land = F.Landscape;
            var art = Box(parent);
            var picture = Put(art,new Picture(Load("circuit-" + App.Venue.Id)));
            picture.Place(0,null,0,F.Short && !land ? 14 : 24);
            picture.style.top = Length.Percent(land ? 24 : F.Short ? 26 : 30);
            var shade = Put(art,new Shape((pen,r) =>
            {
                Draw.Shade(pen,r,false,(0,Look.Night),(land ? .25f : .31f,Look.Night),(land ? .44f : .47f,Look.Dark(.45f)),
                    (land ? .56f : .58f,Look.Dark(0)),(.84f,Look.Dark(.70f)),(.94f,Look.Night),(1,Look.Night));
                if (land) Draw.Shade(pen,r,true,(0,Look.Dark(0)),(.72f,Look.Dark(0)),(1,Look.Night));
            }));
            shade.Place(0,0,0,0);
            return art;
        }

        private void Format(VisualElement parent)
        {
            if (Trial) return;
            Field(parent,"Race format",null,box => Choice(box,Formats,Formats,() => App.Touring ? 1 : 0,i =>
            {
                App.Touring = i == 1;
                App.Repaint();
            },F.Short ? 44 : Look.Choice,F.Grown(15,1.2f)),true);
        }

        // The circuit, or the races of a tournament. Both can be changed.
        private void Course(VisualElement parent)
        {
            var venue = App.Venue;
            string races = App.Races + " races", first = "first " + venue.Name, title = Touring ? "Custom Tour" : venue.Name;
            float wide = F.Landscape ? parent.style.width.value.value : F.Width-F.Left-F.Right;
            VisualElement box = Touring ? Pressable(parent,"Races: Custom Tour, " + races + ", " + first + ". Change races",App.OpenRaces,null) : Box(parent);
            box.Fill();
            var tag = Box(box);
            tag.style.alignSelf = Align.FlexStart;
            tag.style.marginTop = -3;
            tag.style.marginLeft = -8;
            tag.Padded(3,8);
            tag.Border(0,Color.clear,4);
            tag.style.backgroundColor = Look.Dark(.72f);
            Section(tag,++_number,Touring ? "Races" : "Circuit");
            // No room for it with large text on the smallest phone.
            if (Touring && !(F.Short && F.Large && !F.Landscape))
            {
                var strip = Box(box,true);
                strip.style.marginTop = StyleKeyword.Auto;
                strip.style.marginBottom = 8;
                for (int i = 0; i < App.Races; i++) Thumb(strip,venue,Mathf.Min(62,wide/App.Races+3),30).style.marginRight = -3;
            }
            var line = Box(box,true,12);
            line.style.alignItems = Align.FlexEnd;
            if (box.childCount == 2) line.style.marginTop = StyleKeyword.Auto;
            var words = Box(line);
            words.Fill();
            // Beside it stands the plate to change the races.
            Display(words,title,Fitted(title,F.Grown(F.Short ? 32 : Look.Title,1.15f),wide-52-F.Grown(15,1.25f)*3.6f));
            Caption(words,!Touring ? venue.Facts : F.Short && F.Landscape ? races : races + " · " + first,Look.Soft,15,1.25f).Cut().style.marginTop = 3;
            if (!Touring) Item(UiKind.Text,words,venue.Spoken);
            var button = box as Press;
            void Plate(Painter2D pen, Rect r) => Draw.Fill(pen,button.Held ? Look.SteelHigh : Look.Steel,Draw.Slanted(r,r.height*Look.Slant));
            // The whole of a tournament is one button, and this is only its plate. A single race has a button for the next circuit (U3.3.5).
            VisualElement change = Touring ? Put(line,new Shape(Plate)) : button = Pressable(line,"Change circuit",App.ChangeCircuit,(_,pen,r) => Plate(pen,r));
            change.style.height = Look.Target;
            change.style.flexShrink = 0;
            change.style.paddingLeft = change.style.paddingRight = 19;
            change.Centred();
            Write(change,"Change",F.Grown(15,1.25f));
            button.Changed = change.MarkDirtyRepaint;
        }

        private void Rows(VisualElement parent)
        {
            var race = App.Settings.Race;
            float high = F.Short ? 44 : Look.Choice, size = F.Grown(15,1.2f);
            if (Trial) Field(parent,"Ghost","Race your fastest lap",box =>
            {
                var text = Switch(box,null,"Best-lap ghost",() => race.Ghost,on => { race.Ghost = on; App.Settings.SaveRace(); }).Q<Label>();
                OnRefresh(() => text.text = "Best-lap ghost " + (race.Ghost ? "on" : "off"));
            });
            else if (Friends) Field(parent,"Players","One iPhone, 2–4 drivers",box => Choice(box,F.Landscape ? Crews.Select(c => c.Substring(0,1)).ToArray() : Crews,Crews,
                () => App.Players-2,i => { App.Players = i+2; App.Repaint(); },high,size));
            else Field(parent,"Rivals","Apex, Vector and Pulse, all CPU",box => Choice(box,Levels,Levels.Select(l => l + " computer rivals").ToArray(),
                () => (int)App.Settings.Difficulty,i => App.Settings.Difficulty = (Difficulty)i,high,size));
            Field(parent,"Laps",Touring ? "In every race" : "You draw one line for all laps",box => Choice(box,Enumerable.Range(1,RacePreferences.MaxLaps).Select(n => n.ToString()).ToArray(),
                Enumerable.Range(1,RacePreferences.MaxLaps).Select(Words.Laps).ToArray(),() => race.Laps-1,i => { race.Laps = i+1; App.Settings.SaveRace(); },high,F.Grown(24,1.2f),true));
            var modes = new[] { DrawingMode.Auto,DrawingMode.Sectors,DrawingMode.Whole };
            Field(parent,"Drawing view",null,box => Choice(box,Views,Views.Select(v => "Drawing view: " + v).ToArray(),
                () => Array.IndexOf(modes,race.DrawingMode),i => { race.DrawingMode = modes[i]; App.Settings.SaveRace(); },high,size));
            if (Friends) Field(parent,"Drivers","Name and paint",Crew); else Field(parent,"Driver",null,Driver);
            string go = Touring ? "Start tournament" : "Start";
            var start = Main(parent,go,go,App.StartRace,F.Landscape ? F.Short ? 50 : 60 : F.Short ? 54 : (float?)null,Fitted(go,F.Grown(F.Short ? 28 : 32,1.1f),(F.Landscape ? F.Width*.5f : F.Width-F.Left-F.Right)-100));
            if (F.Landscape) start.style.marginTop = StyleKeyword.Auto;
        }

        // The name stands over the choice, or beside it in the rows of a phone on its side.
        private void Field(VisualElement parent, string name, string note, Action<VisualElement> control, bool over = false)
        {
            bool beside = F.Landscape && !over;
            var field = Box(parent,beside,beside ? 0 : F.Large ? F.Short ? 2 : 4 : F.Short ? 3 : 6);
            field.style.flexShrink = 0;
            var label = Box(field);
            if (beside)
            {
                field.style.alignItems = Align.Center;
                label.style.width = F.Short ? F.Grown(122,1.08f) : F.Grown(134,1.15f);
                label.style.flexShrink = 0;
                note = null;
            }
            Section(label,++_number,name,note);
            var box = Box(field);
            if (beside) box.Fill();
            control(box);
        }

        private void Driver(VisualElement parent)
        {
            var driver = App.Settings.Race.Drivers[0];
            var paint = Paint.Of(driver.Paint);
            bool land = F.Landscape;
            var card = Card(parent,driver.Name + ", " + paint.Name + ". Change driver",0,paint);
            card.style.height = land ? F.Short ? 46 : 52 : F.Short ? 52 : 68;
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Center;
            card.style.paddingLeft = land ? 12 : 8;
            Number(card,1,paint);
            var words = Box(card);
            words.Fill();
            bool tight = land && F.Short && F.Large;
            words.style.marginLeft = tight ? 8 : 12;
            float car = land ? 104 : F.Short ? 108 : 150;
            words.style.marginRight = tight ? car : car+12;
            Write(words,driver.Name,F.Grown(18,1.25f)).Cut();
            if (!(F.Large && F.Short)) Caption(words,paint.Name).Cut();
            Car(card,paint,car,land || F.Short ? 0 : -3,land ? 8 : 6);
        }

        // Several drivers share the row: the number and the name on the paint, and the car where there is room.
        private void Crew(VisualElement parent)
        {
            var row = Box(parent,true,6);
            bool land = F.Landscape, two = App.Players == 2, beside = land && two && !F.Short;
            for (int seat = 0; seat < App.Players; seat++)
            {
                var driver = App.Settings.Race.Drivers[seat];
                var paint = Paint.Of(driver.Paint);
                var card = Card(row,"Player " + (seat+1) + ": " + driver.Name + ", " + paint.Name + ". Change driver",seat,paint);
                card.Fill();
                card.style.height = land ? F.Short ? 46 : 52 : F.Short ? 56 : 84;
                card.style.justifyContent = beside ? Justify.FlexStart : Justify.SpaceBetween;
                card.style.flexDirection = beside ? FlexDirection.Row : FlexDirection.Column;
                card.style.alignItems = land ? Align.Center : Align.FlexStart;
                if (beside) card.Padded(0,10); else if (land) card.Padded(F.Short ? 2 : 4,6); else card.Padded(F.Short ? 4 : 6,8);
                if (beside) Car(card,paint,58,12,2);
                else if (!land) Car(card,paint,F.Short ? two ? 78 : 62 : two ? 128 : 94,F.Short ? two ? 0 : 3 : two ? 2 : 9,two ? 2 : F.Short ? -3 : -5);
                Number(card,seat+1,paint);
                var name = Write(card,driver.Name,F.Grown(15,1.25f),null,land && F.Short ? 1.1f : 1.3f).Cut();
                name.style.maxWidth = Length.Percent(100);
                if (beside) { name.Fill(); name.style.marginLeft = 8; name.style.marginRight = 50; }
            }
        }

        private Press Card(VisualElement parent, string spoken, int seat, Paint paint)
        {
            var card = Pressable(parent,spoken,() => App.OpenGarage(seat),null);
            card.style.overflow = Overflow.Hidden;
            card.Border(0,Color.clear,6);
            var back = Put(card,new Shape((pen,r) =>
            {
                if (card.Held) Draw.Fill(pen,r,Look.SteelHigh);
                else Draw.Shade(pen,r,true,(0,Look.Steel),(.3f,Look.Steel),(1,Look.Mix(Look.Steel,paint.Color,.62f)));
            }));
            back.Place(0,0,0,0);
            card.Changed = back.MarkDirtyRepaint;
            return card;
        }

        private void Number(VisualElement card, int number, Paint paint)
        {
            bool small = F.Short && F.Landscape;
            Chip(card,number,paint,30,small ? 22 : 26,small ? 16 : 18);
        }

        private void Car(VisualElement card, Paint paint, float width, float top, float right)
        {
            var car = Box(card);
            car.Place(null,top,right,null);
            car.style.width = width;
            car.style.height = width/2;
            car.style.backgroundImage = new StyleBackground(Load("car-" + paint.Picture));
        }
    }
}
