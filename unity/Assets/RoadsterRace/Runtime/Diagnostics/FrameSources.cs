using System;
using RoadsterRace.Core.Diagnostics;
using UnityEngine;

namespace RoadsterRace.Runtime.Diagnostics
{
    /// <summary>Actual display times. A platform without them has no source; Update times never stand in for them.</summary>
    public interface IPresentSource
    {
        /// <summary>Now on the clock the reports use (ms).</summary>
        double NowMs { get; }

        /// <summary>Copies waiting reports, oldest first, and returns how many. <paramref name="lost"/> were dropped after them.</summary>
        int Drain(PresentSample[] buffer, out int lost);

        /// <summary>U2.0.2: the frame being rendered is the first of the scene without the splash. Only the first call counts.</summary>
        void MarkReady();

        /// <summary>The first frames of the launch so far. Touches and interruptions are the caller's to add.</summary>
        LaunchTrace ReadLaunch();
    }

    /// <summary>The engine's CPU and GPU times of finished frames.</summary>
    public interface IFrameWorkSource
    {
        /// <summary>Copies the frames finished since the last call, oldest first, and returns how many.</summary>
        int Drain(FrameWork[] buffer);
    }

    /// <summary>
    /// Unity's FrameTimingManager. Release players need Frame Timing Stats on in Player Settings (ProjectSetup). It keeps a short
    /// history, so a frame already read is told apart by its start time.
    /// </summary>
    public sealed class UnityFrameWorkSource : IFrameWorkSource
    {
        private readonly FrameTiming[] _timings = new FrameTiming[8];
        private ulong _lastStart;

        public int Drain(FrameWork[] buffer)
        {
            FrameTimingManager.CaptureFrameTimings();
            int count = (int)FrameTimingManager.GetLatestTimings((uint)Math.Min(_timings.Length, buffer.Length), _timings);
            int written = 0;
            for (int i = count - 1; i >= 0; i--)
            {
                FrameTiming timing = _timings[i];
                if (timing.frameStartTimestamp <= _lastStart) continue;
                _lastStart = timing.frameStartTimestamp;
                buffer[written++] = new FrameWork
                {
                    CpuFrameMs = timing.cpuFrameTime,
                    CpuMainThreadMs = timing.cpuMainThreadFrameTime,
                    CpuPresentWaitMs = timing.cpuMainThreadPresentWaitTime,
                    CpuRenderThreadMs = timing.cpuRenderThreadFrameTime,
                    GpuMs = timing.gpuFrameTime,
                };
            }
            return written;
        }
    }
}
