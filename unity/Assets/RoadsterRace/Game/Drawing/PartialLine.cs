using System.Collections.Generic;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;

namespace RoadsterRace.Game.Drawings
{
    /// <summary>src/core/partial-line.ts: finishes a line that was cut off, along the centerline at the player's own pace.</summary>
    public static class PartialLine
    {
        /// <summary>A shorter share of the lap is not enough to finish.</summary>
        public const double MinimumShare = .1;

        /// <summary>The completed line, still to be compiled, or null when too little was drawn.</summary>
        public static DrawSample[] Complete(IReadOnlyList<DrawSample> partial, DrawingQueries course)
        {
            if (partial.Count < 2) return null;
            var track = course.Track;
            double covered = DrawingSectors.Progress(partial, course);
            if (!(covered >= track.Length * MinimumShare)) return null;
            var line = new List<DrawSample>(partial);
            if (covered >= track.Length) return line.ToArray();
            var last = partial[partial.Count - 1];
            double drawn = last.Time - partial[0].Time;
            // Without a measurable pace, use the Example line's lap of seven seconds.
            double pace = drawn > 0 ? drawn / Max(1, covered) : 7000 / track.Length;
            var previous = last.Point;
            double time = last.Time;
            for (int i = 0; i < track.Centerline.Count; i++)
            {
                if (track.Distances[i] <= covered + 2) continue;
                var point = track.Centerline[i];
                time += DrawingSectors.Distance(previous, point) * pace;
                line.Add(new DrawSample(new TrackPoint(point.X, point.Z), time));
                previous = point;
            }
            return line.ToArray();
        }
    }
}
