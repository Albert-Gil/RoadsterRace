using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Cameras;
using RoadsterRace.Game.Drawings;
using Xunit;
using Xunit.Abstractions;
using static RoadsterRace.Game.Tests.NativeVectors;

namespace RoadsterRace.Game.Tests
{
    /// <summary>
    /// U3.2.2: the fixed view of every circuit against the views recorded from the running web game (WebCamera/record.mjs).
    /// The web swaps the top and bottom insets by mistake (see CourseFit), so each comparison swaps them too; the Unity camera
    /// tests check the correct picture.
    /// </summary>
    public sealed class CourseFitTests
    {
        private readonly ITestOutputHelper _output;

        public CourseFitTests(ITestOutputHelper output) => _output = output;

        private static JsonElement[] Recorded() => JsonDocument.Parse(File.ReadAllText(
            FilePath("dotnet", "RoadsterRace.Game.Tests", "WebCamera", "web-camera.json"))).RootElement.EnumerateArray().ToArray();

        private static double[] Numbers(JsonElement e) => e.EnumerateArray().Select(n => n.GetDouble()).ToArray();
        private static double Gap(JsonElement expected, Vec3 actual) => (new Vec3(expected[0].GetDouble(), expected[1].GetDouble(), expected[2].GetDouble()) - actual).Length;

        private sealed class Course
        {
            public CourseFit Fit;
            public DrawingSurface Surface;
        }

        private static Course Load(string id)
        {
            var track = Circuit(id).Definition;
            var queries = new TrackQueries(track);
            var surface = new DrawingSurface(track, queries);
            return new Course { Surface = surface, Fit = new CourseFit(track, queries, surface) };
        }

        [Fact]
        public void EveryCircuitIsShownAsOnTheWeb()
        {
            var views = Recorded();
            Assert.Equal(50, views.Length);
            int sectors = 0, touches = 0;
            double worst = 0;
            foreach (var circuit in views.GroupBy(v => v.GetProperty("circuit").GetString()))
            {
                var course = Load(circuit.Key);
                foreach (var view in circuit)
                {
                    double[] s = Numbers(view.GetProperty("screen"));
                    string label = $"{circuit.Key} {s[0]}x{s[1]}";
                    var area = ScreenArea.WithRails(s[0], s[1], new Insets(s[2], s[3], s[4], s[5]));
                    var space = new[] { area.Course.Left, area.Course.Right, area.Course.Top, area.Course.Bottom };
                    // Browsers lay out in steps of 1/64 pixel.
                    foreach (var (wanted, got) in Numbers(view.GetProperty("space")).Zip(space)) Assert.True(Math.Abs(wanted - got) < .02, $"{label}: rail {wanted}, got {got}");

                    double[] w = Numbers(view.GetProperty("space"));
                    var asTheWeb = new ScreenArea(s[0], s[1], new Insets(w[0], w[1], w[3], w[2]));
                    var watch = Stopwatch.StartNew();
                    var frame = course.Fit.Frame(asTheWeb);
                    double ms = watch.Elapsed.TotalMilliseconds;
                    double away = Gap(view.GetProperty("away"), frame.Away), center = Gap(view.GetProperty("center"), frame.Course.Center);
                    double distance = Math.Abs(view.GetProperty("distance").GetDouble() - frame.Course.Distance);
                    double position = Gap(view.GetProperty("position"), frame.Position(frame.Course));
                    _output.WriteLine($"{label}: distance {frame.Course.Distance:F2} m, off by {distance:F4} m, position {position:F4} m, {ms:F1} ms");
                    Assert.True(away < 2e-6, $"{label}: another direction ({away})");
                    Assert.True(center < 1e-5, $"{label}: center {center}");
                    // On the tablet the browser rounds the scaled picture to whole pixels, which changes its shape by 0.05%.
                    double limit = area.Phone ? .001 : frame.Course.Distance * 2.5e-4;
                    Assert.True(distance < limit && position < limit, $"{label}: distance {distance}, position {position}");
                    Assert.Same(frame, course.Fit.Frame(asTheWeb));

                    TrackPoint? previous = null;
                    foreach (var touch in view.GetProperty("hits").EnumerateArray())
                    {
                        double x = touch[0].GetDouble() / s[0], y = 1 - touch[1].GetDouble() / s[1];
                        var hit = course.Surface.Hit(frame.Position(frame.Course), frame.Ray(x, y), previous);
                        Assert.Equal(touch.GetArrayLength() > 2, hit.HasValue);
                        if (!hit.HasValue) continue;
                        touches++;
                        var p = hit.Value;
                        double off = Math.Sqrt(Math.Pow(p.X - touch[2].GetDouble(), 2) + Math.Pow(p.Z - touch[3].GetDouble(), 2));
                        worst = Math.Max(worst, off);
                        Assert.True(off < (area.Phone ? .01 : .6), $"{label}: a touch lands {off} m away");
                        Assert.True(Missing(touch[4]) == !p.Y.HasValue && Math.Abs((p.Y ?? 0) - (Missing(touch[4]) ? 0 : touch[4].GetDouble())) < (area.Phone ? .01 : .2), $"{label}: height {p.Y}, expected {touch[4]}");
                        Assert.True(Math.Abs((p.CourseProgress ?? 0) - (Missing(touch[5]) ? 0 : touch[5].GetDouble())) < (area.Phone ? .02 : .6), $"{label}: progress {p.CourseProgress}, expected {touch[5]}");
                        Assert.Equal(touch[6].GetString(), p.SectionId);
                        if (p.CourseProgress.HasValue) previous = p;
                    }

                    if (!view.TryGetProperty("sector", out var sector)) continue;
                    sectors++;
                    var session = new DrawingSession(NativeVectors.Course(circuit.Key), Circuit(circuit.Key).PhoneDrawingSectors, 0);
                    Assert.True(session.RestartSector(0));
                    double moved = Gap(sector, frame.Position(DrawingFocus.Start(session, NativeVectors.Course(circuit.Key), frame, course.Surface)));
                    Assert.True(moved < limit, $"{label}: the first sector is shown from {moved} m away");
                }
            }
            _output.WriteLine($"Touches land at most {worst:F3} m from the web's point.");
            Assert.Equal(35, sectors);
            Assert.True(touches > 550);
        }

        /// <summary>
        /// A touch on the road gives a point there, and that point appears under the finger again: drawing continues where the
        /// line seems to end. Previous points decide the level where roads cross.
        /// </summary>
        [Fact]
        public void ADrawnPointStaysUnderTheFinger()
        {
            foreach (var circuit in Circuits)
            {
                var track = circuit.Definition;
                var course = Load(track.Id);
                var area = ScreenArea.WithRails(956, 440, new Insets(62, 62, 0, 21));
                var frame = course.Fit.Frame(area);
                var eye = frame.Position(frame.Course);
                double worst = 0;
                for (int i = 0; i < track.Centerline.Count; i += 5)
                {
                    var p = track.Centerline[i];
                    var here = new TrackPoint(p.X, p.Z, track.Decks != null ? course.Surface.Height(p) : p.Y, p.SectionId, track.Distances[i]);
                    var (x, y) = frame.Project(course.Surface.Place(here), eye);
                    var hit = course.Surface.Hit(eye, frame.Ray(x, y), here);
                    Assert.True(hit.HasValue, $"{track.Id} point {i}");
                    double off = Math.Sqrt(Math.Pow(hit.Value.X - p.X, 2) + Math.Pow(hit.Value.Z - p.Z, 2));
                    worst = Math.Max(worst, off);
                    Assert.True(off < .05, $"{track.Id} point {i} at {track.Distances[i]:F0} m: {off} m away");
                    var (backX, backY) = frame.Project(course.Surface.Place(hit.Value), eye);
                    Assert.True(Math.Abs(backX - x) * area.Width < .1 && Math.Abs(backY - y) * area.Height < .1, $"{track.Id} point {i} moved on the screen");
                }
                _output.WriteLine($"{track.Id}: at most {worst:F3} m from the touched point");
            }
        }

        /// <summary>After a lift, the end of the line and the road to the end of its sector are in view.</summary>
        [Fact]
        public void TheNextSectorIsShownFromTheEndOfTheLine()
        {
            foreach (var circuit in Circuits.Where(c => c.PhoneDrawingSectors > 1))
            {
                string id = circuit.Definition.Id;
                var queries = NativeVectors.Course(id);
                var line = queries.ExampleLine();
                var course = Load(id);
                foreach (var area in new[] { ScreenArea.WithRails(852, 393, new Insets(59, 59, 0, 21)), ScreenArea.WithRails(393, 852, new Insets(0, 0, 59, 34)) })
                {
                    var frame = course.Fit.Frame(area);
                    var session = new DrawingSession(queries, circuit.PhoneDrawingSectors, 0);
                    session.RestartSector(0);
                    Assert.True(session.Begin(1, line[0].Point, 0));
                    int until = (int)(line.Length * .3);
                    for (int i = 1; i <= until; i++) session.Add(line[i].Point, line[i].Time);
                    double covered = session.End(1, null, line[until].Time).Progress;
                    session.SectorFor(covered);
                    var pose = DrawingFocus.Continue(session, queries, frame, course.Surface, covered);
                    Assert.Equal(frame.Course.Distance / session.Zoom, pose.Distance, 9);
                    // showDrawingContinuation in src/main.ts: from 6 m before the end of the line to 20 m into the sector after this one.
                    var next = session.Sectors[session.SectorIndex];
                    var road = DrawingSectors.Upcoming(queries, covered - 6, Math.Min(360, Math.Max(24, next.To - covered + 20)));
                    Assert.Equal(DrawingFocus.Pose(frame, course.Surface, road, new[] { session.Samples[session.Samples.Count - 1].Point }, session.Zoom), pose);
                    var end = session.Samples[session.Samples.Count - 1].Point;
                    var (x, y) = frame.Project(new Vec3(end.X, course.Surface.Height(end), end.Z), frame.Position(pose));
                    Assert.InRange(x * area.Width, area.Course.Left, area.Width - area.Course.Right);
                    Assert.InRange(y * area.Height, area.Course.Bottom, area.Height - area.Course.Top);
                }
            }
        }

        /// <summary>Width, height, and the insets left, right, top, bottom of phones whose sizes are published, upright and turned.</summary>
        [Theory]
        [InlineData(402, 874, 62, 34, 62, 21)] // iPhone 17
        [InlineData(390, 844, 47, 34, 47, 21)] // iPhone 14
        [InlineData(375, 667, 0, 0, 0, 0)] // iPhone SE, whose status bar the app hides
        public void ATurnedPhoneHasTheInsetsOfTheOtherSide(double width, double height, double top, double bottom, double sides, double under)
        {
            Insets upright = new(0, 0, top, bottom), side = new(sides, sides, 0, under);
            Assert.Equal(side, ScreenArea.Turned(width, height, upright));
            Assert.Equal(upright, ScreenArea.Turned(height, width, side));
        }

        [Fact]
        public void ATurnedIPadKeepsItsInsets() => Assert.Equal(new Insets(0, 0, 24, 20), ScreenArea.Turned(834, 1194, new Insets(0, 0, 24, 20)));
    }
}
