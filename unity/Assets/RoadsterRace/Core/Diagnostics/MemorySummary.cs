using System;
using System.Collections.Generic;

namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>
    /// One run's process footprint as Q157 defines it, from the same 15 s active-time readings as U1.7. Reports only; the
    /// gate is the owner's decision. Window times are the run's active time. Null: the run was too short or the platform gave no footprint.
    /// </summary>
    public sealed class MemorySummary
    {
        private const double MinuteMs = 60000;
        /// <summary>Growth above this between the two means is flagged as a possible leak (Q157: a check, not a gate).</summary>
        public const long LeakFlagBytes = 10L * 1024 * 1024;

        /// <summary>Readings in the run that had a footprint.</summary>
        public int Samples;
        /// <summary>Highest footprint of the readings and the once-a-second polls. Reported, not gated.</summary>
        public long? PeakBytes;
        /// <summary>Highest mean of the readings in any 60 s window that starts after minute 1.</summary>
        public long? SustainedBytes;
        /// <summary>Mean over minutes 2 to 4.</summary>
        public long? EarlyMeanBytes;
        /// <summary>Mean over minutes 10 to 12.</summary>
        public long? LateMeanBytes;
        public long? GrowthBytes;
        public bool? GrowthFlagged;
        /// <summary>Memory warnings iOS sent during the run.</summary>
        public int Warnings;

        /// <param name="probes">The run's readings in order, the first at its start and the last at its end.</param>
        /// <param name="activeMsBefore">The record's active time when the run began.</param>
        public static MemorySummary From(IReadOnlyList<Probe> probes, long activeMsBefore, long? polledPeakBytes)
        {
            var result = new MemorySummary { PeakBytes = polledPeakBytes };
            if (probes.Count == 0)
            {
                return result;
            }
            result.Warnings = probes[probes.Count - 1].MemoryWarnings - probes[0].MemoryWarnings;
            var times = new List<double>();
            var bytes = new List<long>();
            foreach (Probe probe in probes)
            {
                if (!probe.PhysFootprintBytes.HasValue) continue;
                times.Add(probe.ActiveMs - activeMsBefore);
                bytes.Add(probe.PhysFootprintBytes.Value);
                if (!(probe.PhysFootprintBytes.Value <= result.PeakBytes)) result.PeakBytes = probe.PhysFootprintBytes.Value;
            }
            result.Samples = bytes.Count;
            for (int i = 0; i < times.Count; i++)
            {
                double from = times[i] - MinuteMs;
                if (from < MinuteMs) continue;
                long? mean = Mean(times, bytes, from, times[i]);
                if (!(mean <= result.SustainedBytes)) result.SustainedBytes = mean;
            }
            double end = times.Count > 0 ? times[times.Count - 1] : 0;
            if (end >= 4 * MinuteMs) result.EarlyMeanBytes = Mean(times, bytes, 2 * MinuteMs, 4 * MinuteMs);
            if (end >= 12 * MinuteMs) result.LateMeanBytes = Mean(times, bytes, 10 * MinuteMs, 12 * MinuteMs);
            result.GrowthBytes = result.LateMeanBytes - result.EarlyMeanBytes;
            result.GrowthFlagged = result.GrowthBytes.HasValue ? result.GrowthBytes > LeakFlagBytes : (bool?)null;
            return result;
        }

        /// <summary>Mean of the readings in (from, to]; null when there are none.</summary>
        private static long? Mean(List<double> times, List<long> bytes, double from, double to)
        {
            double sum = 0;
            int count = 0;
            for (int i = 0; i < times.Count; i++)
            {
                if (times[i] <= from || times[i] > to) continue;
                sum += bytes[i];
                count++;
            }
            return count > 0 ? (long)Math.Round(sum / count) : (long?)null;
        }
    }
}
