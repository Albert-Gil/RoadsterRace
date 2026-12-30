using System;
using System.Collections.Generic;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.Tournaments;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// UX-14.1 Home: a painting that changes on every visit and a tile for every mode. A saved tournament has its card above them, and
    /// discarding it asks first.
    /// </summary>
    public sealed class HomePage : Page
    {
        /// <summary>The file, and which height of the tall painting stays in view upright and sideways (0 top, 1 bottom).</summary>
        public static readonly IReadOnlyList<(string Name, float Upright, float Sideways)> Paintings = new[]
        {
            ("thruster-hop",.62f,.70f), ("drivers-grid",.47f,.55f), ("door-to-door",.45f,.55f), ("water-jump",.42f,.45f), ("canyon-jump",.42f,.48f),
        };

        private const string Stale = "The game version has changed. Your previous tournament cannot resume; start a new tour.";
        // The tiles step back while there is a tournament to go on with.
        private bool _calm;

        public override string Name => "home";

        protected override void Build()
        {
            var tour = App.Race.Tour;
            _calm = tour.Saved != null;
            var (art,upright,sideways) = Paintings[App.Painting];
            // Above a card the smallest phone shows only a strip of the painting: the one with the car.
            Put(View,new Picture(Load("home-" + art),.5f,F.Landscape ? sideways : _calm && F.Short ? .72f : upright)).Place(0,0,F.Landscape ? null : 0,F.Landscape ? 0 : F.Height*.4f);
            var shade = Put(View,new Shape((pen,r) =>
            {
                if (F.Landscape) Draw.Shade(pen,r,true,(0,Look.Dark(0)),(1,Look.Night));
                else Draw.Shade(pen,r,false,(0,Look.Dark(0)),(.6f,Look.Dark(.70f)),(1,Look.Night));
            }));
            if (F.Landscape)
            {
                View[0].style.width = F.Width*.49f;
                shade.Place(F.Width*.39f,0,null,0);
                shade.style.width = F.Width*.102f;
            }
            else
            {
                shade.Place(0,F.Height*.4f,0,null);
                shade.style.height = F.Height*.202f;
            }
            var top = Put(View,new Shape((pen,r) => Draw.Shade(pen,r,false,(0,Look.Dark(.78f)),(.55f,Look.Dark(.45f)),(1,Look.Dark(0)))));
            top.Place(0,0,0,null);
            top.style.height = 170;

            float gap = F.Short ? 6 : 8;
            Inside(false,gap);
            var head = Head(Safe);
            var brand = Box(head,true,12);
            brand.style.alignItems = Align.Center;
            brand.style.marginRight = StyleKeyword.Auto;
            var logo = Box(brand);
            logo.style.width = F.Short ? 37 : 45;
            logo.style.height = F.Short ? 28 : 34;
            logo.style.backgroundImage = new StyleBackground(Load("logo"));
            var name = Display(brand,"Roadster Race",F.Short ? 32 : 40);
            Item(UiKind.Header,name,"Roadster Race");
            Round(head,"gear","Settings",App.OpenSettings);

            var body = Box(Safe,F.Landscape,F.Landscape ? 20 : gap);
            body.Fill();
            var side = body;
            if (F.Landscape) { side = Box(body); side.Fill(44); }
            var air = Box(side);
            air.Fill();
            if (tour.Saved != null) Saved(side,tour.Saved);
            else if (tour.Incompatible) Notice(side,Stale).style.flexShrink = 0;
            var tiles = Box(body,false,gap);
            tiles.style.flexShrink = 0;
            if (F.Landscape) tiles.Fill(56);
            Tiles(tiles,gap,("Solo Race","vs 3 CPU","helmet","solo-" + art,() => App.GoSetup(GameMode.SoloRace)),
                ("Multiplayer","2–4 players","people","multi-" + art,() => App.GoSetup(GameMode.Multiplayer)));
            Tiles(tiles,gap,("Time Trial","Best lap","watch","trial-" + art,() => App.GoSetup(GameMode.TimeTrial)),
                ("Tutorial","1 guided lap","draw","tutorial-" + art,App.OpenTutorial));

            if (App.Phase != GamePhase.TourResume) return;
            var ask = Ask("Start fresh?","This removes the saved championship and its points.");
            Main(ask,"Keep it","Keep it",App.GoHome);
            Answer(ask,"Discard tournament",App.DiscardTour);
        }

        private void Tiles(VisualElement parent, float gap, params (string Name, string Note, string Icon, string Picture, Action Press)[] tiles)
        {
            var row = Box(parent,true,gap);
            if (F.Landscape) row.Fill(); else row.style.height = Mathf.Round(F.Height*.209f*(_calm ? .74f : 1));
            foreach (var tile in tiles) Tile(row,tile.Name,tile.Note,tile.Icon,tile.Picture,tile.Press);
        }

        private void Tile(VisualElement parent, string name, string note, string icon, string picture, Action press)
        {
            var tile = Pressable(parent,name + ", " + note,press,null);
            tile.Fill();
            tile.style.backgroundColor = Look.Panel;
            tile.style.overflow = Overflow.Hidden;
            tile.Border(0,Color.clear,6);
            Put(tile,new Picture(Load(picture),.5f,icon == "draw" ? .82f : .48f)).Fill();
            Color edge = _calm ? Look.SteelHigh : Look.Red;
            bool small = F.Short || F.Landscape;
            var mark = Put(tile,new Shape((pen,r) => Draw.Fill(pen,edge,r.min,new Vector2(r.xMax,0),new Vector2(r.xMax-10,r.yMax),new Vector2(0,r.yMax))));
            mark.Place(0,0,null,null);
            mark.style.width = small ? 52 : 62;
            mark.style.height = small ? 38 : 46;
            mark.style.paddingRight = 8;
            mark.Centred();
            Icon(mark,icon,small ? 24 : 28);
            var words = Box(tile);
            words.style.flexShrink = 0;
            words.style.borderTopWidth = 3;
            words.style.borderTopColor = edge;
            words.style.paddingLeft = F.Short ? 11 : 13;
            words.style.paddingTop = F.Short ? 6 : 9;
            words.style.paddingBottom = F.Short ? 7 : 10;
            float size = F.Grown(F.Short ? 28 : 34,1.1f);
            Display(words,name,F.Landscape ? size : Mathf.Min(size,F.Width*.08f));
            // No room under the name on the smallest phone; a screen reader still says it.
            if (!(_calm && F.Short && !F.Landscape)) Caption(words,note,Look.Soft,F.Short ? 15 : 16,F.Short ? 1.2f : 1.25f).style.marginTop = F.Short ? 1 : 3;
            tile.Changed = () => words.style.backgroundColor = tile.Held ? Look.SteelHigh : Look.Panel;
        }

        private void Saved(VisualElement parent, Tournament tour)
        {
            var card = Box(parent,false,8);
            card.style.flexShrink = 0;
            card.style.backgroundColor = Look.Panel;
            card.Border(0,Color.clear,6);
            card.Padded(12,14);
            int races = tour.Series.Rounds.Count, raced = tour.Round;
            string far = raced + " of " + races + " races", lead = tour.Lead();
            var top = Box(card,true,12);
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.alignItems = Align.FlexEnd;
            var title = Display(top,"Saved tournament",F.Grown(F.Short ? 20 : 21,1.2f)).Cut();
            Caption(top,far,null,Look.Caption,1.25f).style.flexShrink = 0;
            var pips = Put(card,new Shape((pen,r) =>
            {
                float wide = r.width/races;
                for (int i = 0; i < races; i++) Draw.Fill(pen,i < raced ? Look.White : i == raced ? Look.Red : Look.SteelHigh,Draw.Slanted(new Rect(i*wide,0,wide,r.height),3));
            }));
            pips.style.height = 10;
            Caption(card,lead).Cut();
            Item(UiKind.Text,top,"Saved tournament, " + far + ", " + lead);
            var actions = Box(card,true,4);
            // Little width on the smallest phone on its side.
            bool tight = F.Short && F.Landscape;
            Main(actions,"Resume","Resume tournament",App.ResumeTour,52,F.Grown(24,tight ? 1 : 1.2f)).Fill();
            var discard = Pressable(actions,"Discard tournament",App.AskDiscard,null);
            discard.style.minWidth = Look.Target;
            discard.style.height = 52;
            discard.Centred();
            discard.style.paddingLeft = discard.style.paddingRight = tight ? 6 : 12;
            Write(discard,"Discard",F.Grown(15,tight ? 1.1f : 1.25f));
        }
    }
}
