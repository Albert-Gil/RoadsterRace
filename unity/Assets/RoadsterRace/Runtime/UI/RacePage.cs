using System;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Game.Flow;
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
        public static float Side(UiFrame frame) => Mathf.Max(frame.Right-8,(frame.Screen.x-frame.Safe.xMax)/frame.Scale);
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
    /// UX-14.1: countdown and race. Times, the pause button and the two pads; nothing explains anything here. A racing frame creates no
    /// managed garbage (Q216 A), so every text is made before the race.
    /// </summary>
    public sealed class RacePage : Page
    {
        private const float Lately = .5f;
        private static readonly string[] Counts = { "0","1","2","3" }, Seats = { "P1","P1 #1","P1 #2","P1 #3","P1 #4" };
        private readonly float[] _touched = { -9,-9 };
        private Digits _time;
        private Label _lap, _place, _note, _count, _under;
        private PadView _thrust, _hop;
        private VisualElement _countBox;
        private Shape _noteBox, _lights, _plate;
        // The corners of a slanted plate, made once: these are drawn again during a race.
        private readonly Vector2[] _corners = new Vector2[4];
        // How many starting lights the labels were last set for; -1 for new labels, which show nothing true yet.
        private int _lit;
        private Standing[] _order;
        private string _noted;
        private float _spoken;
        private bool _resumed, _toldFinish;
        // The race of the warm-up, or null for the one that is played.
        private readonly RaceSession _rehearsed;
        private RaceSession Session => _rehearsed ?? App.Race.Session;
        /// <summary>The time for eye and ear: it stops when the player finishes, although others still race.</summary>
        private double Clock => Session.Race.Cars[0].State.FinishTime ?? Session.Race.Time;
        private bool Counting => _rehearsed != null ? _rehearsed.Phase == RacePhase.Countdown : App.Phase == GamePhase.Countdown;

        public RacePage(RaceSession rehearsed = null) => _rehearsed = rehearsed;

        public override string Name => "race";
        public override bool Covers => false;

        protected override void Build()
        {
            var racers = App.Racers;
            int cars = Session.Race.Cars.Count, laps = Session.Plan.Laps;
            bool land = F.Landscape;
            _order = new Standing[cars];
            _noted = null;
            _lit = -1;
            _resumed = Session.Tick > 0;
            Inside();
            var timing = Box(Safe,!land,land ? 3 : -6);
            if (land) timing.Place(0,0,null,0); else timing.Place(0,0,0,null);
            timing.style.justifyContent = Justify.Center;
            timing.style.alignItems = land ? Align.FlexStart : Align.Stretch;
            var time = Value(timing,"Time",true);
            time.Add(_time = new Digits(22));
            Item(UiKind.Text,time.parent,"Time",null,() => Words.Spoken(Clock));
            _lap = Counted(timing,"Lap",Words.Of(laps),() => Words.Part(Lap(Session),laps));
            _place = Counted(timing,"Position",Words.Of(cars),() => Words.Part(Place(),cars));

            var pause = Round(Safe,"pause","Pause race",() => App.Race.Pause());
            // In the middle, or as high as the pads need it: a phone on its side can be 375 points high.
            float high = F.Height-F.Top-F.Bottom, above = high-(PadView.ThrustSize+5+PadView.HopSize)-Look.Gap-Look.Target;
            if (land) pause.Place(null,Mathf.Min((high-Look.Target)/2,above),0,null); else pause.Place(0,null,null,0);

            _noteBox = new Shape((pen,r) => { if (_noted != null) Plate(pen,r,.88f); });
            _noteBox.style.height = 38;
            _noteBox.style.paddingLeft = _noteBox.style.paddingRight = 20;
            _noteBox.Centred();
            var noteRow = Box(Safe,true);
            noteRow.Place(0,land ? 0 : 56,0,null);
            noteRow.style.justifyContent = Justify.Center;
            noteRow.Add(_noteBox);
            _note = Write(_noteBox,"",Look.Body);

            _countBox = Box(Safe);
            _countBox.Place(0,0,0,0);
            _countBox.Centred();
            // The web's starting lights: one more every second.
            _countBox.Add(_lights = new Shape((pen,r) =>
            {
                if (_lit <= 0) return;
                Plate(pen,r,.88f);
                for (int i = 0; i < 3; i++) Draw.Circle(pen,r.center+new Vector2((i-1)*36,0),12,i < _lit ? Look.Red : Look.SteelHigh);
            }));
            _lights.style.width = 150; _lights.style.height = 48; _lights.style.marginBottom = 10;
            _plate = new Shape((pen,r) => { if (_lit > 0) Plate(pen,r,.8f); });
            _plate.style.width = 190; _plate.style.height = 130;
            _plate.Centred();
            _countBox.Add(_plate);
            _count = Display(_plate,"3",120);
            _under = Display(_countBox,_resumed ? "Back to your line." : "Your line. Your moment.",22);
            _under.style.marginTop = 10;
            // Readable over sand and road.
            _under.style.textShadow = new TextShadow { offset = new Vector2(0,1),blurRadius = 6,color = Look.Night };
            Item(UiKind.Header,_countBox,"Race",null,() => App.Phase == GamePhase.Countdown ? Words.StartsIn(Session.CountdownSeconds) : "Running");

            _hop = new PadView(false,racers[0].Paint,"P1");
            _thrust = new PadView(true,racers[0].Paint,Seats[0]);
            var pads = Box(View,!land,land ? 5 : 6);
            pads.Place(null,null,PadView.Side(F),F.Bottom);
            pads.style.alignItems = Align.Center;
            pads.Add(_hop);
            pads.Add(_thrust);
            Pad(_thrust,Ability.Thrust,"Thrust",land ? new Vector2(PadView.ThrustSize/2,PadView.ThrustSize/2) : new Vector2(PadView.ThrustSize/2,PadView.ThrustSize/2));
            Pad(_hop,Ability.Hop,"Hop",land ? new Vector2(PadView.ThrustSize/2,PadView.ThrustSize+5+PadView.HopSize/2) : new Vector2(PadView.ThrustSize+6+PadView.HopSize/2,PadView.ThrustSize/2));
            App.Race.Pads.Pressed -= Touched;
            App.Race.Pads.Pressed += Touched;
            Update();
        }

        // Center: points from the bottom right corner of the pads.
        private void Pad(PadView view, Ability ability, string name, Vector2 center)
        {
            float size = ability == Ability.Thrust ? PadView.ThrustSize : PadView.HopSize, x = F.Width-PadView.Side(F)-center.x, y = F.Bottom+center.y;
            App.Race.Pads.Place(ability,new Rect((x-size/2)*F.Scale,(y-size/2)*F.Scale,size*F.Scale,size*F.Scale));
            Item(UiKind.Pad,view,name,() =>
            {
                // iOS may report a thumb on the pad as an activation too.
                if (Time.unscaledTime-_touched[(int)ability] > Lately) App.Race.Press(0,ability);
            },() => State(ability,out _),null,() => App.Phase == GamePhase.Racing && !Session.Race.Cars[0].State.Finished);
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

        private void Touched(Ability ability) => _touched[(int)ability] = Time.unscaledTime;

        private VisualElement Value(VisualElement parent, string caption, bool on)
        {
            var plate = new Shape((pen,r) =>
            {
                float slant = r.height*Look.Slant;
                Draw.Fill(pen,on ? Look.White : Look.Dark(.88f),Draw.Slanted(r,slant));
                if (on) Draw.Fill(pen,Look.Red,new Vector2(slant,0),new Vector2(slant+8,0),new Vector2(8,r.yMax),new Vector2(0,r.yMax));
            });
            plate.style.height = 44;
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
            var label = Display(value,"–",22);
            Display(value,of,15,Look.Soft).style.marginBottom = 1;
            Item(UiKind.Text,value.parent,caption,null,spoken);
            return label;
        }

        /// <summary>The player's lap; after the finish the last one.</summary>
        internal static int Lap(RaceSession session) => Math.Min((int)session.Race.Cars[0].State.Lap,session.Plan.Laps);

        private int Place()
        {
            Session.Standings.Fill(_order);
            foreach (var car in _order) if (car.Player == 0) return car.Rank;
            return 0;
        }

        private string State(Ability ability, out bool ready)
        {
            var state = Session.Race.Cars[0].State;
            bool thrust = ability == Ability.Thrust;
            double left = (thrust ? state.ThrustReadyAt : state.HopReadyAt)-state.Time;
            ready = false;
            if (state.Finished) return "Done";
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
            var state = session.Race.Cars[0].State;
            _time.Set(Clock);
            Set(_lap,Words.Number(Lap(session)));
            int place = Place();
            Set(_place,place > 0 ? Words.Number(place) : "–");
            _thrust.Seat(Seats[place]);
            // Dark until the start: a press in the countdown does not count.
            _thrust.Show(State(Ability.Thrust,out bool thrust),thrust && !counting);
            _hop.Show(State(Ability.Hop,out bool hop),hop && !counting);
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
            double ghost = counting ? 0 : session.Race.GhostStartRemaining;
            string note = App.Notices.Text ?? (ghost > 0 ? Words.Ghost(ghost) : null);
            if (!ReferenceEquals(note,_noted))
            {
                _note.text = note ?? "";
                _noted = note;
                _noteBox.MarkDirtyRepaint();
            }
            // Values for the screen reader, once a second, and at once when the pads stop working.
            if (!ScreenReader.On || state.Finished == _toldFinish && Time.unscaledTime-_spoken < 1) return;
            _toldFinish = state.Finished;
            _spoken = Time.unscaledTime;
            App.Reader.Refresh();
        }

        public override void Release() => App.Race.Pads.CancelAll();
        protected override void Closed() => App.Race.Pads.Pressed -= Touched;
    }

    /// <summary>What just happened to the player's car, for a moment: the web's race notices.</summary>
    public sealed class RaceNotices
    {
        private const float Shown = 1.7f;
        private RaceSession _session;
        private string[] _laps;
        private string _text;
        private float _until;

        public string Text => Time.unscaledTime < _until ? _text : null;

        /// <summary>The race on the screen, or null.</summary>
        public void Follow(RaceSession session)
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
        }

        private void Happened(PlayerEvent happened)
        {
            if (happened.Player != 0) return;
            var e = happened.Event;
            string text = e.Type switch
            {
                "lap" => _laps[RacePage.Lap(_session)],
                "collision" => "Barrier contact",
                "recovery" => e.Penalty > 0 ? Words.Crashed(e.Penalty.Value) : "Recovering",
                _ => null,
            };
            if (text == null) return;
            _text = text;
            _until = Time.unscaledTime+Shown;
            ScreenReader.Say(text);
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
            Plate(row,"Restart","Restart with the same lines",() => { App.Race.Restart(); App.Refresh(); },52,size,true,"restart",null,free).Fill();
            Plate(row,"New lines","New lines",App.BeginDrawing,52,size,true,"draw",null,free).Fill();
            Switch(ask,"sound","Sound",() => App.Sound,App.SetSound);
        }
    }
}
