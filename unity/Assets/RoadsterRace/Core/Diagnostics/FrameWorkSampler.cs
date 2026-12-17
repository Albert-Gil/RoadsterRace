namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>One frame's CPU and GPU times as the engine reports them (ms). Zero or less: not reported.</summary>
    public struct FrameWork
    {
        public double CpuFrameMs;
        public double CpuMainThreadMs;
        public double CpuPresentWaitMs;
        public double CpuRenderThreadMs;
        public double GpuMs;
    }

    public sealed class FrameWorkSummary
    {
        /// <summary>Frames the engine reported during active gameplay.</summary>
        public int Frames;
        public SeriesSummary CpuFrame;
        public SeriesSummary CpuMainThread;
        public SeriesSummary CpuPresentWait;
        public SeriesSummary CpuRenderThread;
        public SeriesSummary Gpu;
        /// <summary>Reported frames without a GPU time (the engine writes zero). Never counted as 0 ms.</summary>
        public int GpuMissing;
    }

    /// <summary>
    /// One run's CPU and GPU frame times (U2.0). The engine reports each frame <see cref="LagFrames"/> frames late, so the first
    /// reports after a start or resume still describe earlier frames and are skipped; the last few active frames are not reported.
    /// </summary>
    public sealed class FrameWorkSampler
    {
        /// <summary>Unity's FrameTimingManager returns results with a fixed delay of four frames.</summary>
        public const int LagFrames = 4;

        private readonly SampleSeries _cpuFrame = new SampleSeries();
        private readonly SampleSeries _main = new SampleSeries();
        private readonly SampleSeries _wait = new SampleSeries();
        private readonly SampleSeries _render = new SampleSeries();
        private readonly SampleSeries _gpu = new SampleSeries();
        private int _frames;
        private int _gpuMissing;
        private int _skip;
        private bool _active;

        /// <summary>Starts, resumes or stops measuring.</summary>
        public void SetActive(bool active)
        {
            _active = active;
            _skip = LagFrames + 1;
        }

        public void Add(FrameWork work)
        {
            if (!_active)
            {
                return;
            }
            if (_skip > 0)
            {
                _skip--;
                return;
            }
            _frames++;
            if (work.CpuFrameMs > 0) _cpuFrame.Add(work.CpuFrameMs);
            if (work.CpuMainThreadMs > 0) _main.Add(work.CpuMainThreadMs);
            // No wait is a real reading of zero, not a missing one.
            if (work.CpuPresentWaitMs >= 0) _wait.Add(work.CpuPresentWaitMs);
            if (work.CpuRenderThreadMs > 0) _render.Add(work.CpuRenderThreadMs);
            if (work.GpuMs > 0) _gpu.Add(work.GpuMs);
            else _gpuMissing++;
        }

        /// <summary>Null when the engine reported no frame.</summary>
        public FrameWorkSummary Summary()
        {
            return _frames == 0 ? null : new FrameWorkSummary
            {
                Frames = _frames,
                CpuFrame = _cpuFrame.Summary(),
                CpuMainThread = _main.Summary(),
                CpuPresentWait = _wait.Summary(),
                CpuRenderThread = _render.Summary(),
                Gpu = _gpu.Summary(),
                GpuMissing = _gpuMissing,
            };
        }
    }
}
