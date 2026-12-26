using System;
using System.Linq;
using RoadsterRace.Core.Computer;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Game.Saves;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>UX-14.2 race setup for Solo Race: one screen without scrolling. The start button never moves.</summary>
    public sealed class SetupPage : Page
    {
        private static readonly string[] Levels = { "Easy", "Normal", "Hard" }, Views = { "Auto", "By sector", "Whole circuit" };
        private float _gap;
        private int _number;

        public override string Name => "setup";

        protected override void Build()
        {
            _number = 0;
            _gap = F.Large ? F.Short ? 5 : 9 : 12;
            if (F.Landscape) Sideways(); else Upright();
        }

        private void Upright()
        {
            Inside(false,_gap);
            var hero = Box(Safe,false,F.Short && !F.Large ? 13 : 20);
            hero.Fill();
            var art = Art(hero);
            art.Place(-F.Left,60,-F.Right,0);
            var head = Head(hero);
            Band(head,"Solo race","Race setup");
            Tools(head);
            Circuit(hero);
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
            Band(hero,"Solo race","Race setup").style.marginRight = 22;
            Circuit(hero);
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
            var picture = Put(art,new Picture(Load("circuit-" + Venue.Newport.Id)));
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

        private void Circuit(VisualElement parent)
        {
            var venue = Venue.Newport;
            var box = Box(parent);
            box.Fill();
            var tag = Box(box);
            tag.style.alignSelf = Align.FlexStart;
            tag.style.marginTop = -3;
            tag.style.marginLeft = -8;
            tag.Padded(3,8);
            tag.Border(0,Color.clear,4);
            tag.style.backgroundColor = Look.Dark(.72f);
            Section(tag,++_number,"Circuit");
            var words = Box(box);
            words.style.marginTop = StyleKeyword.Auto;
            Display(words,venue.Name,F.Grown(F.Short ? 32 : Look.Title,1.15f));
            Caption(words,venue.Facts,Look.Soft,15,1.25f).style.marginTop = 3;
            Item(UiKind.Text,words,venue.Spoken);
        }

        private void Rows(VisualElement parent)
        {
            var race = App.Settings.Race;
            float high = F.Short ? 44 : Look.Choice, size = F.Grown(15,1.2f);
            Field(parent,"Rivals","Apex, Vector and Pulse, all CPU",box => Choice(box,Levels,Levels.Select(l => l + " computer rivals").ToArray(),
                () => (int)App.Settings.Difficulty,i => App.Settings.Difficulty = (Difficulty)i,high,size));
            Field(parent,"Laps","You draw one line for all laps",box => Choice(box,Enumerable.Range(1,RacePreferences.MaxLaps).Select(n => n.ToString()).ToArray(),
                Enumerable.Range(1,RacePreferences.MaxLaps).Select(Words.Laps).ToArray(),() => race.Laps-1,i => { race.Laps = i+1; App.Settings.SaveRace(); },high,F.Grown(24,1.2f),true));
            var modes = new[] { DrawingMode.Auto,DrawingMode.Sectors,DrawingMode.Whole };
            Field(parent,"Drawing view",null,box => Choice(box,Views,Views.Select(v => "Drawing view: " + v).ToArray(),
                () => Array.IndexOf(modes,race.DrawingMode),i => { race.DrawingMode = modes[i]; App.Settings.SaveRace(); },high,size));
            Field(parent,"Driver",null,Driver);
            var start = Main(parent,"Start","Start",App.StartRace,F.Landscape ? F.Short ? 50 : 60 : (float?)null);
            if (F.Landscape) start.style.marginTop = StyleKeyword.Auto;
        }

        private void Field(VisualElement parent, string name, string note, Action<VisualElement> control)
        {
            var field = Box(parent,F.Landscape,F.Landscape ? 0 : F.Large ? F.Short ? 2 : 4 : 6);
            var label = Box(field);
            if (F.Landscape)
            {
                field.style.alignItems = Align.Center;
                label.style.width = F.Short ? F.Grown(122,1.08f) : F.Grown(134,1.15f);
                label.style.flexShrink = 0;
                note = null;
            }
            Section(label,++_number,name,note);
            var box = Box(field);
            if (F.Landscape) box.Fill();
            control(box);
        }

        private void Driver(VisualElement parent)
        {
            var driver = App.Settings.Race.Drivers[0];
            var paint = Paint.Of(driver.Paint);
            bool land = F.Landscape;
            var card = Pressable(parent,driver.Name + ", " + paint.Name + ". Change driver",App.OpenGarage,null);
            card.style.height = land ? F.Short ? 46 : 52 : F.Short ? 52 : 68;
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Center;
            card.style.paddingLeft = land ? 12 : 8;
            card.style.overflow = Overflow.Hidden;
            card.Border(0,Color.clear,6);
            var back = Put(card,new Shape((pen,r) =>
            {
                if (card.Held) Draw.Fill(pen,r,Look.SteelHigh);
                else Draw.Shade(pen,r,true,(0,Look.Steel),(.3f,Look.Steel),(1,Look.Mix(Look.Steel,paint.Color,.62f)));
            }));
            back.Place(0,0,0,0);
            card.Changed = back.MarkDirtyRepaint;
            Chip(card,1,paint,30,F.Short && land ? 22 : 26,F.Short && land ? 16 : 18);
            var words = Box(card);
            words.Fill();
            bool tight = land && F.Short && F.Large;
            words.style.marginLeft = tight ? 8 : 12;
            float car = land ? 104 : F.Short ? 108 : 150;
            words.style.marginRight = tight ? car : car+12;
            Write(words,driver.Name,F.Grown(18,1.25f)).Cut();
            if (!(F.Large && F.Short)) Caption(words,paint.Name).Cut();
            var picture = Box(card);
            picture.Place(null,land || F.Short ? 0 : -3,land ? 8 : 6,null);
            picture.style.width = car;
            picture.style.height = car/2;
            picture.style.backgroundImage = new StyleBackground(Load("car-" + paint.Picture));
        }
    }
}
