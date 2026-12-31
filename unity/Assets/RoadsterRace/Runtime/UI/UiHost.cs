using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Rules;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.Tournaments;
using RoadsterRace.Game.Tutorial;
using RoadsterRace.Runtime.App;
using RoadsterRace.Runtime.Cameras;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Sounds;
using RoadsterRace.Runtime.Vehicles;
using RoadsterRace.Runtime.Venues;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Phase = UnityEngine.InputSystem.TouchPhase;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// The app's screens (U3.2.5, ADR-0013): shows the page of the current phase, and the pages that belong to a phase but are none
    /// of their own. One page exists at a time. Touches come from <see cref="TouchInput"/>; only lists and text fields take UI Toolkit's own.
    /// </summary>
    public sealed class UiHost : IDisposable
    {
        private const float FadeSeconds = .3f, SlideSeconds = .25f, SlidePoints = 24;
        /// <summary>A page on top of the phase's own.</summary>
        public enum Extra { None, Settings, TouchTest, Garage, Races, Stages }

        private readonly PhaseMachine _flow;
        private readonly TestScene _scene;
        private readonly GameSound _sound;
        private readonly Camera _camera;
        private readonly GameObject _host;
        private readonly PanelSettings _panel;
        private readonly VisualElement _root;
        private readonly int _everything;
        private readonly GraphicsTier _graphics;
        private UiFrame _frame;
        private Extra _extra;
        private GamePhase _phase;
        private float _textScale = 1, _scrolled, _shownAt;
        private bool _moving, _slides, _keepsLine;
        private GamePhase _asked;
        private int _seed, _drawn = -1;
        private Task<RaceCircuit> _loading;
        private string _fetched;
        private RaceSession _session;
        private readonly Vector3[] _cars = new Vector3[LocalRace.MaxSeats];
        private IEnumerator _rehearsal;
        private VisualElement _unseen;
        private RacePage _rehearsedPage;
        private bool _rehearsed;
        private SoundCue _cue;

        public Page Page { get; private set; }
        public ScreenReader Reader { get; } = new ScreenReader();
        public RaceRunner Race { get; }
        public GameSettings Settings { get; }
        public GamePhase Phase => _flow.Current;
        /// <summary>The phase whose page is open. The question whether to leave a tournament stands over that page.</summary>
        public GamePhase Shown => _phase == GamePhase.TourExit ? _asked : _phase;
        public Extra Open => _extra;
        /// <summary>What to lay out for. Tests replace it to check other phones.</summary>
        public Func<UiFrame> Frame { get; set; }
        /// <summary>How much of the screen iOS's keyboard takes, in pixels.</summary>
        public Func<float> Keyboard { get; set; } = () => TouchScreenKeyboard.visible ? TouchScreenKeyboard.area.height : 0;
        /// <summary>iOS's Reduce Motion: pages only fade, cars do not lean, scenery stands still.</summary>
        public bool Calm { get; set; }
        /// <summary>The Home painting for this visit.</summary>
        public int Painting { get; private set; } = -1;
        /// <summary>The test scene can be opened: only in builds with the diagnostics recorder.</summary>
        public bool TestBuild => DiagnosticsRecorder.Instance;
        public bool Sound => !_sound.Muted;
        /// <summary>The circuit for drawing and racing, or null until it is read and, for the first race, rehearsed.</summary>
        public RaceCircuit Circuit { get; private set; }
        /// <summary>The line that is being drawn or was just accepted; null from the countdown on and wherever there is no circuit.</summary>
        public DrawingTurn Drawing { get; private set; }
        /// <summary>Whose line it is, and who is ready.</summary>
        public DrawingTurns Turns { get; private set; } = new DrawingTurns(GameMode.SoloRace,1);
        public RaceNotices Notices { get; } = new RaceNotices();
        /// <summary>On the results of several people, what each of them wants next; otherwise null.</summary>
        public RematchVote Vote { get; private set; }

        // What race setup offers beside the stored preferences. It lasts until the app closes.
        /// <summary>What the player chose on Home, or the mode of the tournament that goes on.</summary>
        public GameMode Mode { get; private set; } = GameMode.SoloRace;
        public string ModeName => Mode switch { GameMode.Multiplayer => "Multiplayer", GameMode.TimeTrial => "Time trial", GameMode.Tutorial => "Tutorial", _ => "Solo race" };
        /// <summary>The people of a Multiplayer race.</summary>
        public int Players { get; set; } = 2;
        /// <summary>Race setup starts a tournament instead of a single race. Time Trial has none.</summary>
        public bool Touring { get; set; }
        /// <summary>The races of a Custom Tour.</summary>
        public int Races { get; set; } = 3;
        /// <summary>Whose name and paint the garage shows.</summary>
        public int Seat { get; private set; }
        /// <summary>The people who draw and race on this phone.</summary>
        public int Humans => Race.Session?.Plan.Humans ?? Mode.Humans(Players);
        /// <summary>The people, then the CPU drivers, in the order of the cars. A tournament keeps the drivers it began with.</summary>
        public Racer[] Racers => Race.Tour.Active != null
            ? Race.Tour.Active.Drivers.Select(d => new Racer(d.Name,d.Paint,d.Computer)).ToArray()
            : Settings.Race.Drivers.Take(Humans).Select(d => new Racer(d.Name,d.Paint,false))
                .Concat(Raced == GameMode.SoloRace ? Rivals : Enumerable.Empty<Racer>()).ToArray();
        private static readonly Racer[] Rivals = { new Racer("Apex","cobalt",true), new Racer("Vector","solar",true), new Racer("Pulse","verdant",true) };
        // The mode of the race on the screen, or of the next one.
        private GameMode Raced => Race.Session != null ? Race.Mode : Mode;
        /// <summary>The circuit that is raced next, or now. Tournaments and the tutorial are on Newport Island (Q301 A).</summary>
        public Venue Venue => Race.Tour.Active != null ? Venue.Of(Race.Tour.Active.Series.Rounds[Race.Tour.Round].CircuitId)
            : Mode == GameMode.Tutorial || Touring && Mode != GameMode.TimeTrial ? Venue.Newport : Venue.Of(Settings.Race.CircuitId);

        /// <summary>The race that is being rehearsed behind a menu, or null.</summary>
        public RaceSession Rehearsing { get; private set; }
        /// <summary>The circuit is on the screen, fitted between the controls.</summary>
        private bool OnCourse => Shown is GamePhase.Drawing or GamePhase.Preview or GamePhase.Ready or GamePhase.Countdown or GamePhase.Racing or GamePhase.Coaching or GamePhase.Paused;
        /// <summary>Where a car of the race is drawn.</summary>
        internal Vector3 CarAt(int car) => _scene.CarAt(car);
        /// <summary>Several people share this phone: the camera shows all their cars, and nobody zooms.</summary>
        private bool Sharing => Race.Session.Plan.Humans > 1;
        /// <summary>
        /// The camera follows the player's car, or the cars of several people: only while they race, and only if the player wants it to.
        /// </summary>
        private bool Following => _phase == GamePhase.Racing && _flow.Current == GamePhase.Racing && Settings.FollowCamera && Circuit?.Camera.View != null
            && (Sharing ? !Race.Session.Race.Finished : !Race.Session.Race.Cars[0].State.Finished);

        public UiHost(PhaseMachine flow, RaceRunner race, TestScene scene, GameSound sound, GameSettings settings, Camera camera, Transform parent)
        {
            _flow = flow;
            _scene = scene;
            _sound = sound;
            _camera = camera;
            _everything = camera.cullingMask;
            Race = race;
            Settings = settings;
            Frame = Measure;
            _panel = Object.Instantiate(Resources.Load<PanelSettings>("UI/Panel"));
            _host = new GameObject("UI");
            _host.transform.SetParent(parent,false);
            var document = _host.AddComponent<UIDocument>();
            document.panelSettings = _panel;
            _root = document.rootVisualElement;
            _root.styleSheets.Add(Resources.Load<StyleSheet>("UI/Ui"));
            _root.AddToClassList("ui");
            // Touches outside the controls belong to the game.
            _root.pickingMode = PickingMode.Ignore;
            AccessibilitySettings.fontScaleChanged += SetTextScale;
            SetTextScale(AccessibilitySettings.fontScale);
            ReadMotion();
            _graphics = new GraphicsTier(settings.Graphics,Mathf.Min(Frame().Width,Frame().Height) > 500);
            _scene.Render(_graphics.Level);
            _phase = _flow.Current;
            Arrive(_phase);
            Show(false);
        }

        public void Dispose()
        {
            // The scene closes: an interrupted line changes no page any more.
            Drawing = null;
            EndRehearsal();
            AccessibilitySettings.fontScaleChanged -= SetTextScale;
            Page?.Close();
            Page = null;
            Reader.Dispose();
            if (_camera) _camera.cullingMask = _everything;
            if (_host) _host.SetActive(false);
            Object.Destroy(_host);
            Object.Destroy(_panel);
        }

        /// <summary>The app's component is switched on or off. Off shows the plain circuit, as the picture comparison needs it.</summary>
        public void Visible(bool visible)
        {
            if (!_host || !_camera) return;
            if (!visible) Page?.LetGo();
            _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            _camera.cullingMask = visible && Page != null && Page.Covers ? 0 : _everything;
        }

        private void SetTextScale(float scale) => _textScale = scale;

        private UiFrame Measure()
        {
            var layout = _scene.Layout;
            return new UiFrame(new Vector2(UnityEngine.Screen.width,UnityEngine.Screen.height),layout.Safe,layout.Scale,_textScale);
        }

        /// <summary>Call once per frame, after the race has advanced.</summary>
        public void Update()
        {
            Prepare();
            if (_flow.Current != _phase)
            {
                var from = _phase;
                _phase = _flow.Current;
                _extra = Extra.None;
                Arrive(from);
                Show(true);
            }
            else if (Page != null && !Frame().Equals(_frame))
            {
                Page.LetGo();
                Lay();
            }
            Course();
            Govern();
            if (Page != null)
            {
                Animate();
                Page.Update();
            }
            // Last, because the screen that a button leads to may begin with silence.
            if (_cue != SoundCue.None) _sound.Cue(_cue);
            _cue = SoundCue.None;
            if (Page == null) return;
            if (Page.ListMoved(ref _scrolled)) Reader.Moved();
            Reader.Update();
        }

        /// <summary>Every touch outside the test scene.</summary>
        public void Receive(int id, Phase phase, double time, Vector2 position)
        {
            var page = Page;
            page?.Touch(id,phase,position);
            // The control led to another page: the touch ends there.
            if (Page != page) return;
            if (_phase == GamePhase.TourExit) return;
            page?.Receive(id,phase,time,position);
            // Two fingers on the course zoom; a thumb on a pad or on the pause button never does.
            if (Following && !Sharing && (phase != UnityEngine.InputSystem.TouchPhase.Began || !Page.Covered(position))) Circuit.Camera.Pinch(id,phase,position);
        }

        /// <summary>The app was left or paused. It may not come back, so the zoom is stored now.</summary>
        public void Interrupt()
        {
            if (_phase is GamePhase.Racing or GamePhase.Coaching) KeepZoom();
            Page?.LetGo();
        }

        // ---- Pages

        private void Arrive(GamePhase from)
        {
            // The question whether to leave stands over the page, and behind it nothing changes.
            if (_phase == GamePhase.TourExit) { _asked = from; return; }
            if (from == GamePhase.TourExit)
            {
                if (_phase == _asked)
                {
                    // The circuit may have been read in the meantime.
                    if (_phase == GamePhase.Drawing && Drawing == null) NewLine();
                    return;
                }
                from = _asked;
            }
            Keep(_phase is GamePhase.Countdown or GamePhase.Racing or GamePhase.Coaching or GamePhase.Paused);
            // A race has its own copy of the line and draws it itself, so the turn, and with it the circuit, is let go when one begins.
            // Before that, while the others take their corners, nobody sees a line.
            if (_phase is GamePhase.Countdown or GamePhase.Ready || !OnCourse) Drawing = null;
            if (from is GamePhase.Drawing or GamePhase.Preview && (!OnCourse || _phase == GamePhase.Ready)) _scene.DrawLine(null,null);
            // The test scene has a graphics button of its own.
            if (from == GamePhase.Diagnostics) _scene.Render(_graphics.Level);
            // The tutorial's freeze is a moment of the race: nothing is stored for it.
            if (from is GamePhase.Racing or GamePhase.Coaching && !(_phase is GamePhase.Racing or GamePhase.Coaching)) KeepZoom();
            // Settings can reset the zoom between two races.
            if (_phase == GamePhase.Countdown) Circuit?.Camera.Zoom.Restore(Settings.ZoomFactor);
            // The next race begins with the whole course again, also when this one ended with the camera on the car.
            if (!OnCourse && Circuit?.Camera.View != null) Circuit.Camera.EndRace(true);
            // A tournament that is left stays saved, unless it is complete.
            if (_phase is GamePhase.Welcome or GamePhase.Setup) Race.Tour.Leave();
            // The CPU drivers' lines stay the same until the player opens a new Solo Race.
            if (_phase == GamePhase.Setup && from == GamePhase.Welcome) _seed = UnityEngine.Random.Range(1,int.MaxValue);
            // Every way to the drawing begins on one of these, and the circuit stays until Home.
            if (_phase is GamePhase.Setup or GamePhase.TourIntro or GamePhase.TutorialIntro) Fetch(Venue);
            if (_phase == GamePhase.Drawing)
            {
                // The lines of the others stay when one of them draws his again or takes the phone. From anywhere else all draw anew.
                if (!(from is GamePhase.Preview or GamePhase.Handoff) || Turns.Complete) Turns = new DrawingTurns(Mode,Players);
                NewLine();
            }
            Vote = _phase == GamePhase.Results ? RematchVote.For(Raced,Humans,Race.Tour.Active) : null;
            // The question on Home was answered: it is still the same visit.
            if (_phase != GamePhase.Welcome || from == GamePhase.TourResume) return;
            // Another painting on every visit.
            int next = UnityEngine.Random.Range(0,HomePage.Paintings.Count-(Painting < 0 ? 0 : 1));
            Painting = Painting >= 0 && next >= Painting ? next+1 : next;
        }

        private Page Choose() => _extra switch
        {
            Extra.Settings => new SettingsPage(),
            Extra.TouchTest => new TouchTestPage(),
            Extra.Garage => new GaragePage(),
            Extra.Races => new RacesPage(),
            Extra.Stages => new StagesPage(),
            _ => Shown switch
            {
                // Their questions stand on the page that asks them.
                GamePhase.Welcome or GamePhase.TourResume => new HomePage(),
                GamePhase.Setup or GamePhase.TourReplace => new SetupPage(),
                GamePhase.TourIntro or GamePhase.TutorialIntro => new StagesPage(),
                GamePhase.Drawing or GamePhase.Preview => new DrawingPage(),
                GamePhase.Handoff => new PassPage(),
                GamePhase.Ready => new ReadyPage(),
                GamePhase.Countdown or GamePhase.Racing or GamePhase.Coaching => new RacePage(),
                GamePhase.Paused => new PausedPage(),
                GamePhase.Results => Race.Tour.Active != null ? new TourResultsPage() : Race.Lesson != null ? new TutorialDonePage() : Race.Trial != null ? new TrialResultsPage() : new RaceResultsPage(),
                GamePhase.Error => new ErrorPage(),
                _ => null,
            },
        };

        private void Show(bool animate)
        {
            // The countdown becomes the race on the same page, and a thumb may already rest on a pad. The tutorial's freeze keeps it too.
            if (_phase is GamePhase.Racing or GamePhase.Coaching && Page is RacePage)
            {
                if (ScreenReader.On) Reader.Refresh();
                return;
            }
            // Close first: the next page may load the same picture.
            Page?.Close();
            Page = Choose();
            _slides = animate && _extra != Extra.None && _extra != Extra.Stages;
            _shownAt = animate ? Time.unscaledTime : -1;
            _moving = animate && Page != null;
            Lay();
            Record(animate);
        }

        // Closed pages stay in memory while a race runs. A collection in the race would find them otherwise, and UI Toolkit allocates for
        // every element that it takes back (U3.2.8.b.6). Collecting them in the countdown instead takes frames of over 16.7 ms.
        private readonly List<WeakReference> _closed = new List<WeakReference>();
        private readonly List<object> _kept = new List<object>();
        private bool _keeping;

        private void Closed(VisualElement element)
        {
            _closed.RemoveAll(old => !old.IsAlive);
            _closed.Add(new WeakReference(element));
            if (_keeping) _kept.Add(element);
        }

        private void Keep(bool on)
        {
            if (on == _keeping) return;
            _keeping = on;
            _kept.Clear();
            if (!on) return;
            // Also those from before the last race that nothing has collected yet.
            foreach (var old in _closed) if (old.Target is object alive) _kept.Add(alive);
        }

        private void Lay()
        {
            foreach (var child in _root.Children()) Closed(child);
            _camera.cullingMask = Page != null && Page.Covers ? 0 : _everything;
            _frame = Frame();
            _panel.scale = _frame.Scale;
            if (Page == null)
            {
                _root.Clear();
                _root.style.backgroundColor = Color.clear;
                Reader.Clear();
                return;
            }
            Page.Open(this,_root,_frame);
            _scrolled = Page.Scrolled;
            Reader.Show(Page.Items);
            Animate();
        }

        private void Animate()
        {
            if (!_moving) return;
            float since = Time.unscaledTime-_shownAt, slide = _slides && !Calm ? 1-Mathf.SmoothStep(0,1,since/SlideSeconds) : 0;
            _moving = since < FadeSeconds;
            Page.Content.style.opacity = Mathf.Clamp01(since/FadeSeconds);
            Page.Content.style.translate = new Translate(slide*SlidePoints,0);
            if (!_moving) Reader.Moved();
        }

        /// <summary>A choice changed something on the page.</summary>
        public void Refresh()
        {
            Page?.Refresh();
            Reader.Refresh();
        }

        /// <summary>The page shows something else now: build it again, without an animation.</summary>
        public void Repaint() => Lay();

        // ---- The circuit behind the race screens

        // Reads a circuit unless it is there or on its way. The one before goes, with its scenery and a warm-up on it.
        private void Fetch(Venue venue)
        {
            if (_scene.Course.id != venue.Id)
            {
                EndRehearsal();
                // The circuit and the screen change in one frame: one run of the recorder, not two.
                if (DiagnosticsRecorder.Instance) DiagnosticsRecorder.Instance.Hold();
                _scene.Open(venue.Id);
            }
            _sound.SetVenue(venue.Id);
            if (_fetched == venue.Id && (Circuit != null || _loading != null)) return;
            Circuit = null;
            _fetched = venue.Id;
            _loading = RaceCircuit.Load(venue.Id,_camera,Frame(),Settings.ZoomFactor);
        }

        private void Prepare()
        {
            if (_phase == GamePhase.Welcome) Leave();
            else if (Circuit == null && _loading != null && _loading.IsCompleted)
            {
                if (_loading.IsFaulted)
                {
                    Debug.LogException(_loading.Exception.InnerException);
                    _loading = null;
                    _flow.Go(GamePhase.Error);
                }
                else if (!Warming(_loading.Result))
                {
                    Circuit = _loading.Result;
                    _loading = null;
                    // The phone is being turned: the race waits for the player (PAR-032).
                    Circuit.Camera.Turning += () => Race.Pause();
                    if (_phase == GamePhase.Drawing) BeginDrawing();
                }
            }
            if (_session == Race.Session) return;
            _session = Race.Session;
            if (_session != null) Dress(_session);
            Notices.Follow(_session,Racers);
        }

        // Home keeps no race and no circuit. One that is still being read is dropped when it arrives.
        private void Leave()
        {
            if (Circuit == null && (_loading == null || !_loading.IsCompleted)) return;
            EndRehearsal();
            Circuit = null;
            _loading = null;
            Race.Forget();
        }

        private void Dress(RaceSession session)
        {
            var racers = Racers;
            for (int i = 0; i < session.Race.Cars.Count && i < racers.Length; i++) _scene.Dress(i,racers[i].Paint.Color,racers[i].Paint == Paint.All[0]);
        }

        private bool Fit(RaceCircuit circuit, UiFrame frame)
        {
            if (!circuit.Camera.SetScreen(frame.Screen,frame.Safe,frame.Scale)) return false;
            _scene.Refit();
            return true;
        }

        private void KeepZoom()
        {
            if (Circuit != null) Settings.ZoomFactor = Circuit.Camera.Zoom.Factor;
        }

        // Auto graphics: measured in every frame, but a step down takes a moment, so it waits for a screen on which nobody drives or draws.
        private void Govern()
        {
            if (_phase == GamePhase.Diagnostics) return;
            _graphics.Sample(Time.unscaledDeltaTime*1000.0);
            if (!_graphics.StepDownPending || _phase is GamePhase.Drawing or GamePhase.Countdown or GamePhase.Racing or GamePhase.Coaching or GamePhase.Paused || !_graphics.StepDown()) return;
            _scene.Render(_graphics.Level);
            _graphics.Restart();
            Refresh();
        }

        // ---- Warm-up

        // More letters, words and lines than any text of a race; the longest one is the tutorial's about Hop.
        private const string LongText = Letters + Numbers + Numbers + Numbers + Numbers, Numbers = "\n1 2 3 4 5 6 7 8\n9 10 11 12 13";
        private const int LettersAtOnce = 12, TextsAtOnce = 96, RehearsedFrames = 60;
        // Everything a race page can say, and the rest of the keyboard for the names of the drivers.
        private const string Letters = "0123456789.:/#+-– ·…’ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz,;!?'&()";

        /// <summary>
        /// Before the first race of the app's life: true while a second of another race is raced behind the menu, where nobody sees it.
        /// It makes what the first race would stop for: every letter with its kerning, the pictures of the race page, and the shaders of
        /// the cars and their effects.
        /// </summary>
        private bool Warming(RaceCircuit circuit)
        {
            if (_rehearsed) return false;
            // The test scene uses the same cars: start again when it is left.
            if (_phase == GamePhase.Diagnostics) { EndRehearsal(); return true; }
            _rehearsal ??= Rehearse(circuit);
            try
            {
                // Without a menu that covers everything there is nothing to hide behind: the first race starts cold.
                if (Page != null && Page.Covers && _rehearsal.MoveNext()) return true;
            }
            catch (Exception e)
            {
                // The warm-up is only for speed.
                Debug.LogException(e);
            }
            EndRehearsal();
            return !(_rehearsed = true);
        }

        private void EndRehearsal()
        {
            _rehearsal = null;
            Rehearsing = null;
            _rehearsedPage?.Close();
            _rehearsedPage = null;
            if (_unseen != null) Closed(_unseen);
            _unseen?.RemoveFromHierarchy();
            _unseen = null;
            if (_camera && Page != null && Page.Covers) _camera.cullingMask = 0;
        }

        private IEnumerator Rehearse(RaceCircuit circuit)
        {
            var line = Race.Compile(circuit.Track,circuit.Example);
            while (!line.IsCompleted) yield return null;
            var race = Race.Rehearse(new RaceSetup(circuit.Track,line.Result.Route) { Rivals = 3, Difficulty = Difficulty.Easy, Seed = 1 });
            while (!race.IsCompleted) yield return null;
            var session = race.Result;

            // Below the page, which is opaque.
            _unseen = new VisualElement { pickingMode = PickingMode.Ignore };
            _unseen.Place(0,0,0,0);
            _root.panel.visualTree.Insert(0,_unseen);
            var letters = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            _unseen.Add(letters);
            foreach (var font in new[] { Look.Semi,Look.Display,Look.Regular })
            {
                letters.style.unityFontDefinition = font;
                for (int i = 0; i < Letters.Length; i += LettersAtOnce)
                {
                    letters.text = Letters.Substring(i,Math.Min(LettersAtOnce,Letters.Length-i));
                    yield return null;
                }
            }

            // Unity writes texts on all its worker threads, and each keeps buffers that grow with the longest text it has had. Enough long
            // ones at once give every worker its share now, or it would grow them in a race (U3.2.8.b.6).
            var wall = new VisualElement { pickingMode = PickingMode.Ignore };
            for (int i = 0; i < TextsAtOnce; i++) wall.Add(new Label(LongText) { pickingMode = PickingMode.Ignore, enableRichText = false });
            _unseen.Add(wall);
            for (int i = 0; i < 6; i++)
            {
                wall.Query().ForEach(element => element.MarkDirtyRepaint());
                yield return null;
            }
            Closed(wall);
            wall.RemoveFromHierarchy();

            _rehearsedPage = new RacePage(session,circuit);
            _rehearsedPage.Open(this,_unseen,Frame());
            _unseen.Query().ForEach(element => element.pickingMode = PickingMode.Ignore);
            yield return null;
            Fit(circuit,Frame());
            Dress(session);
            Rehearsing = session;
            for (int i = 0; i < RehearsedFrames; i++)
            {
                _camera.cullingMask = _everything;
                if (i == 3) for (int tick = 0; tick < RaceSession.CountdownTicks; tick++) session.Advance(1/60.0);
                if (i == 10) session.Press(0,Ability.Thrust);
                if (i == 25) session.Press(0,Ability.Hop);
                if (i == 40) _scene.Splash(0);
                session.Advance(1/60.0);
                if (i > 3) circuit.Camera.Follow(0,_scene.CarAt(0),1/60f);
                _rehearsedPage.Update();
                // Everything at once, for longer than the GPU lags behind: the lists inside UI Toolkit grow now and not in a race.
                if (i >= RehearsedFrames-8) _unseen.Query().ForEach(element => element.MarkDirtyRepaint());
                yield return null;
            }
            circuit.Camera.EndRace(true);
        }

        // The camera, and the line under the finger.
        private void Course()
        {
            if (!OnCourse || Circuit == null) return;
            if (Fit(Circuit,Frame())) Drawing?.Reframed();
            var camera = Circuit.Camera;
            if (Following && Sharing) camera.Share(_cars,_scene.Racing(Race.Session,_cars),Time.deltaTime);
            else if (Following)
            {
                Keys(camera);
                camera.Follow(0,_scene.CarAt(0),Time.deltaTime);
            }
            // The tutorial has frozen the race: the picture stands still with it.
            else if (_phase != GamePhase.Coaching)
            {
                if (camera.View.Racing) camera.EndRace(Calm);
                camera.Tick(Time.unscaledDeltaTime);
            }
            _scene.Zoom((float)(camera.View.Pose.Distance/camera.View.Frame.Course.Distance));
            if (Drawing == null || !(Shown is GamePhase.Drawing or GamePhase.Preview)) return;
            Drawing.Update();
            // An accepted lap shows the step that closes it (OI-32), and an undo takes it away again.
            int revision = (Drawing.Session.Turn*100003+Drawing.Session.Revision)*2+(Drawing.Session.Closing.HasValue || Drawing.Line != Drawing.Session.Shown ? 1 : 0);
            if (revision == _drawn) return;
            _drawn = revision;
            Drawing.Session.Dirty = false;
            if (_scene.DrawLine(Drawing.Line,p => CourseCamera.ToUnity(Circuit.Camera.Surface.Place(p))))
                DiagnosticsRecorder.Instance?.InkLatency.InkUpdated(Time.realtimeSinceStartupAsDouble);
        }

        // + and - of a keyboard, by their place as on the web.
        private static void Keys(CourseCamera camera)
        {
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys == null) return;
            if (keys.equalsKey.wasPressedThisFrame || keys.numpadPlusKey.wasPressedThisFrame) camera.Zoom.In(camera.View.Frame);
            if (keys.minusKey.wasPressedThisFrame || keys.numpadMinusKey.wasPressedThisFrame) camera.Zoom.Out(camera.View.Frame);
        }

        // Every screen is a run of its own in the export. A pause belongs to its race but is not measured (Q157).
        private void Record(bool shown)
        {
            var recorder = DiagnosticsRecorder.Instance;
            if (!recorder || !shown) return;
            // The test scene names its own runs.
            if (Page == null) { recorder.SetScreen(null); return; }
            if (_phase == GamePhase.Paused) { recorder.SetGameplay(false); return; }
            bool racing = Page is RacePage;
            recorder.SetScreen(Page.Name,racing ? Race.Session.Race.Cars.Count : (int?)null,racing ? Race.Session.Plan.Laps : (int?)null);
            recorder.SetGameplay(true);
        }

        private void Turn(Extra extra)
        {
            _extra = extra;
            Show(true);
        }

        // ---- What the pages can do

        public void OpenSettings() => Turn(Extra.Settings);
        public void OpenTouchTest() => Turn(Extra.TouchTest);
        public void OpenRaces() => Turn(Extra.Races);
        public void OpenGarage(int seat = 0)
        {
            Seat = seat;
            Turn(Extra.Garage);
        }
        /// <summary>From the touch test back to the settings, from the others to the phase's own page.</summary>
        public void Back() => Turn(_extra == Extra.TouchTest ? Extra.Settings : Extra.None);

        public void GoHome()
        {
            if (_flow.Current == GamePhase.Welcome) { if (_extra != Extra.None) Turn(Extra.None); }
            else _flow.Go(AsksBeforeLeaving && _flow.CanGo(GamePhase.TourExit) ? GamePhase.TourExit : GamePhase.Welcome);
        }

        /// <summary>A tournament with races left is being played: the way out saves it, and asks.</summary>
        public bool AsksBeforeLeaving => Race.Tour.AsksBeforeLeaving;
        /// <summary>Yes to that question. The tournament waits on Home.</summary>
        public void SaveAndExit() => _flow.Go(GamePhase.Welcome);

        public void GoSetup() => _flow.Go(GamePhase.Setup);

        public void GoSetup(GameMode mode)
        {
            Mode = mode;
            GoSetup();
        }

        public void OpenTutorial()
        {
            Mode = GameMode.Tutorial;
            _flow.Go(GamePhase.TutorialIntro);
        }

        /// <summary>From race setup to the screen with the stages of the race. A tournament in place of a saved one asks first.</summary>
        public void StartRace()
        {
            if (!Touring || Mode == GameMode.TimeTrial)
            {
                // Not with every step through the circuits: this one is raced.
                Fetch(Venue);
                Turn(Extra.Stages);
            }
            else if (Race.Tour.WouldReplace) _flow.Go(GamePhase.TourReplace);
            else StartTour();
        }

        /// <summary>Race setup steps to the next circuit and stores it. It is read when the player starts.</summary>
        public void ChangeCircuit()
        {
            Settings.Race.CircuitId = Venue.Next.Id;
            Settings.SaveRace();
            Repaint();
            ScreenReader.Say(Venue.Spoken);
        }

        // ---- Tournaments

        /// <summary>A Custom Tour with the choices of race setup. It takes the place of a saved one.</summary>
        public void StartTour()
        {
            Race.Tour.Start(Tournament.Start(Mode,Settings.Difficulty,_seed,Players,Settings.Race.Laps,Enumerable.Repeat(Venue.Newport.Id,Races).ToArray(),CircuitVersions.Of,Settings.Race));
            _flow.Go(GamePhase.TourIntro);
        }

        /// <summary>The saved tournament, with the drivers and laps it began with: to its next race, or to its result when all are raced.</summary>
        public void ResumeTour()
        {
            if (!Race.Tour.Resume()) return;
            var tour = Race.Tour.Active;
            Mode = tour.Mode;
            if (Mode == GameMode.Multiplayer) Players = tour.Drivers.Count;
            tour.Restore(Settings.Race);
            Settings.SaveRace();
            _flow.Go(tour.Complete ? GamePhase.Results : GamePhase.TourIntro);
        }

        /// <summary>From the points to the stages of the next race.</summary>
        public void NextRace()
        {
            Race.Tour.BeginRound();
            _flow.Go(GamePhase.TourIntro);
        }

        /// <summary>The championship again: the same races and drivers, no points, new lines.</summary>
        public void ReplayTour()
        {
            Race.Tour.Replay();
            _flow.Go(GamePhase.TourIntro);
        }

        public void AskDiscard() => _flow.Go(GamePhase.TourResume);

        public void DiscardTour()
        {
            Race.Tour.Discard();
            GoHome();
        }

        /// <summary>No to a question: back to the page that asked it.</summary>
        public void Return() => _flow.Back();

        /// <summary>A new line from the start box: from the stages, the rail, the pause or the results.</summary>
        public void BeginDrawing()
        {
            if (_flow.Current != GamePhase.Drawing) { _flow.Go(GamePhase.Drawing); return; }
            NewLine();
            Lay();
        }

        private void NewLine()
        {
            if (_keepsLine) { _keepsLine = false; return; }
            // The stages wait for the circuit; any other way here waits on the empty page.
            if (Circuit == null) return;
            var frame = Frame();
            if (Circuit.Camera.View == null) Fit(Circuit,frame);
            int sectors = DrawingSectors.Count(Venue.Sectors,Settings.Race.DrawingMode,DrawingSectors.PhoneSized(true,frame.Width,frame.Height),Mode == GameMode.Tutorial);
            var turn = Drawing = new DrawingTurn(Circuit,Race,sectors,() => Calm);
            turn.Changed += () => { if (Drawing == turn && Page is DrawingPage) Lay(); };
            turn.Accepted += () => _flow.Go(GamePhase.Preview);
            turn.Failed += error =>
            {
                Debug.LogException(error);
                _flow.Go(GamePhase.Error);
            };
        }

        /// <summary>A change to the drawn line; from the preview it goes back to drawing with what is left of it.</summary>
        public void Edit(Func<DrawingTurn, bool> change)
        {
            if (!change(Drawing) || _flow.Current != GamePhase.Preview) return;
            _keepsLine = true;
            _flow.Go(GamePhase.Drawing);
        }

        /// <summary>The accepted line counts: the next driver gets the phone, all take their corners, or the race begins.</summary>
        public void RaceThisLine()
        {
            if (_flow.Current != GamePhase.Preview || Race.Preparing) return;
            var next = Turns.Complete ? GamePhase.Countdown : Turns.Accept(Drawing.Route);
            if (next == GamePhase.Countdown) Begin(); else _flow.Go(next);
        }

        /// <summary>A driver has taken his corner. The last one starts the race.</summary>
        public void GetReady(int seat)
        {
            if (_flow.Current != GamePhase.Ready || Race.Preparing || Turns.IsReady(seat)) return;
            if (Turns.Ready(seat)) Begin(); else Refresh();
        }

        /// <summary>The same lines again. Several people take their corners once more.</summary>
        public void RestartRace()
        {
            if (Humans == 1) { Race.Restart(); Refresh(); return; }
            Turns.Again();
            _flow.Go(GamePhase.Ready);
        }

        /// <summary>One driver's wish after the race. The last one decides for all what happens.</summary>
        public void Cast(int seat, RematchChoice choice)
        {
            if (_flow.Current != GamePhase.Results || !Vote.Cast(seat,choice) || !Vote.Outcome.HasValue) return;
            if (Vote.Outcome == RematchChoice.Home) GoHome();
            else if (Vote.Outcome == RematchChoice.NewLines) BeginDrawing();
            else if (Race.Tour.Active != null) ReplayTour();
            else RestartRace();
        }

        private void Begin()
        {
            Race.Start(Mode == GameMode.Tutorial ? TutorialRun.Race(Circuit.Track,Turns.Lines[0]) : Turns.Race(Circuit.Track,Settings.Race.Laps,Mode,Settings.Difficulty,_seed,Race.Tour.Active),Mode);
            Refresh();
        }

        public void OpenTestScene() => _flow.Go(GamePhase.Diagnostics);

        public void SetSound(bool on) => _sound.SetMuted(!on);

        /// <summary>A control was used, by its spoken name: the sounds of src/main.ts. It is played at the end of the frame.</summary>
        public void Hear(string control) => _cue = control switch
        {
            // The race's own sounds follow, or silence.
            "Pause race" or "Resume" or "Race this line" or "Sound" => SoundCue.None,
            "Home" or "Race setup" or "Start again" or "New lines" or "Draw new lines" or "Back" or "Keep it" or "Save and exit" or "Leave tournament" or "Leave tutorial" => SoundCue.UiBack,
            "Start" or "Start tournament" or "Resume tournament" or "Draw now" or "Restart with the same lines" or "Keep playing" or "Race tournament again" or "Start tutorial" or "Try the tutorial again" => SoundCue.UiConfirm,
            _ => SoundCue.UiSelect,
        };

        public void SetGraphics(GraphicsChoice choice)
        {
            Settings.Graphics = choice;
            _graphics.Choose(choice);
            _scene.Render(_graphics.Level);
        }

        /// <summary>The line under the graphics choice, as on the web.</summary>
        public string GraphicsNote => Settings.Graphics == GraphicsChoice.Auto
            ? "Auto · " + _graphics.Level + " on this device. Steps down if the frame rate drops." : "Fixed for this device.";

        // ---- Reduce Motion

#if UNITY_IOS && !UNITY_EDITOR
        // UIKit's own C function.
        [DllImport("__Internal")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool UIAccessibilityIsReduceMotionEnabled();
#endif

        /// <summary>At the start and whenever the player comes back from iOS's settings.</summary>
        public void ReadMotion()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Calm = CarMotion.Reduced = VenueMotion.ReducedMotion = UIAccessibilityIsReduceMotionEnabled();
#endif
        }
    }
}
