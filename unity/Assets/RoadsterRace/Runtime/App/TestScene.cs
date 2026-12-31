using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using RoadsterRace.Core;
using RoadsterRace.Core.Diagnostics;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.TimeTrial;
using RoadsterRace.Runtime.Determinism;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Effects;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Sounds;
using RoadsterRace.Runtime.Vehicles;
using RoadsterRace.Runtime.Venues;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.App
{
    /// <summary>
    /// The test scene behind Settings: the Newport and Tahoe replays, Tahoe Live, Corpus and the Stats controls (U1.3 to U2.2). It is
    /// the Diagnostics phase and stays in test builds throughout U3 (Q240 A). It also holds the circuit and the cars of the race, until
    /// the circuits get a place of their own (U3.4.4).
    /// </summary>
    public sealed class TestScene : IDisposable
    {
        private const string Newport = "coastal-launch";
        private readonly Transform _root;
        private readonly IDiagnosticsPlatform _platform;
        private readonly VehicleView[] _views = new VehicleView[4];
        private readonly SceneMeshes _assets;
        private readonly ReplayAudio _audio;
        private readonly ReplayHud _hud;
        private readonly RouteLine _route;
        private readonly RaceEffects _effects;
        private readonly Camera _camera;
        private readonly MobileRendering _rendering;
        private readonly DiagnosticsOverlay _stats;
        private readonly RaceView _race;
        private SceneMeshes _scenery;
        private Transform _venue;
        private float _water;
        private Replay _replay;
        private RaceScript _script;
        private Transform _gate;
        private Vector2 _screen;
        private float _length, _shadows;
        private ScreenOrientation _orientation;
        private double _elapsed, _droppedSeconds;
        private bool _gameplay = true;
        private bool _paused, _interrupted, _msaa;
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
        public CorpusRunner Corpus { get; }

        public TestScene(GameObject root, Camera camera, IDiagnosticsPlatform platform, GameSound sound)
        {
            _root = root.transform;
            _camera = camera;
            _platform = platform;
            Corpus = new CorpusRunner(platform);
            _rendering = new MobileRendering();
            var ground = GameObject.Find("Ground");
            if (ground) ground.SetActive(false);
            _assets = new SceneMeshes();
            LoadCircuit(Newport);
            var car = _assets.Read("Roadster","Body","Fixed brakes","Front left","Front right","Rear left","Rear right");
            var whole = CarMesh.Join(_assets,car);
            _effects = new RaceEffects(_root,_assets,_views.Length,Course.scale) { Water = _water };
            for (int i = 0; i < _views.Length; i++) _views[i] = new VehicleView(_root,Course,i,_assets,car,whole,_effects);
            _route = new RouteLine(_root,_assets);
            _audio = new ReplayAudio(root,sound);
            _race = new RaceView(_views,_route,_effects,new GhostCar(_root,Course,_assets,car,whole));
            _hud = new ReplayHud(_assets);
            _stats = DiagnosticsRecorder.Instance?.GetComponent<DiagnosticsOverlay>();
            Reframe();
        }

        public void Dispose()
        {
            Corpus.Stop();
            SetGameplay(true);
            _rendering.Dispose();
            _scenery.Dispose();
            _effects.Dispose();
            _assets.Dispose();
        }

        /// <summary>The scene is switched off: no contact stays held and Stats closes.</summary>
        public void Hide()
        {
            Touches.CancelAll();
            if (_stats) _stats.Visible = false;
        }

        /// <summary>
        /// Another phase takes over the circuit and the cars (U3.1.5): the replay, Live, the ink and the gate go, and the circuit is
        /// Newport Island again. A race on another one opens it itself.
        /// </summary>
        public void Leave()
        {
            Hide();
            Open(Newport);
            if (Live != null) SetLive(false);
            Touches.Discard();
            _route.Refresh(Touches,_length);
            if (_gate) _gate.gameObject.SetActive(false);
            foreach (var view in _views) view.Show(false);
            _effects.Flush();
            _audio.SetActive(false);
        }

        /// <summary>The Stats button that leaves for Home.</summary>
        public event Action Closing;
        /// <summary>The graphics level in use. It takes a new image size and new shadow maps: never during a race.</summary>
        public void Render(GraphicsLevel level)
        {
            if (_rendering.Tier == (RenderTier)(int)level) return;
            Apply((RenderTier)(int)level);
        }

        /// <summary>
        /// U3.2.9, session B: Medium with 4x MSAA, to compare. The switch is on the Stats display and also counts for the races, until the
        /// app closes. Low and High stay as they are. The runs of the export say which one was measured.
        /// </summary>
        private bool SmoothMedium => _msaa && _rendering.Tier == RenderTier.Medium;

        private void Apply(RenderTier tier)
        {
            DiagnosticsRecorder.Note("changes the graphics level");
            _rendering.Apply(tier);
            // The copy that MobileRendering works on, never the project's asset.
            if (SmoothMedium) UniversalRenderPipeline.asset.msaaSampleCount = 4;
            RecordSetup();
        }

        /// <summary>Another view took over the camera (U3.2.6): shadows and line width follow it.</summary>
        public void Refit()
        {
            _rendering.Fit(_camera,Course);
            _shadows = UniversalRenderPipeline.asset.shadowDistance;
            _route.Fit(_camera,Layout.Scale);
        }

        /// <summary>
        /// The race camera shows this share of the whole course: the shadows reach only as far as it sees, so that the same shadow map
        /// is as fine on the followed car as its picture. It allocates nothing.
        /// </summary>
        public void Zoom(float share)
        {
            float distance = Mathf.Lerp(30,_shadows,share);
            if (Mathf.Abs(UniversalRenderPipeline.asset.shadowDistance-distance) > .01f) UniversalRenderPipeline.asset.shadowDistance = distance;
        }

        /// <summary>The driver's paint on a car of the race.</summary>
        public void Dress(int car, Color paint, bool steel) => _views[car].Dress(paint,steel);
        /// <summary>Where a car of the race is drawn.</summary>
        public Vector3 CarAt(int car) => _views[car].Position;
        /// <summary>A car falls into the water; for the rehearsal, which has no such accident.</summary>
        public void Splash(int car) => _effects.Splash(car,_views[car].Position);

        /// <summary>The line that is being drawn, or null for none. True when it was given new geometry.</summary>
        public bool DrawLine(IReadOnlyList<DrawSample> line, Func<TrackPoint, Vector3> place)
        {
            Touches.Discard();
            _route.Stamp(Touches,0);
            for (int i = 0; line != null && i < line.Count; i++)
            {
                Touches.Ink.Add(place(line[i].Point));
                _route.Stamp(Touches,line[i].Time/1000);
            }
            return _route.Refresh(Touches,_length);
        }

        /// <summary>The circuit of the next race (U3.3.5). It takes a moment: only while a menu covers the course.</summary>
        public void Open(string circuit)
        {
            if (Course.id == circuit) return;
            LoadCircuit(circuit);
            Reframe();
            // The test scene shows its start box itself.
            if (_gate) _gate.gameObject.SetActive(false);
        }

        /// <summary>The test scene is back: its replay starts again.</summary>
        public void Return()
        {
            PresentRace(null);
            Open(Newport);
            foreach (var view in _views) view.Dress(Course);
            _audio.SetActive(true);
            SetCars(CarCount);
            // The race screens may have moved the camera.
            Layout = null;
            Reframe();
        }

        /// <summary>Call once per frame outside the Diagnostics phase: draws the race that is being played, if any, and the ghost of a Time Trial.</summary>
        /// <param name="rehearsal">Nobody sees this race: it also shows the ghost, so that its shader is ready.</param>
        public void PresentRace(RaceSession session, TimeTrialRun trial = null, bool rehearsal = false) => _race.Present(session,Course,trial,rehearsal);

        /// <summary>Where the cars that still race are drawn, for the camera of several people. Returns how many there are.</summary>
        public int Racing(RaceSession session, Vector3[] positions)
        {
            int count = 0;
            for (int i = 0; i < session.Race.Cars.Count; i++) if (!session.Race.Cars[i].State.Finished) positions[count++] = _views[i].Position;
            return count;
        }

        /// <summary>The app was paused or left (only a pause stops the replay and Live), or came back.</summary>
        public void Interrupt(bool paused, bool unfocused)
        {
            _paused = paused;
            _interrupted = paused || unfocused;
            if (_interrupted) Touches.CancelAll();
            _audio.SetInterrupted(_interrupted);
        }

        private void LoadCircuit(string circuit)
        {
            double start = Time.realtimeSinceStartupAsDouble;
            bool another = _venue;
            if (another)
            {
                Touches.CancelAll();
                Touches.Discard();
                _venue.gameObject.SetActive(false);
                Object.Destroy(_venue.gameObject);
                _scenery.Dispose();
                Layout = null;
            }
            Course = Course.Load(circuit);
            _length = Course.Length();
            _replay = new Replay(Course.ticks,Course.every,Course.cars);
            _venue = new GameObject(Course.Name).transform;
            _venue.SetParent(_root,false);
            _scenery = new SceneMeshes(scenery: true);
            Transform Add(Mesh mesh, Material material = null) => _scenery.Attach(_venue,_scenery.Own(mesh),material);
            if (Course.Tahoe)
            {
                _gate = null;
                _rendering.Sun(MobileRendering.Coast);
                VenueSky.Snow();
                Add(IslandGeometry.SnowGate(Course));
                var parts = _scenery.Read("Alpine","Snow road","Hills and forest","Resort");
                _scenery.Attach(_venue,parts[0].Mesh,_scenery.Road);
                _scenery.Attach(_venue,parts[1].Mesh,_scenery.Terrain,cast: true);
                _scenery.Attach(_venue,parts[2].Mesh,cast: true);
            }
            else
            {
                var scenery = VenueScene.Load(Course.id,_venue);
                _water = scenery.Water ?? 0;
                _rendering.Sun(scenery.Sun);
                if (_effects != null) _effects.Water = _water;
                _gate = Add(IslandGeometry.TouchGate(Course));
            }
            // The pictures of the circuit before stay loaded until somebody asks. Unity does that in the next frames, when its scenery is gone.
            if (another) Resources.UnloadUnusedAssets();
            _elapsed = 0;
            StopLive();
            double ms = (Time.realtimeSinceStartupAsDouble-start)*1000;
            DiagnosticsRecorder.Note("loads the circuit",ms);
            RecordSetup((long)Math.Round(ms));
        }

        private void RecordSetup(long loadMs = 0)
        {
            if (DiagnosticsRecorder.Instance) DiagnosticsRecorder.Instance.SetReplay(Course.id,Course.Name,CarCount,
                _rendering.Tier + (SmoothMedium ? " 4x MSAA" : ""),_rendering.Scale,loadMs,Live != null);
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
            _effects.Flush();
            if (Live != null) SetLive(true);
            else RecordSetup();
        }

        public void Reframe()
        {
            var size = new Vector2(Screen.width,Screen.height);
            var safe = Screen.safeArea;
            if (Layout != null && size == _screen && Layout.Safe == safe && _orientation == Screen.orientation) return;
            Touches.CancelAll();
            DiagnosticsRecorder.Note("fits the circuit to the screen");
            _screen = size;
            _orientation = Screen.orientation;
            var metrics = _platform.ReadDisplay();
            float scale = metrics.PointsWidth > 0 && metrics.PointsHeight > 0
                ? Mathf.Min(size.x,size.y) / Mathf.Min(metrics.PointsWidth.Value,metrics.PointsHeight.Value) : 1;
#if UNITY_EDITOR
            // iOS Game View presets report device pixels without UIKit point metrics.
            if (Mathf.Min(size.x,size.y) >= 1000 && Mathf.Max(size.x,size.y) > 2 * Mathf.Min(size.x,size.y)) scale = 3;
#endif
            Layout = new Controls(safe,size,scale,Course.camera,Course.Tahoe || Course.Raised);
            CourseView.Fit(_camera,Course,Layout.Area,size,Layout.Phone);
            _rendering.Fit(_camera,Course);
            _route.Fit(_camera,scale);
        }

        // Diagnostic only: the default stays 60 (BootstrapInfo); a tap on Stats > Refresh switches the open run's mode and target.
        private void ToggleRefresh()
        {
            var recorder = DiagnosticsRecorder.Instance;
            if (!recorder) return;
            string mode = RefreshModes.Next(recorder.RefreshMode);
            int? max = _platform.ReadDevice().MaxFramesPerSecond;
            if (!max.HasValue || max.Value <= 0) max = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            recorder.SetRefresh(mode,RefreshModes.TargetFor(mode,max));
        }

        private void Notice(string text)
        {
            _message = text;
            _until = Time.unscaledTime + 2;
        }

        public void Receive(int id, Phase phase, double time, Vector2 position)
        {
            if (DiagnosticsRecorder.Instance) DiagnosticsRecorder.Instance.Touched();
            if (_interrupted) return;
            Reframe();
            var hit = Layout.Hit(position,_stats && _stats.Visible);
            if ((Course.Tahoe || Course.Raised) && (hit == Control.Drawing || hit == Control.Trace)) hit = Control.None;
            int revision = Touches.Revision;
            var command = Touches.Receive(id,phase,time,hit,CourseView.Ground(_camera,position),Course);
            _route.Stamp(Touches,time);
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
                    Apply(next);
                    break;
                case Control.Msaa:
                    // Always seen at once: the switch is about Medium.
                    _msaa = !_msaa;
                    Apply(RenderTier.Medium);
                    break;
                case Control.Circuit:
                    LoadCircuit(Course.Tahoe ? Newport : "snowy-tahoe");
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
                case Control.Home:
                    Closing?.Invoke();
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

        public void Update()
        {
            if (Corpus.Poll()) SetGameplay(true);
            if (Live != null) PresentLive();
            else PresentReplay();
            _effects.Flush();
            if (_route.Refresh(Touches,_length)) DiagnosticsRecorder.Instance?.InkLatency.InkUpdated(Time.realtimeSinceStartupAsDouble);
            if (_gate) _gate.gameObject.SetActive(!Touches.Held(Control.Drawing));
        }

        private void PresentReplay()
        {
            if (!_paused) _elapsed = (_elapsed + Time.deltaTime) % _replay.Duration;
            _effects.Begin((float)_elapsed);
            for (int i = 0; i < CarCount; i++)
            {
                var pose = _replay.Sample(i,_elapsed);
                _views[i].Present(pose,Course,i,_elapsed,CarMotion.Of(Course,_replay,i,_elapsed));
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
            float seconds = Live.Host.Tick/60f;
            _effects.Begin(seconds);
            for (int i = 0; i < CarCount; i++)
            {
                var pose = Live.Pose(i);
                _views[i].Present(pose,Course,_script.Queries,CarMotion.Of(Live.Host.Race.Cars[i].State,seconds));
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

        public void Draw()
        {
            if (Layout != null) _hud.Draw(Layout,Touches,CarCount,_views[0].Paint,_audio.Muted,
                _stats && _stats.Visible,Time.unscaledTime < _until ? _message : LiveStatus(),Course.Tahoe,_rendering.Tier,
                RefreshModes.Label(DiagnosticsRecorder.Instance?.RefreshMode,Application.targetFrameRate),Live != null,Corpus.Label,Corpus.Running,_msaa);
        }
    }
}
