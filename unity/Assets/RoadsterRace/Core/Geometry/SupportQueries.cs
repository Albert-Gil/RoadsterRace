using System;
using System.Collections.Generic;
using RoadsterRace.Core.Track;
using P = RoadsterRace.Core.Track.TrackPoint;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Geometry
{
    // The queries run many times per car and tick. Lists here are read by index: foreach over an IReadOnlyList allocates an
    // enumerator each time (AUD-01.1.6).
    public sealed partial class TrackQueries
    {
        public static double DeckElevation(P p, DeckSurface deck)
        {
            if (!(deck.From is P a && deck.To is P b && deck.ToElevation is double y)) return deck.Elevation;
            double dx = b.X - a.X, dz = b.Z - a.Z;
            var n = deck.GradeNormal ?? new P(dx, dz);
            double t = Clamp(((p.X - a.X) * n.X + (p.Z - a.Z) * n.Z) / (dx * n.X + dz * n.Z));
            return Lerp(deck.Elevation, y, t);
        }

        public DeckSurface DeckAt(P p, double ceiling = double.PositiveInfinity, string id = null)
        {
            DeckSurface result = null;
            double height = double.NegativeInfinity;
            var decks = track.Decks;
            for (int i = 0; decks != null && i < decks.Count; i++)
            {
                var d = decks[i];
                if ((id != null && id != d.Id) || !Inside(p, d.Footprint)) continue;
                double h = DeckElevation(p, d);
                if (h <= ceiling + .05 && h > height) { result = d; height = h; }
            }
            return result;
        }

        public static (double Along, double Across) JumpCoordinates(P p, TrackJump j)
        {
            double x = p.X - j.From.X, z = p.Z - j.From.Z;
            return (x * j.Forward.X + z * j.Forward.Z, x * j.Forward.Z - z * j.Forward.X);
        }

        private TrackJump Corridor(P p, bool includeGap, bool includeCrests)
        {
            var jumps = track.Jumps;
            for (int i = 0; jumps != null && i < jumps.Count; i++)
            {
                var j = jumps[i];
                if (!includeCrests && j.Kind == "crest") continue;
                var c = JumpCoordinates(p, j);
                if (c.Along >= 0 && c.Along <= j.RampLength + (includeGap ? j.Gap : 0) &&
                    Math.Abs(c.Across) <= j.Width / 2) return j;
            }
            return null;
        }

        public double? DeckPlanningHeight(P p)
        {
            var j = Corridor(p, false, true);
            if (j == null)
            {
                var deck = DeckAt(p);
                if (deck != null) return DeckElevation(p, deck);
                j = Corridor(p, true, true);
                if (j == null) return null;
            }
            double d = JumpCoordinates(p, j).Along, y = j.TakeoffElevation ?? 0;
            return d <= j.RampLength ? y + Clamp(d / Max(.001, j.RampLength)) * j.LipHeight :
                Lerp(y + j.LipHeight, j.LandingElevation ?? 0, Clamp((d - j.RampLength) / Max(.001, j.Gap)));
        }

        public double GroundHeight(P p)
        {
            if (track.Decks != null) return DeckPlanningHeight(p) ?? 0;
            if (track.Terrain != null) return TerrainSurface(p).Height;
            if (track.Sections != null) return RoadHeight(LocateRoad(p).Progress);
            var j = Corridor(p, false, false);
            return j == null ? 0 : Clamp(JumpCoordinates(p, j).Along / j.RampLength) * j.LipHeight;
        }

        private bool RoadSupported(P p)
        {
            var r = LocateRoad(p);
            return r.Section != null && r.Section.Flight != true && r.Distance <= r.SupportWidth / 2 + 1e-6;
        }

        public bool Supported(P p)
        {
            if (track.Decks != null) return DeckAt(p) != null;
            if (track.Sections != null) return RoadSupported(p);
            if (track.Supports == null) return true;
            var water = track.WaterOpenings;
            for (int i = 0; water != null && i < water.Count; i++) if (Inside(p, water[i].Footprint)) return false;
            var supports = track.Supports;
            for (int i = 0; i < supports.Count; i++) if (Inside(p, supports[i].Footprint)) return true;
            return false;
        }

        public bool VehicleSupported(P p, double heading, string deckId = null)
        {
            if (track.Decks == null && track.Sections == null && track.Supports == null) return true;
            double half = track.CarLength / 2 - .15, side = track.CarWidth / 2 - .1, sin = Sin(heading), cos = Cos(heading);
            for (int f = -1; f <= 1; f += 2)
                for (int s = -1; s <= 1; s += 2)
                {
                    var q = new P(p.X + sin * half * f + cos * side * s, p.Z + cos * half * f - sin * side * s, p.Y, p.SectionId, p.CourseProgress);
                    if (track.Decks != null ? DeckAt(q, id: deckId) == null : !Supported(q)) return false;
                }
            return true;
        }

        public double? SupportBelow(P p, double elevation)
        {
            if (track.Decks != null)
            {
                var deck = DeckAt(p, elevation);
                if (deck == null) return null;
                double y = DeckElevation(p, deck), h = DeckPlanningHeight(p) ?? y;
                return h <= elevation + .05 ? h : y;
            }
            if (track.Terrain != null)
            {
                double h = TerrainSurface(p).Height;
                return h <= elevation + .05 ? h : null;
            }
            if (track.Sections == null) return null;
            double? height = null;
            void Consider(double y)
            {
                if (y <= elevation + .05 && (!height.HasValue || y > height.Value)) height = y;
            }
            for (int i = 1; i < track.Centerline.Count; i++)
            {
                var a = track.Centerline[i - 1];
                var b = track.Centerline[i];
                double t = Fraction(p, a, b);
                if (t < 0 || t > 1) continue;
                double s = Lerp(track.Distances[i - 1], track.Distances[i], Clamp(t));
                if (SectionAt(s).Flight != true && Distance(p, Mix(a, b, Clamp(t))) <= RoadSupportWidth(s) / 2)
                    Consider(RoadHeight(s));
            }
            if (RoadSupported(p)) Consider(LocateRoad(p).Height);
            return height;
        }

        private bool Paved(P p)
        {
            if (DeckAt(p)?.RacingSurface == true) return true;
            var areas = track.PavedAreas;
            for (int i = 0; areas != null && i < areas.Count; i++) if (Inside(p, areas[i])) return true;
            return false;
        }

        public (double SandAmount, double Grip, double Response, double Drag, string Surface) SampleSurface(P p)
        {
            bool snow = track.Surface == "packed-snow", dirt = track.Surface == "packed-dirt";
            double d = 0;
            void Include(IReadOnlyList<P> path)
            {
                for (int i = 1; i < path.Count; i++)
                {
                    var a = path[i - 1];
                    var b = path[i];
                    d = Min(d, Distance(p, Mix(a, b, Clamp(Fraction(p, a, b)))));
                }
            }
            if (!Paved(p))
            {
                if (track.Sections != null) d = LocateRoad(p).Distance;
                else
                {
                    d = Centerline.Project(p).Distance;
                    var jumps = track.Decks == null ? track.Jumps : null;
                    for (int i = 0; jumps != null && i < jumps.Count; i++) Include(jumps[i].Branch);
                    var lanes = track.HopShortcuts;
                    for (int i = 0; lanes != null && i < lanes.Count; i++) Include(lanes[i].Branch);
                }
            }
            // RULES v22. Drag is the profile coefficient, independent of the blend.
            double sand = Clamp((d - (track.RoadWidth - track.CarWidth) / 2) / 1.2);
            string surface = sand > .25 ? (snow ? "deep-snow" : "sand") : (snow || dirt ? track.Surface : "asphalt");
            return (sand, Lerp(snow ? 26.4 : dirt ? 38.4 : 45, snow ? 7.5 : 6.5, sand),
                Lerp(7.5, 1.8, sand), snow ? 1.1 : .95, surface);
        }
    }
}
