using System;
using System.Collections.Generic;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using static RoadsterRace.Core.Determinism.SharedMath;

namespace RoadsterRace.Core.Simulation
{
    /// <summary>A starting pose: planar position and heading along the gate.</summary>
    public readonly struct GridPose
    {
        public double X { get; }
        public double Z { get; }
        public double Heading { get; }

        public GridPose(double x, double z, double heading)
        {
            X = x; Z = z; Heading = heading;
        }

        public void Deconstruct(out double x, out double z, out double heading)
        {
            x = X; z = Z; heading = Heading;
        }
    }

    /// <summary>
    /// NET-02.2b.2: gridPose, startingGrid, rowLayout, clearStart and staggeredGrid in src/core/local-race.ts. Multi-car
    /// races start side by side, every car in a row the same distance behind the line; up to four cars share a row and
    /// five to eight use two rows whose members rotate with the grid rotation. Within a row cars keep the lateral order of
    /// their drawn gate anchors (ties by rotated slot), at least a car width plus a gap apart. If the rows are not clear
    /// and supported they move back together; only a gate too cramped for any row falls back to the staggered placement.
    /// JavaScript's sort is stable, so the sorts here are stable insertion sorts with the same comparators.
    /// </summary>
    public static class StartingGrid
    {
        /// <summary>GRID_ROW_SIZE in src/core/seat-limits.ts.</summary>
        public const int RowSize = 4;

        private static double Clamp(double v, double lo, double hi) => Max(lo, Min(hi, v));
        private static int Modulo(int v, int n) => ((v % n) + n) % n;

        /// <summary>startGate: the authored gate, or createStartFinish(start, centerline[1], roadWidth).</summary>
        private static (double CX, double CZ, double FX, double FZ, double Width) Gate(TrackDefinition track)
        {
            var gate = track.StartFinish;
            if (gate != null) return (gate.Center.X, gate.Center.Z, gate.Forward.X, gate.Forward.Z, gate.Width);
            var a = track.Start;
            var next = track.Centerline[1];
            double length = Planar.Distance(a, next);
            if (length == 0 || double.IsNaN(length)) length = 1;
            return (a.X, a.Z, (next.X - a.X) / length, (next.Z - a.Z) / length, track.RoadWidth);
        }

        /// <summary>gridPose: a slot behind the start gate, <paramref name="across"/> metres to the right of its centre.</summary>
        public static GridPose Pose(TrackDefinition track, int slot, double? across = null, int? row = null)
        {
            var (cx, cz, fx, fz, _) = Gate(track);
            double heading = Atan2(fx, fz);
            double back = Max(3.2, track.CarLength / 2 + .4) + (row ?? slot / 2) * (track.CarLength + .5);
            double side = across ?? (slot % 2 != 0 ? 1 : -1) * Max(1.6, track.CarWidth / 2 + .2);
            return new GridPose(cx - Sin(heading) * back + Cos(heading) * side, cz - Cos(heading) * back - Sin(heading) * side, heading);
        }

        /// <summary>A stable sort (Array.prototype.sort is stable): an element moves left only past a strictly greater one.</summary>
        private static void StableSort<T>(List<T> list, Func<T, T, double> compare)
        {
            for (int i = 1; i < list.Count; i++)
            {
                var item = list[i];
                int j = i - 1;
                while (j >= 0 && compare(list[j], item) > 0) { list[j + 1] = list[j]; j--; }
                list[j + 1] = item;
            }
        }

        private sealed class Layout
        {
            public List<(int Player, int Slot, double Preferred)> Order;
            public double[] Across;
        }

        /// <summary>The anchor's offset to the right of the gate centre, clamped inside the usable gate.</summary>
        private static double Preferred(CompiledRoute route, double cx, double cz, double rx, double rz, double limit)
        {
            var anchor = route.Points[0].Point;
            return Clamp((anchor.X - cx) * rx + (anchor.Z - cz) * rz, -limit, limit);
        }

        /// <summary>startingGrid: one pose per player (route) for a race of two or more cars.</summary>
        public static GridPose[] Allocate(TrackDefinition track, TrackQueries queries, IReadOnlyList<CompiledRoute> routes, int rotation = 0)
        {
            int n = routes.Count;
            var rows = new List<List<int>>();
            if (n <= RowSize)
            {
                var all = new List<int>();
                for (int p = 0; p < n; p++) all.Add(p);
                rows.Add(all);
            }
            else
            {
                var front = new List<int>();
                var back = new List<int>();
                for (int p = 0; p < n; p++) if (Modulo(p + rotation, n) < RowSize) front.Add(p);
                for (int p = 0; p < n; p++) if (Modulo(p + rotation, n) >= RowSize) back.Add(p);
                rows.Add(front);
                rows.Add(back);
            }
            var layouts = new List<Layout>();
            foreach (var members in rows) layouts.Add(RowLayout(track, routes, members, rotation));
            if (layouts.TrueForAll(l => l != null))
                for (int @base = 0; @base < 4; @base++)
                {
                    var placed = new List<GridPose[]>();
                    for (int k = 0; k < layouts.Count; k++)
                    {
                        var across = layouts[k].Across;
                        var poses = new GridPose[across.Length];
                        for (int i = 0; i < across.Length; i++) poses[i] = Pose(track, 0, across[i], @base + k);
                        placed.Add(poses);
                    }
                    bool clear = true;
                    foreach (var row in placed)
                    {
                        foreach (var p in row) if (!ClearStart(queries, p)) { clear = false; break; }
                        if (!clear) break;
                    }
                    if (clear)
                    {
                        var result = new GridPose[n];
                        for (int k = 0; k < layouts.Count; k++)
                            for (int i = 0; i < layouts[k].Order.Count; i++) result[layouts[k].Order[i].Player] = placed[k][i];
                        return result;
                    }
                }
            return Staggered(track, queries, routes, rotation);
        }

        /// <summary>rowLayout: anchor order (ties by rotated slot), at least a car width plus a gap apart, inside the gate.</summary>
        private static Layout RowLayout(TrackDefinition track, IReadOnlyList<CompiledRoute> routes, List<int> members, int rotation)
        {
            var (cx, cz, fx, fz, width) = Gate(track);
            double rx = fz, rz = -fx;
            double limit = (width - track.CarWidth) / 2 - 0.2, gap = track.CarWidth + 0.45;
            var order = new List<(int Player, int Slot, double Preferred)>();
            foreach (int player in members)
                order.Add((player, Modulo(player + rotation, routes.Count), Preferred(routes[player], cx, cz, rx, rz, limit)));
            StableSort(order, (a, b) => { double d = a.Preferred - b.Preferred; return d != 0 && !double.IsNaN(d) ? d : a.Slot - b.Slot; });
            var across = new double[order.Count];
            for (int i = 0; i < across.Length; i++) across[i] = order[i].Preferred;
            for (int i = 1; i < across.Length; i++) across[i] = Max(across[i], across[i - 1] + gap);
            across[across.Length - 1] = Min(across[across.Length - 1], limit);
            for (int i = across.Length - 2; i >= 0; i--) across[i] = Min(across[i], across[i + 1] - gap);
            return across[0] >= -limit - 1e-9 ? new Layout { Order = order, Across = across } : null;
        }

        /// <summary>clearStart: no barrier within 0.15 m and the whole car supported.</summary>
        private static bool ClearStart(TrackQueries queries, GridPose p) =>
            !queries.BarrierContact(new TrackPoint(p.X, p.Z), p.Heading, 0.15).HasValue && queries.VehicleSupported(new TrackPoint(p.X, p.Z), p.Heading);

        /// <summary>staggeredGrid: each driver near their own crossing anchor, in staggered rows, without overlapping a neighbour.</summary>
        private static GridPose[] Staggered(TrackDefinition track, TrackQueries queries, IReadOnlyList<CompiledRoute> routes, int rotation)
        {
            var (cx, cz, fx, fz, width) = Gate(track);
            double rx = fz, rz = -fx;
            double limit = (width - track.CarWidth) / 2 - 0.2;
            int n = routes.Count;
            var occupied = new List<GridPose>();
            var poses = new GridPose[n];
            for (int slot = 0; slot < n; slot++)
            {
                int player = Modulo(slot - rotation, n);
                double preferred = Preferred(routes[player], cx, cz, rx, rz, limit);
                var candidates = new List<double> { preferred };
                int count = (int)System.Math.Ceiling(limit * 8) + 1;
                for (int i = 0; i < count; i++) candidates.Add(Clamp(-limit + i * 0.25, -limit, limit));
                StableSort(candidates, (a, b) => System.Math.Abs(a - preferred) - System.Math.Abs(b - preferred));
                // Identical edge anchors may need four staggered rows: prefer a clear row behind that anchor over a large
                // sideways detour across the start.
                var rowsBehind = new List<int>();
                for (int i = 0; i < 4 - slot / 2; i++) rowsBehind.Add(slot / 2 + i);
                var near = candidates.FindAll(across => System.Math.Abs(across - preferred) <= .3);
                GridPose? found = null;
                foreach (var list in new[] { near, candidates })
                {
                    foreach (int row in rowsBehind)
                    {
                        foreach (double across in list)
                        {
                            var p = Pose(track, slot, across, row);
                            if (!ClearStart(queries, p)) continue;
                            var body = new ContactBody(p.X, p.Z, 0, 0, p.Heading, 0, null);
                            bool overlaps = false;
                            foreach (var other in occupied)
                                if (VehicleContact.Contact(body, new ContactBody(other.X, other.Z, 0, 0, other.Heading, 0, null), track, queries,
                                    track.CarWidth + 0.25).HasValue) { overlaps = true; break; }
                            if (!overlaps) { found = p; break; }
                        }
                        if (found.HasValue) break;
                    }
                    if (found.HasValue) break;
                }
                if (!found.HasValue) throw new InvalidOperationException("The starting grid has no safe space for this driver.");
                poses[player] = found.Value;
                occupied.Add(found.Value);
            }
            return poses;
        }
    }
}
