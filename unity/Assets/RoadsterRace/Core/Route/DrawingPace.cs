using System;
using System.Collections.Generic;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Route
{
    // Time is the gesture clock in milliseconds. Sector input may also carry
    // an unadjusted event clock, which is never used to calculate pace.
    public readonly struct DrawSample
    {
        public TrackPoint Point { get; }
        public double Time { get; }
        public double? InputTime { get; }

        public DrawSample(TrackPoint point, double time, double? inputTime = null)
        {
            Point = point;
            Time = time;
            InputTime = inputTime;
        }

        internal DrawSample AtTime(double time) => new DrawSample(Point, time, InputTime);

        internal static TrackPoint Interpolate(TrackPoint a, TrackPoint b, double t)
        {
            double? Blend(double? x, double? y) =>
                x.HasValue && y.HasValue ? Lerp(x.Value, y.Value, t) : (double?)null;
            var progress = Blend(a.CourseProgress, b.CourseProgress);
            return new TrackPoint(Lerp(a.X, b.X, t), Lerp(a.Z, b.Z, t), Blend(a.Y, b.Y),
                progress.HasValue ? (t < .5 ? a.SectionId : b.SectionId) : null, progress);
        }
    }

    // Compiler v21 and live ink use the same metre-based gesture filter.
    public static class DrawingPace
    {
        private const double MinSpeed = 9, MaxSpeed = 30.5, GestureRadius = 5;
        /// <summary>PACE_RANGE in src/core/drawing-pace.ts (m/s); the CPU planner clamps its target speeds to it.</summary>
        public const double PaceMin = MinSpeed, PaceMax = MaxSpeed;
        private const double PauseRadius = .35, PauseLimitMs = 400, Spacing = 1;

        public static double PaceToSpeed(double metresPerSecond, double trackLength)
        {
            double u = Clamp((metresPerSecond / trackLength - .015) / .245);
            return Lerp(MinSpeed, MaxSpeed, u * u * (3 - 2 * u));
        }

        public static DrawSample[] CompressPauses(IReadOnlyList<DrawSample> input)
        {
            var output = new DrawSample[input.Count];
            if (input.Count == 0) return output;
            var anchor = input[0];
            double removed = 0, previousExcess = 0;
            for (int i = 0; i < input.Count; i++)
            {
                var p = input[i];
                if (!double.IsFinite(p.Time) || !double.IsFinite(p.Point.X) || !double.IsFinite(p.Point.Z)
                    || (i > 0 && p.Time < input[i - 1].Time))
                    throw new ArgumentException("Expected finite samples in timestamp order.", nameof(input));
                if (Distance(p.Point, anchor.Point) > PauseRadius)
                {
                    anchor = p;
                    previousExcess = 0;
                }
                double excess = Max(0, p.Time - anchor.Time - PauseLimitMs);
                removed += Max(0, excess - previousExcess);
                previousExcess = excess;
                output[i] = p.AtTime(p.Time - removed);
            }
            return output;
        }

        internal static double[] Cumulative(IReadOnlyList<DrawSample> samples)
        {
            var ds = new double[samples.Count];
            for (int i = 1; i < ds.Length; i++)
                ds[i] = ds[i - 1] + Distance(samples[i - 1].Point, samples[i].Point);
            return ds;
        }

        private static DrawSample TimedAt(IReadOnlyList<DrawSample> samples, double[] ds, double at)
        {
            int lo = 0, hi = ds.Length - 1;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) / 2;
                if (ds[mid] <= at) lo = mid;
                else hi = mid;
            }
            double t = Clamp((at - ds[lo]) / Max(1e-9, ds[hi] - ds[lo]));
            var a = samples[lo];
            var b = samples[hi];
            return new DrawSample(DrawSample.Interpolate(a.Point, b.Point, t), Lerp(a.Time, b.Time, t));
        }

        public static DrawSample[] Resample(IReadOnlyList<DrawSample> input)
        {
            var samples = CompressPauses(input);
            if (samples.Length < 2) return samples;
            var ds = Cumulative(samples);
            double total = ds[ds.Length - 1];
            if (total < 1e-6) return new[] { samples[0] };
            int count = checked((int)Math.Ceiling(total / Spacing));
            var output = new DrawSample[checked(count + 1)];
            output[0] = samples[0];
            output[count] = samples[samples.Length - 1];
            for (int i = 1; i < count; i++) output[i] = TimedAt(samples, ds, total * i / count);
            return output;
        }

        public static double[] GestureSpeeds(IReadOnlyList<DrawSample> samples, double trackLength)
        {
            if (samples.Count == 0) return Array.Empty<double>();
            if (samples.Count == 1) return new[] { MinSpeed };
            var ds = Cumulative(samples);
            var speeds = new double[ds.Length];
            for (int i = 0; i < ds.Length; i++)
            {
                double from = Max(0, ds[i] - GestureRadius), to = Min(ds[ds.Length - 1], ds[i] + GestureRadius);
                double elapsed = TimedAt(samples, ds, to).Time - TimedAt(samples, ds, from).Time;
                speeds[i] = PaceToSpeed((to - from) / Max(.001, elapsed / 1000), trackLength);
            }
            return speeds;
        }
    }
}
