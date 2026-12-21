using System;
using System.Collections.Generic;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Vehicle;
using static RoadsterRace.Core.Determinism.SharedMath;

namespace RoadsterRace.Core.Computer
{
    /// <summary>
    /// NET-02.5.2: plannedGrip in src/core/computer.ts. The immutable planned terrain under a CPU line is sampled once,
    /// every <see cref="DriverProfiles.GripSampleSpacing"/> metres, instead of on every ability decision; a lookup returns
    /// the lower of the two neighbouring samples, so a surface transition is judged conservatively. This cache only feeds
    /// the Thrust decision. The car itself always samples the real surface (<see cref="TrackQueries.SampleSurface"/> in
    /// <see cref="CarSimulation"/>), and curvature and traffic are evaluated live.
    /// </summary>
    public sealed class PlannedGrip
    {
        private readonly double[] values;
        private readonly double length;

        public PlannedGrip(CompiledRoute route, TrackQueries queries)
        {
            length = route.Length;
            int count = (int)Math.Ceiling(route.Length / DriverProfiles.GripSampleSpacing);
            values = new double[count + 1];
            for (int i = 0; i < values.Length; i++)
                values[i] = queries.SampleSurface(RouteSampler.Sample(route, (double)i / count * route.Length).Point).Grip;
        }

        /// <summary>The sampled grip values (count + 1 of them, the last at the route's full length).</summary>
        public IReadOnlyList<double> Values => values;

        /// <summary>The conservative planned grip at a route distance (wrapped to one lap).</summary>
        public double At(double distance)
        {
            int index = (int)Math.Min(values.Length - 2,
                Math.Floor(Polyline.Modulo(distance, length) / length * (values.Length - 1)));
            return Min(values[index], values[index + 1]);
        }
    }
}
