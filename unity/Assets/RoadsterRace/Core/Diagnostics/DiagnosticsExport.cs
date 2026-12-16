using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>
    /// Writes a <see cref="DiagnosticsRecord"/> as the U0.10 JSON export (schema 1, same field names) plus Unity additions.
    /// Every U0.10 field is either filled or null; each null path is listed once in the top-level <c>unavailable</c> array
    /// with its reason, so the file says what the platform could not report. Output is deterministic and independent of
    /// the current culture.
    /// </summary>
    public static class DiagnosticsExport
    {
        public const string Source = "unity-u1.3";

        public static readonly string ScopeMemory =
            "physFootprintBytes is the whole Unity app process (task_vm_info.phys_footprint, what Xcode and jetsam count). "
            + "Unity runs in one process, so unlike the web record's Capacitor-only number this includes the engine, GPU resources "
            + "and the managed heap; never compare the two as totals. managedHeapBytes is the garbage-collected heap alone.";
        public static readonly string ScopeThermal =
            "ProcessInfo.thermalState: nominal, fair, serious or critical, as iOS reports it; not a temperature. "
            + "Sampled once a second, so a change is stamped within about a second.";
        public static readonly string ScopeFrames =
            "Intervals between Update calls (Stopwatch time) while a run is going, from the frame sampler; background, lock, "
            + "focus-change and loading intervals are excluded. racingMs is accumulated active (measured) time. Jank: intervals "
            + "over 20 ms (missed 60 Hz) and 34 ms (under 30 Hz). Percentiles are nearest-rank. Rendering-only replay, "
            + "no simulation. peakDrawCalls includes the HUD and render passes. scale is the URP request relative to screen "
            + "pixels. Render dimensions are derived from that request. cssWidth and cssHeight are in points.";
        public static readonly string ScopeColdLaunch =
            "From process start (sysctl) to the first managed code, and to the first Update of the bootstrap scene. "
            + "pageToHomeMs is unavailable: the skeleton has no Home screen.";
        public static readonly string ScopeCircuitLoad =
            "Boot measures first managed code to first Update. Circuit switches measure synchronous scene replacement.";

        public static readonly string ScopeInkLatency =
            "Proxy only, not display latency: for the first ink point of each stroke, milliseconds from the touch event's own timestamp "
            + "to the frame that gave the point to the ink line (updateMs) and to the end of that frame's render submission "
            + "(submitMs). CPU-side clocks on one timeline; GPU work, scan-out and panel response are excluded, so a camera measurement "
            + "is always larger.";

        private const string DefaultReason = "Not reported on this platform (the iOS plugin supplies it).";

        private static readonly Dictionary<string, string> Reasons = new Dictionary<string, string>
        {
            ["launches[].pageToHomeMs"] = "The Unity skeleton has no Home screen.",
            ["tenMinute"] = "Fewer than ten minutes of active time were recorded.",
            ["races[].laps"] = "The bootstrap scene has no race.",
            ["races[].cars"] = "The bootstrap scene has no cars.",
            ["races[].effectiveFps"] = "No active time was recorded in this run.",
            ["races[].frames.frameP50Ms"] = "No active frame interval was recorded in this run.",
            ["races[].frames.frameP95Ms"] = "No active frame interval was recorded in this run.",
            ["races[].frames.frameP99Ms"] = "No active frame interval was recorded in this run.",
            ["races[].frames.frameMaxMs"] = "No active frame interval was recorded in this run.",
            ["races[].frames.peakDrawCalls"] = "No positive draw counter sample after the run transition.",
            ["races[].frames.stepDownPending"] = "Unity has no Auto graphics tier.",
            ["races[].frames.countdownFrames"] = "The skeleton has no countdown phase.",
            ["races[].frames.otherFrames"] = "The skeleton has no other race phases.",
            ["races[].frames.coveredFrames"] = "The skeleton has no full-screen panels over a race.",
            ["races[].frames.coveredMs"] = "The skeleton has no full-screen panels over a race.",
            ["races[].frames.lateStart"] = "The skeleton has no race countdown to start late.",
            ["races[].frames.lateVisible"] = "The skeleton has no race countdown to start late.",
            ["inkLatencyProxy.samples[].submitMs"] = "The render pipeline reported no end of submission for that frame.",
        };

        public static string FileName(DiagnosticsRecord record, long nowEpochMs)
        {
            string machine = record.Device != null && !string.IsNullOrEmpty(record.Device.Machine) ? record.Device.Machine : "device";
            return "roadster-u13-" + SafeName(machine) + "-" + Iso(nowEpochMs).Replace(':', '-').Replace('.', '-') + ".json";
        }

        private static string SafeName(string value)
        {
            var builder = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                builder.Append(char.IsLetterOrDigit(c) || c == ',' || c == '-' || c == '_' ? c : '_');
            }
            return builder.ToString();
        }

        public static string Iso(long epochMs)
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(epochMs).UtcDateTime
                .ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }

        public static string ToJson(DiagnosticsRecord record)
        {
            JObj root = Build(record);
            var nulls = new List<string>();
            CollectNulls(root, string.Empty, nulls);
            var unavailable = new List<object>();
            foreach (string path in nulls)
            {
                string reason;
                if (!Reasons.TryGetValue(path, out reason))
                {
                    reason = DefaultReason;
                }
                unavailable.Add(new JObj().Add("path", path).Add("reason", reason));
            }
            root.Add("unavailable", unavailable);

            var builder = new StringBuilder(32 * 1024);
            Write(builder, root, 0);
            builder.Append('\n');
            return builder.ToString();
        }

        private static JObj Build(DiagnosticsRecord r)
        {
            var races = new List<object>();
            foreach (RunRecord run in r.Runs)
            {
                races.Add(BuildRun(run));
            }
            var probes = new List<object>();
            foreach (Probe probe in r.Probes)
            {
                probes.Add(BuildProbe(probe));
            }
            var launches = new List<object>();
            foreach (LaunchRecord launch in r.Launches)
            {
                launches.Add(new JObj()
                    .Add("at", Iso(launch.AtEpochMs))
                    .Add("processToPageMs", launch.ProcessToPageMs)
                    .Add("pageToHomeMs", null)
                    .Add("pageToSceneReadyMs", launch.PageToSceneReadyMs)
                    .Add("processToSceneReadyMs", launch.ProcessToSceneReadyMs));
            }
            var loads = new List<object>();
            foreach (LoadRecord load in r.CircuitLoads)
            {
                loads.Add(new JObj().Add("circuitId", load.CircuitId).Add("choice", load.Choice).Add("ms", load.Ms).Add("boot", load.Boot));
            }
            var thermal = new List<object>();
            foreach (ThermalChange change in r.ThermalChanges)
            {
                thermal.Add(new JObj().Add("epochMs", change.EpochMs).Add("state", ThermalStates.Name(change.State)));
            }

            return new JObj()
                .Add("schema", DiagnosticsRecord.Schema)
                .Add("source", Source)
                .Add("scope", new JObj()
                    .Add("memory", ScopeMemory)
                    .Add("thermal", ScopeThermal)
                    .Add("frames", ScopeFrames)
                    .Add("coldLaunch", ScopeColdLaunch)
                    .Add("circuitLoad", ScopeCircuitLoad))
                .Add("startedAt", Iso(r.StartedAtEpochMs))
                .Add("buildId", r.BuildId)
                .Add("device", BuildDevice(r.Device))
                .Add("launches", launches)
                .Add("circuitLoads", loads)
                .Add("races", races)
                .Add("racingMs", r.ActiveMs)
                .Add("probes", probes)
                .Add("tenMinute", r.TenMinute != null ? BuildProbe(r.TenMinute) : null)
                .Add("thermalChanges", thermal)
                .Add("inkLatencyProxy", BuildInkLatency(r.InkLatency));
        }

        private static JObj BuildInkLatency(InkLatencyProbe probe)
        {
            probe = probe ?? new InkLatencyProbe();
            var samples = new List<object>();
            var updates = new List<double>();
            var submits = new List<double>();
            foreach (InkLatencyProbe.Sample sample in probe.Samples)
            {
                samples.Add(new JObj().Add("updateMs", Round(sample.UpdateMs)).Add("submitMs", Round(sample.SubmitMs)));
                updates.Add(sample.UpdateMs);
                if (sample.SubmitMs.HasValue) submits.Add(sample.SubmitMs.Value);
            }
            var result = new JObj()
                .Add("kind", "input-to-ink-cpu-submission-proxy")
                .Add("displayLatency", false)
                .Add("definition", ScopeInkLatency)
                .Add("strokes", probe.Samples.Count)
                .Add("dropped", probe.Dropped);
            if (updates.Count > 0)
            {
                result.Add("updateMs", Summary(updates)).Add("submitMs", submits.Count > 0 ? Summary(submits) : new JObj().Add("count", 0));
            }
            return result.Add("samples", samples);
        }

        private static JObj Summary(List<double> values)
        {
            return new JObj()
                .Add("count", values.Count)
                .Add("median", Round(InkLatencyProbe.Median(values)))
                .Add("min", Round(values.Min()))
                .Add("max", Round(values.Max()));
        }

        private static JObj BuildDevice(DeviceInfo d)
        {
            d = d ?? new DeviceInfo();
            return new JObj()
                .Add("machine", d.Machine)
                .Add("systemName", d.SystemName)
                .Add("systemVersion", d.SystemVersion)
                .Add("appVersion", d.AppVersion)
                .Add("appBuild", d.AppBuild)
                .Add("nativeWidth", d.NativeWidth)
                .Add("nativeHeight", d.NativeHeight)
                .Add("maxFramesPerSecond", d.MaxFramesPerSecond)
                .Add("unityVersion", d.UnityVersion)
                .Add("graphicsApi", d.GraphicsApi)
                .Add("scriptingBackend", d.ScriptingBackend);
        }

        private static JObj BuildProbe(Probe p)
        {
            return new JObj()
                .Add("epochMs", p.EpochMs)
                .Add("racingMs", p.ActiveMs)
                .Add("thermalState", p.Thermal.HasValue ? ThermalStates.Name(p.Thermal.Value) : null)
                .Add("physFootprintBytes", p.PhysFootprintBytes)
                .Add("availableBytes", p.AvailableBytes)
                .Add("lowPowerMode", p.LowPowerMode)
                .Add("memoryWarnings", p.MemoryWarnings)
                .Add("managedHeapBytes", p.ManagedHeapBytes);
        }

        private static JObj BuildRun(RunRecord run)
        {
            RunContext c = run.Context ?? new RunContext();
            FrameSummary f = run.Frames;
            RunEnvironment start = run.StartEnvironment ?? new RunEnvironment();
            RunEnvironment end = run.EndEnvironment ?? new RunEnvironment();
            long racingMs = (long)Math.Round(f.ActiveMs);
            double? effectiveFps = racingMs > 0 ? Math.Round(f.TotalFrames / (racingMs / 1000.0), 1) : (double?)null;

            JObj frames = new JObj()
                .Add("sessionStartLevel", start.QualityLevel)
                .Add("level", end.QualityLevel)
                .Add("changesDuring", new List<object>())
                .Add("stepDownPending", null)
                .Add("scale", Round(end.Scale))
                .Add("renderWidth", end.RenderWidth)
                .Add("renderHeight", end.RenderHeight)
                .Add("peakDrawCalls", end.PeakDrawCalls)
                .Add("cssWidth", end.CssWidth)
                .Add("cssHeight", end.CssHeight)
                .Add("devicePixelRatio", Round(end.DevicePixelRatio))
                .Add("frames", f.Frames)
                .Add("totalFrames", f.TotalFrames)
                .Add("truncated", f.Truncated)
                .Add("frameP50Ms", Round(f.P50Ms))
                .Add("frameP95Ms", Round(f.P95Ms))
                .Add("frameP99Ms", Round(f.P99Ms))
                .Add("frameMaxMs", Round(f.MaxMs))
                .Add("racingMs", racingMs)
                .Add("over20Frames", f.Over20Frames)
                .Add("over34Frames", f.Over34Frames)
                .Add("slowFrames", f.SlowFrames)
                .Add("countdownFrames", null)
                .Add("otherFrames", null)
                .Add("hiddenIntervals", f.HiddenIntervals)
                .Add("loadingIntervals", f.LoadingIntervals)
                .Add("coveredFrames", null)
                .Add("coveredMs", null)
                .Add("lateStart", null)
                .Add("lateVisible", null)
                .Add("resized", run.Resized)
                .Add("levelAtStart", start.QualityLevel)
                .Add("changesBefore", new List<object>())
                .Add("targetFrameRate", end.TargetFrameRate);

            return new JObj()
                .Add("circuitId", c.CircuitId)
                .Add("circuitName", c.CircuitName)
                .Add("mode", c.Mode)
                .Add("laps", c.Laps)
                .Add("cars", c.Cars)
                .Add("camera", c.Camera)
                .Add("orientation", c.Orientation)
                .Add("choice", c.Choice)
                .Add("renderer", c.Renderer)
                .Add("refresh", new JObj().Add("mode", c.RefreshMode).Add("targetFrameRate", end.TargetFrameRate))
                .Add("endedAt", Iso(run.EndedAtEpochMs))
                .Add("frames", frames)
                .Add("effectiveFps", effectiveFps)
                .Add("racingMsBefore", run.ActiveMsBefore)
                .Add("start", run.Start != null ? BuildProbe(run.Start) : null)
                .Add("end", run.End != null ? BuildProbe(run.End) : null)
                .Add("inProgress", run.InProgress);
        }

        private static double? Round(double? value)
        {
            return value.HasValue ? Math.Round(value.Value, 3) : (double?)null;
        }

        // ---- A small ordered JSON tree and writer (UnityEngine.JsonUtility cannot write null or nested arrays of objects). ----

        private sealed class JObj
        {
            public readonly List<KeyValuePair<string, object>> Items = new List<KeyValuePair<string, object>>();

            public JObj Add(string key, object value)
            {
                Items.Add(new KeyValuePair<string, object>(key, value));
                return this;
            }
        }

        private static void CollectNulls(object node, string path, List<string> nulls)
        {
            var obj = node as JObj;
            if (obj != null)
            {
                foreach (KeyValuePair<string, object> item in obj.Items)
                {
                    string child = path.Length == 0 ? item.Key : path + "." + item.Key;
                    if (item.Value == null)
                    {
                        AddOnce(nulls, child);
                    }
                    else
                    {
                        CollectNulls(item.Value, child, nulls);
                    }
                }
                return;
            }
            var list = node as IList;
            if (list != null)
            {
                string element = path + "[]";
                foreach (object value in list)
                {
                    if (value == null)
                    {
                        AddOnce(nulls, element);
                    }
                    else
                    {
                        CollectNulls(value, element, nulls);
                    }
                }
            }
        }

        private static void AddOnce(List<string> list, string value)
        {
            if (!list.Contains(value))
            {
                list.Add(value);
            }
        }

        private static void Write(StringBuilder b, object value, int depth)
        {
            if (value == null)
            {
                b.Append("null");
                return;
            }
            var obj = value as JObj;
            if (obj != null)
            {
                if (obj.Items.Count == 0)
                {
                    b.Append("{}");
                    return;
                }
                b.Append("{\n");
                for (int i = 0; i < obj.Items.Count; i++)
                {
                    Indent(b, depth + 1);
                    WriteString(b, obj.Items[i].Key);
                    b.Append(": ");
                    Write(b, obj.Items[i].Value, depth + 1);
                    b.Append(i + 1 < obj.Items.Count ? ",\n" : "\n");
                }
                Indent(b, depth);
                b.Append('}');
                return;
            }
            var list = value as IList;
            if (list != null)
            {
                if (list.Count == 0)
                {
                    b.Append("[]");
                    return;
                }
                b.Append("[\n");
                for (int i = 0; i < list.Count; i++)
                {
                    Indent(b, depth + 1);
                    Write(b, list[i], depth + 1);
                    b.Append(i + 1 < list.Count ? ",\n" : "\n");
                }
                Indent(b, depth);
                b.Append(']');
                return;
            }
            if (value is string)
            {
                WriteString(b, (string)value);
            }
            else if (value is bool)
            {
                b.Append((bool)value ? "true" : "false");
            }
            else if (value is double)
            {
                double number = (double)value;
                if (double.IsNaN(number) || double.IsInfinity(number))
                {
                    b.Append("null");
                }
                else
                {
                    b.Append(number.ToString("R", CultureInfo.InvariantCulture));
                }
            }
            else
            {
                b.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            }
        }

        private static void Indent(StringBuilder b, int depth)
        {
            b.Append(' ', depth * 2);
        }

        private static void WriteString(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            b.Append(c);
                        }
                        break;
                }
            }
            b.Append('"');
        }
    }
}
