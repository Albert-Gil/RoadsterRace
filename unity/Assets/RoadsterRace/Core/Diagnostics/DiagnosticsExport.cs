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
        /// <summary>The U2.0 additions. The U1 fields, their names and their meanings are unchanged.</summary>
        public const string Instrumentation = "u2.0";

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

        public static readonly string ScopePresentation =
            "races[].presentation: intervals between the times consecutive drawables appeared on the display (MTLDrawable.presentedTime). "
            + "This is the Q157 frame interval. races[].frames stays the interval between Update calls and is not a substitute: when "
            + "presentation is null there is no display timing. effectiveFps is displayed intervals over their summed length. A frame "
            + "belongs to a run by its submission time. The last few frames of a run are reported after it ends and are not counted.";
        public static readonly string ScopeCpuGpu =
            "races[].cpuGpu: Unity FrameTimingManager. cpuFrame is the time between the ends of two frames and includes waiting, so it follows "
            + "the frame cap. Use cpuMainThread, cpuRenderThread and gpu for headroom. cpuPresentWait is main-thread time waiting for Present. "
            + "Reports lag four frames: the first five after a start or resume are skipped. A missing GPU time is counted, never read as 0 ms.";
        public static readonly string ScopeMissed =
            "missedFrames: active intervals over 1.5 target frame periods (missedThresholdMs), in frames for Update and in presentation for display. "
            + "stalls: each active interval over 100 ms; runMs is the run's active time and epochMs the wall clock, both at its end.";
        public static readonly string ScopeRunMemory =
            "races[].memory: physFootprintBytes from the readings every 15 s of active time, as in U1.7. sustainedBytes is the highest mean of "
            + "any 60 s window starting after minute 1. growthBytes is the minute 10-12 mean minus the minute 2-4 mean; growthFlagged means over 10 MiB, "
            + "a leak check and not a gate. peakBytes also includes the once-a-second polls. memoryWarnings counts Application.lowMemory during the run.";
        public static readonly string ScopeGameplay =
            "Frame metrics and active time cover active gameplay (countdown and racing). Intervals touching menus or results are counted in "
            + "excludedIntervals and excludedMs only. The replay scenes have no menus, so there everything is active.";

        public static readonly string ScopeSimulation =
            "races[].simulation: runs whose mode is live-simulation-N move the cars with the C# simulation, not a replay (scope.frames describes the replay runs). "
            + "stepUs: microseconds of main-thread time per 60 Hz tick for the scripted presses, the CPU drivers and the race step, nearest-rank percentiles; "
            + "drawing is not included. droppedMs: time discarded after long frames, which slows a race on the clock and never changes its result. "
            + "results: each race that ended in the run, with finish times in race seconds. hash is stateHash v1 of the final tick and expectedHash the one recorded "
            + "with the Q146 twin, which .NET on Linux reproduces. match needs the recorded length and every compared hash (tick 0, each 60th tick, the final tick); "
            + "firstMismatchTick is the first compared tick that differed. Hashing is outside stepUs: hashUs is its main-thread time per compared tick, a cost of this check and not of the game.";

        public static readonly string ScopeLaunchTrace =
            "launchTrace: the raw first frames of this launch, for the first stable frame (U2.0.2). No figure here is a result: "
            + "unity/Tools/first-stable-frame.mjs applies the definition. submittedMs, presentedMs, hostMs, touchedMs and interruptedMs are "
            + "CACurrentMediaTime in ms, the clock of MTLDrawable.presentedTime. Each index is one drawable, in submission order; presentedMs 0 means never "
            + "shown and null means not reported yet. processStartEpochMs is on the wall clock; clocks.loaded and clocks.ready give both clocks at one "
            + "instant (when the app loads UnityFramework, and at the ready mark) within spreadMs. readyFrame is the first scene frame submitted after the splash ended.";

        private const string DefaultReason = "Not reported on this platform (the iOS plugin supplies it).";

        private const string NoPresent = "No display interval was recorded in this run.";
        private const string NoGpu = "No GPU time was reported in this run.";
        private const string NoStep = "No tick was simulated in this run.";
        private const string NoHash = "No state was hashed in this run.";
        private const string NoWindow = "The run was too short for this window, or the platform reports no footprint.";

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
            ["races[].frames.missedFrames"] = "The run had no frame-rate target.",
            ["races[].frames.missedThresholdMs"] = "The run had no frame-rate target.",
            ["races[].tenMinute"] = "Fewer than ten minutes of active time were recorded in this run.",
            ["races[].presentation"] = "No display timestamps on this platform. races[].frames is Update cadence, not a substitute.",
            ["races[].presentation.effectiveFps"] = NoPresent,
            ["races[].presentation.frameP50Ms"] = NoPresent,
            ["races[].presentation.frameP95Ms"] = NoPresent,
            ["races[].presentation.frameP99Ms"] = NoPresent,
            ["races[].presentation.frameMaxMs"] = NoPresent,
            ["races[].presentation.missedFrames"] = "The run had no frame-rate target.",
            ["races[].presentation.missedThresholdMs"] = "The run had no frame-rate target.",
            ["races[].cpuGpu"] = "Unity's FrameTimingManager reported no frame in this run.",
            ["races[].cpuGpu.gpu.p50Ms"] = NoGpu,
            ["races[].cpuGpu.gpu.p95Ms"] = NoGpu,
            ["races[].cpuGpu.gpu.p99Ms"] = NoGpu,
            ["races[].cpuGpu.gpu.maxMs"] = NoGpu,
            ["races[].simulation"] = "The cars followed a recorded trajectory in this run.",
            ["races[].simulation.stepUs.p50"] = NoStep,
            ["races[].simulation.stepUs.p95"] = NoStep,
            ["races[].simulation.stepUs.p99"] = NoStep,
            ["races[].simulation.stepUs.max"] = NoStep,
            ["races[].simulation.hashUs.p50"] = NoHash,
            ["races[].simulation.hashUs.max"] = NoHash,
            ["races[].simulation.results[].difficulty"] = "The race had no CPU drivers.",
            ["races[].simulation.results[].firstMismatchTick"] = "Every compared hash matched.",
            ["races[].simulation.results[].finishTimes[]"] = "The car did not finish.",
            ["races[].memory.sustainedBytes"] = NoWindow,
            ["races[].memory.earlyMeanBytes"] = NoWindow,
            ["races[].memory.lateMeanBytes"] = NoWindow,
            ["races[].memory.growthBytes"] = NoWindow,
            ["races[].memory.growthFlagged"] = NoWindow,
            ["launchTrace"] = "No display timestamps on this platform.",
            ["launchTrace.clocks.ready"] = "No scene frame had been rendered without the splash.",
            ["launchTrace.readyFrame"] = "No frame was submitted after the ready mark, or the buffer was full before it.",
            ["launchTrace.presentedMs[]"] = "Metal had not reported the frame when the file was written.",
            ["launchTrace.touchedMs"] = "The screen was not touched before the export.",
            ["launchTrace.interruptedMs"] = "The app did not lose focus before the export.",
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

            var warnings = new List<object>();
            foreach (MemoryWarningEvent warning in r.MemoryWarnings)
            {
                warnings.Add(new JObj().Add("epochMs", warning.EpochMs).Add("racingMs", warning.ActiveMs).Add("physFootprintBytes", warning.PhysFootprintBytes));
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
                .Add("inkLatencyProxy", BuildInkLatency(r.InkLatency))
                .Add("memoryWarnings", warnings)
                .Add("launchTrace", BuildLaunchTrace(r.LaunchTrace))
                .Add("instrumentation", new JObj()
                    .Add("version", Instrumentation)
                    .Add("gameplay", ScopeGameplay)
                    .Add("presentation", ScopePresentation)
                    .Add("cpuGpu", ScopeCpuGpu)
                    .Add("missedAndStalls", ScopeMissed)
                    .Add("memory", ScopeRunMemory)
                    .Add("simulation", ScopeSimulation)
                    .Add("launchTrace", ScopeLaunchTrace));
        }

        private static JObj BuildLaunchTrace(LaunchTrace t)
        {
            if (t == null)
            {
                return null;
            }
            return new JObj()
                .Add("processStartEpochMs", Round(t.ProcessStartEpochMs))
                .Add("prewarmed", t.Prewarmed)
                .Add("clocks", new JObj().Add("loaded", BuildClocks(t.Loaded)).Add("ready", BuildClocks(t.Ready)))
                .Add("readyFrame", t.ReadyFrame)
                .Add("capacity", t.Capacity)
                .Add("touchedMs", Round(t.TouchedMs))
                .Add("interruptedMs", Round(t.InterruptedMs))
                .Add("drawableIds", t.DrawableIds.Select(id => (object)id).ToList())
                .Add("submittedMs", t.SubmittedMs.Select(ms => (object)Round(ms)).ToList())
                .Add("presentedMs", t.PresentedMs.Select(ms => (object)Round(ms)).ToList());
        }

        private static JObj BuildClocks(ClockPair? pair)
        {
            return pair.HasValue
                ? new JObj().Add("hostMs", Round(pair.Value.HostMs)).Add("epochMs", Round(pair.Value.EpochMs)).Add("spreadMs", Round(pair.Value.SpreadMs))
                : null;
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
                .Add("targetFrameRate", end.TargetFrameRate)
                .Add("intervalSource", "update-cadence");
            AddPacing(frames, f);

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
                .Add("inProgress", run.InProgress)
                .Add("tenMinute", run.TenMinute != null ? BuildProbe(run.TenMinute) : null)
                .Add("presentation", BuildPresentation(run.Presentation))
                .Add("cpuGpu", BuildWork(run.Work))
                .Add("memory", BuildMemory(run.Memory ?? new MemorySummary()))
                .Add("simulation", BuildSimulation(run.Simulation));
        }

        private static JObj BuildSimulation(SimulationSummary s)
        {
            if (s == null)
            {
                return null;
            }
            var results = new List<object>();
            foreach (SimulatedRace race in s.Races)
            {
                results.Add(new JObj()
                    .Add("id", race.Id)
                    .Add("difficulty", race.Difficulty)
                    .Add("ticks", race.Ticks)
                    .Add("recordedTicks", race.RecordedTicks)
                    .Add("match", race.Match)
                    .Add("hash", race.Hash)
                    .Add("expectedHash", race.ExpectedHash)
                    .Add("hashesCompared", race.HashesCompared)
                    .Add("firstMismatchTick", race.FirstMismatchTick)
                    .Add("finishTimes", race.FinishTimes.Select(t => (object)t).ToList()));
            }
            return new JObj()
                .Add("ticks", s.Step.Count)
                .Add("stepUs", new JObj()
                    .Add("p50", Round(s.Step.P50))
                    .Add("p95", Round(s.Step.P95))
                    .Add("p99", Round(s.Step.P99))
                    .Add("max", Round(s.Step.Max)))
                .Add("hashUs", new JObj()
                    .Add("p50", Round(s.Hash.P50))
                    .Add("max", Round(s.Hash.Max)))
                .Add("droppedMs", Round(s.DroppedMs))
                .Add("results", results);
        }

        /// <summary>The U2.0 fields the Update and display intervals share.</summary>
        private static JObj AddPacing(JObj target, FrameSummary f)
        {
            var stalls = new List<object>();
            foreach (FrameStall stall in f.Stalls ?? Array.Empty<FrameStall>())
            {
                var entry = new JObj().Add("runMs", Round(stall.RunMs)).Add("ms", Round(stall.Ms));
                if (stall.EpochMs.HasValue) entry.Add("epochMs", stall.EpochMs.Value);
                stalls.Add(entry);
            }
            return target
                .Add("missedFrames", f.MissedFrames)
                .Add("missedThresholdMs", Round(f.MissedThresholdMs))
                .Add("excludedIntervals", f.ExcludedIntervals)
                .Add("excludedMs", Round(f.ExcludedMs))
                .Add("stalls", stalls)
                .Add("stallsDropped", f.StallsDropped);
        }

        private static JObj BuildPresentation(PresentSummary p)
        {
            if (p == null)
            {
                return null;
            }
            FrameSummary f = p.Intervals;
            return AddPacing(new JObj()
                .Add("intervalSource", "present-to-present")
                .Add("clock", "MTLDrawable.presentedTime")
                .Add("effectiveFps", f.ActiveMs > 0 ? Round(f.TotalFrames / (f.ActiveMs / 1000.0)) : null)
                .Add("activeMs", Round(f.ActiveMs))
                .Add("intervals", f.TotalFrames)
                .Add("truncated", f.Truncated)
                .Add("frameP50Ms", Round(f.P50Ms))
                .Add("frameP95Ms", Round(f.P95Ms))
                .Add("frameP99Ms", Round(f.P99Ms))
                .Add("frameMaxMs", Round(f.MaxMs))
                .Add("hiddenIntervals", f.HiddenIntervals)
                .Add("notShown", p.NotShown)
                .Add("outOfOrder", p.OutOfOrder)
                .Add("lostReports", p.Lost), f);
        }

        private static JObj BuildWork(FrameWorkSummary w)
        {
            if (w == null)
            {
                return null;
            }
            return new JObj()
                .Add("source", "FrameTimingManager")
                .Add("frames", w.Frames)
                .Add("cpuFrame", BuildSeries(w.CpuFrame))
                .Add("cpuMainThread", BuildSeries(w.CpuMainThread))
                .Add("cpuPresentWait", BuildSeries(w.CpuPresentWait))
                .Add("cpuRenderThread", BuildSeries(w.CpuRenderThread))
                .Add("gpu", BuildSeries(w.Gpu))
                .Add("gpuMissing", w.GpuMissing);
        }

        private static JObj BuildSeries(SeriesSummary s)
        {
            return new JObj()
                .Add("count", s.Count)
                .Add("p50Ms", Round(s.P50))
                .Add("p95Ms", Round(s.P95))
                .Add("p99Ms", Round(s.P99))
                .Add("maxMs", Round(s.Max));
        }

        private static JObj BuildMemory(MemorySummary m)
        {
            return new JObj()
                .Add("samples", m.Samples)
                .Add("peakBytes", m.PeakBytes)
                .Add("sustainedBytes", m.SustainedBytes)
                .Add("earlyMeanBytes", m.EarlyMeanBytes)
                .Add("lateMeanBytes", m.LateMeanBytes)
                .Add("growthBytes", m.GrowthBytes)
                .Add("growthFlagged", m.GrowthFlagged)
                .Add("memoryWarnings", m.Warnings);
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
