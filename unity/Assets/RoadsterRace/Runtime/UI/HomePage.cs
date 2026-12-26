using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>UX-14.1 Home, its first version: a painting that changes on every visit and one tile. Modes that are not built are not shown.</summary>
    public sealed class HomePage : Page
    {
        /// <summary>The file, and which height of the tall painting stays in view on a phone held sideways (0 top, 1 bottom).</summary>
        public static readonly IReadOnlyList<(string Name, float Focus)> Paintings = new[]
        {
            ("thruster-hop",.70f), ("drivers-grid",.55f), ("door-to-door",.55f), ("water-jump",.45f), ("canyon-jump",.48f),
        };

        public override string Name => "home";

        protected override void Build()
        {
            var (art,focus) = Paintings[App.Painting];
            var painting = Put(View,new Picture(Load("home-" + art),.5f,F.Landscape ? focus : .5f));
            var shade = Put(View,new Shape((pen,r) =>
            {
                if (F.Landscape) Draw.Shade(pen,r,true,(0,Look.Dark(0)),(1,Look.Night));
                else Draw.Shade(pen,r,false,(0,Look.Dark(0)),(1,Look.Dark(.82f)));
            }));
            if (F.Landscape)
            {
                painting.Place(0,0,null,0);
                painting.style.width = F.Width*.49f;
                shade.Place(F.Width*.39f,0,null,0);
                shade.style.width = F.Width*.102f;
            }
            else
            {
                painting.Place(0,0,0,0);
                shade.Place(0,F.Height*.66f,0,0);
            }
            var top = Put(View,new Shape((pen,r) => Draw.Shade(pen,r,false,(0,Look.Dark(.78f)),(.55f,Look.Dark(.45f)),(1,Look.Dark(0)))));
            top.Place(0,0,0,null);
            top.style.height = 170;

            Inside(false,F.Short ? 6 : 8);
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

            var row = Box(Safe,true);
            row.Fill();
            row.style.justifyContent = Justify.FlexEnd;
            row.style.alignItems = F.Landscape ? Align.Stretch : Align.FlexEnd;
            Tile(row,"Solo Race","vs 3 CPU","helmet","solo-" + art,App.GoSetup);
        }

        private void Tile(VisualElement parent, string name, string note, string icon, string picture, System.Action press)
        {
            var tile = Pressable(parent,name + ", " + note,press,null);
            tile.style.backgroundColor = Look.Panel;
            tile.style.overflow = Overflow.Hidden;
            tile.Border(0,Color.clear,6);
            if (F.Landscape) tile.style.width = (F.Width-F.Left-F.Right-20)*.56f;
            else { tile.style.flexGrow = 1; tile.style.height = F.Height*.209f*1.45f; }
            Put(tile,new Picture(Load(picture),.5f,.48f)).Fill();
            bool small = F.Short || F.Landscape;
            var mark = Put(tile,new Shape((pen,r) => Draw.Fill(pen,Look.Red,r.min,new Vector2(r.xMax,0),new Vector2(r.xMax-10,r.yMax),new Vector2(0,r.yMax))));
            mark.Place(0,0,null,null);
            mark.style.width = small ? 52 : 62;
            mark.style.height = small ? 38 : 46;
            mark.style.paddingRight = 8;
            mark.Centred();
            Icon(mark,icon,small ? 24 : 28);
            var words = Box(tile);
            words.style.flexShrink = 0;
            words.style.borderTopWidth = 3;
            words.style.borderTopColor = Look.Red;
            words.style.paddingLeft = F.Short ? 11 : 13;
            words.style.paddingTop = F.Short ? 6 : 9;
            words.style.paddingBottom = F.Short ? 7 : 10;
            Display(words,name,F.Short ? F.Grown(28,1.1f) : F.Grown(46,1.15f));
            Caption(words,note,Look.Soft,F.Short ? 15 : 16,F.Short ? 1.2f : 1.25f).style.marginTop = F.Short ? 1 : 3;
            tile.Changed = () => words.style.backgroundColor = tile.Held ? Look.SteelHigh : Look.Panel;
        }
    }
}
