using System;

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

        public bool ProbeDue => Running && ActiveMs >= NextProbeDue(_lastProbeMs);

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

        public void BeginRun(RunContext context, PlatformReading start, RunEnvironment environment, long epochMs)
        {
            if (Running)
            {
                throw new InvalidOperationException("A run is already going.");
            }
            _sampler = new FrameSampler();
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
                _sampler.Frame(nowMs, hidden, loading);
            }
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
            return probe;
        }

        /// <summary>Ends the run, adds it and its end reading to the record and returns it.</summary>
        public RunRecord EndRun(PlatformReading end, RunEnvironment environment, long epochMs)
        {
            if (!Running)
            {
                throw new InvalidOperationException("No run is going.");
            }
            RunRecord run = Materialize(environment, epochMs, false);
            Probe endProbe = AddProbe(end, epochMs);
            run.End = endProbe;
            _record.Runs.Add(run);
            _record.ActiveMs += (long)Math.Round(run.Frames.ActiveMs);
            _sampler = null;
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
            };
            copy.Launches.AddRange(_record.Launches);
            copy.CircuitLoads.AddRange(_record.CircuitLoads);
            copy.Runs.AddRange(_record.Runs);
            copy.Probes.AddRange(_record.Probes);
            copy.ThermalChanges.AddRange(_record.ThermalChanges);
            if (Running)
            {
                RunRecord open = Materialize(environment, epochMs, true);
                open.End = MakeProbe(current, epochMs, ActiveMs);
                copy.Runs.Add(open);
                copy.ActiveMs += (long)Math.Round(open.Frames.ActiveMs);
            }
            return copy;
        }

        private RunRecord Materialize(RunEnvironment environment, long epochMs, bool inProgress)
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
