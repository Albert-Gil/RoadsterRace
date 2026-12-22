using System.Collections.Generic;

namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>iOS thermal state as <c>ProcessInfo.thermalState</c> reports it. Not a temperature.</summary>
    public enum ThermalState
    {
        Nominal = 0,
        Fair = 1,
        Serious = 2,
        Critical = 3,
    }

    public static class ThermalStates
    {
        public static string Name(ThermalState state)
        {
            switch (state)
            {
                case ThermalState.Nominal: return "nominal";
                case ThermalState.Fair: return "fair";
                case ThermalState.Serious: return "serious";
                case ThermalState.Critical: return "critical";
                default: return "unknown";
            }
        }

        /// <summary>The native plugin's integer (0 nominal to 3 critical); anything else is unknown (null).</summary>
        public static ThermalState? FromNative(int value)
        {
            return value >= 0 && value <= 3 ? (ThermalState)value : (ThermalState?)null;
        }
    }

    /// <summary>
    /// One platform reading. A null field is unavailable on this platform (the export marks it); it is never guessed.
    /// </summary>
    public sealed class PlatformReading
    {
        public ThermalState? Thermal;
        /// <summary>The app process footprint (<c>task_vm_info.phys_footprint</c>, what Xcode and jetsam count).</summary>
        public long? PhysFootprintBytes;
        /// <summary><c>os_proc_available_memory()</c>: how much more the process may use before iOS ends it.</summary>
        public long? AvailableBytes;
        public bool? LowPowerMode;
        public int MemoryWarnings;
        /// <summary>The managed (Mono/IL2CPP GC) heap in use, an addition to the U0.10 fields.</summary>
        public long? ManagedHeapBytes;
    }

    /// <summary>Device and build identity (U0.10 `device`, plus the Unity build).</summary>
    public sealed class DeviceInfo
    {
        public string Machine;
        public string SystemName;
        public string SystemVersion;
        public string AppVersion;
        public string AppBuild;
        public int? NativeWidth;
        public int? NativeHeight;
        public int? MaxFramesPerSecond;
        public string UnityVersion;
        public string GraphicsApi;
        public string ScriptingBackend;
    }

    /// <summary>A reading stamped with the accumulated active time at that moment (U0.10 `Probe`).</summary>
    public sealed class Probe
    {
        public long EpochMs;
        public long ActiveMs;
        public ThermalState? Thermal;
        public long? PhysFootprintBytes;
        public long? AvailableBytes;
        public bool? LowPowerMode;
        public int MemoryWarnings;
        public long? ManagedHeapBytes;
    }

    /// <summary>One memory warning from iOS (Application.lowMemory).</summary>
    public struct MemoryWarningEvent
    {
        public long EpochMs;
        /// <summary>Accumulated active time of the record at the warning (ms).</summary>
        public long ActiveMs;
        public long? PhysFootprintBytes;
    }

    public struct ThermalChange
    {
        public long EpochMs;
        public ThermalState State;
    }

    /// <summary>One cold launch: process start to first managed code to the first frame of the scene.</summary>
    public sealed class LaunchRecord
    {
        public long AtEpochMs;
        public long? ProcessToPageMs;
        public long? PageToSceneReadyMs;
        public long? ProcessToSceneReadyMs;
    }

    public sealed class LoadRecord
    {
        public string CircuitId;
        public string Choice;
        public long Ms;
        public bool Boot;
    }

    /// <summary>What was running and how the display was set when a run began.</summary>
    public sealed class RunContext
    {
        public string CircuitId;
        public string CircuitName;
        public string Mode;
        public int? Laps;
        public int? Cars;
        public string Camera;
        /// <summary>"portrait" or "landscape".</summary>
        public string Orientation;
        /// <summary>The Unity quality level in force (the web's graphics choice).</summary>
        public string Choice;
        public string Renderer;
        /// <summary>U1.7.3 <see cref="RefreshModes"/> value in force for the whole run (a change ends the run).</summary>
        public string RefreshMode;
    }

    /// <summary>The display and render setup at one moment of a run.</summary>
    public sealed class RunEnvironment
    {
        public string QualityLevel;
        public int? RenderWidth;
        public int? RenderHeight;
        public long? PeakDrawCalls;
        /// <summary>Screen size in points.</summary>
        public int? CssWidth;
        public int? CssHeight;
        public double? DevicePixelRatio;
        /// <summary>The URP render scale.</summary>
        public double? Scale;
        public int? TargetFrameRate;
    }

    /// <summary>One finished run (U0.10 `races[]` entry).</summary>
    public sealed class RunRecord
    {
        public RunContext Context;
        public long EndedAtEpochMs;
        public FrameSummary Frames;
        public RunEnvironment StartEnvironment;
        public RunEnvironment EndEnvironment;
        public bool Resized;
        /// <summary>Accumulated active time before this run (ms).</summary>
        public long ActiveMsBefore;
        public Probe Start;
        public Probe End;
        /// <summary>The first reading at or after ten minutes of this run's own active time (U1.8 F6).</summary>
        public Probe TenMinute;
        /// <summary>Present-to-present statistics; null when the platform gives no display times.</summary>
        public PresentSummary Presentation;
        /// <summary>CPU and GPU frame times; null when the engine reported none.</summary>
        public FrameWorkSummary Work;
        public MemorySummary Memory;
        /// <summary>U2.2.2: step times and races of the C# simulation; null in a replay run.</summary>
        public SimulationSummary Simulation;
        /// <summary>True when this entry was taken from a run still going (an autosave), not ended by the owner.</summary>
        public bool InProgress;
    }

    /// <summary>The whole record (U0.10 `BenchRecord`).</summary>
    public sealed class DiagnosticsRecord
    {
        public const int Schema = 1;

        public long StartedAtEpochMs;
        public string BuildId;
        public DeviceInfo Device;
        public readonly List<LaunchRecord> Launches = new List<LaunchRecord>();
        public readonly List<LoadRecord> CircuitLoads = new List<LoadRecord>();
        public readonly List<RunRecord> Runs = new List<RunRecord>();
        /// <summary>Accumulated active time over every finished run (ms).</summary>
        public long ActiveMs;
        public readonly List<Probe> Probes = new List<Probe>();
        public Probe TenMinute;
        public readonly List<ThermalChange> ThermalChanges = new List<ThermalChange>();
        public readonly List<MemoryWarningEvent> MemoryWarnings = new List<MemoryWarningEvent>();
        /// <summary>U1.7.3 input-to-ink submission proxy (not display latency); one per launch.</summary>
        public InkLatencyProbe InkLatency = new InkLatencyProbe();
        /// <summary>U2.0.2: the first frames of the launch; null when the platform gives no display times.</summary>
        public LaunchTrace LaunchTrace;
    }
}
