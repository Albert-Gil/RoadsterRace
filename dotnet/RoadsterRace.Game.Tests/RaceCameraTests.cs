using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Game.Cameras;
using Xunit;
using static RoadsterRace.Game.Tests.NativeVectors;

namespace RoadsterRace.Game.Tests
{
    // U3.2.2: the race camera against race-camera.json.gz. Within 1e-9, because its easing uses the platform's log and exp.
    public sealed class RaceCameraTests
    {
        private const double Tolerance = 1e-9;

        private static void Near(double expected, double actual, string label) =>
            Assert.True(Math.Abs(expected - actual) <= Tolerance, $"{label}: expected {expected:R}, got {actual:R}");

        private static Vec3 Vector(JsonElement e) => new Vec3(Number(e.GetProperty("x")), Number(e.GetProperty("y")), Number(e.GetProperty("z")));

        private static CameraPose Pose(JsonElement e) => new CameraPose(Vector(e.GetProperty("center")), Number(e.GetProperty("distance")));

        private static void Near(JsonElement expected, Vec3 actual, string label)
        {
            var wanted = Vector(expected);
            Near(wanted.X, actual.X, label + ".x");
            Near(wanted.Y, actual.Y, label + ".y");
            Near(wanted.Z, actual.Z, label + ".z");
        }

        private static void Near(JsonElement expected, CameraPose actual, string label)
        {
            Near(expected.GetProperty("center"), actual.Center, label);
            Near(Number(expected.GetProperty("distance")), actual.Distance, label + " distance");
        }

        internal static Dictionary<string, CourseFrame> Frames(JsonElement shared) => shared.GetProperty("frames").EnumerateObject().ToDictionary(f => f.Name, f =>
        {
            double In(string name) => Number(f.Value.GetProperty(name));
            return new CourseFrame(Vector(f.Value.GetProperty("away")), Vector(f.Value.GetProperty("right")), Vector(f.Value.GetProperty("up")),
                In("cx"), In("cy"), In("rx"), In("ry"), In("tangent"), In("aspect"), Pose(f.Value));
        });

        [Fact]
        public void EveryCameraVectorMatchesTheWeb()
        {
            var (shared, cases) = Load("race-camera");
            Assert.Equal(82, cases.Count);
            var settings = shared.GetProperty("settings");
            foreach (var (name, value) in new[]
            {
                ("defaultSpanM", RaceCamera.DefaultSpan), ("minSpanM", RaceCamera.MinSpan), ("referenceLengthM", RaceCamera.ReferenceLength), ("maxLengthScale", RaceCamera.MaxLengthScale),
                ("lookAheadS", RaceCamera.LookAheadSeconds), ("maxLookAheadM", RaceCamera.MaxLookAhead), ("sharedMarginM", RaceCamera.SharedMargin), ("sharedMinSpanM", RaceCamera.SharedMinSpan),
                ("centerTauMs", RaceCamera.CenterTauMs), ("zoomTauMs", RaceCamera.ZoomTauMs), ("zoomInHysteresis", RaceCamera.ZoomInHysteresis),
            }) Same(settings.GetProperty(name), value, name);
            Assert.Equal(11, settings.EnumerateObject().Count());
            var frames = Frames(shared);
            foreach (var c in cases)
            {
                var input = c.Input;
                var frame = input.TryGetProperty("frame", out var name) ? frames[name.GetString()] : null;
                switch (c.Function)
                {
                    case "defaultSpanFor": Near(Number(c.Expected), RaceCamera.DefaultSpanFor(Number(input.GetProperty("length"))), c.Id); break;
                    case "distanceLimits":
                        var (min, max) = RaceCamera.DistanceLimits(frame);
                        Near(Number(c.Expected.GetProperty("min")), min, c.Id);
                        Near(Number(c.Expected.GetProperty("max")), max, c.Id);
                        Near(Number(c.Expected.GetProperty("spanAtCourse")), RaceCamera.SpanForDistance(frame, max), c.Id);
                        Near(Number(c.Expected.GetProperty("distanceAt86")), RaceCamera.DistanceForSpan(frame, 86), c.Id);
                        break;
                    case "poseOf":
                        var pose = Pose(input.GetProperty("pose"));
                        Near(c.Expected.GetProperty("target"), frame.Target(pose), c.Id);
                        Near(c.Expected.GetProperty("position"), frame.Position(pose), c.Id);
                        break;
                    case "followPose":
                        var velocity = input.GetProperty("velocity");
                        Near(c.Expected, RaceCamera.Follow(frame, Vector(input.GetProperty("car")), Number(velocity.GetProperty("x")), Number(velocity.GetProperty("z")), Number(input.GetProperty("span"))), c.Id);
                        break;
                    case "sharedPose": Near(c.Expected, RaceCamera.Shared(frame, input.GetProperty("points").EnumerateArray().Select(Vector).ToArray()), c.Id); break;
                    case "smoothPose":
                        Near(c.Expected, RaceCamera.Smooth(Pose(input.GetProperty("current")), Pose(input.GetProperty("goal")), Number(input.GetProperty("dtMs")), input.GetProperty("hysteresis").GetBoolean()), c.Id);
                        break;
                    case "followSequence":
                        var view = new CourseView(frame);
                        var ticks = input.GetProperty("frames");
                        Assert.Equal(ticks.GetArrayLength(), c.Expected.GetArrayLength());
                        for (int i = 0; i < ticks.GetArrayLength(); i++)
                        {
                            view.Follow(0, new Vec3(Number(ticks[i][1]), Number(ticks[i][2]), Number(ticks[i][3])), Number(input.GetProperty("span")), Number(ticks[i][0]));
                            var got = new[] { view.Velocity.X, view.Velocity.Z, view.Pose.Center.X, view.Pose.Center.Y, view.Pose.Center.Z, view.Pose.Distance };
                            for (int k = 0; k < got.Length; k++) Near(Number(c.Expected[i][k]), got[k], $"{c.Id} frame {i} value {k}");
                        }
                        break;
                    case "raceZoom": Zoom(c, frame); break;
                    default: throw new InvalidOperationException(c.Id);
                }
            }
        }

        private static void Zoom(Case c, CourseFrame frame)
        {
            var zoom = new RaceZoom(Number(c.Input.GetProperty("length")), Number(c.Input.GetProperty("factor")));
            int step = 0, changed = 0;
            zoom.Changed += () => changed++;
            foreach (var op in c.Input.GetProperty("ops").EnumerateArray())
            {
                if (op.TryGetProperty("pinch", out var gaps))
                {
                    zoom.Down(4, 100, 50);
                    zoom.Down(9, 100 + Number(gaps[0]), 50);
                    zoom.Move(9, 100 + Number(gaps[1]), 50, frame);
                    zoom.Up(4);
                    zoom.Up(9);
                }
                else if (op.TryGetProperty("wheel", out var delta)) zoom.Wheel(frame, Number(delta));
                else if (!op.TryGetProperty("key", out var key)) zoom.Reset();
                else if (key.GetString() == "in") zoom.In(frame);
                else zoom.Out(frame);
                var wanted = c.Expected[step++];
                Near(Number(wanted.GetProperty("factor")), zoom.Factor, c.Id);
                Near(Number(wanted.GetProperty("span")), zoom.Span, c.Id);
                // The caller stores three decimals, once per step or whole pinch.
                Same(wanted.GetProperty("stored"), (Math.Floor(zoom.Factor * 1000 + .5) / 1000).ToString(CultureInfo.InvariantCulture), c.Id);
                Assert.Equal(step, changed);
            }
        }

        private static CourseFrame Landscape => Frames(Load("race-camera").Shared)["landscape"];

        [Fact]
        public void OnlyTwoFingersZoomAndAThirdChangesNothing()
        {
            var frame = Landscape;
            var zoom = new RaceZoom(500);
            zoom.Down(1, 0, 0);
            zoom.Move(1, 300, 0, frame);
            Assert.Equal(1, zoom.Factor);
            zoom.Down(2, 400, 0);
            zoom.Down(3, 0, 900);
            zoom.Move(3, 0, 100, frame);
            Assert.Equal(1, zoom.Factor);
            zoom.Move(2, 350, 0, frame);
            Assert.Equal(2, zoom.Factor, 9);
            zoom.Release();
            Assert.False(zoom.Pinching);
            zoom.Move(1, 0, 0, frame);
            Assert.Equal(2, zoom.Factor, 9);
        }

        [Fact]
        public void TheFinishGlidesBackToTheWholeCourseAndATouchCanHoldAGlide()
        {
            var frame = Landscape;
            var view = new CourseView(frame);
            for (int i = 0; i < 200; i++) view.Follow(0, new Vec3(i * .4, 0, 10), 86, 1000 / 60.0);
            Assert.True(view.Racing);
            var from = view.Pose;
            view.EndRace(false);
            Assert.True(view.Gliding);
            Assert.False(view.Racing);
            view.Advance(CourseView.ReturnGlideMs / 2);
            Assert.Equal((from.Distance + frame.Course.Distance) / 2, view.Pose.Distance, 9);
            view.Hold();
            var held = view.Pose;
            view.Advance(1000);
            Assert.Equal(held, view.Pose);
            view.Show(null, CourseView.SectorGlideMs);
            view.Advance(CourseView.SectorGlideMs);
            Assert.False(view.Gliding);
            Assert.Equal(frame.Course.Distance, view.Pose.Distance, 9);
            view.Follow(0, default, 86, 16);
            view.EndRace(true);
            Assert.False(view.Gliding);
            Assert.Equal(frame.Course, view.Pose);
        }

        /// <summary>
        /// U3.2.8.b.9: the results can come while the view still glides back after the player's finish. An end without a glide stops that
        /// one, so that the next countdown shows the whole course; an end with a glide leaves it as it is.
        /// </summary>
        [Fact]
        public void AnImmediateEndAlsoStopsAGlideUnderWay()
        {
            var view = new CourseView(Landscape);
            for (int i = 0; i < 200; i++) view.Follow(0, new Vec3(i * .4, 0, 10), 86, 16);
            view.EndRace(false);
            view.Advance(CourseView.ReturnGlideMs / 4);
            var under = view.Pose;
            view.EndRace(false);
            Assert.True(view.Gliding);
            Assert.Equal(under, view.Pose);
            view.EndRace(true);
            Assert.False(view.Gliding);
            Assert.Equal(view.Frame.Course, view.Pose);
        }

        /// <summary>A rematch can start while the view still glides back; the race then starts from the whole course, as on the web.</summary>
        [Fact]
        public void ARaceStartsFromTheWholeCourseAlsoDuringAGlide()
        {
            var fresh = new CourseView(Landscape);
            fresh.Follow(0, default, 86, 16);
            var view = new CourseView(Landscape);
            for (int i = 0; i < 200; i++) view.Follow(1, new Vec3(i * .4, 0, 10), 86, 16);
            view.EndRace(false);
            view.Advance(CourseView.ReturnGlideMs / 4);
            view.Follow(0, default, 86, 16);
            Assert.False(view.Gliding);
            Assert.Equal(fresh.Pose, view.Pose);
        }

        /// <summary>A recovery moves a car at once; that is not a speed to look ahead of.</summary>
        [Fact]
        public void AJumpOrAnotherCarStartsTheVelocityAgain()
        {
            var view = new CourseView(Landscape);
            view.Follow(0, default, 86, 16);
            for (int i = 1; i <= 60; i++) view.Follow(0, new Vec3(i * .5, 0, 0), 86, 16);
            Assert.True(view.Velocity.X > 25);
            view.Follow(0, new Vec3(80, 0, 0), 86, 16);
            Assert.Equal((0, 0), view.Velocity);
            view.Follow(0, new Vec3(81, 0, 0), 86, 16);
            Assert.True(view.Velocity.X > 0);
            view.Follow(1, new Vec3(81.5, 0, 0), 86, 16);
            Assert.Equal((0, 0), view.Velocity);
        }

        [Fact]
        public void TheRaceCameraAllocatesNothingPerFrame()
        {
            var frame = Landscape;
            var view = new CourseView(frame);
            var zoom = new RaceZoom(717);
            var cars = new Vec3[4];
            void Frames(int from, int to)
            {
                for (int i = from; i < to; i++)
                {
                    for (int car = 0; car < cars.Length; car++) cars[car] = new Vec3(i * .3 + car * 5, 0, car * i * .01);
                    if (i % 200 < 100) view.Follow(0, cars[0], zoom.Span, 16);
                    else if (i % 200 < 180) view.Share(new ReadOnlySpan<Vec3>(cars, 0, 1 + i % 4), 16);
                    else view.EndRace(false);
                    view.Advance(16);
                    zoom.Down(1, 0, 0);
                    zoom.Down(2, 100 + i % 50, 0);
                    zoom.Move(2, 120, 0, frame);
                    zoom.Release();
                }
            }

            Frames(0, 400);
            // The camera's own would be in every round. With other tests beside this one, about one round in 800 has a few kB from the
            // runtime itself.
            long least = long.MaxValue;
            for (int round = 0; round < 5; round++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                Frames(400, 4400);
                least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            Assert.Equal(0, least);
        }
    }
}
