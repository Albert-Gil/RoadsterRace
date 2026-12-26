using System;
using System.Threading.Tasks;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Rules;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Saves;
using RoadsterRace.Runtime.App;
using RoadsterRace.Runtime.Cameras;
using RoadsterRace.Runtime.Diagnostics;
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
    /// of their own. One page exists at a time. Touches for menus come from UI Toolkit, all others from <see cref="TouchInput"/>.
    /// </summary>
    public sealed class UiHost : IDisposable
    {
        private const float FadeSeconds = .3f, SlideSeconds = .25f, SlidePoints = 24;
        /// <summary>A page on top of the phase's own.</summary>
        public enum Extra { None, Settings, TouchTest, Garage, Stages }

        private readonly PhaseMachine _flow;
        private readonly TestScene _scene;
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
        private int _seed, _drawn = -1;
        private Task<RaceCircuit> _loading;
        private Task<RaceStandings> _standings;
        private RaceSession _session;

        public Page Page { get; private set; }
        public ScreenReader Reader { get; } = new ScreenReader();
        public RaceRunner Race { get; }
        public GameSettings Settings { get; }
        public GamePhase Phase => _flow.Current;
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
        public bool Sound => !_scene.Muted;
        /// <summary>The circuit for drawing and racing, or null until it is read.</summary>
        public RaceCircuit Circuit { get; private set; }
        public DrawingTurn Drawing { get; private set; }
        public RaceNotices Notices { get; } = new RaceNotices();
        /// <summary>The player, then the CPU drivers, in the order of the cars.</summary>
        public Racer[] Racers => new[]
        {
            new Racer(Settings.Race.Drivers[0].Name,Settings.Race.Drivers[0].Paint,false), new Racer("Apex","cobalt",true), new Racer("Vector","solar",true), new Racer("Pulse","verdant",true),
        };
        /// <summary>
        /// Prepares the live places of a new race. It projects every route onto the course, too slow for a frame, so it runs beside the
        /// countdown. U3.2.7 replaces it: the places have to be ready when the race is loaded.
        /// </summary>
        public Func<RaceSession, Task<RaceStandings>> PrepareStandings { get; set; } = session => Task.Run(() => new RaceStandings(session.Race));
        /// <summary>The live places, or null until they are prepared.</summary>
        public RaceStandings Standings => _standings != null && _standings.Status == TaskStatus.RanToCompletion ? _standings.Result : null;
        /// <summary>The circuit is on the screen, fitted between the controls.</summary>
        private bool OnCourse => _phase is GamePhase.Drawing or GamePhase.Preview or GamePhase.Ready or GamePhase.Countdown or GamePhase.Racing or GamePhase.Paused;

        public UiHost(PhaseMachine flow, RaceRunner race, TestScene scene, GameSettings settings, Camera camera, Transform parent)
        {
            _flow = flow;
            _scene = scene;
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
            _phase = _flow.Current;
            Arrive(_phase);
            Show(false);
        }

        public void Dispose()
        {
            // The scene closes: an interrupted line changes no page any more.
            Drawing = null;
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
            if (!visible) Page?.Release();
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
                Page.Release();
                Lay();
            }
            Course();
            if (Page == null) return;
            Animate();
            Page.Update();
            if (Page == null) return;
            if (Page.ListMoved(ref _scrolled)) Reader.Moved();
            Reader.Update();
        }

        /// <summary>Every touch outside the test scene.</summary>
        public void Receive(int id, Phase phase, double time, Vector2 position) => Page?.Receive(id,phase,time,position);

        /// <summary>The app was left or paused.</summary>
        public void Interrupt() => Page?.Release();

        // ---- Pages

        private void Arrive(GamePhase from)
        {
            if (from is GamePhase.Drawing or GamePhase.Preview && !OnCourse) { Drawing = null; _scene.DrawLine(null,null); }
            if (_phase == GamePhase.Setup)
            {
                // The CPU drivers' lines stay the same until the player opens a new Solo Race.
                if (from == GamePhase.Welcome) _seed = UnityEngine.Random.Range(1,int.MaxValue);
                _loading ??= RaceCircuit.Load(Venue.Newport.Id,_camera);
            }
            if (_phase == GamePhase.Drawing) NewLine();
            if (_phase != GamePhase.Welcome) return;
            // Another painting on every visit.
            int next = UnityEngine.Random.Range(0,HomePage.Paintings.Count-(Painting < 0 ? 0 : 1));
            Painting = Painting >= 0 && next >= Painting ? next+1 : next;
        }

        private Page Choose() => _extra switch
        {
            Extra.Settings => new SettingsPage(),
            Extra.TouchTest => new TouchTestPage(),
            Extra.Garage => new GaragePage(),
            Extra.Stages => new StagesPage(),
            _ => _phase switch
            {
                GamePhase.Welcome => new HomePage(),
                GamePhase.Setup => new SetupPage(),
                GamePhase.Drawing or GamePhase.Preview => new DrawingPage(),
                GamePhase.Ready => new ReadyPage(),
                GamePhase.Countdown or GamePhase.Racing => new RacePage(),
                GamePhase.Paused => new PausedPage(),
                GamePhase.Results => new ResultsPage(),
                GamePhase.Error => new ErrorPage(),
                _ => null,
            },
        };

        private void Show(bool animate)
        {
            // The countdown becomes the race on the same page, and a thumb may already rest on a pad.
            if (_phase == GamePhase.Racing && Page is RacePage) { Reader.Refresh(); return; }
            // Close first: the next page may load the same picture.
            Page?.Close();
            Page = Choose();
            _slides = animate && _extra != Extra.None && _extra != Extra.Stages;
            _shownAt = animate ? Time.unscaledTime : -1;
            _moving = animate && Page != null;
            Lay();
            Record(animate);
        }

        private void Lay()
        {
            _camera.cullingMask = Page != null && Page.Covers ? 0 : _everything;
            _frame = Frame();
            _panel.scale = _frame.Scale;
            if (Page == null)
            {
                _root.Clear();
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

        private void Prepare()
        {
            if (Circuit == null && _loading != null && _loading.IsCompleted)
            {
                if (_loading.IsFaulted)
                {
                    Debug.LogException(_loading.Exception.InnerException);
                    _loading = null;
                    _flow.Go(GamePhase.Error);
                }
                else
                {
                    Circuit = _loading.Result;
                    if (_phase == GamePhase.Drawing) BeginDrawing();
                }
            }
            if (_session == Race.Session) return;
            _session = Race.Session;
            _standings = _session != null ? PrepareStandings(_session) : null;
            Notices.Follow(_session);
        }

        private bool Fit(UiFrame frame)
        {
            if (!Circuit.Camera.SetScreen(frame.Screen,frame.Safe,frame.Scale)) return false;
            _scene.Refit();
            return true;
        }

        // The camera, and the line under the finger.
        private void Course()
        {
            if (!OnCourse || Circuit == null) return;
            if (Fit(Frame())) Drawing?.Reframed();
            Circuit.Camera.Tick(Time.unscaledDeltaTime);
            if (Drawing == null || !(_phase is GamePhase.Drawing or GamePhase.Preview)) return;
            Drawing.Update();
            int revision = Drawing.Session.Turn*100003+Drawing.Session.Revision;
            if (revision == _drawn) return;
            _drawn = revision;
            Drawing.Session.Dirty = false;
            if (_scene.DrawLine(Drawing.Session.Samples,p => CourseCamera.ToUnity(Circuit.Camera.Surface.Place(p))))
                DiagnosticsRecorder.Instance?.InkLatency.InkUpdated(Time.realtimeSinceStartupAsDouble);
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
        public void OpenGarage() => Turn(Extra.Garage);
        /// <summary>From the touch test back to the settings, from the others to the phase's own page.</summary>
        public void Back() => Turn(_extra == Extra.TouchTest ? Extra.Settings : Extra.None);

        public void GoHome()
        {
            if (_flow.Current == GamePhase.Welcome) { if (_extra != Extra.None) Turn(Extra.None); }
            else _flow.Go(GamePhase.Welcome);
        }

        public void GoSetup() => _flow.Go(GamePhase.Setup);
        /// <summary>From race setup to the screen with the stages of the race.</summary>
        public void StartRace() => Turn(Extra.Stages);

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
            if (Circuit.Camera.View == null) Fit(frame);
            int sectors = DrawingSectors.Count(Venue.Newport.Sectors,Settings.Race.DrawingMode,DrawingSectors.PhoneSized(true,frame.Width,frame.Height),false);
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

        /// <summary>The accepted line against three CPU drivers.</summary>
        public void RaceThisLine()
        {
            Race.Start(new RaceSetup(Circuit.Track,Drawing.Route) { Rivals = 3, Difficulty = Settings.Difficulty, Seed = _seed, Laps = Settings.Race.Laps });
            Refresh();
        }

        public void OpenTestScene() => _flow.Go(GamePhase.Diagnostics);

        public void SetSound(bool on)
        {
            if (on != Sound) _scene.ToggleSound();
        }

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
