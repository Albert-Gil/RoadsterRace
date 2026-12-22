using System;
using System.Collections.Generic;

namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>
    /// The Unity record builder compatible with the historical U0.10 export: one run is measured at a time; readings are due on the
    /// accumulated active time (the frame sampler's clock), never on wall-clock time, so hidden and loading
    /// intervals cannot advance them. Follows the historical U0.10 collector (ref-u0: src/app/benchmark.ts), including the U0.10.1 F1 correction. Pure: all
    /// times and readings are passed in.
    /// </summary>
    public sealed class DiagnosticsSession
    {
        /// <summary>The ten-minute reading U0.10 asks for, on accumulated active time.</summary>
        public const double TenMinutesMs = 600000;
        /// <summary>How often, in active time, a reading is taken while a run is going.</summary>
        public const double ProbeIntervalMs = 15000;

        private DiagnosticsRecord _record;
        private FrameSampler _sampler;
        private RunContext _context;
        private RunEnvironment _startEnvironment;
        private Probe _start;
        private bool _resized;
        private double _lastProbeMs;
        private PresentSampler _presents;
        private FrameWorkSampler _work;
        private SimulationSampler _simulation;
        private readonly List<Probe> _runProbes = new List<Probe>();
        private Probe _runTenMinute;
        private long? _peakFootprint;
        private bool _gameplay = true;
        private bool _suspended;
        private bool _excludeInterval;

        public DiagnosticsSession(string buildId, long nowEpochMs)
        {
            _record = Fresh(buildId, nowEpochMs);
        }

        public DiagnosticsRecord Record => _record;
        public bool Running => _sampler != null;

        /// <summary>Active time over finished runs plus the run now going (ms, unrounded).</summary>
        public double ActiveMs => _record.ActiveMs + (_sampler != null ? _sampler.ActiveElapsedMs : 0);

        /// <summary>The active time at which the next reading is due: every 15 s, and exactly at the ten-minute mark.</summary>
        public static double NextProbeDue(double lastProbeMs)
        {
            return lastProbeMs < TenMinutesMs
                ? Math.Min(lastProbeMs + ProbeIntervalMs, TenMinutesMs)
                : lastProbeMs + ProbeIntervalMs;
        }

        /// <summary>Active intervals counted in the run now going (0 when none).</summary>
        public int ActiveFrames => _sampler != null ? _sampler.ActiveFrames : 0;

        /// <summary>Due every 15 s, at ten minutes of the record's active time and at ten minutes of the run's own.</summary>
        public bool ProbeDue => Running && (ActiveMs >= NextProbeDue(_lastProbeMs)
            || (_runTenMinute == null && _sampler.ActiveElapsedMs >= TenMinutesMs));

        /// <summary>False while menus or results are on screen: that time is counted as excluded, never measured (Q157).</summary>
        public bool Gameplay => _gameplay;

        /// <summary>Display intervals measured in the run now going; null when the platform gives no display times.</summary>
        public int? PresentedFrames => _presents?.ActiveFrames;
        public double PresentedMs => _presents != null ? _presents.ActiveElapsedMs : 0;

        private static DiagnosticsRecord Fresh(string buildId, long nowEpochMs)
        {
            return new DiagnosticsRecord { BuildId = buildId, StartedAtEpochMs = nowEpochMs };
        }

        public void SetDevice(DeviceInfo device)
        {
            _record.Device = device;
        }

        public void AddLaunch(LaunchRecord launch)
        {
            _record.Launches.Add(launch);
        }

        public void AddCircuitLoad(LoadRecord load)
        {
            _record.CircuitLoads.Add(load);
        }

        /// <summary>Adds a thermal state change; a repeat of the latest state is not a change.</summary>
        public void NoteThermal(ThermalState state, long epochMs)
        {
            int n = _record.ThermalChanges.Count;
            if (n > 0 && _record.ThermalChanges[n - 1].State == state)
            {
                return;
            }
            _record.ThermalChanges.Add(new ThermalChange { EpochMs = epochMs, State = state });
        }

        /// <summary>The display size or orientation changed during the open run.</summary>
        public void MarkResized()
        {
            if (Running)
            {
                _resized = true;
            }
        }

        /// <param name="presentMs">Now on the display's host clock, or null when the platform gives no display times.</param>
        public void BeginRun(RunContext context, PlatformReading start, RunEnvironment environment, long epochMs, double? presentMs = null)
        {
            if (Running)
            {
                throw new InvalidOperationException("A run is already going.");
            }
            int? target = environment != null ? environment.TargetFrameRate : null;
            _sampler = new FrameSampler(target);
            _work = new FrameWorkSampler();
            _simulation = new SimulationSampler();
            _presents = presentMs.HasValue ? new PresentSampler(target) : null;
            _runProbes.Clear();
            _runTenMinute = null;
            _peakFootprint = null;
            _suspended = false;
            _excludeInterval = false;
            MarkState(presentMs);
            _context = context;
            _startEnvironment = environment;
            _resized = false;
            _lastProbeMs = _record.ActiveMs;
            _start = AddProbe(start, epochMs);
        }

        /// <summary>A frame drawn at <paramref name="nowMs"/> (see <see cref="FrameSampler.Frame"/>). No-op when no run is going.</summary>
        public void Frame(double nowMs, bool hidden = false, bool loading = false)
        {
            if (_sampler != null)
            {
                _sampler.Frame(nowMs, hidden, loading, _excludeInterval || !_gameplay);
                _excludeInterval = false;
            }
        }

        /// <summary>
        /// Active gameplay (countdown and racing) starts or stops. The intervals across a change are excluded. Outlives the run:
        /// a run begun outside gameplay starts excluded.
        /// </summary>
        public void SetGameplay(bool active, double? presentMs = null)
        {
            if (active == _gameplay)
            {
                return;
            }
            _gameplay = active;
            _excludeInterval = true;
            MarkState(presentMs);
        }

        /// <summary>The app lost focus or went to the background; frames submitted from now on are hidden until <see cref="Resume"/>.</summary>
        public void Suspend(double? presentMs = null)
        {
            _suspended = true;
            MarkState(presentMs);
        }

        public void Resume(double? presentMs = null)
        {
            _suspended = false;
            MarkState(presentMs);
        }

        private void MarkState(double? presentMs)
        {
            if (!Running)
            {
                return;
            }
            _work.SetActive(_gameplay && !_suspended);
            if (_presents != null && presentMs.HasValue)
            {
                _presents.Mark(presentMs.Value, _suspended ? IntervalKind.Hidden : _gameplay ? IntervalKind.Active : IntervalKind.Excluded);
            }
        }

        /// <summary>A display report (see <see cref="PresentSampler.Add"/>). No-op when the run measures no display times.</summary>
        public void Present(PresentSample sample)
        {
            _presents?.Add(sample);
        }

        public void PresentGap(int lost)
        {
            _presents?.Gap(lost);
        }

        /// <summary>The engine's CPU and GPU times of one finished frame.</summary>
        public void Work(FrameWork work)
        {
            _work?.Add(work);
        }

        /// <summary>The simulation of the run now going; null when none is.</summary>
        public SimulationSampler Simulation => _simulation;

        /// <summary>Wall-clock epoch ms minus the frame clock and minus the display clock, to stamp stalls.</summary>
        public void SetEpochOffsets(double frameClock, double? presentClock)
        {
            if (_sampler != null) _sampler.EpochOffsetMs = frameClock;
            if (_presents != null) _presents.EpochOffsetMs = presentClock;
        }

        /// <summary>A footprint read between readings, for the peak only.</summary>
        public void NoteFootprint(long? bytes)
        {
            if (Running && bytes.HasValue && !(bytes <= _peakFootprint))
            {
                _peakFootprint = bytes;
            }
        }

        public void NoteMemoryWarning(long? footprintBytes, long epochMs)
        {
            NoteFootprint(footprintBytes);
            _record.MemoryWarnings.Add(new MemoryWarningEvent { EpochMs = epochMs, ActiveMs = (long)Math.Round(ActiveMs), PhysFootprintBytes = footprintBytes });
        }

        /// <summary>Takes a reading on the active clock and adds it; the first one at or after ten minutes is the ten-minute reading.</summary>
        public Probe AddProbe(PlatformReading reading, long epochMs)
        {
            Probe probe = MakeProbe(reading, epochMs, ActiveMs);
            _lastProbeMs = ActiveMs;
            _record.Probes.Add(probe);
            if (_record.TenMinute == null && probe.ActiveMs >= TenMinutesMs)
            {
                _record.TenMinute = probe;
            }
            if (Running)
            {
                _runProbes.Add(probe);
                if (_runTenMinute == null && _sampler.ActiveElapsedMs >= TenMinutesMs)
                {
                    _runTenMinute = probe;
                }
            }
            return probe;
        }

        /// <summary>Ends the run, adds it and its end reading to the record and returns it.</summary>
        public RunRecord EndRun(PlatformReading end, RunEnvironment environment, long epochMs)
        {
            if (!Running)
            {
                throw new InvalidOperationException("No run is going.");
            }
            AddProbe(end, epochMs);
            RunRecord run = Materialize(environment, epochMs, false, _runProbes);
            _record.Runs.Add(run);
            _record.ActiveMs += (long)Math.Round(run.Frames.ActiveMs);
            _sampler = null;
            _presents = null;
            _work = null;
            _simulation = null;
            _context = null;
            _start = null;
            _startEnvironment = null;
            _resized = false;
            return run;
        }

        /// <summary>
        /// A copy of the record with the open run included as an in-progress entry, for an autosave. Changes nothing:
        /// the run keeps going and no reading is added.
        /// </summary>
        public DiagnosticsRecord Snapshot(PlatformReading current, RunEnvironment environment, long epochMs)
        {
            var copy = new DiagnosticsRecord
            {
                StartedAtEpochMs = _record.StartedAtEpochMs,
                BuildId = _record.BuildId,
                Device = _record.Device,
                ActiveMs = _record.ActiveMs,
                TenMinute = _record.TenMinute,
                InkLatency = _record.InkLatency,
                LaunchTrace = _record.LaunchTrace,
            };
            copy.Launches.AddRange(_record.Launches);
            copy.CircuitLoads.AddRange(_record.CircuitLoads);
            copy.Runs.AddRange(_record.Runs);
            copy.Probes.AddRange(_record.Probes);
            copy.ThermalChanges.AddRange(_record.ThermalChanges);
            copy.MemoryWarnings.AddRange(_record.MemoryWarnings);
            if (Running)
            {
                var probes = new List<Probe>(_runProbes) { MakeProbe(current, epochMs, ActiveMs) };
                RunRecord open = Materialize(environment, epochMs, true, probes);
                copy.Runs.Add(open);
                copy.ActiveMs += (long)Math.Round(open.Frames.ActiveMs);
            }
            return copy;
        }

        /// <param name="probes">The run's readings, ending with its end reading.</param>
        private RunRecord Materialize(RunEnvironment environment, long epochMs, bool inProgress, List<Probe> probes)
        {
            return new RunRecord
            {
                Context = _context,
                EndedAtEpochMs = epochMs,
                Frames = _sampler.Summary(),
                StartEnvironment = _startEnvironment,
                EndEnvironment = environment,
                Resized = _resized,
                ActiveMsBefore = _record.ActiveMs,
                Start = _start,
                End = probes[probes.Count - 1],
                TenMinute = _runTenMinute,
                Presentation = _presents?.Summary(),
                Work = _work.Summary(),
                Simulation = _simulation.Summary(),
                Memory = MemorySummary.From(probes, _record.ActiveMs, _peakFootprint),
                InProgress = inProgress,
            };
        }

        private static Probe MakeProbe(PlatformReading r, long epochMs, double activeMs)
        {
            return new Probe
            {
                EpochMs = epochMs,
                ActiveMs = (long)Math.Round(activeMs),
                Thermal = r.Thermal,
                PhysFootprintBytes = r.PhysFootprintBytes,
                AvailableBytes = r.AvailableBytes,
                LowPowerMode = r.LowPowerMode,
                MemoryWarnings = r.MemoryWarnings,
                ManagedHeapBytes = r.ManagedHeapBytes,
            };
        }
    }
}
