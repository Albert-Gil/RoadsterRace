using System;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;
using P = RoadsterRace.Core.Track.TrackPoint;

namespace RoadsterRace.Core.Computer
{
    /// <summary>
    /// NET-02.5.2: computerRoute in src/core/computer.ts. A CPU line is the practice line (through the first jump for the
    /// drivers that want it), offset into the driver's own lane with a gentle seeded sine variation, compiled by the
    /// ordinary compiler v21, and given planned target speeds: a corner-grip limit, authored jump, crest and ski-takeoff
    /// approaches, and three backward braking passes that wrap across the lap seam. Only the plan is conservative; the
    /// car is simulated with the same physics as a human's.
    /// </summary>
    public static class ComputerPlanner
    {
        public static CompiledRoute Plan(RouteCompiler compiler, Difficulty difficulty, int opponent, int seed)
        {
            var track = compiler.Track;
            bool wantsJump = difficulty == Difficulty.Hard ? opponent < 2 : difficulty == Difficulty.Normal && opponent == 0;
            var raw = compiler.PracticeSamples(7, wantsJump);
            // ((Math.imul(seed ^ (opponent + 1), 1664525) >>> 0) % 628) / 100
            uint mixed = unchecked((uint)((seed ^ (opponent + 1)) * 1664525));
            double phase = (mixed % 628u) / 100.0;
            double lane = opponent % 3 == 0 ? -DriverProfiles.LineOffset : opponent % 3 == 1 ? DriverProfiles.LineOffset : 0;
            var varied = new DrawSample[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                var before = raw[Math.Max(0, i - 1)].Point;
                var after = raw[Math.Min(raw.Length - 1, i + 1)].Point;
                double d = Distance(before, after);
                if (d == 0 || double.IsNaN(d)) d = 1;
                // Independent, modest lane choices make room for passes without following the human.
                double offset = lane + Sin((double)i / (raw.Length - 1) * Math.PI * 2 + phase) * DriverProfiles.LineVariation;
                var p = raw[i].Point;
                var moved = new P(p.X - (after.Z - before.Z) / d * offset, p.Z + (after.X - before.X) / d * offset, p.Y, p.SectionId,
                    p.CourseProgress);
                varied[i] = new DrawSample(moved, raw[i].Time, raw[i].InputTime);
            }
            var result = compiler.Compile(varied);
            if (!Safe(result)) result = compiler.Compile(raw);
            if (!Safe(result)) result = compiler.Compile(compiler.PracticeSamples(7, false));
            if (!Safe(result)) throw new InvalidOperationException($"No safe computer plan for {track.Name}");

            var route = result.Route;
            var points = route.Points;
            double factor = DriverProfiles.Tuning(track.Id, difficulty) * (0.99 + opponent * 0.01);
            double grip = VehicleRules.Surface(track).Grip;
            var speeds = new double[points.Count];
            for (int i = 0; i < speeds.Length; i++)
                speeds[i] = Max(DrawingPace.PaceMin, Min(Min(DrawingPace.PaceMax, DrawingPace.PaceMax * factor),
                    Math.Sqrt(grip * DriverProfiles.CornerGripShare / Max(0.008, Math.Abs(points[i].Curvature))) * factor));
            if (track.Sections != null && track.Jumps != null)
                for (int i = 0; i < speeds.Length; i++)
                    foreach (var j in track.Jumps)
                        if (j.Kind == "crest" && InRange(points[i].Point.CourseProgress, j.EntryProgress, j.ExitProgress))
                            speeds[i] = Max(22, speeds[i]);
            // Authored receiving bends constrain the planned approach, never the physical car.
            // Brake before takeoff: ordinary tire forces are unavailable during the flight itself.
            if (track.Jumps != null)
                for (int i = 0; i < speeds.Length; i++)
                    foreach (var j in track.Jumps)
                        if (j.PlanningSpeed.HasValue && Takes(route, j.Id) &&
                            InRange(points[i].Point.CourseProgress, j.EntryProgress - 40, j.ExitProgress + 24))
                            speeds[i] = Min(speeds[i], j.PlanningSpeed.Value * factor);
            // No braking in flight: arrive at a ski crest with the landing bend already planned.
            if (track.TerrainTakeoffs != null)
                for (int i = 0; i < speeds.Length; i++)
                    foreach (var j in track.TerrainTakeoffs)
                        if (InRange(points[i].Point.CourseProgress, j.Progress - 12, j.Progress + 48))
                            speeds[i] = Min(speeds[i], j.PlanningSpeed * factor);
            // Work around the seam too: braking for turn one starts on the previous lap.
            int count = points.Count - 1;
            for (int pass = 0; pass < 3; pass++)
                for (int i = count - 1; i >= 0; i--)
                {
                    int n = (i + 1) % count;
                    speeds[i] = Min(speeds[i], Math.Sqrt(speeds[n] * speeds[n] +
                        2 * VehicleRules.Braking * DriverProfiles.BrakingShare * Distance(points[i].Point, points[n].Point)));
                }
            speeds[count] = speeds[0];

            var planned = new RoutePoint[points.Count];
            for (int i = 0; i < planned.Length; i++)
                planned[i] = new RoutePoint(points[i].Point, points[i].Distance, speeds[i], points[i].Curvature);
            return new CompiledRoute
            {
                Version = route.Version,
                TrackId = route.TrackId,
                TrackVersion = route.TrackVersion,
                Points = Array.AsReadOnly(planned),
                Length = route.Length,
                DrawingDuration = route.DrawingDuration,
                RemovedPoints = route.RemovedPoints,
                RemovedSeconds = route.RemovedSeconds,
                Jumps = route.Jumps,
                HopShortcuts = route.HopShortcuts,
                Hazards = route.Hazards,
                Crossings = route.Crossings,
            };
        }

        private static bool Safe(RouteResult r) => r.Ok && (r.Route.Hazards == null || r.Route.Hazards.Count == 0);

        // JavaScript comparisons with an undefined course progress are false.
        private static bool InRange(double? value, double from, double to) => value.HasValue && value.Value >= from && value.Value <= to;

        internal static bool Takes(CompiledRoute route, string jump)
        {
            if (route.Jumps == null) return false;
            for (int i = 0; i < route.Jumps.Count; i++) if (route.Jumps[i] == jump) return true;
            return false;
        }
    }
}
