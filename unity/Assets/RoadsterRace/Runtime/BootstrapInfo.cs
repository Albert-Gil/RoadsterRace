using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using RoadsterRace.Core.Host;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Progression;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.TimeTrial;
using RoadsterRace.Game.Tournaments;
using RoadsterRace.Runtime.App;
using RoadsterRace.Runtime.Determinism;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Sounds;
using RoadsterRace.Runtime.UI;
using UnityEngine;
using UnityEngine.Rendering;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime
{
    /// <summary>
    /// The composition root (U3.1.2): the app's only component in the scene. It builds the parts of the app, connects them and hands
    /// them Unity's callbacks. <see cref="Flow"/> decides which part is active.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BootstrapInfo : MonoBehaviour
    {
        private TouchInput _input;
        private TestScene _test;
        private TestGui _gui;
        private GameSound _sound;
        private RaceSound _raceSound;
        private bool _paused, _unfocused;
        private long _rendering;
        // Fixed texts: the phases also change in races.
        private static readonly string[] PhaseNotes = Array.ConvertAll((GamePhase[])Enum.GetValues(typeof(GamePhase)),p => "goes to " + p);

        /// <summary>Where the player's choices are stored: null for the app's own folder. Tests name another before the scene opens.</summary>
        public static SaveFolder Saves { get; set; }

        public PhaseMachine Flow { get; } = new PhaseMachine();
        public RaceRunner Race { get; private set; }
        /// <summary>The app's screens.</summary>
        public UiHost Ui { get; private set; }
        public GameSound Sound => _sound;
        public Course Course => _test.Course;
        public TouchOwners Touches => _test.Touches;
        public Controls Layout => _test.Layout;
        public int CarCount => _test.CarCount;
        public double ReplayTime => _test.ReplayTime;
        public RaceLoop Live => _test.Live;
        public CorpusRunner Corpus => _test.Corpus;
        private bool Testing => Flow.Current == GamePhase.Diagnostics;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            _sound = new GameSound(gameObject);
            _raceSound = new RaceSound(_sound);
            _test = new TestScene(gameObject,Camera.main,DiagnosticsPlatforms.Create(),_sound);
            _gui = gameObject.AddComponent<TestGui>();
            _gui.Draw = _test.Draw;
            _gui.enabled = false;
            _input = new TouchInput(Receive);
            var saves = Saves ?? new SaveFolder(Path.Combine(Application.persistentDataPath,"saves"));
            var settings = new GameSettings(saves);
            var tour = new TournamentDesk(saves,CircuitVersions.Of,new MedalStore(saves),new ChallengeStore(saves));
            Race = new RaceRunner(Flow,new LapStore(saves),tour,() => settings.Race.Ghost);
            _test.Leave();
            Ui = new UiHost(Flow,Race,_test,_sound,settings,Camera.main,transform);
            _sound.Enter(Flow.Current);
            _test.Closing += () =>
            {
                // The test scene goes back only to where it was opened, and that can be race setup.
                if (Flow.Go(GamePhase.Welcome)) return;
                Flow.Back();
                Flow.Go(GamePhase.Welcome);
            };
            Flow.Changed += (from,to) =>
            {
                DiagnosticsRecorder.Note(PhaseNotes[(int)to]);
                if (from == GamePhase.Diagnostics)
                {
                    // The circuit and the screen change in one frame: one run of the recorder, not two.
                    if (DiagnosticsRecorder.Instance) DiagnosticsRecorder.Instance.Hold();
                    _test.Leave();
                }
                if (to == GamePhase.Diagnostics)
                {
                    long opening = Stopwatch.GetTimestamp();
                    _test.Return();
                    DiagnosticsRecorder.Took("opens the test scene",opening);
                }
                _gui.enabled = to == GamePhase.Diagnostics;
                // The test scene has no page, but the last menu's dark ground would stay in front of it (U3.2.9).
                Ui.Visible(to != GamePhase.Diagnostics);
                long sound = Stopwatch.GetTimestamp();
                _sound.Enter(to);
                DiagnosticsRecorder.Took("sounds of the phase",sound);
            };
        }

        private void OnEnable()
        {
            _input.Enable();
            RenderPipelineManager.beginContextRendering += RenderStarts;
            RenderPipelineManager.endContextRendering += RenderSubmitted;
            Ui.Visible(!Testing);
            _gui.enabled = Testing;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginContextRendering -= RenderStarts;
            RenderPipelineManager.endContextRendering -= RenderSubmitted;
            _input.Disable();
            _test.Hide();
            Ui.Visible(false);
            _gui.enabled = false;
        }

        private void OnDestroy()
        {
            Ui?.Dispose();
            Race?.Dispose();
            _test?.Dispose();
            _sound?.Dispose();
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            Interrupt();
        }

        private void OnApplicationFocus(bool focused)
        {
            _unfocused = !focused;
            if (focused) Ui?.ReadMotion();
            Interrupt();
        }

        private void Interrupt()
        {
            if (_paused || _unfocused)
            {
                Race?.Pause();
                Ui?.Interrupt();
                _sound?.Silence();
            }
            else _sound?.Enter(Flow.Current);
            _test?.Interrupt(_paused,_unfocused);
        }

        private void Receive(int id, Phase phase, double time, Vector2 position)
        {
            if (Testing) { _test.Receive(id,phase,time,position); return; }
            if (_paused || _unfocused) return;
            Race.Receive(id,phase,position);
            Ui.Receive(id,phase,time,position);
            // The first ink point of a stroke, stamped with the touch event's own time. UiHost says when the line has it (U3.3.17).
            if (phase == Phase.Began && Ui.Drawing?.Session.Pointer == id) DiagnosticsRecorder.Instance?.InkLatency.Begin(time);
        }

        private void RenderStarts(ScriptableRenderContext context, List<Camera> cameras) => _rendering = Stopwatch.GetTimestamp();

        // U1.7.3: the render pipeline has submitted this frame's commands (CPU side, not display).
        private void RenderSubmitted(ScriptableRenderContext context, List<Camera> cameras)
        {
            var recorder = DiagnosticsRecorder.Instance;
            if (!recorder) return;
            recorder.InkLatency.Submitted(Time.realtimeSinceStartupAsDouble);
            recorder.SceneRendered(SplashScreen.isFinished);
            DiagnosticsRecorder.Took("prepares the picture",_rendering);
        }

        private void Update()
        {
            long start = Stopwatch.GetTimestamp();
            _test.Reframe();
            _input.ReadMouse();
            // A race that is ready during an interruption waits for the player.
            if (!_paused && !_unfocused) Race.Update(Time.deltaTime);
            if (Testing) _test.Update();
            else if (Race.Session != null) _test.PresentRace(Race.Session,Race.Trial);
            else _test.PresentRace(Ui.Rehearsing,rehearsal: true);
            _raceSound.Present(Race.Session);
            Ui.Update();
            _sound.Update(Time.unscaledDeltaTime);
            DiagnosticsRecorder.Took("updates the app",start);
        }
    }
}
