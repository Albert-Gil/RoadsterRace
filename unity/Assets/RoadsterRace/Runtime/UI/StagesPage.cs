using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Host;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.Tournaments;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// UX-14.8: what happens after Start, one line per stage. For one player it goes on by itself after three seconds, unless a screen
    /// reader is on. With several it waits for a tap, because the phone first has to reach the first driver.
    /// </summary>
    public sealed class StagesPage : Page
    {
        public const float Seconds = 3;
        private const float SlideSeconds = .35f, Stagger = .1f, InkFrom = .3f, InkSeconds = 1.5f;
        private float _opened = -1;
        private bool _gone;
        private VisualElement _main, _lap;
        private readonly List<VisualElement> _steps = new List<VisualElement>();

        public override string Name => "stages";
        private float Since => Time.unscaledTime-_opened;
        private bool Friends => App.Humans > 1;
        /// <summary>The tournament whose next race this is, or null.</summary>
        private Tournament Tour => App.Race.Tour.Active;
        private bool Clock => App.Mode == GameMode.TimeTrial;
        private bool Learning => App.Mode == GameMode.Tutorial;
        private bool Waits => ScreenReader.On || Friends || Learning || Tour != null;

        private readonly struct Stage
        {
            public readonly string Name, Line;
            public Stage(string name, string line) { Name = name; Line = line; }
        }

        protected override void Build()
        {
            if (_opened < 0) _opened = Time.unscaledTime;
            _steps.Clear();
            string laps = Words.Laps(App.Settings.Race.Laps);
            var stages = Learning
                ? new[] { new Stage("Draw a line","Your finger sets the pace."), new Stage("Thrust","A burst of speed."), new Stage("Hop","A leap over a rival.") }
                : Friends
                ? new[] { new Stage("Draw your lines","One at a time, " + App.Racers[0].Name + " first."), new Stage("Take your corner","One corner for each driver."), new Stage("Race",laps + ", all together.") }
                : new[] { new Stage("Draw your line","One lap. Your finger sets the pace."), Clock ? new Stage("Race the clock",laps + ". The fastest one counts.") : new Stage("Race",laps + " against three CPU drivers.") };
            int count = stages.Length;
            float foot = F.Short ? F.Landscape ? 64 : 70 : F.Landscape ? 72 : 80;
            float wide = F.Width, high = F.Height-F.Bottom-foot, cut = F.Landscape ? 60 : 34;
            var steps = Box(View);
            steps.Place(0,0,0,null);
            steps.style.height = high;
            steps.style.overflow = Overflow.Hidden;
            // Slanted fields that overlap by their slant, less the white slash between them. The first one also holds the header.
            float extra = F.Landscape ? F.Left-12 : F.Top+(Tour != null ? 96 : 56), share = ((F.Landscape ? wide : high)+(count-1)*(cut-6)-extra)/count, from = 0;
            var fields = new VisualElement[count];
            for (int i = 0; i < count; i++)
            {
                float size = share+(i == 0 ? extra : 0), lead = i == 0 ? 0 : cut, trail = i == count-1 ? 0 : cut;
                fields[i] = Step(steps,F.Landscape ? new Rect(from,0,size,high) : new Rect(0,from,wide,size),F.Landscape
                    ? r => new[] { new Vector2(lead,0),new Vector2(r.xMax,0),new Vector2(r.xMax-trail,r.yMax),new Vector2(0,r.yMax) }
                    : r => new[] { new Vector2(0,lead),new Vector2(r.xMax,0),new Vector2(r.xMax,r.yMax-trail),new Vector2(0,r.yMax) },i == count-1);
                from += size-cut+6;
            }
            // Room for the words under the pictures of a phone on its side.
            float text = F.Large && F.Short ? 140 : 108;
            _lap = Put(fields[0],new Shape(Lap));
            if (F.Landscape) _lap.Place(F.Left,F.Top+60,60,text+4);
            else if (count > 2) { _lap.Place(null,extra,8,44); _lap.style.width = wide*.38f; }
            else { _lap.Place(null,extra+8,8,F.Short ? 132 : 126); _lap.style.width = wide*.88f; }
            if (Friends) Corners(fields[1],text);
            if (Learning) { Button(fields[1],text,Ability.Thrust); Button(fields[2],text,Ability.Hop); }
            else Grid(fields[count-1],cut);
            // The left end of the floor reaches past the slanted edge.
            if (F.Landscape) for (int i = count-2; i >= 0; i--) fields[i].BringToFront();
            Inside();
            var head = Head(Safe);
            if (Tour == null) RaceBand(head,Learning ? (Action)null : App.Back); else Band(head,App.Venue.Name,"Custom Tour · race " + (Tour.Round+1) + " of " + Tour.Series.Rounds.Count);
            HomeButton(head);
            if (Tour != null)
            {
                var strip = Rounds(Safe,Tour,Tour.Round,"now");
                if (!F.Landscape) strip.style.marginTop = 12;
                else
                {
                    strip.Place(null,8,54,null);
                    strip.style.width = Length.Percent(42);
                }
                // It may cover the drawn lap: this is rare, and it matters more.
                if (App.Race.Tour.SaveFailed)
                {
                    var notice = Notice(Safe,"Progress could not be saved. Keep the app open.");
                    notice.style.marginTop = 12;
                    if (F.Landscape) notice.style.width = Length.Percent(46);
                }
            }
            for (int i = 0; i < count; i++)
            {
                bool end = i == count-1;
                if (F.Landscape) Say(fields[i],i+1,stages[i],count,i == 0 ? F.Left+4 : 24,end ? F.Right+4 : i == 0 ? 66 : 60,12);
                else Say(fields[i],i+1,stages[i],count,F.Left+4,F.Right+4,end ? 16 : cut+4);
            }
            string go = Learning ? "Start tutorial" : "Draw now";
            var main = Main(Safe,go,go,() => _gone = true,null,null,null,() => Waits ? 1 : Mathf.Clamp01(Since/Seconds));
            main.style.marginTop = StyleKeyword.Auto;
            _main = main;
            Move();
        }

        private Color Own(float share) => Look.Mix(Look.Night,App.Racers[0].Paint.Color,share);

        private VisualElement Step(VisualElement parent, Rect r, Func<Rect,Vector2[]> shape, bool last)
        {
            var step = new Shape((pen,area) =>
            {
                Draw.Studio(pen,area,shape(area),last ? Own(.30f) : Look.Hex(0x1d2935),last ? Own(.62f) : Look.Hex(0x2f4152),last ? .07f : .05f);
                if (last) return;
                // The white slash of the logo along the edge to the next stage.
                var p = shape(area);
                if (F.Landscape) Draw.Fill(pen,Look.White,p[1],p[1]+new Vector2(7,0),p[2]+new Vector2(7,0),p[2]);
                else Draw.Fill(pen,Look.White,p[2],p[2]+new Vector2(0,60),p[3]+new Vector2(0,60),p[3]);
            });
            step.Place(r.x,r.y,null,null);
            step.style.width = r.width;
            step.style.height = r.height;
            parent.Add(step);
            _steps.Add(step);
            return step;
        }

        private void Say(VisualElement step, int number, Stage stage, int count, float left, float right, float bottom)
        {
            var say = Box(step,false,5);
            say.Place(left,null,right,bottom);
            say.style.alignItems = Align.FlexStart;
            var tag = new Shape((pen,r) => Draw.Fill(pen,number == 1 ? Look.Red : Look.Hex(0x4a5c6d),Draw.Slanted(r,6)));
            tag.style.paddingLeft = 12; tag.style.paddingRight = 14; tag.style.paddingTop = 4; tag.style.paddingBottom = 5;
            say.Add(tag);
            Display(tag,"Stage " + number,F.Grown(18,1.15f));
            // Of three all are as large as the longest name allows, upright beside the picture of the phone.
            float wide = step.style.width.value.value;
            Display(say,stage.Name,count == 2 ? F.Grown(F.Landscape ? 42 : 50,1.1f)
                : F.Landscape ? Fitted(Longest,F.Grown(30,1.08f),wide-84)
                : Fitted(Longest,F.Grown(F.Width*.081f,1.1f),wide-left-F.Right-20-PhoneWide(_steps[1].style.height.value.value)));
            var words = Write(say,Broken(stage.Line),F.Grown(16,1.25f),null,1.2f);
            words.style.height = StyleKeyword.Auto;
            words.style.whiteSpace = WhiteSpace.Normal;
            if (number > 1 || count > 2) words.style.maxWidth = F.Grown(16,1.25f)*12.5f;
            Item(UiKind.Text,say,"Stage " + number + " of " + count + ": " + stage.Name + ". " + stage.Line);
        }

        /// <summary>A line wraps between its words; a name that is one very long word is shortened to fit.</summary>
        private static string Broken(string line)
        {
            const int most = 12;
            var words = line.Split(' ');
            for (int i = 0; i < words.Length; i++) if (words[i].Length > most) words[i] = words[i].Substring(0,most-1) + "…";
            return string.Join(" ",words);
        }

        /// <summary>The button of the race that this step is about, larger than life.</summary>
        private void Button(VisualElement step, float text, Ability ability)
        {
            float w = step.style.width.value.value, h = step.style.height.value.value, size = ability == Ability.Thrust ? PadView.ThrustSize : PadView.HopSize;
            float room = F.Landscape ? h-text-40 : h-70, large = Mathf.Clamp(room/PadView.ThrustSize,1,1.6f);
            var pad = new PadView(ability == Ability.Thrust,App.Racers[0].Paint,"P1");
            pad.Show("Ready",true);
            if (F.Landscape) pad.Place(w/2+8-size/2,20+room/2-size/2,null,null);
            else pad.Place(null,16+room/2-size/2,F.Right+24+PadView.ThrustSize*large/2-size/2,null);
            pad.style.scale = new Scale(new Vector3(large,large,1));
            step.Add(pad);
        }

        private const string Longest = "Take your corner";
        private static float PhoneWide(float step) => (step-60)*.62f;

        /// <summary>The phone from above, with a pad for every driver.</summary>
        private void Corners(VisualElement step, float text)
        {
            float w = step.style.width.value.value, h = step.style.height.value.value, high, wide;
            var phone = Box(step);
            if (F.Landscape)
            {
                float top = Tour != null ? 64 : 24;
                wide = Mathf.Min(w-116,(h-text-top-10)*1.7f);
                high = wide/1.7f;
                // Clear of the header, which is widest with large text on a small phone.
                phone.Place(w/2+(F.Short ? 22 : 12)-wide/2,top,null,null);
            }
            else
            {
                high = h-60;
                wide = PhoneWide(h);
                phone.Place(null,16,F.Right+14,null);
            }
            phone.style.width = wide;
            phone.style.height = high;
            phone.style.backgroundColor = Look.Night;
            phone.Border(3,Look.Soft,14);
            var course = Put(phone,new Shape((pen,r) => Course(pen,r,!F.Landscape,F.Landscape ? .6f : .74f)));
            course.Place(0,0,0,0);
            float size = F.Landscape ? high*.42f : wide*.38f;
            for (int seat = 0; seat < App.Humans; seat++)
            {
                var paint = App.Racers[seat].Paint;
                var pad = new Shape((pen,r) => Draw.Circle(pen,r.center,r.width/2-1,paint.Color,Color.white,2));
                bool right = Seats.IsRight(seat), top = Seats.IsOpposite(seat);
                pad.Place(right ? null : 4,top ? 4 : (float?)null,right ? 4 : (float?)null,top ? null : 4);
                pad.style.width = pad.style.height = size;
                pad.Centred();
                // The far side reads it from there.
                if (top) pad.style.rotate = new Rotate(180);
                phone.Add(pad);
                Display(pad,(seat+1).ToString(),17,paint.On);
            }
        }

        // The circuit as a thin line in the middle, lengthwise.
        private void Course(Painter2D pen, Rect r, bool turned, float share)
        {
            var path = App.Venue.Outline.Select(p => turned ? new Vector2(-p.y,p.x) : p).ToArray();
            Vector2 low = path[0], high = path[0];
            foreach (var p in path) { low = Vector2.Min(low,p); high = Vector2.Max(high,p); }
            float scale = Mathf.Min(r.width*share/(high.x-low.x),r.height*share/(high.y-low.y));
            pen.BeginPath();
            for (int i = 0; i < path.Length; i++)
            {
                var at = r.center+(path[i]-(low+high)/2)*scale;
                if (i == 0) pen.MoveTo(at); else pen.LineTo(at);
            }
            pen.ClosePath();
            pen.lineJoin = LineJoin.Round;
            pen.lineWidth = 4;
            pen.strokeColor = Look.Light(.45f,.05f);
            pen.Stroke();
        }

        // The cars on the start line, the player's in front.
        private void Grid(VisualElement step, float cut)
        {
            float w = step.style.width.value.value, h = step.style.height.value.value, floor = h*(F.Landscape ? .58f : .46f);
            var ground = Put(step,new Shape((pen,r) => Draw.Floor(pen,r,r.height*(F.Landscape ? .06f : .08f))));
            ground.Place(0,null,0,0);
            ground.style.height = floor;
            var places = F.Landscape
                ? new[] { (.66f,.78f,.05f,.30f), (.48f,.56f,.44f,.46f), (.42f,.48f,.06f,.57f), (.36f,.42f,.38f,.63f) }
                : new[] { (.66f,1.18f,.02f,.07f), (.48f,.84f,.40f,.33f), (.42f,.74f,.04f,.45f), (.36f,.64f,.34f,.55f) };
            // Under the numbers of the races there is room for two. In a Time Trial the other car is the ghost.
            int cars = Clock ? 2 : Math.Min(F.Landscape && Tour != null ? 2 : places.Length,App.Racers.Length);
            if (Clock) places = F.Landscape ? new[] { places[0],(.60f,1.08f,.22f,.44f) } : new[] { (.66f,1.18f,.02f,.24f),(.60f,1.08f,.22f,.44f) };
            for (int i = cars-1; i >= 0; i--)
            {
                var (share,most,right,bottom) = places[i];
                bool ghost = Clock && i > 0;
                var car = Box(step);
                if (ghost) car.style.opacity = .5f;
                car.Place(null,null,right*w,bottom*h);
                float wide = Mathf.Min(share*w,most*h);
                car.style.width = wide;
                car.style.height = wide/2;
                car.style.backgroundImage = new StyleBackground(Load("car-" + (ghost ? Paint.Of("steel") : App.Racers[i].Paint).Picture));
            }
            var shade = Put(step,new Shape((pen,r) =>
            {
                var field = F.Landscape ? new[] { new Vector2(cut,0),new Vector2(r.xMax,0),r.max,new Vector2(0,r.yMax) } : new[] { new Vector2(0,cut),new Vector2(r.xMax,0),r.max,new Vector2(0,r.yMax) };
                if (F.Landscape) Draw.Shade(pen,field,r.min,new Vector2(0,r.yMax),(0,Look.Dark(0)),(.45f,Look.Dark(0)),(.76f,Look.Dark(.8f)),(1,Look.Dark(.8f)));
                else Draw.Shade(pen,field,r.min,new Vector2(r.xMax,0),(0,Look.Dark(.82f)),(.14f,Look.Dark(.82f)),(.40f,Look.Dark(.48f)),(.62f,Look.Dark(0)),(1,Look.Dark(0)));
            }));
            shade.Place(0,0,0,0);
        }

        // A lap being drawn: the road, the line so far in its pace colours, and the finger.
        private void Lap(Painter2D pen, Rect r)
        {
            var path = App.Venue.Outline;
            Vector2 low = path[0], high = path[0];
            foreach (var p in path) { low = Vector2.Min(low,p); high = Vector2.Max(high,p); }
            low -= Vector2.one*14; high += Vector2.one*14;
            var size = high-low;
            float scale = Mathf.Min(r.width/size.x,r.height/size.y);
            var shift = r.center-(low+size/2)*scale;
            Vector2 At(int i) => shift+path[i%path.Length]*scale;
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;
            foreach (var (color,width) in new[] { (Look.White,17f), (Look.Hex(0x1a222b),14f) })
            {
                pen.BeginPath();
                pen.MoveTo(At(0));
                for (int i = 1; i < path.Length; i++) pen.LineTo(At(i));
                pen.ClosePath();
                pen.strokeColor = color;
                pen.lineWidth = width*scale;
                pen.Stroke();
            }
            int end = Mathf.RoundToInt(path.Length*.74f), drawn = App.Calm ? end : Mathf.RoundToInt(end*Mathf.Clamp01((Since-InkFrom)/InkSeconds));
            pen.lineWidth = 5.5f*scale;
            for (int i = 0; i < drawn; i++)
            {
                pen.BeginPath();
                pen.MoveTo(At(i));
                pen.LineTo(At(i+1));
                pen.strokeColor = Pace(path,i);
                pen.Stroke();
            }
            Draw.Circle(pen,At(drawn),13*scale,Look.Light(.28f,.3f),Color.white,2*scale);
            Draw.Circle(pen,At(drawn),6*scale,Color.white);
        }

        private static float Turn(Vector2[] path, int i)
        {
            Vector2 a = path[Mathf.Max(0,i-2)], b = path[i], c = path[Mathf.Min(path.Length-1,i+2)];
            return Mathf.Abs(Vector2.SignedAngle(b-a,c-b))*Mathf.Deg2Rad;
        }

        private static Color Pace(Vector2[] path, int i)
        {
            float turn = (Turn(path,i)+Turn(path,Mathf.Max(0,i-1))+Turn(path,Mathf.Min(path.Length-1,i+1)))/3;
            return Look.Hex(turn > .62f ? 0xff5a4a : turn > .34f ? 0xffc247 : 0x5be36f);
        }

        private void Move()
        {
            for (int i = 0; i < _steps.Count; i++)
            {
                float left = App.Calm ? 0 : 1-Mathf.Clamp01((Since-i*Stagger)/SlideSeconds);
                _steps[i].style.translate = new Translate(Length.Percent(-100*left*left*left),0);
            }
        }

        public override void Update()
        {
            Move();
            if (Since < InkFrom+InkSeconds+.2f) _lap.MarkDirtyRepaint();
            if (!Waits) _main.MarkDirtyRepaint();
            // The circuit is usually read long before; on a slow phone the last stage waits for it.
            if (App.Circuit != null && (_gone || !Waits && Since >= Seconds)) App.BeginDrawing();
        }

        /// <summary>After a call or another app the three seconds start again.</summary>
        public override void Release() { if (!_gone) _opened = Time.unscaledTime; }
    }
}
