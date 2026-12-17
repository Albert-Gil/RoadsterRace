using System;
using System.Runtime.InteropServices;
using RoadsterRace.Core.Diagnostics;
using UnityEngine;

namespace RoadsterRace.Runtime.Diagnostics
{
    /// <summary>The current screen in points (the web record's CSS size) and its scale to pixels.</summary>
    public sealed class DisplayMetrics
    {
        public int? PointsWidth;
        public int? PointsHeight;
        public double? Scale;
    }

    /// <summary>
    /// What the diagnostics need from the platform. The iOS implementation calls the native plugin
    /// (Plugins/iOS/RoadsterPerfProbe.mm); everything else reports only what Unity itself knows and leaves the rest
    /// null, which the export marks unavailable. Tests substitute their own.
    /// </summary>
    public interface IDiagnosticsPlatform
    {
        DeviceInfo ReadDevice();

        /// <summary>Thermal state, memory and Low Power Mode now. <see cref="PlatformReading.MemoryWarnings"/> is set by the caller.</summary>
        PlatformReading Read();

        DisplayMetrics ReadDisplay();

        /// <summary>Process start, ms since the Unix epoch (null when the platform cannot say).</summary>
        long? ProcessStartEpochMs();

        /// <summary>Opens the platform share sheet for a file. False when there is none.</summary>
        bool Share(string path);

        /// <summary>Starts and returns the display-time source; null when the platform has none.</summary>
        IPresentSource StartPresentSource();

        /// <summary>The CPU and GPU frame times; null when the platform has none.</summary>
        IFrameWorkSource StartFrameWorkSource();
    }

    public static class DiagnosticsPlatforms
    {
        public static IDiagnosticsPlatform Create()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return new IosDiagnosticsPlatform();
#else
            return new GenericDiagnosticsPlatform();
#endif
        }

        internal static string ScriptingBackend()
        {
#if ENABLE_IL2CPP
            return "il2cpp";
#else
            return "mono";
#endif
        }

        internal static string GraphicsApi()
        {
            return SystemInfo.graphicsDeviceType.ToString().ToLowerInvariant();
        }

        internal static long ManagedHeapBytes()
        {
            return GC.GetTotalMemory(false);
        }
    }

    /// <summary>Editor, desktop and any non-iOS player: what Unity reports, with the iOS-only readings left null.</summary>
    public sealed class GenericDiagnosticsPlatform : IDiagnosticsPlatform
    {
        public DeviceInfo ReadDevice()
        {
            return new DeviceInfo
            {
                Machine = SystemInfo.deviceModel,
                SystemName = Application.platform.ToString(),
                SystemVersion = SystemInfo.operatingSystem,
                AppVersion = Application.version,
                UnityVersion = Application.unityVersion,
                GraphicsApi = DiagnosticsPlatforms.GraphicsApi(),
                ScriptingBackend = DiagnosticsPlatforms.ScriptingBackend(),
            };
        }

        public PlatformReading Read()
        {
            return new PlatformReading { ManagedHeapBytes = DiagnosticsPlatforms.ManagedHeapBytes() };
        }

        public DisplayMetrics ReadDisplay()
        {
            return new DisplayMetrics();
        }

        public long? ProcessStartEpochMs()
        {
            return null;
        }

        public bool Share(string path)
        {
            return false;
        }

        public IPresentSource StartPresentSource()
        {
            return null;
        }

        public IFrameWorkSource StartFrameWorkSource()
        {
            return new UnityFrameWorkSource();
        }
    }

#if UNITY_IOS && !UNITY_EDITOR
    /// <summary>The iPhone and iPad implementation, on the native plugin.</summary>
    public sealed class IosDiagnosticsPlatform : IDiagnosticsPlatform
    {
        [DllImport("__Internal")] private static extern long RRDiag_PhysFootprintBytes();
        [DllImport("__Internal")] private static extern long RRDiag_AvailableBytes();
        [DllImport("__Internal")] private static extern int RRDiag_ThermalState();
        [DllImport("__Internal")] private static extern int RRDiag_LowPowerMode();
        [DllImport("__Internal")] private static extern long RRDiag_ProcessStartEpochMs();
        [DllImport("__Internal")] private static extern IntPtr RRDiag_Machine();
        [DllImport("__Internal")] private static extern IntPtr RRDiag_SystemName();
        [DllImport("__Internal")] private static extern IntPtr RRDiag_SystemVersion();
        [DllImport("__Internal")] private static extern IntPtr RRDiag_AppBuild();
        [DllImport("__Internal")] private static extern int RRDiag_NativeWidth();
        [DllImport("__Internal")] private static extern int RRDiag_NativeHeight();
        [DllImport("__Internal")] private static extern int RRDiag_MaxFramesPerSecond();
        [DllImport("__Internal")] private static extern double RRDiag_ScreenScale();
        [DllImport("__Internal")] private static extern int RRDiag_PointsWidth();
        [DllImport("__Internal")] private static extern int RRDiag_PointsHeight();
        [DllImport("__Internal")] private static extern int RRDiag_Share(string path);
        [DllImport("__Internal")] private static extern int RRDiag_PresentStart();

        public DeviceInfo ReadDevice()
        {
            return new DeviceInfo
            {
                Machine = Text(RRDiag_Machine()),
                SystemName = Text(RRDiag_SystemName()),
                SystemVersion = Text(RRDiag_SystemVersion()),
                AppVersion = Application.version,
                AppBuild = Text(RRDiag_AppBuild()),
                NativeWidth = Positive(RRDiag_NativeWidth()),
                NativeHeight = Positive(RRDiag_NativeHeight()),
                MaxFramesPerSecond = Positive(RRDiag_MaxFramesPerSecond()),
                UnityVersion = Application.unityVersion,
                GraphicsApi = DiagnosticsPlatforms.GraphicsApi(),
                ScriptingBackend = DiagnosticsPlatforms.ScriptingBackend(),
            };
        }

        public PlatformReading Read()
        {
            long footprint = RRDiag_PhysFootprintBytes();
            long available = RRDiag_AvailableBytes();
            return new PlatformReading
            {
                Thermal = ThermalStates.FromNative(RRDiag_ThermalState()),
                PhysFootprintBytes = footprint >= 0 ? footprint : (long?)null,
                AvailableBytes = available >= 0 ? available : (long?)null,
                LowPowerMode = RRDiag_LowPowerMode() != 0,
                ManagedHeapBytes = DiagnosticsPlatforms.ManagedHeapBytes(),
            };
        }

        public DisplayMetrics ReadDisplay()
        {
            double scale = RRDiag_ScreenScale();
            return new DisplayMetrics
            {
                PointsWidth = Positive(RRDiag_PointsWidth()),
                PointsHeight = Positive(RRDiag_PointsHeight()),
                Scale = scale > 0 ? scale : (double?)null,
            };
        }

        public long? ProcessStartEpochMs()
        {
            long start = RRDiag_ProcessStartEpochMs();
            return start > 0 ? start : (long?)null;
        }

        public bool Share(string path)
        {
            return RRDiag_Share(path) != 0;
        }

        public IPresentSource StartPresentSource()
        {
            return RRDiag_PresentStart() != 0 ? new IosPresentSource() : null;
        }

        public IFrameWorkSource StartFrameWorkSource()
        {
            return new UnityFrameWorkSource();
        }

        private static string Text(IntPtr pointer)
        {
            string value = pointer == IntPtr.Zero ? null : Marshal.PtrToStringAnsi(pointer);
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private static int? Positive(int value)
        {
            return value > 0 ? value : (int?)null;
        }
    }

    /// <summary>MTLDrawable.presentedTime through Plugins/iOS/RoadsterPresentProbe.mm.</summary>
    public sealed class IosPresentSource : IPresentSource
    {
        [DllImport("__Internal")] private static extern double RRDiag_HostTimeMs();
        [DllImport("__Internal")] private static extern int RRDiag_PresentDrain([Out] double[] pairs, int capacity, out int lost);

        private readonly double[] _pairs = new double[128];

        public double NowMs => RRDiag_HostTimeMs();

        public int Drain(PresentSample[] buffer, out int lost)
        {
            int count = RRDiag_PresentDrain(_pairs, Math.Min(buffer.Length, _pairs.Length / 2), out lost);
            for (int i = 0; i < count; i++)
            {
                buffer[i] = new PresentSample { SubmittedMs = _pairs[2 * i], PresentedMs = _pairs[2 * i + 1] };
            }
            return count;
        }
    }
#endif
}
