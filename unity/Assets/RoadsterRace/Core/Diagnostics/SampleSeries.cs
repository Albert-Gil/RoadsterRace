using System;

namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>Nearest-rank percentiles of one series (null when it is empty).</summary>
    public struct SeriesSummary
    {
        /// <summary>Every value added.</summary>
        public int Count;
        /// <summary>Values kept for the percentiles (the first <see cref="SampleSeries.MaxSamples"/>).</summary>
        public int Kept;
        public double? P50;
        public double? P95;
        public double? P99;
        public double? Max;
    }

    /// <summary>A growing list of measurements with nearest-rank percentiles. Allocates only when it doubles.</summary>
    public sealed class SampleSeries
    {
        /// <summary>One hour at 60 Hz, half an hour at 120 Hz.</summary>
        public const int MaxSamples = 216000;

        private double[] _values = new double[1024];
        private int _kept;
        private double _max;

        public int Total { get; private set; }

        public void Add(double value)
        {
            _max = Total == 0 ? value : Math.Max(_max, value);
            Total++;
            if (_kept == MaxSamples)
            {
                return;
            }
            if (_kept == _values.Length)
            {
                Array.Resize(ref _values, Math.Min(MaxSamples, _values.Length * 2));
            }
            _values[_kept++] = value;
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

        public SeriesSummary Summary()
        {
            var sorted = new double[_kept];
            Array.Copy(_values, sorted, _kept);
            Array.Sort(sorted);
            return new SeriesSummary
            {
                Count = Total,
                Kept = _kept,
                P50 = Percentile(sorted, _kept, 0.5),
                P95 = Percentile(sorted, _kept, 0.95),
                P99 = Percentile(sorted, _kept, 0.99),
                Max = Total > 0 ? _max : (double?)null,
            };
        }
    }
}
