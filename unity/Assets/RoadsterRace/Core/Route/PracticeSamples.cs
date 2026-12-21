using System.Collections.Generic;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Route.Polyline;

namespace RoadsterRace.Core.Route
{
    // NET-02.5.2: createPracticeSamples in src/core/route.ts. The centerline (or the first authored jump, or a named Hop
    // lane, spliced in with 78 samples) drawn at a constant pace over `durationSeconds`. Used by the CPU planner and for
    // fixture lines.
    public sealed partial class RouteCompiler
    {
        /// <summary>The circuit this compiler validates lines for.</summary>
        public TrackDefinition Track => track;

        /// <summary>createPracticeSamples(track, durationSeconds, jumpBranch) with a boolean branch: the first jump, if any.</summary>
        public DrawSample[] PracticeSamples(double durationSeconds, bool jump) =>
            PracticeSamples(durationSeconds, jump && track.Jumps != null && track.Jumps.Count > 0
                ? (track.Jumps[0].Branch, track.Jumps[0].EntryProgress, track.Jumps[0].ExitProgress)
                : ((IReadOnlyList<TrackPoint>, double, double)?)null);

        /// <summary>createPracticeSamples(track, durationSeconds, id) through the named Hop lane (centerline if unknown).</summary>
        public DrawSample[] PracticeSamples(double durationSeconds, string hopShortcut)
        {
            if (hopShortcut != null && track.HopShortcuts != null)
                foreach (var h in track.HopShortcuts)
                    if (h.Id == hopShortcut) return PracticeSamples(durationSeconds, (h.Branch, h.EntryProgress, h.ExitProgress));
            return PracticeSamples(durationSeconds, ((IReadOnlyList<TrackPoint>, double, double)?)null);
        }

        private DrawSample[] PracticeSamples(double durationSeconds,
            (IReadOnlyList<TrackPoint> Branch, double Entry, double Exit)? selected)
        {
            if (selected.HasValue)
            {
                var j = selected.Value;
                int a = FindIndex(track.Distances, j.Entry), b = FindIndex(track.Distances, j.Exit);
                var branchDistances = Cumulative(j.Branch);
                double branchLength = branchDistances[branchDistances.Length - 1];
                var points = new List<TrackPoint>();
                for (int i = 0; i < a; i++) points.Add(track.Centerline[i]);
                for (int i = 0; i < 78; i++) points.Add(Sample(j.Branch, branchDistances, i / 77.0 * branchLength));
                for (int i = b; i < track.Centerline.Count; i++) points.Add(track.Centerline[i]);
                var ds = Cumulative(points);
                var located = Annotate(points);
                var samples = new DrawSample[located.Length];
                for (int i = 0; i < samples.Length; i++)
                    samples[i] = new DrawSample(located[i], ds[i] / ds[ds.Length - 1] * durationSeconds * 1000);
                return samples;
            }
            var line = new DrawSample[track.Centerline.Count];
            for (int i = 0; i < line.Length; i++)
                line[i] = new DrawSample(track.Centerline[i], track.Distances[i] / track.Length * durationSeconds * 1000);
            return line;
        }

        // Array.prototype.findIndex(d => d >= value). Authored branches always end on the circuit, so a miss is an error.
        private static int FindIndex(IReadOnlyList<double> values, double value)
        {
            for (int i = 0; i < values.Count; i++) if (values[i] >= value) return i;
            throw new System.InvalidOperationException("The branch lies beyond the circuit.");
        }
    }
}
