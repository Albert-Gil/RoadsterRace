using System;
using System.Collections.Generic;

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
        /// <summary>Touches time outside active gameplay (menus, results; Q157). Counted with its length, never in the statistics.</summary>
        Excluded,
    }

    /// <summary>One active interval over <see cref="FrameSampler.StallMs"/>, stamped at its end.</summary>
    public struct FrameStall
    {
        /// <summary>The run's active time at the end of the interval (ms, the interval included).</summary>
        public double RunMs;
        /// <summary>Wall-clock time at the end of the interval; null when the caller gave no clock offset.</summary>
        public long? EpochMs;
        public double Ms;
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
        public int ExcludedIntervals;
        /// <summary>Total length of the excluded intervals (ms).</summary>
        public double ExcludedMs;
        /// <summary>Active intervals over 1.5 target frame periods; null when the run had no frame-rate target.</summary>
        public int? MissedFrames;
        public double? MissedThresholdMs;
        /// <summary>The first <see cref="FrameSampler.MaxStalls"/> active intervals over <see cref="FrameSampler.StallMs"/>.</summary>
        public FrameStall[] Stalls;
        public int StallsDropped;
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
        /// <summary>An active interval over this length is stamped with the time it ended (U1.8 F6).</summary>
        public const double StallMs = 100;
        public const int MaxStalls = 256;
        /// <summary>An active interval over this many target frame periods missed at least one frame.</summary>
        public const double MissedPeriods = 1.5;
        /// <summary>One hour at 60 Hz, half an hour at 120 Hz.</summary>
        public const int MaxSamples = SampleSeries.MaxSamples;

        private readonly SampleSeries _samples = new SampleSeries();
        private readonly double? _missedMs;
        private readonly List<FrameStall> _stalls = new List<FrameStall>(16);
        private int _stallsDropped;
        private int _missed;
        private int _excluded;
        private double _excludedMs;
        private int _slow;
        private int _over20;
        private int _over34;
        private int _hidden;
        private int _loading;
        private double _activeMs;
        private bool _hasLast;
        private double _lastTime;
        private bool _openLoading;

        /// <param name="targetFps">The run's frame-rate target, for the missed-frame count. Null or not positive: no count.</param>
        public FrameSampler(double? targetFps = null)
        {
            _missedMs = targetFps > 0 ? MissedPeriods * 1000.0 / targetFps : null;
        }

        /// <summary>Wall-clock epoch ms minus this sampler's clock, to stamp stalls. The caller keeps it current.</summary>
        public double? EpochOffsetMs { get; set; }

        /// <summary>Active time recorded so far (ms, unrounded), readable while the run goes on.</summary>
        public double ActiveElapsedMs => _activeMs;

        /// <summary>Active intervals counted so far.</summary>
        public int ActiveFrames => _samples.Total;

        /// <summary>
        /// A frame drawn at <paramref name="nowMs"/>. <paramref name="hidden"/>: the interval this frame closes spans a
        /// visibility change. <paramref name="loading"/>: loading is under way, which marks the interval this frame opens.
        /// <paramref name="excluded"/>: any part of the interval this frame closes was outside active gameplay.
        /// The first frame only opens an interval.
        /// </summary>
        public void Frame(double nowMs, bool hidden = false, bool loading = false, bool excluded = false)
        {
            if (_hasLast)
            {
                Record(nowMs - _lastTime, hidden ? IntervalKind.Hidden : _openLoading ? IntervalKind.Loading
                    : excluded ? IntervalKind.Excluded : IntervalKind.Active, nowMs);
            }
            _hasLast = true;
            _lastTime = nowMs;
            _openLoading = loading;
        }

        /// <summary>
        /// Records one interval directly. Zero, negative and NaN lengths are ignored. <paramref name="endMs"/> is its end on
        /// the sampler's clock, used only to stamp a stall.
        /// </summary>
        public void Record(double ms, IntervalKind kind, double? endMs = null)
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
            if (kind == IntervalKind.Excluded)
            {
                _excluded++;
                _excludedMs += ms;
                return;
            }

            _activeMs += ms;
            if (ms > _missedMs) _missed++;
            if (ms > StallMs)
            {
                if (_stalls.Count < MaxStalls)
                {
                    _stalls.Add(new FrameStall
                    {
                        RunMs = _activeMs, Ms = ms,
                        EpochMs = endMs.HasValue && EpochOffsetMs.HasValue ? (long)Math.Round(endMs.Value + EpochOffsetMs.Value) : (long?)null,
                    });
                }
                else
                {
                    _stallsDropped++;
                }
            }
            if (ms > SlowFrameMs) _slow++;
            if (ms > Jank60Ms) _over20++;
            if (ms > Jank30Ms) _over34++;
            _samples.Add(ms);
        }

        /// <summary>Nearest-rank percentile of sorted values (null when empty).</summary>
        public static double? Percentile(double[] sorted, int count, double q)
        {
            return SampleSeries.Percentile(sorted, count, q);
        }

        public FrameSummary Summary()
        {
            SeriesSummary series = _samples.Summary();
            return new FrameSummary
            {
                Frames = series.Kept,
                TotalFrames = series.Count,
                Truncated = series.Count > series.Kept,
                P50Ms = series.P50,
                P95Ms = series.P95,
                P99Ms = series.P99,
                MaxMs = series.Max,
                ActiveMs = _activeMs,
                Over20Frames = _over20,
                Over34Frames = _over34,
                SlowFrames = _slow,
                HiddenIntervals = _hidden,
                LoadingIntervals = _loading,
                ExcludedIntervals = _excluded,
                ExcludedMs = _excludedMs,
                MissedFrames = _missedMs.HasValue ? _missed : (int?)null,
                MissedThresholdMs = _missedMs,
                Stalls = _stalls.ToArray(),
                StallsDropped = _stallsDropped,
            };
        }
    }
}
