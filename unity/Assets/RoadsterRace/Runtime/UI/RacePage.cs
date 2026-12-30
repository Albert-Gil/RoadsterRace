using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.TimeTrial;
using RoadsterRace.Game.Tutorial;
using RoadsterRace.Runtime.App;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// A Thrust or Hop pad as it looks: full paint with a white ring when it can be used, otherwise dark with the seconds left. The
    /// touches belong to <see cref="RacePads"/>.
    /// </summary>
    internal sealed class PadView : Shape
    {
        /// <summary>Points across. Thrust is larger than on the web, where it has 73.6 (U3.3.12, Q283 A).</summary>
        public const float ThrustSize = 80, HopSize = 66;
        /// <summary>
        /// Points from the right edge of the screen to every pad, for its picture and its touches: 8 nearer to the side than the other
        /// controls, but never outside the safe area (Q263 A).
        /// </summary>
        private static float Side(UiFrame frame) => Mathf.Max(frame.Right-8,(frame.Screen.x-frame.Safe.xMax)/frame.Scale);
        public static float LeftSide(UiFrame frame) => Mathf.Max(frame.Left-8,frame.Safe.xMin/frame.Scale);

        /// <summary>Points between Thrust and Hop: above each other on a phone on its side, otherwise side by side.</summary>
        public static float Between(UiFrame frame) => frame.Landscape ? 5 : 6;

        /// <summary>
        /// The middle of a pad in points from the bottom left. Thrust is in the corner, Hop next to it. A single driver has the corner at the
        /// bottom right; several sit around the phone, counterclockwise from the bottom left.
        /// </summary>
        public static Vector2 Middle(UiFrame frame, int seat, int people, Ability ability)
        {
            bool land = frame.Landscape, right = people == 1 || Seats.IsRight(seat), top = people > 1 && Seats.IsOpposite(seat);
            float corner = ThrustSize/2, inner = ability == Ability.Thrust ? corner : ThrustSize+Between(frame)+HopSize/2;
            float x = (land ? corner : inner)+(right ? Side(frame) : LeftSide(frame));
            float y = (land ? inner : corner)+(!top ? frame.Bottom : land ? frame.Top-8 : frame.Top);
            return new Vector2(right ? frame.Width-x : x,top ? frame.Height-y : y);
        }

        /// <summary>Puts a pad in its place on the screen. At the far side it is turned, to be read from there.</summary>
        public static void Stand(VisualElement pad, UiFrame frame, int seat, int people, Ability ability)
        {
            float size = ability == Ability.Thrust ? ThrustSize : HopSize;
            var middle = Middle(frame,seat,people,ability);
            pad.Place(middle.x-size/2,frame.Height-middle.y-size/2,null,null);
            pad.style.width = pad.style.height = size;
            if (people > 1 && Seats.IsOpposite(seat)) pad.style.rotate = new Rotate(180);
        }

        private readonly TwoTone _name, _state, _seat;
        private readonly Icon _icon;
        private readonly Shades _look;
        private readonly Color _on;

        private sealed class Shades { public bool Ready; public Color Waiting, Paint; }

        /// <summary>
        /// One text in white or in a second colour. Every change of a style copies managed memory inside UI Toolkit, which a racing frame
        /// may not (Q216 A). A change of a text does not, so both colours are always there and one of them is empty.
        /// </summary>
        private sealed class TwoTone : VisualElement
        {
            private readonly Label _white, _second;
            private string _text;
            private bool _on;

            public TwoTone(string text, float size, FontDefinition font, Color second)
            {
                pickingMode = PickingMode.Ignore;
                style.height = size+1;
                style.alignSelf = Align.Stretch;
                Add(_white = Made(size,font,UnityEngine.Color.white));
                Add(_second = Made(size,font,second));
                _white.text = _text = text;
            }

            private static Label Made(float size, FontDefinition font, Color color)
            {
                var label = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
                label.Place(0,0,0,0);
                label.style.fontSize = size;
                label.style.unityFontDefinition = font;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.color = color;
                return label;
            }

            public void Set(string text, bool on)
            {
                if (ReferenceEquals(text,_text) && on == _on) return;
                (_text,_on) = (text,on);
                _white.text = on ? "" : text;
                _second.text = on ? text : "";
            }

            public void Set(string text) => Set(text,_on);
            public void Set(bool on) => Set(_text,on);
        }

        /// <summary>A small picture whose colour changes without a change of its style.</summary>
        private sealed class Icon : VisualElement
        {
            private static readonly ushort[] Triangles = { 0,1,2,2,3,0 };
            private readonly Vertex[] _corners = new Vertex[4];
            private readonly Texture2D _texture;
            private Color _color = UnityEngine.Color.white;

            public Icon(Texture2D texture)
            {
                _texture = texture;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void Tint(Color color)
            {
                _color = color;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                var r = contentRect;
                if (r.width < 1 || r.height < 1) return;
                for (int i = 0; i < 4; i++)
                {
                    bool right = i > 1, top = i is 1 or 2;
                    _corners[i] = new Vertex { position = new Vector3(right ? r.xMax : r.xMin,top ? r.yMin : r.yMax,Vertex.nearZ),tint = _color,uv = new Vector2(right ? 1 : 0,top ? 1 : 0) };
                }
                var mesh = context.Allocate(4,6,_texture);
                mesh.SetAllVertices(_corners);
                mesh.SetAllIndices(Triangles);
            }
        }

        public PadView(bool thrust, Paint paint, string seat) : this(thrust,paint,seat,new Shades { Paint = paint.Color, Waiting = Look.Mix(Look.Night,paint.Color,.42f) }) { }

        private PadView(bool thrust, Paint paint, string seat, Shades look) : base((pen,r) =>
            Draw.Circle(pen,r.center,r.width/2-1.5f,look.Ready ? look.Paint : look.Waiting,look.Ready ? UnityEngine.Color.white : Look.Light(.3f,.3f),3))
        {
            _look = look;
            style.width = style.height = thrust ? ThrustSize : HopSize;
            style.flexShrink = 0;
            this.Centred();
            if (thrust) Add(_seat = new TwoTone(seat,13,Look.Semi,paint.On));
            else
            {
                Add(_icon = new Icon(Resources.Load<Texture2D>("UI/icon-up")));
                _icon.style.width = _icon.style.height = 18;
            }
            Add(_name = new TwoTone(thrust ? "THRUST" : "HOP",17,Look.Display,paint.On));
            Add(_state = new TwoTone("",13,Look.Semi,paint.On));
            _on = paint.On;
        }

        /// <summary>The player and, once known, his place in the race.</summary>
        public void Seat(string text) => _seat.Set(text);

        public void Show(string state, bool ready)
        {
            _state.Set(state,ready);
            if (ready == _look.Ready) return;
            _look.Ready = ready;
            _name.Set(ready);
            _seat?.Set(ready);
            _icon?.Tint(ready ? _on : UnityEngine.Color.white);
            MarkDirtyRepaint();
        }
    }

    /// <summary>
    /// UX-14.1: countdown and race. Times, the pause button and two pads for every person; nothing explains anything here. A racing frame
    /// creates no managed garbage (Q216 A), so every text is made before the race.
    /// </summary>
    public sealed class RacePage : Page
    {
        private const float Lately = .5f;
        private static readonly string[] Counts = { "0","1","2","3" };
        // "P1", then "P1 #1" to "P1 #4", for every seat.
        private static readonly string[][] Places = Enumerable.Range(1,Seats.Most).Select(seat => Enumerable.Range(0,Seats.Most+1).Select(place => "P" + seat + (place > 0 ? " #" + place : "")).ToArray()).ToArray();
        // When a finger last landed on a pad of a seat, and who listens for it.
        private readonly float[] _touched = Enumerable.Repeat(-9f,Seats.Most*2).ToArray();
        private readonly Action<Ability>[] _heard;
        private Digits _time, _noteTime, _best;
        // The tutorial's card, and what it says now.
        private VisualElement _cardRow;
        private Shape _card;
        private Label _title, _body, _action;
        private Coach _coach;
        private Ability? _asked;
        private string _after;
        private float _afterUntil;
        private Label _lap, _third, _noteName, _note, _count, _under;
        private (PadView Thrust, PadView Hop)[] _pads = Array.Empty<(PadView, PadView)>();
        private int[] _ranks;
        private VisualElement _countBox;
        private Shape _noteBox, _lights, _plate;
        // Points; the lower ones for several people on a phone on its side.
        private const float Plate44 = 44, Plate34 = 34;
        private float _plateHeight;
        // The corners of a slanted plate, made once: these are drawn again during a race.
        private readonly Vector2[] _corners = new Vector2[4];
        // How many starting lights the labels were last set for; -1 for new labels, which show nothing true yet.
        private int _lit;
        private Standing[] _order;
        private string _noted;
        private float _spoken;
        private bool _resumed;
        private int _toldFinished;
        private NumberLayer _layer;
        // The countdown has stepped aside for the numbers, or need not.
        private bool _aside;
        private float _boxDown, _timesEnd;
        // The race of the warm-up with its circuit, or null for the one that is played.
        private readonly RaceSession _rehearsed;
        private readonly RaceCircuit _circuit;
        private RaceCircuit Circuit => _circuit ?? App.Circuit;
        private RaceSession Session => _rehearsed ?? App.Race.Session;
        private int People => Session.Plan.Humans;
        private TutorialRun Lesson => _rehearsed == null ? App.Race.Lesson : null;
        private TimeTrialRun Trial => _rehearsed == null ? App.Race.Trial : null;
        /// <summary>
        /// The time for eye and ear: it stops when a single player finishes, although others still race. In a Time Trial it is the time of
        /// this lap.
        /// </summary>
        private double Clock
        {
            get
            {
                var car = Session.Race.Cars[0].State;
                return Trial != null ? Math.Max(0,car.Time-car.LapStartedAt) : (People == 1 ? car.FinishTime : null) ?? Session.Race.Time;
            }
        }
        private bool Counting => _rehearsed != null ? _rehearsed.Phase == RacePhase.Countdown : App.Phase == GamePhase.Countdown;

        /// <summary>Where the numbers of the cars stand (U3.3.23); null for a race of one car.</summary>
        public CarNumbers Numbers { get; private set; }

        public RacePage(RaceSession rehearsed = null, RaceCircuit circuit = null)
        {
            _rehearsed = rehearsed;
            _circuit = circuit;
            _heard = Enumerable.Range(0,Seats.Most).Select(seat => (Action<Ability>)(ability => _touched[seat*2+(int)ability] = Time.unscaledTime)).ToArray();
        }

        /// <summary>What the pads leave free of the safe area, in points from the top left.</summary>
        public static Rect Between(UiFrame frame, int people)
        {
            float left = frame.Safe.xMin/frame.Scale, right = frame.Safe.xMax/frame.Scale, top = frame.Height-frame.Safe.yMax/frame.Scale, bottom = frame.Height-frame.Safe.yMin/frame.Scale;
            Vector2 low = PadView.Middle(frame,people > 1 ? 1 : 0,people,Ability.Thrust), across = PadView.Middle(frame,0,people,Ability.Thrust);
            const float half = PadView.ThrustSize/2;
            if (frame.Landscape) return Rect.MinMaxRect(people > 1 ? across.x+half : left,top,low.x-half,bottom);
            return Rect.MinMaxRect(left,people > 2 ? frame.Height-PadView.Middle(frame,2,people,Ability.Thrust).y+half : top,right,frame.Height-low.y-half);
        }

        public override string Name => "race";
        public override bool Covers => false;

        protected override void Build()
        {
            var racers = App.Racers;
            int cars = Session.Race.Cars.Count, laps = Session.Plan.Laps, people = People;
            bool land = F.Landscape, several = people > 1;
            _order = new Standing[cars];
            _ranks = new int[cars];
            _noted = null;
            _lit = -1;
            _resumed = Session.Tick > 0;
            Inside();
            // What the pads leave free at the sides of a phone on its side, from the safe area's top edge.
            float high = F.Height-F.Top-F.Bottom, pads = PadView.ThrustSize+PadView.Between(F)+PadView.HopSize, end = high-pads;
            float left = people > 3 ? pads-8 : 0, right = people > 2 ? pads-8 : 0, room = end-left;
            // Of several, one sits below the times: as many plates above each other as fit, or two beside each other.
            bool low = land && several && room < 3*Plate44+6, beside = land && several && room < 2*Plate34+2;
            bool third = !land || !several || room >= 3*Plate34+4;
            _plateHeight = low ? Plate34 : Plate44;
            bool across = !land || beside;
            var timing = Box(Safe,across,across ? -6 : low ? 2 : 3);
            // With pads at the top of an upright phone the times stand below them.
            if (!land) timing.Place(0,people > 2 ? PadView.ThrustSize+12 : 0,0,null);
            else if (several) timing.Place(PadView.LeftSide(F)-F.Left,left,null,F.Height-F.Top-F.Bottom-end);
            else timing.Place(0,0,null,0);
            timing.style.justifyContent = Justify.Center;
            timing.style.alignItems = beside ? Align.Center : land ? Align.FlexStart : Align.Stretch;
            var time = Value(timing,"Time",true);
            time.Add(_time = new Digits(low ? 18 : 22));
            Item(UiKind.Text,time.parent,"Time",null,() => Words.Spoken(Clock));
            _lap = Counted(timing,several ? "Leader lap" : "Lap",Words.Of(laps),() => Words.Part(Lap(Session),laps));
            _best = null;
            if (Trial != null) _third = Best(timing);
            else _third = !third || cars == 1 ? null : several ? Counted(timing,"Finished",Words.Of(cars),() => Words.Part(Finished(),cars)) : Counted(timing,"Position",Words.Of(cars),() => Words.Part(Place(),cars));

            var pause = Round(Safe,"pause","Pause race",() => App.Race.Pause());
            // In the middle, or as high as the pads need it: a phone on its side can be 375 points high.
            if (land && people > 2) pause.Place(null,(right+end-Look.Target)/2,0,null);
            else if (land) pause.Place(null,Mathf.Min((high-Look.Target)/2,end-Look.Gap-Look.Target),0,null);
            else if (several) pause.Place((F.Width-Look.Target)/2-F.Left,null,null,PadView.ThrustSize+8);
            else pause.Place(0,null,null,0);

            _noteBox = new Shape((pen,r) => { if (_noted != null) Plate(pen,r,.88f); });
            _noteBox.style.height = 38;
            _noteBox.style.paddingLeft = _noteBox.style.paddingRight = 20;
            _noteBox.Centred();
            var noteRow = Box(Safe,true);
            noteRow.Place(0,land ? 0 : people > 2 ? PadView.ThrustSize+68 : 56,0,null);
            noteRow.style.justifyContent = Justify.Center;
            noteRow.Add(_noteBox);
            _noteBox.style.flexDirection = FlexDirection.Row;
            _noteName = Write(_noteBox,"",Look.Body);
            // The space between a name and what happened to him.
            if (several) _noteName.style.marginRight = 5;
            _note = Write(_noteBox,"",Look.Body);
            _noteBox.Add(_noteTime = new Digits(18,false));

            _coach = null;
            _card = null;
            if (Lesson != null) Card(land);
            _countBox = Box(Safe);
            // Below the tutorial's card.
            _boxDown = Lesson != null && !_resumed ? F.Grown(land ? 110 : 150,1.2f) : 0;
            _countBox.Place(0,_boxDown,0,0);
            _countBox.Centred();
            // The web's starting lights: one more every second.
            _countBox.Add(_lights = new Shape((pen,r) =>
            {
                if (_lit <= 0) return;
                Plate(pen,r,.88f);
                for (int i = 0; i < 3; i++) Draw.Circle(pen,r.center+new Vector2((i-1)*36,0),12,i < _lit ? Look.Red : Look.SteelHigh);
            }));
            _lights.name = "lights";
            _lights.style.width = 150; _lights.style.height = 48; _lights.style.marginBottom = 10;
            _plate = new Shape((pen,r) => { if (_lit > 0) Plate(pen,r,.8f); });
            _plate.name = "count";
            _plate.style.width = 190; _plate.style.height = 130;
            _plate.Centred();
            _countBox.Add(_plate);
            _count = Display(_plate,"3",120);
            _under = Display(_countBox,_resumed ? "Back to your line." : several ? "Your lines. One moment." : "Your line. Your moment.",22);
            _under.name = "under";
            _under.style.marginTop = 10;
            // Readable over sand and road.
            _under.style.textShadow = new TextShadow { offset = new Vector2(0,1),blurRadius = 6,color = Look.Night };
            Item(UiKind.Header,_countBox,"Race",null,() => App.Phase == GamePhase.Countdown ? Words.StartsIn(Session.CountdownSeconds) : "Running");

            // Over the times and the countdown, below the pads.
            Numbers = cars > 1 ? new CarNumbers(cars,F.Text) : null;
            _aside = Numbers == null;
            // Points of the screen that the times take: from its left edge on its side, from the top otherwise.
            _timesEnd = land ? several ? PadView.LeftSide(F)+(beside ? 206 : 130) : F.Left+130 : F.Top+(people > 2 ? PadView.ThrustSize+12 : 0)+Plate44;
            // The warm-up has four cars, however many drivers the next race has.
            if (Numbers != null) View.Add(_layer = new NumberLayer(Numbers,(_rehearsed != null ? Paint.All : racers.Select(r => r.Paint)).Take(cars).ToArray()));

            _pads = new (PadView, PadView)[people];
            for (int seat = 0; seat < people; seat++)
            {
                _pads[seat] = (new PadView(true,racers[seat].Paint,Places[seat][0]),new PadView(false,racers[seat].Paint,""));
                Pad(_pads[seat].Thrust,seat,Ability.Thrust);
                Pad(_pads[seat].Hop,seat,Ability.Hop);
                App.Race.PadsOf(seat).Pressed -= _heard[seat];
                App.Race.PadsOf(seat).Pressed += _heard[seat];
            }
            Update();
        }

        /// <summary>
        /// In every countdown, and with several people for the first seconds of the race, as on the web. A car that is not on the screen has
        /// none (RaceView.cs). The warm-up shows them all the time, so that a race finds nothing new.
        /// </summary>
        private void Number(RaceSession session, bool counting)
        {
            bool now = (counting || _rehearsed != null || People > 1 && session.Race.Time < CarNumbers.Seconds) && Circuit?.Camera.View != null, any = false;
            if (now) any = Locate(Numbers,session,false);
            else for (int i = 0; i < Numbers.Count; i++) Numbers.Hide(i);
            _layer.Show(any);
        }

        private bool Locate(CarNumbers numbers, RaceSession session, bool whole)
        {
            bool any = false;
            float half = (float)session.Plan.Track.CarLength/2;
            for (int i = 0; i < numbers.Count; i++)
            {
                var state = session.Race.Cars[i].State;
                if (state.Finished || state.RecoveryWaiting || state.Time < state.RecoveringUntil) { numbers.Hide(i); continue; }
                var at = App.CarAt(i);
                float heading = session.Pose(i).Heading;
                numbers.Set(i,CarNumbers.On(Circuit.Camera,at,whole),CarNumbers.On(Circuit.Camera,at-new Vector3(Mathf.Sin(heading),0,Mathf.Cos(heading))*half,whole));
                any = true;
            }
            if (any) numbers.Place(Between(F,People));
            return any;
        }

        /// <summary>
        /// The countdown stands in the middle, where on some circuits and phones the cars wait for the start. Then it steps aside, as little
        /// as possible. Once: this changes a style. After a pause the camera is still on its way, but the cars stand still.
        /// </summary>
        private void StepAside(RaceSession session)
        {
            _aside = true;
            var numbers = new CarNumbers(Numbers.Count,F.Text);
            if (!Locate(numbers,session,true)) return;
            float width = F.Width-F.Left-F.Right, high = F.Height-F.Top-F.Bottom, under = _under.MeasureTextSize(_under.text,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined).x;
            // As laid out in Build: the lights, the number and the line below, centred.
            const float lights = 48, plate = 130, line = 30, gap = 10;
            float x = F.Left+width/2, y = F.Top+_boxDown+(high-_boxDown-lights-plate-line-2*gap)/2;
            var box = new[] { new Rect(x-75,y,150,lights),new Rect(x-95,y+lights+gap,190,plate),new Rect(x-under/2,y+lights+plate+2*gap,under,line) };
            var taken = new List<Rect>();
            for (int i = 0; i < numbers.Count; i++)
            {
                if (!numbers.Shown(i)) continue;
                var car = CarNumbers.On(Circuit.Camera,App.CarAt(i),true);
                taken.Add(Around(numbers[i],numbers.Radius+4));
                taken.Add(Around(car,(car-numbers.Tail(i)).magnitude+3));
            }
            var free = Between(F,People);
            // The pause button is above the pads or beside them.
            if (F.Landscape) free.xMin = Mathf.Max(free.xMin,_timesEnd); else { free.yMin = Mathf.Max(free.yMin,_timesEnd+4); free.yMax -= People > 1 ? Look.Target+12 : 0; }
            var move = CarNumbers.Aside(box,taken.ToArray(),free);
            if (move == Vector2.zero) return;
            // Not the box itself: it is what VoiceOver frames, and that stays in the safe area.
            foreach (var part in _countBox.Children()) part.style.translate = new Translate(move.x,move.y);
        }

        private static Rect Around(Vector2 middle, float far) => new Rect(middle.x-far,middle.y-far,2*far,2*far);

        /// <summary>Above the course, between the times and the pads. Its texts change during the race, its styles do not: see TwoTone.</summary>
        private void Card(bool land)
        {
            float most = F.Short ? 1.12f : 1.25f;
            _cardRow = Box(Safe,true);
            _cardRow.Place(land ? 122 : 0,land ? 0 : 56,land ? 14 : 0,null);
            _cardRow.style.justifyContent = Justify.Center;
            _cardRow.Add(_card = new Shape((pen,r) => { if (_coach != null) Draw.Rounded(pen,r,6,Look.Dark(.88f)); }));
            _card.style.maxWidth = 470;
            _card.style.flexShrink = 1;
            _card.Padded(12,16);
            _title = Display(_card,"",F.Grown(26,most));
            _body = Paragraph(_card,"",F.Grown(15,most)/F.Text);
            _body.style.marginTop = 4;
            _action = Write(_card,"",F.Grown(17,most),Look.Gold);
            Item(UiKind.Text,_card,"Coach",null,() => _coach?.Spoken ?? "Nothing now");
        }

        /// <summary>The card for this moment, and for a while a word about the ability that was just used.</summary>
        private void Teach(bool counting)
        {
            var awaiting = Lesson.Awaiting;
            if (_asked.HasValue && !awaiting.HasValue)
            {
                _after = _asked == Ability.Thrust ? Coach.AfterThrust : Coach.AfterHop;
                _afterUntil = Time.unscaledTime+3;
                if (ScreenReader.On) ScreenReader.Say(_after);
            }
            _asked = awaiting;
            if (awaiting.HasValue) _afterUntil = 0;
            var coach = counting ? _resumed ? null : Coach.Start : awaiting.HasValue ? Coach.For(awaiting.Value) : null;
            if (coach == _coach) return;
            _coach = coach;
            _title.text = coach?.Title ?? "";
            _body.text = coach?.Body ?? "";
            _action.text = coach?.Action ?? "";
            _card.MarkDirtyRepaint();
            // On a phone on its side the car waits for Hop at the top of the course. The race stands still now, so a style may change.
            if (coach == Coach.Hop && F.Landscape) { _cardRow.style.top = StyleKeyword.Auto; _cardRow.Place(122,null,104,0); }
            if (coach != null && ScreenReader.On) ScreenReader.Say(coach.Spoken);
        }

        private void Pad(PadView view, int seat, Ability ability)
        {
            View.Add(view);
            PadView.Stand(view,F,seat,People,ability);
            float size = ability == Ability.Thrust ? PadView.ThrustSize : PadView.HopSize;
            var corner = PadView.Middle(F,seat,People,ability)-new Vector2(size,size)/2;
            App.Race.PadsOf(seat).Place(ability,new Rect(corner*F.Scale,new Vector2(size,size)*F.Scale));
            string name = ability == Ability.Thrust ? "Thrust" : "Hop";
            Item(UiKind.Pad,view,People > 1 ? "Player " + (seat+1) + ", " + name : name,() =>
            {
                // iOS may report a thumb on the pad as an activation too.
                if (Time.unscaledTime-_touched[seat*2+(int)ability] > Lately) App.Race.Press(seat,ability);
            },() => State(seat,ability,out _),null,() => (App.Phase == GamePhase.Racing || App.Phase == GamePhase.Coaching && Lesson?.Awaiting == ability) && !Session.Race.Cars[seat].State.Finished);
        }

        private void Plate(Painter2D pen, Rect r, float dark)
        {
            float slant = r.height*Look.Slant;
            _corners[0] = new Vector2(r.xMin+slant,r.yMin);
            _corners[1] = new Vector2(r.xMax,r.yMin);
            _corners[2] = new Vector2(r.xMax-slant,r.yMax);
            _corners[3] = new Vector2(r.xMin,r.yMax);
            Draw.Fill(pen,Look.Dark(dark),_corners);
        }

        private VisualElement Value(VisualElement parent, string caption, bool on)
        {
            var plate = new Shape((pen,r) =>
            {
                float slant = r.height*Look.Slant;
                Draw.Fill(pen,on ? Look.White : Look.Dark(.88f),Draw.Slanted(r,slant));
                if (on) Draw.Fill(pen,Look.Red,new Vector2(slant,0),new Vector2(slant+8,0),new Vector2(8,r.yMax),new Vector2(0,r.yMax));
            });
            plate.style.height = _plateHeight;
            plate.style.minWidth = on ? 104 : 68;
            plate.style.paddingLeft = plate.style.paddingRight = 16;
            plate.style.justifyContent = Justify.Center;
            parent.Add(plate);
            Write(plate,caption,13,on ? Look.InkSoft : Look.Muted,1);
            var value = Box(plate,true);
            value.style.marginTop = 1;
            value.style.alignItems = Align.FlexEnd;
            value.style.color = on ? Look.Ink : Look.Text;
            return value;
        }

        private Label Counted(VisualElement parent, string caption, string of, Func<string> spoken)
        {
            var value = Value(parent,caption,false);
            bool low = _plateHeight < Plate44;
            var label = Display(value,"–",low ? 18 : 22);
            Display(value,of,low ? 14 : 15,Look.Soft).style.marginBottom = 1;
            Item(UiKind.Text,value.parent,caption,null,spoken);
            return label;
        }

        /// <summary>The time to beat, also from earlier races. It changes in a racing frame, so it is not one text but its digits.</summary>
        private Label Best(VisualElement parent)
        {
            var value = Value(parent,"Best lap",false);
            var none = Display(value,"–",22);
            value.Add(_best = new Digits(22));
            Item(UiKind.Text,value.parent,"Best lap",null,() => Trial.Best == null ? "none yet" : Words.Spoken(Trial.Best.Duration));
            return none;
        }

        /// <summary>The player's lap, or of several people the leader's; after the finish the last one.</summary>
        internal static int Lap(RaceSession session)
        {
            int lap = 0;
            for (int i = 0; i < session.Plan.Humans; i++) lap = Math.Max(lap,(int)session.Race.Cars[i].State.Lap);
            return Math.Min(lap,session.Plan.Laps);
        }

        private int Finished()
        {
            int home = 0;
            for (int i = 0; i < Session.Race.Cars.Count; i++) if (Session.Race.Cars[i].State.Finished) home++;
            return home;
        }

        private int Place()
        {
            Session.Standings.Fill(_order);
            foreach (var car in _order) _ranks[car.Player] = car.Rank;
            return _ranks[0];
        }

        private string State(int seat, Ability ability, out bool ready)
        {
            var state = Session.Race.Cars[seat].State;
            bool thrust = ability == Ability.Thrust;
            double left = (thrust ? state.ThrustReadyAt : state.HopReadyAt)-state.Time;
            ready = false;
            if (state.Finished) return "Done";
            // While the tutorial waits, only the pad it asks for works.
            if (Lesson?.Awaiting is Ability asked && asked != ability) return "Wait";
            if (state.RecoveryWaiting || state.Time < state.RecoveringUntil) return "Wait";
            if (left > .001) return Words.Left(left);
            if (!thrust && state.Movement == "airborne") return "Air";
            ready = true;
            return "Ready";
        }

        private static void Set(Label label, string text)
        {
            if (!ReferenceEquals(label.text,text)) label.text = text;
        }

        public override void Update()
        {
            var session = Session;
            if (session == null) return;
            bool counting = Counting;
            _time.Set(Clock);
            Set(_lap,Words.Number(Lap(session)));
            int place = Place(), home = Finished();
            if (_best != null)
            {
                var best = Trial.Best;
                Set(_third,best == null ? "–" : "");
                if (best != null) _best.Set(best.Duration);
            }
            else if (_third != null) Set(_third,_pads.Length > 1 ? Words.Number(home) : place > 0 ? Words.Number(place) : "–");
            for (int seat = 0; seat < _pads.Length; seat++)
            {
                var (thrust,hop) = _pads[seat];
                thrust.Seat(Places[seat][_ranks.Length > 1 ? _ranks[seat] : 0]);
                // Dark until the start: a press in the countdown does not count.
                thrust.Show(State(seat,Ability.Thrust,out bool ready),ready && !counting);
                hop.Show(State(seat,Ability.Hop,out ready),ready && !counting);
            }
            // Nothing here is shown or hidden by its style: see TwoTone.
            int lit = counting ? 4-Mathf.Clamp(session.CountdownSeconds,1,3) : 0;
            if (_lit != lit)
            {
                Set(_count,lit > 0 ? Counts[4-lit] : "");
                if (lit == 0) _under.text = "";
                _lit = lit;
                _lights.MarkDirtyRepaint();
                _plate.MarkDirtyRepaint();
            }
            if (Numbers != null) Number(session,counting);
            // As soon as the camera has this screen: when the phone was turned, that is after Build.
            if (!_aside && counting && Circuit?.Camera.View != null && Mathf.Abs((float)Circuit.Camera.Area.Width-F.Width) < 1) StepAside(session);
            if (Lesson != null) Teach(counting);
            double ghost = counting ? 0 : session.Race.GhostStartRemaining;
            var notices = App.Notices;
            string note = notices.Text ?? (Time.unscaledTime < _afterUntil ? _after : ghost > 0 ? Words.Ghost(ghost) : null), name = notices.Name ?? "";
            if (!ReferenceEquals(note,_noted) || !ReferenceEquals(name,_noteName.text))
            {
                _note.text = note ?? "";
                _noteName.text = name;
                if (notices.Finish.HasValue) _noteTime.Set(notices.Finish.Value); else _noteTime.Clear();
                _noted = note;
                _noteBox.MarkDirtyRepaint();
            }
            // Values for the screen reader, once a second, and at once when the pads stop working.
            if (!ScreenReader.On || home == _toldFinished && Time.unscaledTime-_spoken < 1) return;
            _toldFinished = home;
            _spoken = Time.unscaledTime;
            App.Reader.Refresh();
        }

        public override void Release()
        {
            for (int seat = 0; seat < _pads.Length; seat++) App.Race.PadsOf(seat).CancelAll();
        }

        protected override void Closed()
        {
            for (int seat = 0; seat < _pads.Length; seat++) App.Race.PadsOf(seat).Pressed -= _heard[seat];
        }
    }

    /// <summary>What just happened to a person's car, for a moment: the web's race notices. Of several people it also says whose car.</summary>
    public sealed class RaceNotices
    {
        private const float Shown = 1.7f;
        private RaceSession _session;
        private string[] _laps, _names, _prefixes;
        private string _text, _name;
        private double? _finish;
        private float _until;

        private bool On => Time.unscaledTime < _until;
        public string Text => On ? _text : null;
        /// <summary>The driver, when there are several; otherwise null.</summary>
        public string Name => On ? _name : null;
        /// <summary>The time to show after the text.</summary>
        public double? Finish => On ? _finish : null;

        /// <summary>The race on the screen, or null.</summary>
        public void Follow(RaceSession session, Racer[] racers)
        {
            if (_session == session) return;
            if (_session != null) _session.Happened -= Happened;
            _session = session;
            _until = 0;
            if (session == null) return;
            session.Happened += Happened;
            int laps = session.Plan.Laps;
            _laps = new string[laps+1];
            for (int i = 0; i <= laps; i++) _laps[i] = i == laps ? "Final lap" : "Lap " + i + " / " + laps;
            _names = racers.Take(session.Plan.Humans).Select(racer => racer.Name).ToArray();
            _prefixes = _names.Select(name => name + " ·").ToArray();
        }

        private void Happened(PlayerEvent happened)
        {
            if (happened.Player >= _names.Length) return;
            bool several = _names.Length > 1;
            var e = happened.Event;
            string text = e.Type switch
            {
                "lap" => _laps[Math.Min((int)_session.Race.Cars[happened.Player].State.Lap,_laps.Length-1)],
                "collision" => "Barrier contact",
                "recovery" => e.Penalty > 0 ? Words.Crashed(e.Penalty.Value) : "Recovering",
                "finish" => several ? "finished ·" : null,
                _ => null,
            };
            if (text == null) return;
            _finish = e.Type == "finish" ? _session.Race.Cars[happened.Player].State.FinishTime : null;
            _text = text;
            _name = !several ? null : _finish.HasValue ? _names[happened.Player] : _prefixes[happened.Player];
            _until = Time.unscaledTime+Shown;
            if (ScreenReader.On) ScreenReader.Say(!several ? text : _names[happened.Player] + ", " + (_finish.HasValue ? "finished, " + Words.Spoken(_finish.Value) : text));
        }
    }

    /// <summary>UX-14.1: the pause panel over the darkened race.</summary>
    public sealed class PausedPage : Page
    {
        public override string Name => "paused";
        public override bool Covers => false;

        protected override void Build()
        {
            var session = App.Race.Session;
            View.style.backgroundColor = Look.Dark(.78f);
            Inside();
            Safe.style.justifyContent = Justify.Center;
            var ask = Box(Safe,false,F.Landscape && F.Short ? 9 : 12);
            ask.style.backgroundColor = Look.Panel;
            ask.Border(0,Color.clear,6);
            ask.Padded(20,20);
            if (F.Landscape) { ask.style.width = 440; ask.style.alignSelf = Align.Center; }
            var top = Box(ask,true);
            top.style.justifyContent = Justify.SpaceBetween;
            var words = Box(top);
            Display(words,"Paused",F.Grown(Look.Title));
            string facts = "Lap " + RacePage.Lap(session) + " of " + session.Plan.Laps + " · " + Words.Time(session.Race.Time);
            Caption(words,facts).style.marginTop = 6;
            Item(UiKind.Header,words,"Paused, " + facts);
            HomeButton(top);
            Func<bool> free = () => !App.Race.Preparing;
            Main(ask,"Resume","Resume",() => App.Race.Resume(),null,null,free);
            var row = Box(ask,true,5-52*Look.Slant);
            float size = F.Grown(Look.PlateText,1.1f);
            Plate(row,"Restart","Restart with the same lines",App.RestartRace,52,size,true,"restart",null,free).Fill();
            Plate(row,"New lines","New lines",App.BeginDrawing,52,size,true,"draw",null,free).Fill();
            Switch(ask,"sound","Sound",() => App.Sound,App.SetSound);
        }
    }
}
