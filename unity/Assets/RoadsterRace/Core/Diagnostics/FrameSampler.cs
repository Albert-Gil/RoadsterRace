using System;

namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>How an interval between two drawn frames is counted (the same split as the web race sampler).</summary>
    public enum IntervalKind
    {
        /// <summary>Drawn while measuring: counts toward the percentiles, jank counts and active time.</summary>
        Active,
        /// <summary>Spans a background, lock or focus change. Counted, never in the statistics.</summary>
        Hidden,
        /// <summary>Opened by loading. Counted, never in the statistics.</summary>
        Loading,
    }

    /// <summary>One run's frame statistics (U0.10 `frames` object, plus the maximum interval).</summary>
    public sealed class FrameSummary
    {
        /// <summary>Intervals kept for the percentiles (the first <see cref="FrameSampler.MaxSamples"/>).</summary>
        public int Frames;
        /// <summary>Every active interval, kept or not.</summary>
        public int TotalFrames;
        public bool Truncated;
        public double? P50Ms;
        public double? P95Ms;
        public double? P99Ms;
        public double? MaxMs;
        /// <summary>Accumulated active time in ms (unrounded).</summary>
        public double ActiveMs;
        public int Over20Frames;
        public int Over34Frames;
        public int SlowFrames;
        public int HiddenIntervals;
        public int LoadingIntervals;
    }

    /// <summary>
    /// Classifies the intervals between drawn frames and keeps the U0.10 statistics. Pure and clock-free: the caller
    /// passes the time of each drawn frame in ms. Follows the historical U0.10 web sampler (ref-u0: src/presentation/race-sampler.ts): every active interval counts
    /// however slow (no filter), percentiles are nearest-rank, hidden and loading intervals are counted but never enter
    /// the statistics. The sample cap is larger than the web's 36,000 so one twelve-minute run is not truncated.
    /// </summary>
    public sealed class FrameSampler
    {
        /// <summary>An interval over this length is a slow frame (still counted as active).</summary>
        public const double SlowFrameMs = 250;
        /// <summary>Over 20 ms an interval missed a 60 Hz refresh.</summary>
        public const double Jank60Ms = 20;
        /// <summary>Over 34 ms the frame rate fell below 30 Hz.</summary>
        public const double Jank30Ms = 34;
        /// <summary>One hour at 60 Hz, half an hour at 120 Hz.</summary>
        public const int MaxSamples = 216000;

        private double[] _samples = new double[1024];
        private int _count;
        private int _total;
        private int _slow;
        private int _over20;
        private int _over34;
        private int _hidden;
        private int _loading;
        private double _activeMs;
        private double _maxMs;
        private bool _hasLast;
        private double _lastTime;
        private bool _openLoading;

        /// <summary>Active time recorded so far (ms, unrounded), readable while the run goes on.</summary>
        public double ActiveElapsedMs => _activeMs;

        /// <summary>Active intervals counted so far.</summary>
        public int ActiveFrames => _total;

        /// <summary>
        /// A frame drawn at <paramref name="nowMs"/>. <paramref name="hidden"/>: the interval this frame closes spans a
        /// visibility change. <paramref name="loading"/>: loading is under way, which marks the interval this frame opens.
        /// The first frame only opens an interval.
        /// </summary>
        public void Frame(double nowMs, bool hidden = false, bool loading = false)
        {
            if (_hasLast)
            {
                Record(nowMs - _lastTime, hidden ? IntervalKind.Hidden : _openLoading ? IntervalKind.Loading : IntervalKind.Active);
            }
            _hasLast = true;
            _lastTime = nowMs;
            _openLoading = loading;
        }

        /// <summary>Records one interval directly. Zero, negative and NaN lengths are ignored.</summary>
        public void Record(double ms, IntervalKind kind)
        {
            if (!(ms > 0))
            {
                return;
            }
            if (kind == IntervalKind.Hidden)
            {
                _hidden++;
                return;
            }
            if (kind == IntervalKind.Loading)
            {
                _loading++;
                return;
            }

            _total++;
            _activeMs += ms;
            if (ms > _maxMs) _maxMs = ms;
            if (ms > SlowFrameMs) _slow++;
            if (ms > Jank60Ms) _over20++;
            if (ms > Jank30Ms) _over34++;
            if (_count < MaxSamples)
            {
                if (_count == _samples.Length)
                {
                    Array.Resize(ref _samples, Math.Min(MaxSamples, _samples.Length * 2));
                }
                _samples[_count++] = ms;
            }
        }

        /// <summary>Nearest-rank percentile of sorted values (null when empty).</summary>
        public static double? Percentile(double[] sorted, int count, double q)
        {
            if (count == 0)
            {
                return null;
            }
            int rank = (int)Math.Ceiling(count * q) - 1;
            return sorted[Math.Min(count - 1, Math.Max(0, rank))];
        }

        public FrameSummary Summary()
        {
            var sorted = new double[_count];
            Array.Copy(_samples, sorted, _count);
            Array.Sort(sorted);
            return new FrameSummary
            {
                Frames = _count,
                TotalFrames = _total,
                Truncated = _total > _count,
                P50Ms = Percentile(sorted, _count, 0.5),
                P95Ms = Percentile(sorted, _count, 0.95),
                P99Ms = Percentile(sorted, _count, 0.99),
                MaxMs = _total > 0 ? _maxMs : (double?)null,
                ActiveMs = _activeMs,
                Over20Frames = _over20,
                Over34Frames = _over34,
                SlowFrames = _slow,
                HiddenIntervals = _hidden,
                LoadingIntervals = _loading,
            };
        }
    }
}
