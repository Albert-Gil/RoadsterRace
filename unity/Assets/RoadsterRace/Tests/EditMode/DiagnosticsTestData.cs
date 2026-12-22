using RoadsterRace.Core.Diagnostics;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>Shared builders for the diagnostics tests: a full device reading and a frame driver on a fake clock.</summary>
    internal static class DiagnosticsTestData
    {
        public const long EpochBase = 1_797_252_000_000;
        public const double Step60Hz = 1000.0 / 60.0;

        public static PlatformReading Reading(ThermalState thermal = ThermalState.Nominal, long footprint = 300_000_000, int warnings = 0)
        {
            return new PlatformReading
            {
                Thermal = thermal,
                PhysFootprintBytes = footprint,
                AvailableBytes = 3_500_000_000,
                LowPowerMode = false,
                MemoryWarnings = warnings,
                ManagedHeapBytes = 20_000_000,
            };
        }

        public static PlatformReading EmptyReading()
        {
            return new PlatformReading();
        }

        public static DeviceInfo Device()
        {
            return new DeviceInfo
            {
                Machine = "iPhone17,2",
                SystemName = "iOS",
                SystemVersion = "26.2",
                AppVersion = "0.1.0",
                AppBuild = "1",
                NativeWidth = 1320,
                NativeHeight = 2868,
                MaxFramesPerSecond = 120,
                UnityVersion = "6000.3.30f1",
                GraphicsApi = "metal",
                ScriptingBackend = "il2cpp",
            };
        }

        public static RunContext Context(string orientation = "portrait")
        {
            return new RunContext
            {
                CircuitId = "bootstrap",
                CircuitName = "Bootstrap skeleton",
                Mode = "bootstrap-diagnostics",
                Camera = "fixed",
                Orientation = orientation,
                Choice = "Mobile",
                Renderer = "metal",
                RefreshMode = RefreshModes.Capped60,
            };
        }

        public static RunEnvironment Environment()
        {
            return new RunEnvironment
            {
                QualityLevel = "Mobile",
                RenderWidth = 1320,
                RenderHeight = 2868,
                CssWidth = 440,
                CssHeight = 956,
                DevicePixelRatio = 3,
                Scale = 1,
                TargetFrameRate = 60,
            };
        }

        /// <summary>
        /// A session with a run begun at the fake time 0. The first frame (time 0) is already given. With
        /// <paramref name="display"/> the platform also reports display times (on the same fake clock) and CPU/GPU times.
        /// </summary>
        public static DiagnosticsSession Started(PlatformReading start = null, bool display = false)
        {
            var session = new DiagnosticsSession("unity-test", EpochBase);
            session.SetDevice(Device());
            session.BeginRun(Context(), start ?? Reading(), Environment(), EpochBase, display ? 0 : (double?)null);
            session.SetEpochOffsets(EpochBase, EpochBase);
            session.Frame(0);
            return session;
        }

        /// <summary>
        /// Draws frames every <paramref name="stepMs"/> from fake time <paramref name="from"/> for <paramref name="durationMs"/>,
        /// taking a reading whenever one is due, exactly as the recorder does. Returns the fake time reached.
        /// </summary>
        public static double Drive(DiagnosticsSession session, double from, double durationMs, double stepMs = Step60Hz,
            ThermalState thermal = ThermalState.Nominal, bool display = false)
        {
            double t = from;
            double end = from + durationMs;
            while (t < end)
            {
                t += stepMs;
                session.Frame(t);
                if (display)
                {
                    session.Present(new PresentSample { SubmittedMs = t + 5, PresentedMs = t + 30 });
                    session.Work(new FrameWork { CpuFrameMs = stepMs, CpuMainThreadMs = 4, CpuPresentWaitMs = 0, CpuRenderThreadMs = 3, GpuMs = 6 });
                }
                if (session.ProbeDue)
                {
                    session.AddProbe(Reading(thermal), EpochBase + (long)t);
                }
            }
            return t;
        }

        /// <summary>A launch with every figure, as a device reports it.</summary>
        public static LaunchRecord Launch()
        {
            return new LaunchRecord { AtEpochMs = EpochBase + 1, ProcessToPageMs = 180, PageToSceneReadyMs = 950, ProcessToSceneReadyMs = 1130 };
        }

        /// <summary>The first frames of a launch with every figure: process start at host time 1,000 ms, ready after 2,500 ms.</summary>
        public static LaunchTrace LaunchFrames(int frames = 70)
        {
            var trace = new LaunchTrace
            {
                ProcessStartEpochMs = EpochBase + 0.123,
                Loaded = new ClockPair { HostMs = 1_300, EpochMs = EpochBase + 300, SpreadMs = 0.001 },
                Ready = new ClockPair { HostMs = 3_500, EpochMs = EpochBase + 2_500, SpreadMs = 0.002 },
                ReadyFrame = 0,
                Capacity = 1200,
                DrawableIds = new double[frames],
                SubmittedMs = new double[frames],
                PresentedMs = new double?[frames],
                TouchedMs = 9_000,
                InterruptedMs = 9_500,
            };
            for (int i = 0; i < frames; i++)
            {
                trace.DrawableIds[i] = i + 1;
                trace.SubmittedMs[i] = 3_501 + i * Step60Hz;
                trace.PresentedMs[i] = 3_530 + i * Step60Hz;
            }
            return trace;
        }

        /// <summary>A twelve-minute record from a device: one run, every reading present.</summary>
        public static DiagnosticsRecord TwelveMinuteRecord()
        {
            DiagnosticsSession session = Started(display: true);
            session.AddLaunch(Launch());
            session.AddCircuitLoad(new LoadRecord { CircuitId = "bootstrap", Choice = "Mobile", Ms = 950, Boot = true });
            session.NoteThermal(ThermalState.Nominal, EpochBase);
            double t = Drive(session, 0, 12 * 60 * 1000, display: true);
            session.NoteThermal(ThermalState.Fair, EpochBase + (long)t);
            session.EndRun(Reading(ThermalState.Fair), Environment(), EpochBase + (long)t);
            session.Record.LaunchTrace = LaunchFrames();
            return session.Record;
        }
    }
}
