using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using RoadsterRace.Core.Diagnostics;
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
        private int _runNumber;
        private int _cars;
        private string _circuitId = "bootstrap", _circuitName = "Bootstrap skeleton";

        public void SetReplay(string id, string name, int cars, long loadMs = 0)
        {
            bool changed = _circuitId != id;
            if (!changed && _cars == cars) return;
            _cars = cars;
            _circuitId = id;
            _circuitName = name;
            if (!_firstFrameSeen || !_session.Running) return;
            _session.EndRun(ReadNow(), MakeEnvironment(), _epochMs());
            if (changed) _session.AddCircuitLoad(new LoadRecord
            {
                CircuitId = id, Choice = QualityName(), Ms = loadMs, Boot = false,
            });
            BeginRun();
        }
        private string _status = "Diagnostics starting";
        private string _lastExport = string.Empty;
        private PlatformReading _lastReading = new PlatformReading();

        public static DiagnosticsRecorder Instance { get; private set; }

        /// <summary>The record being built (null until the first frame, or until <see cref="Initialize"/>).</summary>
        public DiagnosticsSession Session => _session;

        /// <summary>One or two short lines for the overlay, refreshed about once a second.</summary>
        public string Status => _status;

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
            Application.lowMemory += OnLowMemory;
        }

        private void OnDisable()
        {
            Application.lowMemory -= OnLowMemory;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnLowMemory()
        {
            _memoryWarnings++;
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
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            _nextPollMs = _clockMs() + PollIntervalMs;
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
            }
            _session.Frame(now, hidden);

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

        private void BeginRun()
        {
            _runNumber++;
            _session.BeginRun(MakeContext(), ReadNow(), MakeEnvironment(), _epochMs());
        }

        /// <summary>Thermal state is polled once a second (iOS has a notification, but this keeps the plugin to plain calls).</summary>
        private void Poll()
        {
            PlatformReading reading = _platform.Read();
            reading.MemoryWarnings = _memoryWarnings;
            _lastReading = reading;
            if (reading.Thermal.HasValue)
            {
                _session.NoteThermal(reading.Thermal.Value, _epochMs());
            }
            _status = StatusLine();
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
            return "Run " + _runNumber + " · " + Mathf.FloorToInt((float)(seconds / 60)).ToString("00") + ":" + Mathf.FloorToInt((float)(seconds % 60)).ToString("00")
                + " active · " + fps.ToString("0.0") + " fps\nthermal " + thermal + " · memory " + memory
                + (_lastExport.Length > 0 ? "\n" + _lastExport : string.Empty);
        }

        private static string QualityName()
        {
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
                Mode = _cars == 0 ? "bootstrap-diagnostics" : $"rendering-only-replay-{_cars}",
                Camera = "fixed",
                Orientation = Screen.width >= Screen.height ? "landscape" : "portrait",
                Choice = QualityName(),
                Renderer = DiagnosticsPlatforms.GraphicsApi(),
            };
        }

        private RunEnvironment MakeEnvironment()
        {
            DisplayMetrics display = _platform.ReadDisplay();
            int displayWidth = Screen.currentResolution.width;
            return new RunEnvironment
            {
                QualityLevel = QualityName(),
                RenderWidth = Screen.width,
                RenderHeight = Screen.height,
                CssWidth = display.PointsWidth,
                CssHeight = display.PointsHeight,
                DevicePixelRatio = display.Scale,
                // Render target width over the display's current resolution width (1 = full native resolution).
                Scale = displayWidth > 0 ? (double)Screen.width / displayWidth : (double?)null,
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
            _pendingHidden = true;
            Autosave();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                _pendingHidden = true;
            }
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
                _session.EndRun(ReadNow(), MakeEnvironment(), epoch);
            }
            string json = DiagnosticsExport.ToJson(_session.Record);
            string path = Path.Combine(Application.persistentDataPath, DiagnosticsExport.FileName(_session.Record, epoch));
            File.WriteAllText(path, json, new UTF8Encoding(false));
            bool shared = share && _platform.Share(path);
            _lastExport = "Saved " + Path.GetFileName(path) + (shared ? " (share sheet open)" : string.Empty);
            BeginRun();
            _status = StatusLine();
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
                DiagnosticsRecord snapshot = _session.Snapshot(ReadNow(), MakeEnvironment(), _epochMs());
                File.WriteAllText(Path.Combine(Application.persistentDataPath, AutosaveFileName), DiagnosticsExport.ToJson(snapshot), new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning("[Diagnostics] Autosave failed: " + exception.Message);
            }
        }
    }
}
