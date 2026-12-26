using System;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Saves;
using RoadsterRace.Runtime.App;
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
        public enum Extra { None, Settings, TouchTest, Garage }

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
        private bool _moving, _slides;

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
        public bool TabletSized => _frame.Width > 0 && Mathf.Min(_frame.Width,_frame.Height) > 500;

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
            Arrive();
            Show(false);
        }

        public void Dispose()
        {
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
            if (_flow.Current != _phase)
            {
                _phase = _flow.Current;
                _extra = Extra.None;
                Arrive();
                Show(true);
            }
            else if (Page != null && !Frame().Equals(_frame))
            {
                Page.Release();
                Lay();
            }
            if (Page == null) return;
            Animate();
            Page.Update();
            if (Page.ListMoved(ref _scrolled)) Reader.Moved();
            Reader.Update();
        }

        /// <summary>Every touch outside the test scene.</summary>
        public void Receive(int id, Phase phase, double time, Vector2 position) => Page?.Receive(id,phase,time,position);

        /// <summary>The app was left or paused.</summary>
        public void Interrupt() => Page?.Release();

        // ---- Pages

        private void Arrive()
        {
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
            _ => _phase switch
            {
                GamePhase.Welcome => new HomePage(),
                GamePhase.Setup => new SetupPage(),
                GamePhase.Error => new ErrorPage(),
                _ => null,
            },
        };

        private void Show(bool animate)
        {
            // Close first: the next page may load the same picture.
            Page?.Close();
            Page = Choose();
            _slides = animate && _extra != Extra.None;
            _shownAt = animate ? Time.unscaledTime : -1;
            _moving = animate && Page != null;
            // The test scene names its own runs.
            if (animate) DiagnosticsRecorder.Instance?.SetScreen(Page?.Name);
            Lay();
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
        /// <summary>From race setup to the first stage. Comes with the race screens (U3.2.6).</summary>
        public void StartRace() { }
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
