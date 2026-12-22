using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using RoadsterRace.Core;
using RoadsterRace.Core.Diagnostics;
using RoadsterRace.Core.Host;
using RoadsterRace.Runtime.Determinism;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Newport;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime
{
    [DisallowMultipleComponent]
    public sealed class BootstrapInfo : MonoBehaviour
    {
        private readonly IDiagnosticsPlatform _platform = DiagnosticsPlatforms.Create();
        private readonly VehicleView[] _views = new VehicleView[4];
        private SceneMeshes _assets;
        private SceneMeshes _scenery;
        private Transform _venue;
        private Replay _replay;
        private RaceScript _script;
        private ReplayAudio _audio;
        private ReplayHud _hud;
        private InkLine _ink;
        private Camera _camera;
        private MobileRendering _rendering;
        private DiagnosticsOverlay _stats;
        private Transform _gate;
        private Vector2 _screen;
        private ScreenOrientation _orientation;
        private double _elapsed, _droppedSeconds;
        private bool _gameplay = true;
        private bool _mergingDisabled, _paused, _unfocused;
        private string _message = "";
        private float _until;

        public Course Course { get; private set; }
        public TouchOwners Touches { get; } = new TouchOwners();
        public Controls Layout { get; private set; }
        public int CarCount { get; private set; } = 4;
        public double ReplayTime => _elapsed;
        /// <summary>The simulated races on Tahoe, or null while the recorded trajectory plays (U2.2).</summary>
        public RaceLoop Live { get; private set; }
        /// <summary>The full-corpus determinism run (NET-02.3.2), started from the Stats panel.</summary>
        public CorpusRunner Corpus { get; private set; }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Corpus = new CorpusRunner(_platform);
            _camera = Camera.main;
            _rendering = new MobileRendering();
            var ground = GameObject.Find("Ground");
            if (ground) ground.SetActive(false);
            _assets = new SceneMeshes();
            LoadCircuit(false);
            var car = _assets.Read("Roadster","Body","Fixed brakes","Front left","Front right","Rear left","Rear right");
            var shadow = _assets.Own(IslandGeometry.Contact(Course.scale));
            for (int i = 0; i < _views.Length; i++) _views[i] = new VehicleView(transform,Course,i,_assets,car,shadow);
            _audio = new ReplayAudio(gameObject);
            _hud = new ReplayHud(_assets);
            _ink = new InkLine(transform,_assets.Surface);
            _stats = DiagnosticsRecorder.Instance?.GetComponent<DiagnosticsOverlay>();
            Reframe();
        }

        private void LoadCircuit(bool tahoe)
        {
            double start = Time.realtimeSinceStartupAsDouble;
            if (_venue)
            {
                Touches.CancelAll();
                Touches.Discard();
                _venue.gameObject.SetActive(false);
                Destroy(_venue.gameObject);
                _scenery.Dispose();
                Layout = null;
            }
            Course = Course.Load(tahoe);
            _replay = new Replay(Course.ticks,Course.every,Course.cars);
            _venue = new GameObject(Course.Name).transform;
            _venue.SetParent(transform,false);
            _scenery = new SceneMeshes(scenery: true);
            Transform Add(Mesh mesh, Material material = null) => _scenery.Attach(_venue,_scenery.Own(mesh),material);
            if (tahoe)
            {
                _gate = null;
                Add(IslandGeometry.SnowGate(Course));
                var parts = _scenery.Read("Alpine","Snow road","Hills and forest","Resort");
                _scenery.Attach(_venue,parts[0].Mesh,_scenery.Road);
                _scenery.Attach(_venue,parts[1].Mesh,_scenery.Terrain,cast: true);
                _scenery.Attach(_venue,parts[2].Mesh,cast: true);
            }
            else
            {
                Add(IslandGeometry.Terrain(Course),_scenery.Terrain);
                Add(IslandGeometry.Road(Course),_scenery.Road);
                _gate = Add(IslandGeometry.TouchGate(Course));
                Add(IslandGeometry.Parcels(Course));
                foreach (var part in _scenery.Read("Island","Harbour","Clubhouse","Gardens","Shore"))
                    _scenery.Attach(_venue,part.Mesh,cast: true);
            }
            _elapsed = 0;
            StopLive();
            RecordSetup((long)Math.Round((Time.realtimeSinceStartupAsDouble-start)*1000));
        }

        private void RecordSetup(long loadMs = 0)
        {
            if (DiagnosticsRecorder.Instance) DiagnosticsRecorder.Instance.SetReplay(Course.id,Course.Name,CarCount,
                _rendering.Tier.ToString(),_rendering.Scale,loadMs,Live != null);
        }

        private void SetLive(bool live)
        {
            double start = Time.realtimeSinceStartupAsDouble;
            _elapsed = 0;
            StopLive();
            if (live)
            {
                _script ??= LoadScript();
                Live = new RaceLoop(_script,_script.Races.Where(r => r.Cars == CarCount).ToArray());
                Live.Stepped += RecordStep;
                Live.RaceEnded += RecordRace;
            }
            RecordSetup((long)Math.Round((Time.realtimeSinceStartupAsDouble-start)*1000));
        }

        private void StopLive()
        {
            Live = null;
            _droppedSeconds = 0;
            SetGameplay(true);
        }

        // Q157: the countdown and the race are measured, the results pause and a corpus run are not.
        private void SetGameplay(bool active)
        {
            active &= !Corpus.Running;
            if (_gameplay == active) return;
            _gameplay = active;
            if (DiagnosticsRecorder.Instance) DiagnosticsRecorder.Instance.SetGameplay(active);
        }

        private static void RecordStep(RaceHost host)
        {
            var simulation = DiagnosticsRecorder.Instance?.Simulation;
            simulation?.Step(host.StepMicroseconds);
            if (host.HashMicroseconds.HasValue) simulation?.Hash(host.HashMicroseconds.Value);
        }

        private static void RecordRace(RaceHost host)
        {
            DiagnosticsRecorder.Instance?.Simulation?.Race(new SimulatedRace
            {
                Id = host.Script.Id,
                Difficulty = host.Script.Difficulty?.ToString().ToLowerInvariant(),
                Ticks = host.Tick,
                RecordedTicks = host.Script.Ticks,
                Match = host.Check.Matches,
                Hash = host.Check.Hash,
                ExpectedHash = host.Check.ExpectedHash,
                HashesCompared = host.Check.Compared,
                FirstMismatchTick = host.Check.FirstMismatchTick,
                FinishTimes = host.Race.Cars.Select(car => car.State.FinishTime).ToArray(),
            });
        }

        private static RaceScript LoadScript()
        {
            using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Race/Tahoe").bytes),CompressionMode.Decompress);
            return RaceScript.Read(stream);
        }

        private void SetCars(int cars)
        {
            CarCount = cars;
            _elapsed = 0;
            for (int i = 0; i < _views.Length; i++) _views[i].Show(i < cars);
            if (Live != null) SetLive(true);
            else RecordSetup();
        }

        private void Reframe()
        {
            var size = new Vector2(Screen.width,Screen.height);
            var safe = Screen.safeArea;
            if (Layout != null && size == _screen && Layout.Safe == safe && _orientation == Screen.orientation) return;
            Touches.CancelAll();
            _screen = size;
            _orientation = Screen.orientation;
            var metrics = _platform.ReadDisplay();
            float scale = metrics.PointsWidth > 0 && metrics.PointsHeight > 0
                ? Mathf.Min(size.x,size.y) / Mathf.Min(metrics.PointsWidth.Value,metrics.PointsHeight.Value) : 1;
#if UNITY_EDITOR
            // iOS Game View presets report device pixels without UIKit point metrics.
            if (Mathf.Min(size.x,size.y) >= 1000 && Mathf.Max(size.x,size.y) > 2 * Mathf.Min(size.x,size.y)) scale = 3;
#endif
            Layout = new Controls(safe,size,scale,Course.camera,Course.Tahoe);
            CourseView.Fit(_camera,Course,Layout.Area,size,Layout.Phone);
            _rendering.Fit(_camera,Course);
            _ink.Fit(_camera,scale);
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            _mergingDisabled = InputSystem.settings.disableRedundantEventsMerging;
            InputSystem.settings.disableRedundantEventsMerging = true;
            Touch.onFingerDown += FingerEvent;
            Touch.onFingerMove += FingerEvent;
            Touch.onFingerUp += FingerEvent;
            RenderPipelineManager.endContextRendering += RenderSubmitted;
        }

        private void OnDisable()
        {
            Touch.onFingerDown -= FingerEvent;
            Touch.onFingerMove -= FingerEvent;
            Touch.onFingerUp -= FingerEvent;
            RenderPipelineManager.endContextRendering -= RenderSubmitted;
            InputSystem.settings.disableRedundantEventsMerging = _mergingDisabled;
            EnhancedTouchSupport.Disable();
            Touches.CancelAll();
            if (_stats) _stats.Visible = false;
        }

        private void OnDestroy()
        {
            Corpus.Stop();
            SetGameplay(true);
            _rendering?.Dispose();
            _scenery?.Dispose();
            _assets?.Dispose();
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            Interrupt();
        }

        private void OnApplicationFocus(bool focused)
        {
            _unfocused = !focused;
            Interrupt();
        }

        private void Interrupt()
        {
            if (_paused || _unfocused) Touches.CancelAll();
            _audio?.SetInterrupted(_paused || _unfocused);
        }

        // U1.7.3: the render pipeline has submitted this frame's commands (CPU side, not display).
        private void RenderSubmitted(ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras)
        {
            var recorder = DiagnosticsRecorder.Instance;
            if (!recorder) return;
            recorder.InkLatency.Submitted(Time.realtimeSinceStartupAsDouble);
            recorder.SceneRendered(SplashScreen.isFinished);
        }

        // Diagnostic only: the default stays 60 (Awake); a tap on Stats > Refresh switches the open run's mode and target.
        private void ToggleRefresh()
        {
            var recorder = DiagnosticsRecorder.Instance;
            if (!recorder) return;
            string mode = RefreshModes.Next(recorder.RefreshMode);
            int? max = _platform.ReadDevice().MaxFramesPerSecond;
            if (!max.HasValue || max.Value <= 0) max = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            recorder.SetRefresh(mode,RefreshModes.TargetFor(mode,max));
        }

        private void FingerEvent(Finger finger)
        {
            // Callback per history record, including several moves and the lift within one frame.
            var touch = finger.lastTouch;
            Receive(touch.touchId,touch.phase,touch.time,touch.screenPosition);
        }

        private void Notice(string text)
        {
            _message = text;
            _until = Time.unscaledTime + 2;
        }

        private void Receive(int id, Phase phase, double time, Vector2 position)
        {
            if (DiagnosticsRecorder.Instance) DiagnosticsRecorder.Instance.Touched();
            if (_paused || _unfocused) return;
            Reframe();
            if (phase == Phase.Began) _audio.Gesture();
            var hit = Layout.Hit(position,_stats && _stats.Visible);
            if (Course.Tahoe && (hit == Control.Drawing || hit == Control.Trace)) hit = Control.None;
            int revision = Touches.Revision;
            var command = Touches.Receive(id,phase,time,hit,CourseView.Ground(_camera,position),Course);
            // U1.7.3 proxy: the first ink point of a stroke, stamped with the touch event's own time.
            if (phase == Phase.Began && Touches.Revision != revision && Touches.Ink.Count == 1)
                DiagnosticsRecorder.Instance?.InkLatency.Begin(time);
            if (command == Control.None) return;
            _audio.Press(command);
            if (Corpus.Running && command >= Control.Cars && command != Control.Audio && command != Control.Stats)
            {
                Notice("Corpus is running");
                return;
            }
            switch (command)
            {
                case Control.Corpus:
                    if (Live != null) SetLive(false);
                    Corpus.Press();
                    SetGameplay(true);
                    break;
                case Control.Tier:
                    var next = _rendering.Tier == RenderTier.High ? RenderTier.Low : _rendering.Tier + 1;
                    _rendering.Apply(next);
                    RecordSetup();
                    break;
                case Control.Circuit:
                    LoadCircuit(!Course.Tahoe);
                    Reframe();
                    Notice(Course.Name);
                    break;
                case Control.Live:
                    SetLive(Live == null);
                    break;
                case Control.Refresh:
                    ToggleRefresh();
                    break;
                case Control.Cars:
                    SetCars(CarCount == 4 ? 1 : 4);
                    break;
                case Control.Stats:
                    if (_stats)
                    {
                        Touches.CancelAll();
                        _stats.Visible = !_stats.Visible;
                    }
                    break;
                case Control.Export:
                case Control.Copy:
                    DiagnosticsOverlay.Press(DiagnosticsRecorder.Instance,command == Control.Export
                        ? DiagnosticsOverlayLayout.ExportButton : DiagnosticsOverlayLayout.CopyButton);
                    break;
                case Control.Trace:
                    if (!Touches.Trace.Complete) { Notice("Start in the green box"); break; }
                    try
                    {
                        string path = Path.Combine(Application.persistentDataPath,"newport-trace.json");
                        File.WriteAllText(path,Touches.Trace.ToJson(),new UTF8Encoding(false));
                        if (!_platform.Share(path)) Notice("Trace saved");
                    }
                    catch (Exception ex) { Notice("Trace export failed"); Debug.LogError(ex.Message); }
                    break;
            }
        }

        private void Update()
        {
            Reframe();
#if UNITY_EDITOR
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var button = mouse.leftButton;
                var p = mouse.position.ReadValue();
                if (button.wasPressedThisFrame) Receive(-1,Phase.Began,Time.realtimeSinceStartupAsDouble,p);
                else if (button.isPressed && mouse.delta.ReadValue() != Vector2.zero)
                    Receive(-1,Phase.Moved,Time.realtimeSinceStartupAsDouble,p);
                if (button.wasReleasedThisFrame) Receive(-1,Phase.Ended,Time.realtimeSinceStartupAsDouble,p);
            }
#endif
            if (Corpus.Poll()) SetGameplay(true);
            if (Live != null) PresentLive();
            else PresentReplay();
            if (_ink.Refresh(Touches,_camera)) DiagnosticsRecorder.Instance?.InkLatency.InkUpdated(Time.realtimeSinceStartupAsDouble);
            if (_gate) _gate.gameObject.SetActive(!Touches.Held(Control.Drawing));
        }

        private void PresentReplay()
        {
            if (!_paused) _elapsed = (_elapsed + Time.deltaTime) % _replay.Duration;
            for (int i = 0; i < CarCount; i++)
            {
                var pose = _replay.Sample(i,_elapsed);
                _views[i].Present(pose,Course,i,_elapsed);
                if (i == 0) _audio.Motor(pose.Speed);
            }
        }

        // Thrust and Hop taps are not passed on: the scripted car must repeat its recorded race.
        private void PresentLive()
        {
            if (!_paused) Live.Advance(Time.deltaTime);
            if (Live.DroppedSeconds > _droppedSeconds)
            {
                DiagnosticsRecorder.Instance?.Simulation?.Dropped((Live.DroppedSeconds-_droppedSeconds)*1000);
                _droppedSeconds = Live.DroppedSeconds;
            }
            SetGameplay(Live.Phase != RacePhase.Results);
            for (int i = 0; i < CarCount; i++)
            {
                var pose = Live.Pose(i);
                _views[i].Present(pose,Course,_script.Queries);
                if (i == 0) _audio.Motor(Live.Phase == RacePhase.Racing ? pose.Speed : 0);
            }
        }

        private string LiveStatus()
        {
            if (Corpus.Running) return Corpus.Label;
            if (Live == null || Live.Phase == RacePhase.Racing) return "";
            if (Live.Phase == RacePhase.Results) return "Race " + Live.Completed + (Live.Host.Check.Matches ? " · hash OK" : " · HASH DIFFERS");
            var difficulty = Live.Host.Script.Difficulty;
            return (difficulty.HasValue ? difficulty + " · " : "") + Live.CountdownSeconds;
        }

        private void OnGUI()
        {
            if (Layout != null) _hud.Draw(Layout,Touches,CarCount,_views[0].Paint,_audio.Muted,
                _stats && _stats.Visible,Time.unscaledTime < _until ? _message : LiveStatus(),Course.Tahoe,_rendering.Tier,
                RefreshModes.Label(DiagnosticsRecorder.Instance?.RefreshMode,Application.targetFrameRate),Live != null,Corpus.Label,Corpus.Running);
        }
    }
}
