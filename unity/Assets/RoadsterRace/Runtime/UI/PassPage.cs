using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>What the two screens between the lines and the race have in common (UX-14.8).</summary>
    public abstract class TurnPage : Page
    {
        private static readonly string[] Stages = { "Draw","Corners","Race" };

        /// <summary>The stages of the race in small: a tick for what is done, red for what is now. Not a control.</summary>
        protected void StageBar(VisualElement parent, int now)
        {
            var bar = Box(parent,true,5);
            bar.style.flexShrink = 0;
            for (int i = 0; i < Stages.Length; i++)
            {
                bool done = i < now, here = i == now;
                var stage = Box(bar,false,4);
                stage.Fill();
                var line = Put(stage,new Shape((pen,r) => Draw.Fill(pen,done ? Look.White : here ? Look.Red : Look.SteelHigh,Draw.Slanted(r,2))));
                line.style.height = 6;
                var words = Box(stage,true,4);
                words.style.alignItems = Align.Center;
                if (done) Icon(words,"check",16,Look.White);
                Caption(words,Stages[i],done || here ? Look.Text : Look.Muted,14,1.25f);
            }
            Item(UiKind.Text,bar,"Stage " + (now+1) + " of 3: " + Stages[now]);
        }
    }

    /// <summary>
    /// Between two drivers: who gets the phone, who has drawn already, and which corner is his. It covers the course, so nobody sees the
    /// line of the driver before.
    /// </summary>
    public sealed class PassPage : TurnPage
    {
        public override string Name => "pass";

        protected override void Build()
        {
            bool land = F.Landscape;
            var racers = App.Racers;
            int seat = App.Turns.Turn;
            var next = racers[seat];
            string number = (seat+1).ToString();
            // Beside the car there is little height, above all with large text.
            bool tight = land && (F.Short || F.Large);
            float gap = tight ? 6 : land ? 10 : 12, wide = F.Width*.56f;
            var podium = land
                ? Podium(View,next.Paint,number,F.Short ? 72 : 112,F.Short ? 6 : 26,F.Height,420,wide*.08f,wide*.17f,true)
                : Podium(View,next.Paint,number,F.Short ? 72 : 96,F.Short ? 6 : 26,F.Height,420,0,F.Right);
            Inside();
            var head = Head(Safe);
            var tour = App.Race.Tour.Active;
            if (tour == null) RaceBand(head); else Band(head,App.Venue.Name,"Custom Tour · race " + (tour.Round+1) + " of " + tour.Series.Rounds.Count);
            HomeButton(head);
            Box(Safe).Fill();
            var side = Box(Safe,false,gap);
            side.style.flexShrink = 0;
            if (land)
            {
                podium.Place(0,0,null,0);
                podium.style.width = wide;
                side.style.width = Length.Percent(48);
                side.style.alignSelf = Align.FlexEnd;
            }
            else
            {
                podium.Place(0,0,0,null);
                side.RegisterCallback<GeometryChangedEvent>(_ => podium.style.height = F.Top+side.layout.y-12);
            }
            StageBar(side,0);

            string title = "Pass to " + next.Name;
            int longest = 1;
            foreach (string word in title.Split(' ')) longest = Mathf.Max(longest,word.Length);
            float room = land ? (F.Width-F.Left-F.Right)*.48f : F.Width-F.Left-F.Right;
            // Two lines if need be, but no word wider than the page.
            var name = Display(side,title + ".",Mathf.Min(F.Grown(F.Short ? land ? 28 : 32 : Look.Title,1.1f),room/((longest+1)*.68f)));
            name.style.height = StyleKeyword.Auto;
            name.style.whiteSpace = WhiteSpace.Normal;
            Item(UiKind.Header,name,title);
            string line = "The previous line is hidden. Draw yours, then take the " + Words.Corner(seat) + " corner.";
            var words = Paragraph(side,line,Look.Body,Look.Soft);
            words.style.fontSize = tight ? F.Grown(15,1.15f) : F.Grown(Look.Body,F.Short ? 1.15f : UiFrame.LargestText);
            Item(UiKind.Text,words,line);

            var turns = Box(side,true,6);
            turns.style.flexShrink = 0;
            for (int i = 0; i < App.Turns.Humans; i++)
            {
                bool done = i < seat, now = i == seat;
                var turn = Box(turns,true,7);
                turn.Fill(now ? 1.7f : 1);
                turn.style.height = F.Large && tight ? 34 : 40;
                turn.style.alignItems = Align.Center;
                turn.style.paddingLeft = turn.style.paddingRight = 8;
                turn.style.backgroundColor = Look.Panel;
                turn.Border(now ? 2 : 0,Look.White,4);
                Chip(turn,i+1,racers[i].Paint);
                if (now) Caption(turn,"Now",Look.Text,Look.Caption,1.25f);
                if (done) Icon(turn,"check",18).style.marginLeft = StyleKeyword.Auto;
                Item(UiKind.Text,turn,"Player " + (i+1) + ", " + racers[i].Name + ": " + (done ? "line locked in" : now ? "draws now" : "waits"));
            }
            Main(side,"Draw now","Draw now",App.BeginDrawing);
        }
    }
}
