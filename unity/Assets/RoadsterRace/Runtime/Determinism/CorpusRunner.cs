using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using RoadsterRace.Core.Diagnostics;
using RoadsterRace.Core.Host;
using RoadsterRace.Runtime.Diagnostics;
using UnityEngine;

namespace RoadsterRace.Runtime.Determinism
{
    /// <summary>
    /// NET-02.3.2: runs <see cref="CorpusRun"/> on one worker thread and shares its JSON. Everything that needs Unity or the
    /// iOS plugin (assets, paths, device readings, the share sheet) stays on the main thread. Test data and a diagnostic, not
    /// part of the game.
    /// </summary>
    public sealed class CorpusRunner
    {
        private const int StackBytes = 8 * 1024 * 1024;

        /// <summary>Tests set this to run a few races only. The export then says that it is not a full run.</summary>
        public static Func<string, bool> Only;

        private readonly IDiagnosticsPlatform _platform;
        private double _started;

        public CorpusRunner(IDiagnosticsPlatform platform)
        {
            _platform = platform;
        }

        /// <summary>The current or last run, or null.</summary>
        public CorpusRun Run { get; private set; }
        /// <summary>From the start until <see cref="Poll"/> has written the final file.</summary>
        public bool Running { get; private set; }
        public string Path { get; private set; }

        public string Label
        {
            get
            {
                if (Run == null) return "Corpus";
                if (Running) return "Corpus · " + Run.Done + "/" + Run.Total;
                return Run.Passed ? "Corpus · OK" : Run.Failed > 0 ? "Corpus · " + Run.Failed + " DIFFER" : "Corpus · PROBLEM";
            }
        }

        /// <summary>Starts a run. After a finished one it opens the share sheet for that file again.</summary>
        public void Press()
        {
            if (Running) return;
            if (Path != null && File.Exists(Path))
            {
                _platform.Share(Path);
                return;
            }
            DeviceInfo device = _platform.ReadDevice();
            string machine = new string((device.Machine ?? "device").Select(c => char.IsLetterOrDigit(c) || c == ',' ? c : '-').ToArray());
            string path = System.IO.Path.Combine(Application.persistentDataPath, "roadster-net0232-" + machine + "-" +
                DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH-mm-ss'Z'", CultureInfo.InvariantCulture) + ".json");
            var packs = Resources.LoadAll<TextAsset>("Corpus").Select(a => new KeyValuePair<string, byte[]>(a.name, a.bytes)).ToList();
            var runtime = new List<KeyValuePair<string, string>>();
            void Add(string key, string value) => runtime.Add(new KeyValuePair<string, string>(key, value));
            Add("machine", device.Machine);
            Add("os", device.SystemName + " " + device.SystemVersion);
            Add("unity", device.UnityVersion);
            Add("scriptingBackend", device.ScriptingBackend);
            Add("architecture", System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString());
            Add("buildId", DiagnosticsRecorder.BuildId());
            runtime.AddRange(Readings());
            Run = new CorpusRun(packs, runtime, Only, json =>
            {
                // A copy for a run that is stopped. A failed write must not end the run; the last write reports it.
                try { File.WriteAllText(path, json, new UTF8Encoding(false)); }
                catch (IOException) { }
            });
            Path = path;
            Running = true;
            _started = Time.realtimeSinceStartupAsDouble;
            new Thread(Run.Execute, StackBytes) { IsBackground = true, Name = "Corpus" }.Start();
        }

        /// <summary>Call once per frame. True on the frame that ends a run, after the final file was written and shared.</summary>
        public bool Poll()
        {
            if (!Running || !Run.Ended) return false;
            Running = false;
            var end = Readings();
            end.Add(new KeyValuePair<string, string>("seconds",
                (Time.realtimeSinceStartupAsDouble - _started).ToString("0.0", CultureInfo.InvariantCulture)));
            try
            {
                File.WriteAllText(Path, Run.ToJson(true, end), new UTF8Encoding(false));
                _platform.Share(Path);
            }
            catch (Exception exception)
            {
                Debug.LogError("[Corpus] " + exception.Message);
                Path = null;
            }
            return true;
        }

        /// <summary>Ends the worker at its next tick.</summary>
        public void Stop()
        {
            Run?.Cancel();
        }

        private List<KeyValuePair<string, string>> Readings()
        {
            PlatformReading reading = _platform.Read();
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("utc", DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)),
                new KeyValuePair<string, string>("thermal", reading.Thermal.HasValue ? ThermalStates.Name(reading.Thermal.Value) : null),
                new KeyValuePair<string, string>("physFootprintBytes", reading.PhysFootprintBytes?.ToString(CultureInfo.InvariantCulture)),
            };
        }
    }
}
