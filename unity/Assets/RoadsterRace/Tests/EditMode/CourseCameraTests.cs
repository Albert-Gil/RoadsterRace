using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Cameras;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Runtime.Cameras;
using RoadsterRace.Tests.PlayMode;
using UnityEngine;
using UnityEngine.TestTools;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>
    /// U3.2.2 on a real Unity camera: road, start box and jumps of every circuit inside the safe rectangle with the 20-point phone
    /// margin, in both orientations, on every iPhone size that runs iOS 26 (iPhone SE 2 and iPhone 11 or newer). Editor evidence only.
    /// </summary>
    public sealed class CourseCameraTests
    {
        private const float Margin = 20;

        /// <summary>
        /// Portrait size in points, pixels per point, and the safe insets: portrait top and bottom, landscape bottom (landscape sides
        /// equal the portrait top). The Device Simulator has four generic iPhones; the sizes marked "Editor only" it does not have.
        /// </summary>
        private static readonly (string Name, float Width, float Height, float Scale, float Top, float Bottom, float LandscapeBottom)[] Phones =
        {
            ("Simulator: Classic (SE 2, SE 3)", 375, 667, 2, 0, 0, 0),
            ("Simulator: Notch Small (11 Pro, 12 mini, 13 mini)", 375, 812, 3, 50, 34, 21),
            ("Simulator: Notch (12, 13, 14, 16e)", 390, 844, 3, 47, 34, 21),
            ("Simulator: Notch Large (12 and 13 Pro Max, 14 Plus)", 428, 926, 3, 47, 34, 21),
            ("Editor only: SE with Display Zoom", 320, 568, 2, 0, 0, 0),
            ("Editor only: 11, 11 Pro Max", 414, 896, 2, 48, 34, 21),
            ("Editor only: 14 Pro, 15, 15 Pro, 16", 393, 852, 3, 59, 34, 21),
            ("Editor only: 14 and 15 Pro Max, 15 and 16 Plus", 430, 932, 3, 59, 34, 21),
            ("Editor only: 16 Pro, 17, 17 Pro", 402, 874, 3, 62, 34, 21),
            ("Editor only: Air", 420, 912, 3, 68, 34, 21),
            ("Editor only: 16 and 17 Pro Max", 440, 956, 3, 62, 34, 21),
        };

        private static readonly string[] Circuits =
        {
            "coastal-launch", "orbital-launchyard", "golden-gate", "santa-monica", "la-nights", "snowy-tahoe", "capitan-yosemite",
            "canyon-south-rim", "san-diego-fleet", "lax",
        };

        private Camera _camera;

        [SetUp]
        public void Open() => _camera = new GameObject("Course camera").AddComponent<Camera>();

        [TearDown]
        public void Close() => UnityEngine.Object.DestroyImmediate(_camera.gameObject);

        private static RaceScript Load(string circuit)
        {
            using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Corpus/" + circuit).bytes), CompressionMode.Decompress);
            return RaceScript.Read(stream);
        }

        private static (Vector2 Pixels, Rect Safe) Screen((string Name, float Width, float Height, float Scale, float Top, float Bottom, float LandscapeBottom) phone, bool portrait)
        {
            float s = phone.Scale;
            return portrait
                ? (new Vector2(phone.Width, phone.Height) * s, new Rect(0, phone.Bottom * s, phone.Width * s, (phone.Height - phone.Top - phone.Bottom) * s))
                : (new Vector2(phone.Height, phone.Width) * s, new Rect(phone.Top * s, phone.LandscapeBottom * s, (phone.Height - 2 * phone.Top) * s, (phone.Width - phone.LandscapeBottom) * s));
        }

        // Taken from the track itself, not from the list that the fit uses.
        private static List<Vector3> MustBeVisible(TrackDefinition track, TrackQueries queries)
        {
            var points = new List<Vector3>();
            void Path(IReadOnlyList<TrackPoint> path, bool closed)
            {
                for (int i = 0; i < path.Count; i++)
                {
                    var middle = path[i];
                    float height = (float)(middle.Y ?? queries.LocateRoad(middle).Height);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var edge = TrackQueries.RoadEdge(path, i, track.RoadWidth, side, closed);
                        points.Add(new Vector3((float)edge.X, height, (float)edge.Z));
                    }
                }
            }

            Path(track.Centerline, true);
            foreach (var lane in track.HopShortcuts ?? Array.Empty<HopShortcut>()) Path(lane.Branch, false);
            foreach (var jump in track.Jumps ?? Array.Empty<TrackJump>())
            {
                Path(jump.Branch, false);
                var forward = new Vector3((float)jump.Forward.X, 0, (float)jump.Forward.Z);
                var across = new Vector3(forward.z, 0, -forward.x) * (float)jump.Width / 2;
                var lip = new Vector3((float)jump.From.X, (float)((jump.TakeoffElevation ?? 0) + jump.LipHeight), (float)jump.From.Z) + forward * (float)jump.RampLength;
                points.Add(lip + across);
                points.Add(lip - across);
            }
            var corners = new DrawingQueries(track, queries).StartBox();
            points.AddRange(corners.Select(c => new Vector3((float)c.X, (float)(track.Decks != null ? queries.DeckPlanningHeight(c) ?? 0 : 0), (float)c.Z)));
            return points;
        }

        [TestCaseSource(nameof(Circuits))]
        public void EveryIPhoneShowsTheWholeCourseInsideItsSafeRectangle(string circuit)
        {
            var script = Load(circuit);
            var points = MustBeVisible(script.Track, script.Queries);
            var course = new CourseCamera(_camera, script.Track, script.Queries);
            var slowest = (Name: "", Milliseconds: 0.0);
            foreach (var phone in Phones)
                foreach (bool portrait in new[] { false, true })
                {
                    var (pixels, safe) = Screen(phone, portrait);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    Assert.IsTrue(course.SetScreen(pixels, safe, phone.Scale));
                    if (watch.Elapsed.TotalMilliseconds > slowest.Milliseconds) slowest = (phone.Name, watch.Elapsed.TotalMilliseconds);
                    var area = course.Area;
                    Assert.IsTrue(area.Phone);
                    Assert.AreEqual(portrait, area.Portrait);
                    Assert.Greater(_camera.transform.up.y, .2f, "the picture is upright");
                    // The rails of the Thrust and Hop pads are 73.6 points and more, beside the safe area.
                    float rail = 73.6f * Mathf.Max(1, phone.Width / 430) + 4;
                    float left = safe.xMin / phone.Scale + (portrait ? 0 : rail), right = safe.xMax / phone.Scale - (portrait ? 0 : rail);
                    float bottom = safe.yMin / phone.Scale + (portrait ? rail : 0), top = safe.yMax / phone.Scale - (portrait ? rail : 0);
                    float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                    foreach (var point in points)
                    {
                        var v = _camera.WorldToViewportPoint(point);
                        Assert.IsTrue(v.z > _camera.nearClipPlane && v.z < _camera.farClipPlane, $"{phone.Name}: {point} is outside the clip planes");
                        minX = Mathf.Min(minX, v.x * (float)area.Width);
                        maxX = Mathf.Max(maxX, v.x * (float)area.Width);
                        minY = Mathf.Min(minY, v.y * (float)area.Height);
                        maxY = Mathf.Max(maxY, v.y * (float)area.Height);
                    }
                    string label = $"{phone.Name} {(portrait ? "portrait" : "landscape")}: x {minX:F2} to {maxX:F2} in {left:F2} to {right:F2}, y {minY:F2} to {maxY:F2} in {bottom:F2} to {top:F2}";
                    Assert.IsTrue(minX >= left + Margin - .05f && maxX <= right - Margin + .05f && minY >= bottom + Margin - .05f && maxY <= top - Margin + .05f, label);
                }
            TestContext.WriteLine($"{circuit}: slowest fit {slowest.Milliseconds:F0} ms ({slowest.Name})");
        }

        /// <summary>What the finger covers is what it draws on: Game's maths and Unity's camera agree on every circuit.</summary>
        [TestCaseSource(nameof(Circuits))]
        public void ATouchDrawsUnderTheFinger(string circuit)
        {
            var script = Load(circuit);
            var course = new CourseCamera(_camera, script.Track, script.Queries);
            var (pixels, safe) = Screen(Phones[Phones.Length - 1], false);
            course.SetScreen(pixels, safe, 3);
            for (int i = 0; i < script.Track.Centerline.Count; i += 7)
            {
                var road = script.Track.Centerline[i];
                var p = new TrackPoint(road.X, road.Z, script.Track.Decks != null ? course.Surface.Height(road) : road.Y, road.SectionId, script.Track.Distances[i]);
                var world = _camera.WorldToViewportPoint(CourseCamera.ToUnity(course.Surface.Place(p)));
                var (x, y) = course.Project(p);
                Assert.AreEqual(world.x * course.Area.Width, x, .02, "x of point " + i);
                Assert.AreEqual(world.y * course.Area.Height, y, .02, "y of point " + i);
                var hit = course.Ground(new Vector2(world.x * pixels.x, world.y * pixels.y), p);
                Assert.IsTrue(hit.HasValue);
                Assert.Less(Math.Sqrt(Math.Pow(hit.Value.X - p.X, 2) + Math.Pow(hit.Value.Z - p.Z, 2)), .1, "point " + i);
            }
        }

        /// <summary>
        /// A view of terrain takes up to a second to calculate. The loading of a circuit does it for both ways of holding the phone, so
        /// that neither the first picture nor a turn holds a frame.
        /// </summary>
        [Test]
        public void BothWaysOfHoldingThePhoneAreReadyAfterLoading([Values("capitan-yosemite", "snowy-tahoe")] string circuit, [Values] bool portrait)
        {
            var script = Load(circuit);
            foreach (var phone in new[] { Phones[0], Phones[2], Phones[8], Phones[10] })
            {
                var (pixels, safe) = Screen(phone, portrait);
                var (turned, turnedSafe) = Screen(phone, !portrait);
                var prepared = new CourseCamera(_camera, script.Track, script.Queries);
                System.Threading.Tasks.Task.Run(() => prepared.Prepare(pixels, safe, phone.Scale)).Wait();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                prepared.SetScreen(pixels, safe, phone.Scale);
                double first = watch.Elapsed.TotalSeconds;
                watch.Restart();
                prepared.SetScreen(turned, turnedSafe, phone.Scale);
                double second = watch.Elapsed.TotalSeconds;
                Assert.Less(Math.Max(first, second), 1 / 60.0, $"{phone.Name}: {first * 1000:0.0} and {second * 1000:0.0} ms");
                var pose = prepared.View.Pose;
                var plain = new CourseCamera(_camera, script.Track, script.Queries);
                plain.SetScreen(turned, turnedSafe, phone.Scale);
                Assert.AreEqual(plain.View.Pose.Distance, pose.Distance, "the same picture as without");
            }
        }

        [Test]
        public void TurningThePhoneCancelsTheStrokeBeforeThePictureChanges()
        {
            var script = Load("santa-monica");
            var queries = new DrawingQueries(script.Track, script.Queries);
            var line = queries.ExampleLine();
            var session = new DrawingSession(queries, 2, 0);
            var course = new CourseCamera(_camera, script.Track, script.Queries);
            int turns = 0;
            CourseFrame before = null;
            course.Turning += () =>
            {
                turns++;
                Assert.AreSame(before, course.View.Frame, "touches still mean the old picture");
                session.Cancel();
            };
            var (landscape, landscapeSafe) = Screen(Phones[8], false);
            var (portrait, portraitSafe) = Screen(Phones[8], true);
            course.SetScreen(landscape, landscapeSafe, 3);
            before = course.View.Frame;
            // The safe area can arrive a frame late: a new picture, but the phone was not turned.
            Assert.IsTrue(course.SetScreen(landscape, new Rect(0, 0, landscape.x, landscape.y), 3));
            Assert.IsTrue(course.SetScreen(landscape, landscapeSafe, 3));
            Assert.IsFalse(course.SetScreen(landscape, landscapeSafe, 3));
            Assert.AreEqual(0, turns);

            session.RestartSector(0);
            session.Begin(1, line[0].Point, 0);
            for (int i = 1; i < 60; i++) session.Add(line[i].Point, i * 16);
            course.SetScreen(portrait, portraitSafe, 3);
            Assert.AreEqual(1, turns);
            Assert.IsNull(session.Pointer);
            Assert.IsEmpty(session.Samples, "a first stroke is cleared");
            Assert.IsNull(session.End(1, null, 2000), "the finger that is still down draws nothing more");

            session.Begin(2, line[0].Point, 0);
            for (int i = 1; i < 60; i++) session.Add(line[i].Point, i * 16);
            session.End(2, null, 960);
            var kept = session.Samples.ToArray();
            session.ContinueFrom(kept.Length - 5, 3, 3000, null);
            session.Add(line[60].Point, 3016);
            before = course.View.Frame;
            course.SetScreen(landscape, landscapeSafe, 3);
            Assert.AreEqual(2, turns);
            CollectionAssert.AreEqual(kept, session.Samples, "a continued line gets its end back");
        }

        [Test]
        public void TwoFingersZoomTheFollowedCarAndAPadTouchDoesNot()
        {
            var script = Load("lax");
            var course = new CourseCamera(_camera, script.Track, script.Queries);
            var (pixels, safe) = Screen(Phones[8], false);
            course.SetScreen(pixels, safe, 3);
            int stored = 0;
            course.Zoom.Changed += () => stored++;
            var start = script.Track.Start;
            var car = new Vector3((float)start.X, 0, (float)start.Z);
            for (int i = 0; i < 300; i++) course.Follow(0, car, 1 / 60f);
            float near = _camera.transform.position.y;
            course.Pinch(1, Phase.Began, pixels / 2);
            course.Pinch(2, Phase.Began, pixels / 2 + new Vector2(600, 0));
            course.Pinch(2, Phase.Moved, pixels / 2 + new Vector2(400, 0));
            Assert.AreEqual(1.5, course.Zoom.Factor, 1e-6);
            course.Pinch(1, Phase.Ended, pixels / 2);
            course.Pinch(2, Phase.Canceled, pixels / 2);
            Assert.AreEqual(1, stored);
            for (int i = 0; i < 300; i++) course.Follow(0, car, 1 / 60f);
            Assert.Greater(_camera.transform.position.y, near * 1.3f);

            // The finish returns to the exact fixed view.
            var fixedView = CourseCamera.ToUnity(course.View.Frame.Position(course.View.Frame.Course));
            course.EndRace(false);
            for (int i = 0; i < 60; i++) course.Tick(1 / 60f);
            Assert.AreEqual(fixedView, _camera.transform.position);
        }

        [Test]
        public void EveryCarOfASharedPhoneStaysInView()
        {
            var script = Load("lax");
            var course = new CourseCamera(_camera, script.Track, script.Queries);
            var (pixels, safe) = Screen(Phones[0], true);
            course.SetScreen(pixels, safe, 2, 4);
            var cars = new Vector3[4];
            for (int frame = 0; frame < 900; frame++)
            {
                for (int car = 0; car < 4; car++)
                {
                    var p = script.Queries.LocateRoad(script.Track.Centerline[(frame + car * car * 9) % script.Track.Centerline.Count]);
                    cars[car] = new Vector3((float)p.Point.X, (float)p.Height, (float)p.Point.Z);
                }
                course.Share(cars, 4, 1 / 60f);
                if (frame < 120) continue;
                foreach (var car in cars)
                {
                    var v = _camera.WorldToViewportPoint(car);
                    Assert.IsTrue(v.z > 0 && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1, $"frame {frame}: {v}");
                }
            }
        }

        /// <summary>
        /// U3.2.8.a: the three reviewed races on Unity's own camera, all cars on one phone. Every recorded race runs without
        /// Unity in dotnet/RoadsterRace.Game.Tests/SharedCameraTests.cs.
        /// </summary>
        [Test]
        public void ARecordedRaceKeepsEveryCarInsideTheCourseArea(
            [Values("coastal-launch-2p-1l", "canyon-south-rim-2p-1l", "snowy-tahoe-4p-1l")] string id, [Values] bool portrait)
        {
            var script = Load(id.Substring(0, id.Length - 6));
            var race = script.Races.Single(r => r.Id == id);
            var session = new RaceSession(new RacePlan(script.Track, script.Queries, RaceHost.Plan(script, race), race.Lines.Count, race.Laps, race.GridRotation));
            foreach (var press in race.Presses) session.Press((int)press.Tick, press.Seat, press.Ability == "hop" ? Ability.Hop : Ability.Thrust);
            var course = new CourseCamera(_camera, script.Track, script.Queries);
            var (pixels, safe) = Screen(Phones[Phones.Length - 1], portrait);
            course.SetScreen(pixels, safe, 3, race.Cars);
            var area = course.Area;
            var cars = new Vector3[race.Cars];
            while (session.Phase == RacePhase.Countdown) session.Advance(1 / 60.0);
            int checkedCars = 0;
            while (session.Phase == RacePhase.Racing)
            {
                session.Advance(1 / 60.0);
                int count = 0;
                for (int seat = 0; seat < race.Cars; seat++)
                {
                    if (session.Race.Cars[seat].State.Finished) continue;
                    var pose = session.Pose(seat);
                    cars[count++] = new Vector3(pose.X, pose.Y, pose.Z);
                }
                if (count == 0) break;
                course.Share(cars, count, 1 / 60f);
                for (int i = 0; i < count; i++, checkedCars++)
                {
                    var v = _camera.WorldToViewportPoint(cars[i]);
                    double x = v.x * area.Width, y = v.y * area.Height;
                    Assert.IsTrue(v.z > 0 && x >= area.Course.Left && x <= area.Width - area.Course.Right && y >= area.Course.Bottom && y <= area.Height - area.Course.Top,
                        $"tick {session.Tick}: a car at {x:F0}, {y:F0} points");
                }
            }
            Assert.Greater(checkedCars, race.Ticks);
        }

        // In this class, so that its first call does not also set up another one.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Planted() => GC.KeepAlive(new byte[64]);

        [UnityTest]
        public IEnumerator MovingTheCameraAllocatesNothing()
        {
            var script = Load("coastal-launch");
            var course = new CourseCamera(_camera, script.Track, script.Queries);
            var (pixels, safe) = Screen(Phones[8], false);
            course.SetScreen(pixels, safe, 3);
            var cars = new[] { new Vector3(0, 0, -34), new Vector3(9, 0, -30), new Vector3(20, 1, -30) };
            int frame = 0;
            Action race = () =>
            {
                frame++;
                cars[0].x += .4f;
                course.SetScreen(pixels, safe, 3);
                if (frame % 3 == 0) course.Share(cars, 3, 1 / 60f);
                else course.Follow(0, cars[0], 1 / 60f);
                course.Pinch(1, Phase.Began, pixels / 2);
                course.Pinch(2, Phase.Began, pixels);
                course.Pinch(2, Phase.Moved, pixels * .9f);
                course.EndRace(false);
                course.Tick(1 / 60f);
            };
            for (int i = 0; i < 10; i++) race();
            var meter = new AllocationMeter();
            yield return meter.Open();
            for (int i = 0; i < 100; i++) meter.Run(race);
            int planted = meter.Run(Planted);
            yield return meter.Read();
            meter.Close();
            meter.AssertNothingBut(planted, "CourseCameraTests.Planted", "moving the camera; block n is frame n");
        }
    }
}
