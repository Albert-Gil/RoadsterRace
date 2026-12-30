using RoadsterRace.Game.Tournaments;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>UX-14.2 the races of a Custom Tour: how many there are, and what a place is worth.</summary>
    public sealed class RacesPage : Page
    {
        private const string Points = "1st 10 · 2nd 6 · 3rd 4 · 4th 0 points.", Rules = "Shared places share points; fresh lines every round.";

        public override string Name => "races";

        protected override void Build()
        {
            Inside(false,F.Landscape ? 10 : 14);
            var head = Head(Safe);
            Band(head,"Races",null,App.Back);
            HomeButton(head);
            var sides = Box(Safe,F.Landscape,F.Landscape ? 20 : 14);
            sides.Fill();
            var left = Box(sides,false,2);
            if (F.Landscape) left.Fill(40); else { left.style.flexShrink = 0; left.style.marginTop = 8; }
            Paragraph(left,Points,15).style.unityFontDefinition = Look.Semi;
            Paragraph(left,Rules,15,Look.Muted);
            Item(UiKind.Text,left,Points + " " + Rules);
            var right = Box(sides,false,10);
            right.Fill(60);
            Count(right);
            var list = List(right);
            list.Fill();
            for (int i = 0; i < App.Races; i++) Row(list,i+1,Venue.Newport,i > 0);
            EndList();
            Main(right,"Done","Done",App.Back,F.Landscape ? F.Short ? 48 : 60 : (float?)null);
        }

        private void Count(VisualElement parent)
        {
            var row = Box(parent,true,10);
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            var name = Write(row,"Number of races",F.Grown(Look.Body));
            name.style.marginRight = StyleKeyword.Auto;
            Item(UiKind.Text,name,"Number of races",null,() => App.Races.ToString());
            Step(row,"less","One race fewer",-1);
            var number = Display(row,App.Races.ToString(),F.Grown(Look.Head,1.15f));
            number.style.minWidth = 34;
            number.style.unityTextAlign = TextAnchor.MiddleCenter;
            Step(row,"more","One race more",1);
        }

        private void Step(VisualElement parent, string icon, string spoken, int by)
        {
            Round(parent,icon,spoken,() =>
            {
                App.Races += by;
                App.Repaint();
                ScreenReader.Say(App.Races + " races");
            },() => App.Races+by >= Tournament.MinRounds && App.Races+by <= Tournament.MaxRounds);
        }

        private void Row(VisualElement parent, int number, Venue venue, bool follows)
        {
            var row = Box(parent,true,10);
            row.style.alignItems = Align.Center;
            row.style.height = 50*Mathf.Min(F.Text,1.15f);
            row.style.marginTop = follows ? 5 : 0;
            row.style.backgroundColor = Look.Panel;
            row.style.paddingLeft = row.style.paddingRight = 12;
            row.Border(0,Color.clear,6);
            var place = Display(row,number.ToString(),F.Grown(Look.PlateText),Look.Muted);
            place.style.width = 24*Mathf.Min(F.Text,1.2f);
            place.style.unityTextAlign = TextAnchor.MiddleCenter;
            if (!F.Short && !F.Large) Thumb(row,venue,F.Landscape ? 66 : 42,F.Landscape ? 38 : 28);
            var words = Box(row);
            words.Fill();
            Write(words,venue.Name,F.Grown(Look.Body,1.2f),null,1.2f).Cut();
            if (!F.Landscape) Caption(words,venue.Facts).Cut();
            Item(UiKind.Text,row,"Race " + number + ": " + venue.Name);
        }
    }
}
