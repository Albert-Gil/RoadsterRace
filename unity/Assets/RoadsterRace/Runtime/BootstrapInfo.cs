using System.Collections.Generic;
using RoadsterRace.Core.Host;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime.App;
using RoadsterRace.Runtime.Determinism;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Newport;
using UnityEngine;
using UnityEngine.Rendering;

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
        public Course Course => _test.Course;
        public TouchOwners Touches => _test.Touches;
        public Controls Layout => _test.Layout;
        public int CarCount => _test.CarCount;
        public double ReplayTime => _test.ReplayTime;
        public RaceLoop Live => _test.Live;
        public CorpusRunner Corpus => _test.Corpus;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            _test = new TestScene(gameObject,Camera.main,DiagnosticsPlatforms.Create());
            _input = new TouchInput(_test.Receive);
            // There is no Home screen before U3.2.5: the app opens on the test scene.
            Flow.Go(GamePhase.Diagnostics);
        }

        private void OnEnable()
        {
            _input.Enable();
            RenderPipelineManager.endContextRendering += RenderSubmitted;
        }

        private void OnDisable()
        {
            RenderPipelineManager.endContextRendering -= RenderSubmitted;
            _input.Disable();
            _test.Hide();
        }

        private void OnDestroy() => _test?.Dispose();

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            _test?.Interrupt(_paused,_unfocused);
        }

        private void OnApplicationFocus(bool focused)
        {
            _unfocused = !focused;
            _test?.Interrupt(_paused,_unfocused);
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
            _test.Update();
        }

        private void OnGUI() => _test.Draw();
    }
}
