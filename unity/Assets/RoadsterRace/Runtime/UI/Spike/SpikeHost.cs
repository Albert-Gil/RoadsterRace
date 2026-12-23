using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Vehicle;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime.App;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Newport;
using UnityEngine;
using UnityEngine.Accessibility;

namespace RoadsterRace.Runtime.UI.Spike
{
    /// <summary>
    /// U3.1.5: the UI framework test, opened from Stats: the same setup list and race pages in UI Toolkit or uGUI, one at a time,
    /// around a real race on Newport's recorded line. It decides what a page says and does; the screens only draw it.
    /// </summary>
    public sealed class SpikeHost : IDisposable
    {
        private const float ScrollRest = .25f, TouchedLately = .5f;
        private static readonly (string Name, string Class, int Metres)[] Circuits =
        {
            ("Newport Island","CLUB / 2",351), ("Launchsite","SPORT / 3",461), ("Golden Gate","EXPERT / 4",496), ("Santa Monica","SPORT / 3",661),
            ("Grand Canyon","SPORT / 3",851), ("LA nights","EXPERT / 4",734), ("Snowy Tahoe","SPORT / 3",555), ("Capitan Yosemite","SPORT / 3",717),
            ("San Diego Fleet","EXPERT / 4",737), ("LAX","EXPERT / 4",1313),
        };
        private static readonly (string Name, int Color)[] Paints =
        {
            ("Stainless steel gray",0xaeb4b8), ("Crimson",0xd51f35), ("Cobalt blue",0x3b79e6), ("Solar yellow",0xf1be37),
            ("Verdant green",0x45a77b), ("Ultraviolet",0xa477e5),
        };

        private readonly PhaseMachine _flow;
        private readonly RaceRunner _race;
        private readonly TestScene _test;
        private readonly Transform _parent;

        // The player's choices, kept while the app runs.
        private Difficulty _difficulty = Difficulty.Normal;
        private int _laps = 1, _view, _paint;
        private string _driver = "Driver 1";

        private SpikeReader _reader;
        private SpikeFrame _frame;
        private SpikeItem _start;
        private Task<RaceScript> _script;
        private Task<RouteResult> _line;
        private bool _starting, _busy, _active, _bothHeld;
        private int _touches, _spoken;
        private float _textScale = 1, _scroll, _scrolledAt, _saidAt;
        private readonly float[] _touchedAt = new float[2];
        private RaceSession _session;
        private RaceStandings _rules;
        private Standing[] _places;
        private SpikeHud _hud;

        /// <summary>The screen for now, or null while the test is closed.</summary>
        public ISpikeScreen Screen { get; private set; }
        public SpikePage Page { get; private set; }
        public SpikeReader Reader => _reader;
        /// <summary>What to lay out for. Tests replace it to check other phones.</summary>
        public Func<SpikeFrame> Frame { get; set; }

        public SpikeHost(PhaseMachine flow, RaceRunner race, TestScene test, Transform parent)
        {
            _flow = flow;
            _race = race;
            _test = test;
            _parent = parent;
            Frame = Measure;
        }

        public void Open(bool toolkit)
        {
            if (Screen != null || _flow.Current != GamePhase.Diagnostics) return;
            _test.OpenNewport();
            _flow.Back();
            if (_flow.Current == GamePhase.Welcome) _flow.Go(GamePhase.Setup);
            Screen = toolkit ? (ISpikeScreen)new ToolkitScreen(_parent) : new CanvasScreen(_parent);
            _reader = new SpikeReader();
            _race.Pads.Pressed += Touched;
            AccessibilitySettings.fontScaleChanged += SetTextScale;
            SetTextScale(AccessibilitySettings.fontScale);
            if (_script == null)
            {
                var bytes = Resources.Load<TextAsset>("Corpus/coastal-launch").bytes;
                _script = Task.Run(() =>
                {
                    using var stream = new GZipStream(new MemoryStream(bytes),CompressionMode.Decompress);
                    return RaceScript.Read(stream);
                });
            }
            Show();
        }

        public void Dispose() => Close();

        private void Close()
        {
            if (Screen == null) return;
            _race.Pads.Pressed -= Touched;
            AccessibilitySettings.fontScaleChanged -= SetTextScale;
            _reader.Dispose();
            Screen.Dispose();
            Screen = null;
            Page = null;
            _session = null;
            _starting = false;
            DiagnosticsRecorder.Instance?.SetScreen(null);
            DiagnosticsRecorder.Instance?.SetGameplay(true);
        }

        // From iOS's text size; larger ones than twice the normal size would leave no room on a phone.
        private void SetTextScale(float scale) => _textScale = Mathf.Clamp(scale,.8f,2);

        private SpikeFrame Measure()
        {
            var layout = _test.Layout;
            return new SpikeFrame(new Vector2(UnityEngine.Screen.width,UnityEngine.Screen.height),layout.Safe,layout.Scale,_textScale,
                layout[Control.Thrust],layout[Control.Hop]);
        }

        /// <summary>Call once per frame, after the race has advanced.</summary>
        public void Update()
        {
            if (Screen == null) return;
            if (_flow.Current == GamePhase.Diagnostics) { Close(); return; }
            Prepare();
            var frame = Frame();
            if (Layout(_flow.Current) != _shown || !frame.Equals(_frame)) Show();
            if (Busy != _busy) { _busy = Busy; Refresh(); }
            bool racing = _flow.Current is GamePhase.Countdown or GamePhase.Racing;
            if (racing) Draw();
            else if (Screen.Scroll != _scroll)
            {
                _scroll = Screen.Scroll;
                _scrolledAt = Time.unscaledTime;
                _reader.Moved();
            }
            if (racing && SpikeReader.On && Time.unscaledTime > _saidAt+1) { _saidAt = Time.unscaledTime; _reader.Refresh(); }
            _reader.Update();
            Measured(racing || Time.unscaledTime < _scrolledAt+ScrollRest);
        }

        // The recorder counts only moving time: the list while it scrolls, the countdown and the race.
        private void Measured(bool active)
        {
            if (active == _active) return;
            _active = active;
            DiagnosticsRecorder.Instance?.SetGameplay(active);
        }

        // One page per group of phases. Preparing a race passes Drawing and Preview, which U3.2 fills; the list stays meanwhile.
        private enum Shown { Setup, Race, Paused, Results, Error }
        private Shown _shown;

        private static Shown Layout(GamePhase phase) => phase switch
        {
            GamePhase.Countdown or GamePhase.Racing => Shown.Race,
            GamePhase.Paused => Shown.Paused,
            GamePhase.Results => Shown.Results,
            GamePhase.Error => Shown.Error,
            _ => Shown.Setup,
        };

        private bool Busy => _starting || _race.Preparing || !_script.IsCompleted;

        private void Show()
        {
            // Read before the page is drawn: work that ends while it is drawn is then noticed in the next frame.
            _busy = Busy;
            _shown = Layout(_flow.Current);
            _frame = Frame();
            Page = _shown switch
            {
                Shown.Race => RacePage(),
                Shown.Paused => PausedPage(),
                Shown.Results => ResultsPage(),
                Shown.Error => Panel("Something went wrong","Close the app and open it again."),
                _ => SetupPage(),
            };
            string id = Screen is ToolkitScreen ? "ui-toolkit" : "ugui";
            if (_shown == Shown.Setup) DiagnosticsRecorder.Instance?.SetScreen("setup-list-" + id);
            else if (_shown == Shown.Race) DiagnosticsRecorder.Instance?.SetScreen("played-race-" + id + "-" + _race.Session.Race.Cars.Count,_race.Session.Race.Cars.Count,_race.Session.Plan.Laps);
            DiagnosticsRecorder.Instance?.SetGameplay(_active = _shown == Shown.Race);
            Screen.Show(Page,_frame);
            _scroll = Screen.Scroll;
            _reader.Show(Page);
        }

        private void Refresh()
        {
            Screen.Refresh();
            _reader.Refresh();
        }

        // ---- Pages

        private static SpikeItem Header(string text) => new SpikeItem { Kind = SpikeKind.Header, Text = text };
        private static SpikeItem Line(Func<string> value) => new SpikeItem { Kind = SpikeKind.Text, Text = value(), Value = value };
        private SpikeItem Button(string text, string spoken, Action press, SpikeKind kind = SpikeKind.Button) =>
            new SpikeItem { Kind = kind, Text = text, Spoken = spoken, Press = press, Enabled = () => !_starting && !_race.Preparing };

        private SpikeItem Choice(SpikeKind kind, string text, string spoken, Func<bool> selected, Action choose) => new SpikeItem
        {
            Kind = kind, Text = text, Spoken = spoken, Selected = selected, Press = () => { choose(); Refresh(); },
        };

        private static SpikeSection Section(SpikePage page, string title, string note = "")
        {
            var section = new SpikeSection { Title = title, Note = note };
            section.Items.Add(Header(title));
            page.Sections.Add(section);
            return section;
        }

        private static string Laps(int laps) => laps + (laps == 1 ? " lap" : " laps");

        private SpikePage SetupPage()
        {
            var page = new SpikePage { Layout = SpikeLayout.List, Title = Header("Race setup") };
            page.Corner = Button("CLOSE","Close, back to the test scene",() => _flow.Go(GamePhase.Diagnostics));
            var circuits = Section(page,"01 / CIRCUIT","This test races on Newport Island");
            for (int i = 0; i < Circuits.Length; i++)
            {
                var (name,grade,metres) = Circuits[i];
                bool first = i == 0;
                circuits.Items.Add(new SpikeItem
                {
                    Kind = SpikeKind.Card, Text = name, Detail = (i+1).ToString("00") + " · " + grade + " · " + metres + " m",
                    Spoken = name + " circuit, " + metres + " metres", Selected = () => first, Enabled = () => first, Press = () => { },
                });
            }
            var grid = Section(page,"02 / GRID","Three computer rivals");
            foreach (Difficulty difficulty in Enum.GetValues(typeof(Difficulty)))
                grid.Items.Add(Choice(SpikeKind.Segment,difficulty.ToString(),difficulty + " rivals",() => _difficulty == difficulty,() => _difficulty = difficulty));
            var distance = Section(page,"03 / RACE DISTANCE","One drawn line, repeated each lap");
            for (int n = 1; n <= 6; n++)
            {
                int laps = n;
                distance.Items.Add(Choice(SpikeKind.Segment,laps.ToString(),Laps(laps),() => _laps == laps,() => _laps = laps));
            }
            var drawing = Section(page,"04 / DRAWING VIEW","No effect in this test");
            foreach (var (name,index) in new[] { "Auto","By sector","Whole circuit" }.Select((name,index) => (name,index)))
                drawing.Items.Add(Choice(SpikeKind.Segment,name,name + " drawing view",() => _view == index,() => _view = index));
            var driver = Section(page,"05 / DRIVER & PAINT","The paint colours the pads");
            driver.Items.Add(new SpikeItem { Kind = SpikeKind.Field, Text = "Driver name", Value = () => _driver, Type = text => _driver = text });
            for (int i = 0; i < Paints.Length; i++)
            {
                int paint = i;
                var swatch = Choice(SpikeKind.Swatch,Paints[i].Name,Paints[i].Name + " paint",() => _paint == paint,() => _paint = paint);
                swatch.Color = SpikeStyle.Hex(Paints[i].Color);
                driver.Items.Add(swatch);
            }
            var test = Section(page,"THIS TEST",Screen.Name);
            test.Items.Add(Line(() => "Text size " + _textScale.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)
                + " · screen reader " + (SpikeReader.On ? "on" : "off")));
            page.Footer.Add(Line(() => "Newport Island · recorded line · " + Laps(_laps) + " · " + _difficulty));
            _start = Button("START RACE",null,StartRace,SpikeKind.Primary);
            _start.Value = () => _starting || _race.Preparing ? "PREPARING…" : "START RACE";
            _start.Enabled = () => !_starting && !_race.Preparing && _script.IsCompleted;
            page.Footer.Add(_start);
            return page;
        }

        private SpikePage RacePage()
        {
            var session = _race.Session;
            if (session != _session)
            {
                _session = session;
                _rules = new RaceStandings(session.Race);
                _places = new Standing[session.Race.Cars.Count];
                _bothHeld = false;
                _touches = _spoken = 0;
            }
            var page = new SpikePage { Layout = SpikeLayout.Race, Paint = SpikeStyle.Hex(Paints[_paint].Color) };
            page.Corner = Button("II","Pause",() => _race.Pause());
            SpikeItem Value(string text, string spoken, Func<string> value) => new SpikeItem { Kind = SpikeKind.Text, Text = text, Spoken = spoken, Value = value };
            page.Footer.Add(Value("TIME","Time",() => SpikeText.Time(_hud.Time)));
            page.Footer.Add(Value("LAP","Lap",() => _hud.Lap + " of " + _hud.Laps));
            page.Footer.Add(Value("PLACE","Place",() => _hud.Place + " of " + _hud.Cars));
            page.Footer.Add(new SpikeItem { Kind = SpikeKind.Pad, Text = "THRUST", Spoken = "Thrust", Value = () => _hud.Thrust.Status, Press = () => Spoken(Ability.Thrust) });
            page.Footer.Add(new SpikeItem { Kind = SpikeKind.Pad, Text = "HOP", Spoken = "Hop", Value = () => _hud.Hop.Status, Press = () => Spoken(Ability.Hop) });
            _race.Pads.Place(Ability.Thrust,_frame.Thrust);
            _race.Pads.Place(Ability.Hop,_frame.Hop);
            return page;
        }

        private static SpikePage Panel(string title, params string[] lines)
        {
            var page = new SpikePage { Layout = SpikeLayout.Panel, Title = Header(title) };
            var section = new SpikeSection();
            foreach (string line in lines) section.Items.Add(Line(() => line));
            page.Sections.Add(section);
            return page;
        }

        private SpikePage PausedPage()
        {
            var page = Panel("Paused");
            page.Footer.Add(Button("RESUME",null,() => _race.Resume(),SpikeKind.Primary));
            page.Footer.Add(Button("RESTART",null,Restart));
            page.Footer.Add(Button("RACE SETUP",null,() => { _flow.Go(GamePhase.Welcome); _flow.Go(GamePhase.Setup); }));
            return page;
        }

        private SpikePage ResultsPage()
        {
            var state = _session.Race.Cars[0].State;
            _rules.Fill(_places);
            int place = _places.First(p => p.Player == 0).Rank;
            string YesNo(bool yes) => yes ? "yes" : "no";
            var page = Panel("Place " + place + " of " + _places.Length,
                "Race time " + SpikeText.Time(state.FinishTime ?? state.Time) + " · best lap " + SpikeText.Time(state.LapTimes.Length > 0 ? state.LapTimes.Min() : 0),
                "Used: Thrust " + state.ThrustCount + ", Hop " + state.HopCount,
                "Touches on the pads: " + _touches + " · both held at once: " + YesNo(_bothHeld),
                "Pressed through the screen reader: " + _spoken,
                "Drawn with " + Screen.Name);
            page.Footer.Add(Button("RACE AGAIN",null,Restart,SpikeKind.Primary));
            page.Footer.Add(Button("RACE SETUP",null,() => _flow.Go(GamePhase.Setup)));
            return page;
        }

        // ---- The race

        private void StartRace()
        {
            _starting = _flow.Go(GamePhase.Drawing);
            Refresh();
        }

        private void Restart()
        {
            _race.Restart();
            Refresh();
        }

        // Compiles the recorded line once, then asks for a race. RaceRunner shows it when it is built.
        private void Prepare()
        {
            if (!_starting || !_script.IsCompleted) return;
            try
            {
                var recorded = _script.Result.Races.First(r => r.Set == "solo-u2");
                _line ??= _race.Compile(_script.Result.Track,recorded.Lines[0]);
                if (!_line.IsCompleted) return;
                if (!_line.Result.Ok) throw new InvalidDataException("The recorded line was not accepted.");
                _flow.Go(GamePhase.Preview);
                _starting = false;
                _race.Start(new RaceSetup(_script.Result.Track,_line.Result.Route) { Rivals = 3, Difficulty = _difficulty, Seed = recorded.Seed, Laps = _laps });
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                _starting = false;
                _flow.Go(GamePhase.Error);
            }
        }

        private void Touched(Ability ability)
        {
            _touches++;
            _touchedAt[(int)ability] = Time.unscaledTime;
            _bothHeld |= _race.Pads.Held(Ability.Thrust) && _race.Pads.Held(Ability.Hop);
        }

        // The pads allow direct touches under VoiceOver. If it reports the same touch as an activation too, it counts once.
        private void Spoken(Ability ability)
        {
            if (Time.unscaledTime < _touchedAt[(int)ability]+TouchedLately) return;
            if (_race.Press(0,ability)) _spoken++;
        }

        private void Draw()
        {
            var race = _session.Race;
            var state = race.Cars[0].State;
            _rules.Fill(_places);
            for (int i = 0; i < _places.Length; i++) if (_places[i].Player == 0) _hud.Place = _places[i].Rank;
            _hud.Cars = _places.Length;
            _hud.Time = state.FinishTime ?? state.Time;
            _hud.Laps = _session.Plan.Laps;
            _hud.Lap = Mathf.Clamp((int)state.Lap,1,_hud.Laps);
            _hud.Countdown = _session.CountdownSeconds;
            bool waiting = state.RecoveryWaiting || state.Time < state.RecoveringUntil;
            _hud.Thrust = Pad(Ability.Thrust,state.ThrustReadyAt-state.Time,VehicleRules.ThrustRecharge,state.Finished,waiting,false);
            _hud.Hop = Pad(Ability.Hop,state.HopReadyAt-state.Time,VehicleRules.HopRecharge,state.Finished,waiting,state.Movement == "airborne");
            Screen.Draw(_hud);
        }

        private SpikeHud.Pad Pad(Ability ability, double left, double recharge, bool finished, bool waiting, bool airborne) => new SpikeHud.Pad
        {
            Held = _race.Pads.Held(ability),
            Charge = left > .001 ? Mathf.Clamp((float)(1-left/recharge),0,.999f) : 1,
            Status = finished ? "DONE" : waiting ? "WAIT" : left > .001 ? SpikeText.Left(left) : airborne ? "AIR" : "READY",
        };
    }
}
