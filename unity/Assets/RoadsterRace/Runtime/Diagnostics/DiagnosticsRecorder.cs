using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using RoadsterRace.Core.Diagnostics;
using Unity.Profiling;
using UnityEngine;

namespace RoadsterRace.Runtime.Diagnostics
{
    /// <summary>What an export wrote and whether the share sheet was opened.</summary>
    public readonly struct ExportResult
    {
        public ExportResult(string path, string json, bool shared)
        {
            Path = path;
            Json = json;
            Shared = shared;
        }

        public string Path { get; }
        public string Json { get; }
        public bool Shared { get; }
    }

    /// <summary>
    /// U1.3 native performance diagnostics. Created before the first scene loads, it measures from launch: the cold launch,
    /// frame intervals, memory and thermal readings (every 15 s of active time and at the ten-minute mark), and exports the
    /// U0.10 record as JSON through the share sheet. The measuring is Update-driven and allocation-free per frame; the
    /// pure rules live in RoadsterRace.Core.Diagnostics. One record covers one app launch.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DiagnosticsRecorder : MonoBehaviour
    {
        public const string AutosaveFileName = "roadster-u13-latest.json";
        private const double PollIntervalMs = 1000;

        private static double s_managedStartMs;
        private static long s_managedStartEpochMs;

        private IDiagnosticsPlatform _platform;
        private DiagnosticsSession _session;
        private Func<double> _clockMs;
        private Func<long> _epochMs;
        private double _managedStartMs;
        private long _managedStartEpochMs;
        private bool _firstFrameSeen;
        private bool _pendingHidden;
        private int _memoryWarnings;
        private int _lastWidth;
        private int _lastHeight;
        private double _nextPollMs;
        private IPresentSource _presentSource;
        private IFrameWorkSource _workSource;
        private readonly PresentSample[] _presentBuffer = new PresentSample[64];
        private readonly FrameWork[] _workBuffer = new FrameWork[8];
        private int _runNumber;
        private int _cars;
        private bool _live;
        private string _circuitId = "bootstrap", _circuitName = "Bootstrap skeleton";
        private string _screen;
        private int? _screenCars, _screenLaps;

        private string _refreshMode = RefreshModes.Capped60;
        private string _tier;
        private float _renderScale = 1;
        private ProfilerRecorder _drawCalls;
        private long? _peakDrawCalls;
        private int _firstSample;
        private bool _launchReady, _held;
        private RecordDetails _details;
        private double? _lastUpdateMs;
        private double? _touchedMs, _interruptedMs;

        /// <summary>The U1.7.3 mode of the open run (capped-60 until a diagnostic run selects native-max).</summary>
        public string RefreshMode => _refreshMode;

        /// <summary>The input-to-ink submission proxy (U1.7.3); exported with the record. Not display latency.</summary>
        public InkLatencyProbe InkLatency { get; } = new InkLatencyProbe();

        /// <summary>U3.3.17: the app does this in the current frame, for the list of long frames. A fixed text: also for races.</summary>
        public static void Note(string what, double? ms = null)
        {
            if (Instance) Instance._details?.Note(what, ms);
        }

        /// <summary>The same for a part that has just ended. <paramref name="start"/> is <c>Stopwatch.GetTimestamp()</c> at its start.</summary>
        public static void Took(string what, long start)
        {
            if (Instance) Instance._details?.Note(what, (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }

        /// <summary>
        /// Diagnostic refresh switch. The open run ends with the old target, then the target is applied and a new run begins,
        /// so every run has one mode and one target. Awake keeps the 60 fps default; nothing else changes the target.
        /// </summary>
        public void SetRefresh(string mode, int target)
        {
            if (mode == _refreshMode && target == Application.targetFrameRate) return;
            bool running = _firstFrameSeen && _session.Running;
            if (running) EndRun(_epochMs());
            Application.targetFrameRate = target;
            _refreshMode = mode;
            if (running) BeginRun();
            _newStatus = _session != null;
        }

        /// <summary>
        /// Q157: frame metrics cover active gameplay (countdown and racing). A host with menus or results calls this with false
        /// while they show; that time is counted as excluded and the run continues, so one run can cover back-to-back races.
        /// The replay scenes never call it: everything there is active.
        /// </summary>
        public void SetGameplay(bool active)
        {
            EnsureInitialized();
            _session.SetGameplay(active, PresentNow());
        }

        /// <summary>
        /// U2.0.2: the scene's frame has been rendered and is about to be submitted. The first one without the splash is the
        /// frame the first stable frame is counted from.
        /// </summary>
        public void SceneRendered(bool splashFinished)
        {
            if (_launchReady || !splashFinished || _presentSource == null) return;
            _launchReady = true;
            _presentSource.MarkReady();
        }

        /// <summary>U2.0.2: a launch touched before it was stable does not count, so the trace says when the first touch came.</summary>
        public void Touched()
        {
            _touchedMs ??= PresentNow();
        }

        /// <summary>The open run's simulation figures (U2.2.2); null between runs and before the first frame.</summary>
        public SimulationSampler Simulation => _session?.Simulation;

        /// <param name="live">The C# simulation moves the cars (U2.2) instead of a recorded trajectory.</param>
        public void SetReplay(string id, string name, int cars, string tier, float scale, long loadMs = 0, bool live = false)
        {
            bool changed = _circuitId != id || live && !_live;
            if (!changed && _cars == cars && tier == _tier && scale == _renderScale && live == _live) return;
            bool running = _firstFrameSeen && _session.Running;
            if (running) EndRun(_epochMs());
            _tier = tier;
            _renderScale = scale;
            _cars = cars;
            _live = live;
            _circuitId = id;
            _circuitName = name;
            if (!running && !_held) return;
            if (changed) _session.AddCircuitLoad(new LoadRecord
            {
                CircuitId = id, Choice = QualityName(), Ms = loadMs, Boot = false,
            });
            if (running) BeginRun();
        }

        /// <summary>
        /// Ends the open run and begins the next one at the end of this frame: for several changes at once, which would each leave an
        /// empty run (U3.2.8.b.7).
        /// </summary>
        public void Hold()
        {
            if (!_firstFrameSeen || !_session.Running) return;
            EndRun(_epochMs());
            _held = true;
        }

        /// <summary>
        /// U3.1.5: names the screen being measured, which gets a run of its own, in place of the replay's mode. Null returns to
        /// the replay's mode.
        /// </summary>
        public void SetScreen(string mode, int? cars = null, int? laps = null)
        {
            if (mode == _screen && cars == _screenCars && laps == _screenLaps) return;
            Note(mode == null ? "leaves the screens" : "shows " + mode);
            bool running = _firstFrameSeen && _session.Running;
            if (running) EndRun(_epochMs());
            _screen = mode;
            _screenCars = cars;
            _screenLaps = laps;
            if (running) BeginRun();
        }

        private string _status = "Diagnostics starting";
        private bool _newStatus;
        private string _lastExport = string.Empty;
        private PlatformReading _lastReading = new PlatformReading();

        public static DiagnosticsRecorder Instance { get; private set; }

        /// <summary>The record being built (null until the first frame, or until <see cref="Initialize"/>).</summary>
        public DiagnosticsSession Session => _session;

        /// <summary>One or two short lines for the overlay, refreshed about once a second.</summary>
        public string Status
        {
            get
            {
                // Made for the display only while it shows: a race with the display off builds no text.
                if (_newStatus) _status = StatusLine();
                _newStatus = false;
                return _status;
            }
        }

        public string LastExport => _lastExport;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void MarkManagedStart()
        {
            s_managedStartMs = Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
            s_managedStartEpochMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoCreate()
        {
            if (Instance != null)
            {
                return;
            }
            var host = new GameObject("Diagnostics") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(host);
            host.AddComponent<DiagnosticsRecorder>();
            host.AddComponent<DiagnosticsOverlay>();
        }

        private void Awake()
        {
            Instance = this;
            // Keep the screen lit through a twelve-minute measurement (iOS locks sooner by default).
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        private void OnEnable()
        {
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
            _details ??= new RecordDetails();
            Application.lowMemory += OnLowMemory;
        }

        private void OnDisable()
        {
            _drawCalls.Dispose();
            Application.lowMemory -= OnLowMemory;
        }

        private void OnDestroy()
        {
            _details?.Dispose();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnLowMemory()
        {
            Note("iOS warns about memory");
            _memoryWarnings++;
            _session?.NoteMemoryWarning(_platform.Read().PhysFootprintBytes, _epochMs());
        }

        /// <summary>
        /// Sets the platform and clocks. Called once, by the first frame with the defaults or by a test before it.
        /// The managed start is when managed code first ran (the web record's "page").
        /// </summary>
        public void Initialize(IDiagnosticsPlatform platform, Func<double> clockMs, Func<long> epochMs, double managedStartMs, long managedStartEpochMs)
        {
            if (_session != null)
            {
                throw new InvalidOperationException("Diagnostics are already initialized.");
            }
            _platform = platform;
            _clockMs = clockMs;
            _epochMs = epochMs;
            _managedStartMs = managedStartMs;
            _managedStartEpochMs = managedStartEpochMs;
            _session = new DiagnosticsSession(BuildId(), _epochMs());
            _session.SetDevice(_platform.ReadDevice());
            _session.Record.InkLatency = InkLatency;
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            _nextPollMs = _clockMs() + PollIntervalMs;
            _presentSource = _platform.StartPresentSource();
            _workSource = _platform.StartFrameWorkSource();
        }

        private double? PresentNow()
        {
            return _presentSource?.NowMs;
        }

        private void EnsureInitialized()
        {
            if (_session == null)
            {
                Initialize(DiagnosticsPlatforms.Create(), DefaultClockMs, DefaultEpochMs, s_managedStartMs, s_managedStartEpochMs);
            }
        }

        private static double DefaultClockMs()
        {
            return Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
        }

        private static long DefaultEpochMs()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        public static string BuildId()
        {
            string guid = Application.buildGUID;
            string suffix = string.IsNullOrEmpty(guid) ? "editor" : guid.Substring(0, Math.Min(8, guid.Length));
            return "unity-" + Application.version + "-" + suffix;
        }

        private void Update()
        {
            EnsureInitialized();
            double now = _clockMs();
            if (!_firstFrameSeen)
            {
                OnFirstFrame(now);
            }

            bool hidden = _pendingHidden;
            _pendingHidden = false;
            if (Screen.width != _lastWidth || Screen.height != _lastHeight)
            {
                _lastWidth = Screen.width;
                _lastHeight = Screen.height;
                _session.MarkResized();
                Note("the screen has another size");
            }
            if (hidden) _session.Resume(PresentNow());
            DrainFrameSources();
            _session.Frame(now, hidden);
            RecordDetails.LongFrame entry = _details.Frame(now - _lastUpdateMs ?? 0, _lastUpdateMs.HasValue && !hidden, _epochMs());
            if (entry != null) entry.Screen = Mode();
            _lastUpdateMs = now;
            // The counter describes the previous frame. Skip the transition
            // and first complete frame to avoid charging the previous tier.
            if (!hidden && Time.frameCount >= _firstSample && _drawCalls.Valid && _drawCalls.LastValue > 0)
                _peakDrawCalls = Math.Max(_peakDrawCalls ?? 0, _drawCalls.LastValue);

            if (_session.ProbeDue)
            {
                _lastReading = ReadNow();
                _session.AddProbe(_lastReading, _epochMs());
            }
            if (now >= _nextPollMs)
            {
                _nextPollMs = now + PollIntervalMs;
                Poll();
            }
        }

        // The screens have changed by now.
        private void LateUpdate()
        {
            if (!_held) return;
            _held = false;
            if (!_session.Running) BeginRun();
        }

        private void OnFirstFrame(double now)
        {
            _firstFrameSeen = true;
            long epoch = _epochMs();
            long? processStart = _platform.ProcessStartEpochMs();
            _session.AddLaunch(new LaunchRecord
            {
                AtEpochMs = epoch,
                ProcessToPageMs = processStart.HasValue ? _managedStartEpochMs - processStart.Value : (long?)null,
                PageToSceneReadyMs = (long)Math.Round(now - _managedStartMs),
                ProcessToSceneReadyMs = processStart.HasValue ? epoch - processStart.Value : (long?)null,
            });
            _session.AddCircuitLoad(new LoadRecord
            {
                CircuitId = _circuitId,
                Choice = QualityName(),
                Ms = (long)Math.Round(now - _managedStartMs),
                Boot = true,
            });
            _lastReading = ReadNow();
            if (_lastReading.Thermal.HasValue)
            {
                _session.NoteThermal(_lastReading.Thermal.Value, epoch);
            }
            BeginRun();
        }

        /// <summary>Display and CPU/GPU reports of finished frames. Each carries its own time, so reading them late is harmless.</summary>
        private void DrainFrameSources()
        {
            if (_presentSource != null)
            {
                int count;
                do
                {
                    int lost;
                    count = _presentSource.Drain(_presentBuffer, out lost);
                    for (int i = 0; i < count; i++) _session.Present(_presentBuffer[i]);
                    _session.PresentGap(lost);
                }
                while (count == _presentBuffer.Length);
            }
            if (_workSource != null)
            {
                int count = _workSource.Drain(_workBuffer);
                for (int i = 0; i < count; i++)
                {
                    _session.Work(_workBuffer[i]);
                    _details.Work(_workBuffer[i]);
                }
            }
        }

        private void SyncClocks()
        {
            long epoch = _epochMs();
            double? present = PresentNow();
            _session.SetEpochOffsets(epoch - _clockMs(), present.HasValue ? epoch - present.Value : (double?)null);
        }

        private void EndRun(long epochMs)
        {
            DrainFrameSources();
            PlatformReading reading = ReadNow();
            _details.Memory(Mode(), QualityName(), reading.PhysFootprintBytes);
            _session.EndRun(reading, MakeEnvironment(), epochMs);
        }

        private string Mode()
        {
            return _screen ?? (_cars == 0 ? "bootstrap-diagnostics" : _live ? $"live-simulation-{_cars}" : $"rendering-only-replay-{_cars}");
        }

        private void BeginRun()
        {
            // Frames finished before the run (the engine keeps a short history from launch) are not part of it.
            DrainFrameSources();
            _peakDrawCalls = null;
            _firstSample = Time.frameCount + 2;
            _runNumber++;
            _session.BeginRun(MakeContext(), ReadNow(), MakeEnvironment(), _epochMs(), PresentNow());
            SyncClocks();
        }

        /// <summary>Thermal state is polled once a second (iOS has a notification, but this keeps the plugin to plain calls).</summary>
        private void Poll()
        {
            PlatformReading reading = ReadNow();
            _lastReading = reading;
            _session.NoteFootprint(reading.PhysFootprintBytes);
            SyncClocks();
            if (reading.Thermal.HasValue)
            {
                _session.NoteThermal(reading.Thermal.Value, _epochMs());
            }
            _newStatus = true;
        }

        private PlatformReading ReadNow()
        {
            PlatformReading reading = _platform.Read();
            reading.MemoryWarnings = _memoryWarnings;
            return reading;
        }

        private string StatusLine()
        {
            double seconds = _session.ActiveMs / 1000.0;
            double runMs = _session.ActiveMs - _session.Record.ActiveMs;
            double fps = _session.Running && runMs > 0 ? _session.ActiveFrames / runMs * 1000.0 : 0;
            string thermal = _lastReading.Thermal.HasValue ? ThermalStates.Name(_lastReading.Thermal.Value) : "n/a";
            string memory = _lastReading.PhysFootprintBytes.HasValue
                ? (_lastReading.PhysFootprintBytes.Value / 1048576.0).ToString("0") + " MB"
                : "n/a";
            string shown = _session.PresentedFrames.HasValue && _session.PresentedMs > 0
                ? (_session.PresentedFrames.Value / _session.PresentedMs * 1000.0).ToString("0.0")
                : "n/a";
            return "Run " + _runNumber + " · " + Mathf.FloorToInt((float)(seconds / 60)).ToString("00") + ":" + Mathf.FloorToInt((float)(seconds % 60)).ToString("00")
                + " active · " + fps.ToString("0.0") + " fps · shown " + shown + "\nrefresh " + _refreshMode + " @ " + Application.targetFrameRate + " · ink proxy " + InkLatency.Samples.Count
                + "\nthermal " + thermal + " · memory " + memory + " · warn " + _memoryWarnings
                + (_lastExport.Length > 0 ? "\n" + _lastExport : string.Empty);
        }

        private string QualityName()
        {
            if (_tier != null) return _tier;
            string[] names = QualitySettings.names;
            int level = QualitySettings.GetQualityLevel();
            return level >= 0 && level < names.Length ? names[level] : "unknown";
        }

        private RunContext MakeContext()
        {
            return new RunContext
            {
                CircuitId = _circuitId,
                CircuitName = _circuitName,
                Mode = Mode(),
                Laps = _screen != null ? _screenLaps : _live ? 1 : (int?)null,
                Cars = _screen != null ? _screenCars : _live ? _cars : (int?)null,
                Camera = "fixed",
                Orientation = Screen.width >= Screen.height ? "landscape" : "portrait",
                Choice = QualityName(),
                Renderer = DiagnosticsPlatforms.GraphicsApi(),
                RefreshMode = _refreshMode,
            };
        }

        private RunEnvironment MakeEnvironment()
        {
            DisplayMetrics display = _platform.ReadDisplay();
            return new RunEnvironment
            {
                QualityLevel = QualityName(),
                RenderWidth = (int)(Screen.width * _renderScale),
                RenderHeight = (int)(Screen.height * _renderScale),
                PeakDrawCalls = _peakDrawCalls,
                CssWidth = display.PointsWidth,
                CssHeight = display.PointsHeight,
                DevicePixelRatio = display.Scale,
                Scale = _renderScale,
                TargetFrameRate = Application.targetFrameRate,
            };
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused)
            {
                return;
            }
            // The interval across the pause is not active time; and write what has been measured, in case the app is ended in the background.
            Hide();
            Autosave();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                Hide();
            }
        }

        private void ReadLaunch()
        {
            LaunchTrace trace = _presentSource?.ReadLaunch();
            if (trace != null)
            {
                trace.TouchedMs = _touchedMs;
                trace.InterruptedMs = _interruptedMs;
            }
            _session.Record.LaunchTrace = trace;
        }

        private void Hide()
        {
            _pendingHidden = true;
            _interruptedMs ??= PresentNow();
            _session?.Suspend(PresentNow());
        }

        /// <summary>
        /// Ends the run, writes the record to a file in the app's documents folder and (when asked) opens the share sheet.
        /// Measuring continues in a new run on the same record, so the ten-minute clock keeps running.
        /// </summary>
        public ExportResult Export(bool share)
        {
            EnsureInitialized();
            if (!_firstFrameSeen)
            {
                throw new InvalidOperationException("Nothing is recorded before the first frame.");
            }
            long epoch = _epochMs();
            if (_session.Running)
            {
                EndRun(epoch);
            }
            ReadLaunch();
            string json = _details.AddTo(DiagnosticsExport.ToJson(_session.Record));
            string path = Path.Combine(Application.persistentDataPath, DiagnosticsExport.FileName(_session.Record, epoch));
            File.WriteAllText(path, json, new UTF8Encoding(false));
            bool shared = share && _platform.Share(path);
            _lastExport = "Saved " + Path.GetFileName(path) + (shared ? " (share sheet open)" : string.Empty);
            BeginRun();
            Note("writes the export");
            _newStatus = true;
            return new ExportResult(path, json, shared);
        }

        /// <summary>Writes the record so far (the open run as an in-progress entry) to the autosave file. Never throws.</summary>
        public void Autosave()
        {
            if (_session == null || !_firstFrameSeen)
            {
                return;
            }
            try
            {
                ReadLaunch();
                DiagnosticsRecord snapshot = _session.Snapshot(ReadNow(), MakeEnvironment(), _epochMs());
                File.WriteAllText(Path.Combine(Application.persistentDataPath, AutosaveFileName), _details.AddTo(DiagnosticsExport.ToJson(snapshot)), new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning("[Diagnostics] Autosave failed: " + exception.Message);
            }
        }
    }
}
