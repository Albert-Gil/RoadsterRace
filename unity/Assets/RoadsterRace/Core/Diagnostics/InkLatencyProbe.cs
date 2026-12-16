using System;
using System.Collections.Generic;

namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>
    /// U1.7.3 input-to-ink submission proxy: for the first ink point of each stroke, the time from the touch event's own
    /// timestamp to (a) the frame that handed the new point to the ink line and (b) the end of that frame's render
    /// submission. Both are CPU-side timestamps on one clock (seconds since app start). They exclude GPU time, scan-out
    /// and panel response, so they are NOT display latency and never replace a camera measurement. Pure and clock-agnostic.
    /// </summary>
    public sealed class InkLatencyProbe
    {
        public const int Capacity = 200;

        public readonly struct Sample
        {
            public Sample(double updateMs, double? submitMs)
            {
                UpdateMs = updateMs;
                SubmitMs = submitMs;
            }

            public double UpdateMs { get; }
            public double? SubmitMs { get; }
        }

        private readonly List<Sample> _samples = new List<Sample>();
        private double? _pendingInput;
        private double _openInput;
        private bool _open;

        public IReadOnlyList<Sample> Samples => _samples;
        /// <summary>Strokes that began after <see cref="Capacity"/> samples were kept.</summary>
        public int Dropped { get; private set; }

        /// <summary>A stroke's first ink point was accepted; <paramref name="inputSeconds"/> is the touch event's timestamp.</summary>
        public void Begin(double inputSeconds) => _pendingInput = inputSeconds;

        /// <summary>The ink line has just been given its geometry (end of the frame's update).</summary>
        public void InkUpdated(double nowSeconds)
        {
            if (!_pendingInput.HasValue) return;
            double input = _pendingInput.Value;
            _pendingInput = null;
            _open = false;
            if (_samples.Count >= Capacity)
            {
                Dropped++;
                return;
            }
            _samples.Add(new Sample((nowSeconds - input) * 1000.0, null));
            _openInput = input;
            _open = true;
        }

        /// <summary>The render pipeline finished submitting a frame; completes the sample opened by that frame's update.</summary>
        public void Submitted(double nowSeconds)
        {
            if (!_open) return;
            _open = false;
            int last = _samples.Count - 1;
            _samples[last] = new Sample(_samples[last].UpdateMs, (nowSeconds - _openInput) * 1000.0);
        }

        /// <summary>Nearest-rank median, as the frame sampler's percentiles; null when empty.</summary>
        public static double? Median(IReadOnlyList<double> values)
        {
            if (values.Count == 0) return null;
            var sorted = new List<double>(values);
            sorted.Sort();
            return sorted[(int)Math.Ceiling(0.5 * sorted.Count) - 1];
        }
    }
}
