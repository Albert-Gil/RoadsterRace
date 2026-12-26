using System.Collections.Generic;
using RoadsterRace.Core.Host;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Saves;
using RoadsterRace.Runtime.App;
using RoadsterRace.Runtime.Determinism;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Newport;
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
        private bool _paused, _unfocused;

        public PhaseMachine Flow { get; } = new PhaseMachine();
        public RaceRunner Race { get; private set; }
        /// <summary>The app's screens.</summary>
        public UiHost Ui { get; private set; }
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
            _test = new TestScene(gameObject,Camera.main,DiagnosticsPlatforms.Create());
            _input = new TouchInput(Receive);
            Race = new RaceRunner(Flow);
            _test.Leave();
            // Choices last until the app closes. U3.2.7 gives them their folder.
            Ui = new UiHost(Flow,Race,_test,new GameSettings(new SaveFolder(null)),Camera.main,transform);
            _test.Closing += () => Flow.Go(GamePhase.Welcome);
            Flow.Changed += (from,to) =>
            {
                if (from == GamePhase.Diagnostics) _test.Leave();
                if (to == GamePhase.Diagnostics) _test.Return();
            };
        }

        private void OnEnable()
        {
            _input.Enable();
            RenderPipelineManager.endContextRendering += RenderSubmitted;
            Ui.Visible(true);
        }

        private void OnDisable()
        {
            RenderPipelineManager.endContextRendering -= RenderSubmitted;
            _input.Disable();
            _test.Hide();
            Ui.Visible(false);
        }

        private void OnDestroy()
        {
            Ui?.Dispose();
            Race?.Dispose();
            _test?.Dispose();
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
            }
            _test?.Interrupt(_paused,_unfocused);
        }

        private void Receive(int id, Phase phase, double time, Vector2 position)
        {
            if (Testing) { _test.Receive(id,phase,time,position); return; }
            if (phase == Phase.Began) _test.Gesture();
            if (_paused || _unfocused) return;
            Race.Receive(id,phase,position);
            Ui.Receive(id,phase,time,position);
        }

        // U1.7.3: the render pipeline has submitted this frame's commands (CPU side, not display).
        private void RenderSubmitted(ScriptableRenderContext context, List<Camera> cameras)
        {
            var recorder = DiagnosticsRecorder.Instance;
            if (!recorder) return;
            recorder.InkLatency.Submitted(Time.realtimeSinceStartupAsDouble);
            recorder.SceneRendered(SplashScreen.isFinished);
        }

        private void Update()
        {
            _test.Reframe();
            _input.ReadMouse();
            // A race that is ready during an interruption waits for the player.
            if (!_paused && !_unfocused) Race.Update(Time.deltaTime);
            if (Testing) _test.Update();
            else _test.PresentRace(Race.Session);
            Ui.Update();
        }

        private void OnGUI()
        {
            if (Testing) _test.Draw();
        }
    }
}
