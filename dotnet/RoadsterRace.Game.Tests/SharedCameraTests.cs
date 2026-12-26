using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RoadsterRace.Core.Host;
using RoadsterRace.Game.Cameras;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Game.Tests
{
    /// <summary>
    /// U3.2.8.a.1 and .2: the shared race camera on every recorded race with two or more cars, all of them on one phone. A car counts
    /// as visible inside the course area, without the safe-area insets and the control rails. Projected and searched here without
    /// the code under test.
    /// </summary>
    public sealed class SharedCameraTests
    {
        private const double FrameMs = 1000 / 60.0;
        private readonly ITestOutputHelper _output;

        public SharedCameraTests(ITestOutputHelper output) => _output = output;

        /// <summary>The largest iPhone and the smallest screen, in both orientations.</summary>
        private static readonly (string Name, double Width, double Height, Insets Safe)[] Screens =
        {
            ("large landscape", 956, 440, new Insets(62, 62, 0, 21)),
            ("large portrait", 440, 956, new Insets(0, 0, 62, 34)),
            ("small landscape", 568, 320, new Insets(0, 0, 0, 0)),
            ("small portrait", 320, 568, new Insets(0, 0, 0, 0)),
        };

        private sealed class Run
        {
            public string Id, Circuit;
            public int Cars;
            /// <summary>Per tick from 1, the cars that still race.</summary>
            public List<Vec3[]> Ticks = new List<Vec3[]>();
            public CourseFrame[] Frames;
            public ScreenArea[] Areas;
        }

        private static readonly Lazy<Run[]> Runs = new Lazy<Run[]>(() =>
        {
            var runs = new ConcurrentBag<Run>();
            Parallel.ForEach(RaceSessionTests.Packs(), path =>
            {
                var script = RaceSessionTests.Pack(path);
                var fit = new CourseFit(script.Track, script.Queries);
                foreach (var race in script.Races.Where(r => r.Cars > 1))
                {
                    var run = new Run { Id = race.Id, Circuit = script.Track.Id, Cars = race.Cars };
                    var session = new RaceSession(RaceSessionTests.Plan(script, race));
                    foreach (var press in race.Presses) session.Press((int)press.Tick, press.Seat, press.Ability == "hop" ? Ability.Hop : Ability.Thrust);
                    while (session.Phase == RacePhase.Countdown) session.Advance(1 / 60.0);
                    while (session.Phase == RacePhase.Racing)
                    {
                        session.Advance(1 / 60.0);
                        var racing = Enumerable.Range(0, race.Cars).Where(i => !session.Race.Cars[i].State.Finished).ToArray();
                        run.Ticks.Add(racing.Select(i => session.Pose(i)).Select(p => new Vec3(p.X, p.Y, p.Z)).ToArray());
                    }
                    Assert.Equal(race.Ticks, run.Ticks.Count);
                    run.Areas = Screens.Select(s => ScreenArea.WithRails(s.Width, s.Height, s.Safe, race.Cars)).ToArray();
                    run.Frames = run.Areas.Select(a => fit.Frame(a)).ToArray();
                    runs.Add(run);
                }
            });
            return runs.OrderBy(r => r.Id, StringComparer.Ordinal).ToArray();
        });

        /// <summary>How far, in points, the worst car lies outside the course area; negative inside it.</summary>
        private static double Miss(CourseFrame frame, ScreenArea area, CameraPose pose, Vec3[] cars)
        {
            var eye = frame.Position(pose);
            double miss = double.NegativeInfinity;
            foreach (var car in cars)
            {
                var (x, y) = frame.Project(car, eye);
                x *= area.Width;
                y *= area.Height;
                miss = Math.Max(miss, Math.Max(Math.Max(area.Course.Left - x, x - (area.Width - area.Course.Right)), Math.Max(area.Course.Bottom - y, y - (area.Height - area.Course.Top))));
            }
            return miss;
        }

        /// <summary>
        /// The smallest miss of any view from this distance that looks at this height: a search over the ground, in two directions.
        /// The miss has one valley, because the views that hold the cars within any given miss form a convex area.
        /// </summary>
        private static double SmallestMiss(CourseFrame frame, ScreenArea area, double height, double distance, Vec3[] cars)
        {
            static double Valley(Func<double, double> f, double from, double to)
            {
                for (int i = 0; i < 60; i++)
                {
                    double a = from + (to - from) / 3, b = to - (to - from) / 3;
                    if (f(a) < f(b)) to = b;
                    else from = a;
                }
                return f((from + to) / 2);
            }

            double x = cars.Average(c => c.X), z = cars.Average(c => c.Z);
            return Valley(dx => Valley(dz => Miss(frame, area, new CameraPose(new Vec3(x + dx, height, z + dz), distance), cars), -300, 300), -300, 300);
        }

        private static string Spans(IEnumerable<int> ticks)
        {
            var spans = new List<(int From, int To)>();
            foreach (int t in ticks)
                if (spans.Count > 0 && spans[^1].To == t - 1) spans[^1] = (spans[^1].From, t);
                else spans.Add((t, t));
            return string.Join(" ", spans.Select(s => s.From == s.To ? $"{s.From}" : $"{s.From}-{s.To}"));
        }

        /// <summary>How often the zoom turns round, counting only moves of more than 1%.</summary>
        private static int Turns(IReadOnlyList<double> distances)
        {
            int turns = 0, direction = 0;
            double high = distances[0], low = high;
            foreach (double d in distances)
            {
                high = Math.Max(high, d);
                low = Math.Min(low, d);
                int moved = direction <= 0 && d > low * 1.01 ? 1 : direction >= 0 && d < high / 1.01 ? -1 : 0;
                if (moved == 0) continue;
                if (direction != 0) turns++;
                direction = moved;
                high = low = d;
            }
            return turns;
        }

        private sealed class Result
        {
            public List<int> Missed = new List<int>();
            public List<double> Distances = new List<double>();
            public double Worst;
        }

        /// <summary>Runs a view over a race and lists the ticks at which a car lies outside the course area although a view could hold them all.</summary>
        private Result Watch(Run run, int screen, int step, Func<Vec3[], double, CameraPose> show, bool excuse)
        {
            var (frame, area) = (run.Frames[screen], run.Areas[screen]);
            var result = new Result();
            var excused = new List<int>();
            for (int t = step - 1; t < run.Ticks.Count; t += step)
            {
                var cars = run.Ticks[t];
                if (cars.Length == 0) break;
                var pose = show(cars, FrameMs * step);
                result.Distances.Add(pose.Distance);
                double miss = Miss(frame, area, pose, cars);
                if (miss <= 0) continue;
                result.Worst = Math.Max(result.Worst, miss);
                double smallest = excuse ? SmallestMiss(frame, area, pose.Center.Y, frame.Course.Distance, cars) : double.NegativeInfinity;
                if (smallest > -1e-6 && miss < smallest + .05) excused.Add(t + 1);
                else result.Missed.Add(t + 1);
            }
            if (excused.Count > 0) _output.WriteLine($"Exception, no view holds them all: {run.Id}, {Screens[screen].Name}, ticks {Spans(excused)}, at most {result.Worst:F1} points");
            return result;
        }

        private static IEnumerable<(Run Run, int Screen)> Every() => Runs.Value.SelectMany(r => Enumerable.Range(0, Screens.Length).Select(s => (r, s)));

        private static CameraPose Goal(CourseFrame frame, Vec3[] cars) => RaceCamera.Contain(frame, RaceCamera.Shared(frame, cars), cars);

        [Fact]
        public void EveryRecordedRaceWithTwoOrMoreCarsIsChecked()
        {
            Assert.Equal(70, Runs.Value.Length);
            Assert.Equal(10, Runs.Value.Select(r => r.Circuit).Distinct().Count());
            Assert.Equal(171742, Runs.Value.Sum(r => r.Ticks.Count));
            Assert.Equal((0, 0, 1, 2), (Turns(new[] { 100.0, 100.5, 100, 100.5 }), Turns(new[] { 100.0, 90, 80, 80.1 }), Turns(new[] { 100.0, 90, 80, 90, 100 }), Turns(new[] { 100.0, 102, 100, 102 })));
        }

        /// <summary>F1: on Newport the web's goal itself loses a car that is still racing.</summary>
        [Fact]
        public void TheGoalHoldsEveryRacingCar()
        {
            int corrected = 0;
            foreach (var (run, s) in Every())
            {
                var frame = run.Frames[s];
                var goal = Watch(run, s, 1, (cars, _) =>
                {
                    CameraPose web = RaceCamera.Shared(frame, cars), pose = Goal(frame, cars);
                    Assert.True(pose.Distance <= frame.Course.Distance * (1 + 1e-12), "wider than the whole course");
                    // With 20 points to spare on a phone, the web's goal needs no correction.
                    if (Miss(frame, run.Areas[s], web, cars) < -run.Areas[s].Clearance - 1e-6) Assert.Equal(web, pose);
                    else corrected++;
                    return pose;
                }, true);
                Assert.True(goal.Missed.Count == 0, $"{run.Id}, {Screens[s].Name}: {goal.Worst:F1} points outside at ticks {Spans(goal.Missed)}");
            }
            _output.WriteLine($"{corrected} of {Runs.Value.Sum(r => r.Ticks.Count) * Screens.Length} goals corrected");
        }

        /// <summary>
        /// Any view and any cars, because the recorded races need a wider view in only 72 frames: the correction moves away only when
        /// no nearer view holds the cars, and at the whole course it finds the view that misses least.
        /// </summary>
        [Fact]
        public void TheCorrectionIsNoLargerThanNeeded()
        {
            var random = new Random(8);
            double Within(double range) => (random.NextDouble() * 2 - 1) * range;
            int kept = 0, slid = 0, farther = 0, limited = 0;
            for (int i = 0; i < 1500; i++)
            {
                var run = Runs.Value[random.Next(Runs.Value.Length)];
                int s = random.Next(Screens.Length);
                var (frame, area, course) = (run.Frames[s], run.Areas[s], run.Frames[s].Course);
                double reach = course.Distance * frame.Tangent * (.2 + random.NextDouble());
                var pose = new CameraPose(course.Center + new Vec3(Within(40), random.NextDouble() * 6, Within(40)), course.Distance * (.2 + .8 * random.NextDouble()));
                var cars = Enumerable.Range(0, 1 + random.Next(4)).Select(_ => course.Center + new Vec3(Within(reach), random.NextDouble() * 12, Within(reach))).ToArray();
                var held = RaceCamera.Contain(frame, pose, cars);
                double miss = Miss(frame, area, held, cars) + area.Clearance;
                string label = $"case {i}, {run.Id}, {Screens[s].Name}: {miss:F4} points, distance {pose.Distance:F2} to {held.Distance:F2} of {course.Distance:F2}";
                Assert.Equal(pose.Center.Y, held.Center.Y, 9);
                Assert.True(held.Distance >= pose.Distance && held.Distance <= course.Distance * (1 + 1e-12), label);
                if (miss > 1e-6)
                {
                    Assert.True(course.Distance - held.Distance < .01, label);
                    Assert.True(miss - area.Clearance < SmallestMiss(frame, area, held.Center.Y, course.Distance, cars) + .05, label);
                    limited++;
                }
                else if (held.Distance > pose.Distance)
                {
                    double nearer = Math.Max(pose.Distance, held.Distance * .998);
                    Assert.True(SmallestMiss(frame, area, held.Center.Y, nearer, cars) + area.Clearance > -.02 * (held.Distance - nearer), label);
                    farther++;
                }
                else if (held.Equals(pose)) kept++;
                else slid++;
                if (!held.Equals(pose)) Assert.True(Miss(frame, area, pose, cars) + area.Clearance > -1e-6, label + " was already in view");
            }
            _output.WriteLine($"{kept} kept, {slid} slid, {farther} from farther away, {limited} at the limit");
            Assert.True(Math.Min(Math.Min(kept, slid), Math.Min(farther, limited)) > 50);
        }

        [Fact]
        public void TheReviewedGoalOfNewportIsCorrected()
        {
            var run = Runs.Value.Single(r => r.Id == "coastal-launch-2p-1l");
            for (int s = 0; s < 2; s++)
            {
                var frame = run.Frames[s];
                var web = Watch(run, s, 1, (cars, _) => RaceCamera.Shared(frame, cars), false);
                Assert.Equal(s == 0 ? "1169-1271" : "1158-1271", Spans(web.Missed));
                Assert.Empty(Watch(run, s, 1, (cars, _) => Goal(frame, cars), false).Missed);
            }
        }

        /// <summary>F2: the view that the player sees, at 60 and at 20 frames per second.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        public void EveryRacingCarStaysInTheViewThatIsShown(int step)
        {
            int before = 0, after = 0, most = 0;
            foreach (var (run, s) in Every())
            {
                var (frame, view) = (run.Frames[s], new CourseView(run.Frames[s]));
                var shown = Watch(run, s, step, (cars, ms) => { view.Share(cars, ms); return view.Pose; }, true);
                string label = $"{run.Id}, {Screens[s].Name}";
                Assert.True(shown.Missed.Count == 0, $"{label}: {shown.Worst:F1} points outside at ticks {Spans(shown.Missed)}");
                Assert.True(shown.Distances.Max() <= frame.Course.Distance * (1 + 1e-12), label + " is wider than the whole course");

                // CAM-02.2, no pumping: the correction may not make the zoom turn round more often than the web's view does.
                var pose = frame.Course;
                var web = Watch(run, s, step, (cars, ms) => pose = RaceCamera.Smooth(pose, RaceCamera.Shared(frame, cars), ms, true), false);
                int was = Turns(web.Distances), now = Turns(shown.Distances);
                before += was;
                after += now;
                most = Math.Max(most, now - was);
                if (now != was) _output.WriteLine($"{label}: the zoom turns {now} times, {was} on the web");
            }
            _output.WriteLine($"zoom turns: {after}, {before} on the web; at most {most} more in one race");
            Assert.True(after <= before && most <= 1, $"{after} zoom turns, {before} on the web, at most {most} more in one race");
        }

        /// <summary>The races and ticks of the review, on its screen; the web's formula must still lose the car there, or this proves nothing.</summary>
        [Theory]
        [InlineData("coastal-launch-2p-1l", "1176-1271")]
        [InlineData("canyon-south-rim-2p-1l", "569-584")]
        [InlineData("snowy-tahoe-4p-1l", "715-726")]
        public void TheReviewedRacesKeepTheirCarsInView(string id, string lost)
        {
            var run = Runs.Value.Single(r => r.Id == id);
            for (int s = 0; s < 2; s++)
            {
                var (frame, view, pose) = (run.Frames[s], new CourseView(run.Frames[s]), run.Frames[s].Course);
                var web = Watch(run, s, 1, (cars, ms) => pose = RaceCamera.Smooth(pose, RaceCamera.Shared(frame, cars), ms, true), false);
                if (s == 0) Assert.Equal(lost, Spans(web.Missed));
                Assert.NotEmpty(web.Missed);
                Assert.Empty(Watch(run, s, 1, (cars, ms) => { view.Share(cars, ms); return view.Pose; }, false).Missed);
            }
        }
    }
}
