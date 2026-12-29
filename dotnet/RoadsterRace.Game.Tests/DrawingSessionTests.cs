using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Drawings;
using Xunit;
using static RoadsterRace.Game.Tests.NativeVectors;

namespace RoadsterRace.Game.Tests
{
    // U3.2.1: the drawing session against every session case recorded from the web (drawing-session.json.gz).
    public sealed class DrawingSessionTests
    {
        // Phone sectors: this backward lap never crosses the finish, so the web asks to continue; Unity gives the reason (Q234 A).
        private const string SectorsWrongWay = "sectors-wrong-way";

        private static double? Drawn(JsonElement step) => Missing(step) ? (double?)null : Number(step);

        [Fact]
        public void EveryRecordedDrawingGivesTheWebsAnswer()
        {
            var cases = Load("drawing-session").Cases.Where(c => c.Function == "replayDrawing").ToList();
            Assert.Equal(193, cases.Count);
            var files = new Dictionary<string, JsonElement>();
            int accepted = 0, corrected = 0, sectors = 0;
            foreach (var c in cases)
            {
                string id = c.Input.GetProperty("trackId").GetString(), name = c.Input.GetProperty("case").GetString();
                if (!files.TryGetValue(id, out var file))
                    files[id] = file = JsonDocument.Parse(Unzip("fixtures", "reference", "drawing", id + ".json.gz")).RootElement;
                var drawing = file.GetProperty("cases").EnumerateArray().Single(d => d.GetProperty("id").GetString() == name);
                var session = new DrawingSession(Course(id), c.Input.GetProperty("sectors").GetInt32(), 0);
                var expected = c.Expected.GetProperty("steps").EnumerateArray().ToList();
                int step = 0, compiled = 0;
                CompileOutcome last = null;
                foreach (var (index, op, pointer, sample, time, point) in Events(drawing.GetProperty("events")))
                {
                    string label = c.Id + " event " + index;
                    StrokeEnd end = null;
                    bool rejected = false;
                    switch (op)
                    {
                        case 's': session.RestartSector(0); break;
                        case 'w': session.ChooseWhole(); break;
                        case 'b': rejected = !session.Begin(pointer, point.Value, time); break;
                        case 'm': if (session.Pointer == pointer) session.Add(point.Value, time); break;
                        case 'c': session.ContinueFrom(sample, pointer, time, point); break;
                        case 'e': end = session.End(pointer, point, time); break;
                        default: throw new InvalidOperationException(label);
                    }
                    if (!rejected && end == null) continue;
                    var wanted = expected[step++];
                    Assert.True(wanted.GetProperty("event").GetInt32() == index, label);
                    if (rejected) { Assert.Equal("begin-rejected", wanted.GetProperty("kind").GetString()); continue; }
                    Assert.True(wanted.GetProperty("kind").GetString() == (end.Request == null ? "sector" : "compile"), label);
                    Same(wanted.GetProperty("progress"), double.IsPositiveInfinity(end.Progress) ? (double?)null : end.Progress, label);
                    Assert.Null(end.Message);
                    if (end.Request == null) { sectors++; continue; }
                    SameDigest(wanted.GetProperty("samples"), Digest(end.Request.Samples), label + " samples");
                    if (c.Expected.TryGetProperty("samples", out var handed)) SameSamples(handed[compiled++], end.Request.Samples, label);
                    var result = Compiler(id).Compile(end.Request.Samples);
                    // The compiler still says what the web says; only the session corrects it.
                    SameCompiled(wanted.GetProperty("compiled"), result, label);
                    last = session.Accept(end.Request, result, end.Progress);
                    Assert.True(wanted.GetProperty("outcome").GetString() == last.Kind.ToString().ToLowerInvariant(), label + " outcome");
                    if (last.Kind == CompileOutcomeKind.Error)
                    {
                        Assert.Equal(c.Difference == null ? result.Message : DrawingSession.BackwardMessage, last.Message);
                        Assert.Equal(result.Point?.X, last.Point?.X);
                        Assert.Equal(result.Point?.Z, last.Point?.Z);
                        if (c.Difference != null) corrected++;
                    }
                    else Assert.Null(last.Message);
                }
                Assert.Equal(expected.Count, step);
                if (last?.Kind == CompileOutcomeKind.Preview)
                {
                    accepted++;
                    Assert.Same(last, session.Preview);
                }
                Assert.Equal(c.Kind == "normal", last?.Kind == CompileOutcomeKind.Preview);
            }
            Assert.Equal(124, accepted);
            Assert.Equal(20, corrected);
            Assert.True(sectors > 0);
        }

        // decodeEvents in tools/drawing-traces.ts: running sums of whole hundredths of a millisecond and of millimetres.
        private static IEnumerable<(int Index, char Op, int Pointer, int Sample, double Time, TrackPoint? Point)> Events(JsonElement stored)
        {
            string ops = stored.GetProperty("op").GetString();
            JsonElement[] Column(string name) => stored.TryGetProperty(name, out var c) ? c.EnumerateArray().ToArray() : null;
            double?[] Scaled(string name, double scale)
            {
                double sum = 0;
                return Column(name)?.Select(v => Missing(v) ? (double?)null : (sum += v.GetDouble()) / scale).ToArray();
            }
            var pointers = Column("pointer");
            var samples = Column("sample");
            var sections = Column("sectionId");
            double?[] time = Scaled("time", 100), x = Scaled("x", 1000), z = Scaled("z", 1000), y = Scaled("y", 1000), progress = Scaled("courseProgress", 1000);
            int Whole(JsonElement[] column, int i) => column == null || Missing(column[i]) ? 0 : column[i].GetInt32();
            for (int i = 0; i < ops.Length; i++)
                yield return (i, ops[i], Whole(pointers, i), Whole(samples, i), time?[i] ?? 0, x?[i] is double px && z?[i] is double pz
                    ? new TrackPoint(px, pz, y?[i], sections == null || Missing(sections[i]) ? null : sections[i].GetString(), progress?[i]) : (TrackPoint?)null);
        }

        [Fact]
        public void EveryScriptGivesTheWebsStateAfterEveryCall()
        {
            var cases = Load("drawing-session").Cases.Where(c => c.Function == "DrawingSession").ToList();
            Assert.Equal(18, cases.Count);
            var corrected = new List<string>();
            foreach (var c in cases)
            {
                string track = c.Input.GetProperty("trackId").GetString();
                var session = new DrawingSession(Course(track), c.Input.GetProperty("sectors").GetInt32(), 0);
                (StrokeEnd End, RouteResult Result) pending = default;
                var steps = c.Input.GetProperty("steps").EnumerateArray().ToList();
                var expected = c.Expected.GetProperty("steps").EnumerateArray().ToList();
                for (int i = 0; i < steps.Count; i++)
                {
                    var step = steps[i];
                    var result = expected[i].GetProperty("result");
                    string op = step.GetProperty("op").GetString(), label = $"{c.Id} step {i} {op}";
                    int Whole(string name) => step.GetProperty(name).GetInt32();
                    double time = Drawn(Get(step, "time")) ?? 0;
                    TrackPoint? point = Missing(Get(step, "point")) ? (TrackPoint?)null : Sample(step.GetProperty("point")).Point;
                    switch (op)
                    {
                        case "begin": Assert.True(result.GetBoolean() == session.Begin(Whole("pointer"), point.Value, time), label); break;
                        case "moves":
                            if (session.Pointer == Whole("pointer"))
                                foreach (var move in Samples(step.GetProperty("points"))) session.Add(move.Point, move.Time);
                            break;
                        case "continueFrom": session.ContinueFrom(Whole("sample"), Whole("pointer"), time, point); break;
                        case "continueCandidates": Same(result, session.ContinueCandidates(), label); break;
                        case "restartSector": Assert.True(result.GetBoolean() == session.RestartSector(Whole("index")), label); break;
                        case "chooseWhole": Assert.True(result.GetBoolean() == session.ChooseWhole(), label); break;
                        case "undo": Same(result, session.Undo().ToString().ToLowerInvariant(), label); break;
                        case "cancel": Same(result, session.Cancel().ToString().ToLowerInvariant(), label); break;
                        case "restore": session.Restore(Samples(step.GetProperty("samples"))); break;
                        case "end":
                        {
                            var end = session.End(Whole("pointer"), point, time);
                            Assert.True(Missing(result) == (end == null), label);
                            pending = default;
                            if (end == null) break;
                            Same(result.GetProperty("kind"), end.Request == null ? "sector" : "compile", label);
                            Same(result.GetProperty("progress"), end.Progress, label);
                            Assert.True(end.Message == null, label);
                            if (end.Request != null) pending = (end, Compiler(track).Compile(end.Request.Samples));
                            break;
                        }
                        case "accept":
                        {
                            SameCompiled(step.GetProperty("compiled"), pending.Result, label);
                            var change = step.GetProperty("change");
                            var r = pending.End.Request;
                            var request = new CompileRequest(r.Session, change.TryGetProperty("turn", out var t) ? t.GetInt32() : r.Turn,
                                change.TryGetProperty("revision", out var v) ? v.GetInt32() : r.Revision, change.TryGetProperty("venue", out var w) ? w.GetString() : r.Venue, r.Samples);
                            var outcome = session.Accept(request, pending.Result, pending.End.Progress);
                            Same(result.GetProperty("kind"), outcome.Kind.ToString().ToLowerInvariant(), label);
                            if (outcome.Kind == CompileOutcomeKind.Sector) Same(result.GetProperty("progress"), outcome.Progress, label);
                            if (outcome.Kind != CompileOutcomeKind.Error)
                            {
                                Assert.True(outcome.Message == (c.Id == SectorsWrongWay ? DrawingSession.BackwardMessage : null), label);
                                if (outcome.Message != null) corrected.Add(c.Id);
                                break;
                            }
                            if (c.Difference == null) Same(result.GetProperty("message"), outcome.Message, label);
                            else { Assert.Equal(DrawingSession.BackwardMessage, outcome.Message); corrected.Add(c.Id); }
                            Same(result.GetProperty("progress"), outcome.Progress, label);
                            SamePoint(Get(result, "point"), outcome.Point, label);
                            Assert.Equal(result.GetProperty("sector").GetBoolean(), outcome.KeepsLine);
                            break;
                        }
                        default: throw new InvalidOperationException(label);
                    }
                    SameState(expected[i].GetProperty("state"), session, label);
                }
                SameSamples(c.Expected.GetProperty("samples"), session.Samples, c.Id);
            }
            Assert.Equal(new[] { SectorsWrongWay, "sectors-reverse-u-turn" }, corrected);
            Assert.Equal(cases.Where(c => c.Difference != null).Select(c => c.Id).OrderBy(x => x), corrected.OrderBy(x => x));
        }

        private static void SameState(JsonElement expected, DrawingSession s, string label)
        {
            Assert.True((Missing(expected.GetProperty("pointer")) ? (int?)null : expected.GetProperty("pointer").GetInt32()) == s.Pointer, label + " pointer");
            SameDigest(expected.GetProperty("samples"), Digest(s.Samples), label + " samples");
            Assert.True(expected.GetProperty("revision").GetInt32() == s.Revision, label + " revision");
            Same(expected.GetProperty("zoom"), s.Zoom, label + " zoom");
            Assert.True(expected.GetProperty("sectorIndex").GetInt32() == s.SectorIndex, label + " sector");
            Same(expected.GetProperty("sectorStarts"), s.SectorStarts, label + " sector starts");
            Same(expected.GetProperty("strokeStarts"), s.StrokeStarts, label + " stroke starts");
            foreach (var (name, value) in new[] { ("dirty", s.Dirty), ("preview", s.Preview != null), ("overview", s.Overview), ("sectorMode", s.SectorMode), ("canContinue", s.CanContinue) })
                Assert.True(expected.GetProperty(name).GetBoolean() == value, label + " " + name);
            var view = expected.GetProperty("view");
            var seen = s.View(true);
            Assert.True(Missing(view) == !seen.HasValue, label + " view");
            if (!seen.HasValue) return;
            Assert.Equal((view.GetProperty("index").GetInt32(), view.GetProperty("total").GetInt32(), view.GetProperty("overview").GetBoolean(),
                    view.GetProperty("continuing").GetBoolean(), view.GetProperty("canUndo").GetBoolean()),
                (seen.Value.Index, seen.Value.Total, seen.Value.Overview, seen.Value.Continuing, seen.Value.CanUndo));
        }

        [Fact]
        public void ATouchGrabsTheSameSampleAsOnTheWeb()
        {
            var (shared, all) = Load("drawing-session");
            var settings = shared.GetProperty("settings");
            Same(settings.GetProperty("retakeMetres"), DrawingSettings.RetakeMetres, "retake");
            Same(shared.GetProperty("continueRadiusPx"), DrawingSettings.ContinueRadius, "radius");
            foreach (var zoom in settings.GetProperty("zoomPerSector").EnumerateObject()) Same(zoom.Value, DrawingSettings.Zoom(int.Parse(zoom.Name)), "zoom");
            Assert.Equal(1, DrawingSettings.Zoom(1));
            var cases = all.Where(c => c.Function == "pickContinueSample").ToList();
            Assert.Equal(6, cases.Count);
            foreach (var c in cases)
            {
                var candidates = c.Input.GetProperty("candidates").EnumerateArray().Select(r => (r[0].GetInt32(), r[1].GetDouble(), r[2].GetDouble())).ToList();
                var touch = c.Input.GetProperty("touch");
                Same(c.Expected, DrawingSectors.Grab(candidates, touch[0].GetDouble(), touch[1].GetDouble(), DrawingSettings.ContinueRadius), c.Id);
            }
            Assert.Equal(all.Count, all.Count(c => c.Function == "replayDrawing" || c.Function == "DrawingSession" || c.Function == "pickContinueSample"));
        }

        /// <summary>The compiler runs on another thread, so what it was given must not follow the live line.</summary>
        [Fact]
        public void ARequestKeepsItsLineWhileTheSessionGoesOn()
        {
            var course = Course("coastal-launch");
            var line = course.ExampleLine();
            var session = new DrawingSession(course, 1, 0);
            Assert.True(session.Begin(1, line[0].Point, line[0].Time));
            for (int i = 1; i < line.Length; i++) session.Add(line[i].Point, line[i].Time);
            var end = session.End(1, null, line[line.Length - 1].Time);
            var given = end.Request.Samples.ToArray();
            Assert.True(session.Begin(2, line[0].Point, 1e6));
            Assert.Equal(given, end.Request.Samples);
            Assert.Single(session.Samples);
            Assert.Equal(CompileOutcomeKind.Stale, session.Accept(end.Request, Compiler("coastal-launch").Compile(given), end.Progress).Kind);
        }

        /// <summary>By sector, a lift short of 90% of the lap continues and a later one is compiled. No recorded case lifts near it.</summary>
        [Theory]
        [InlineData(.88, false)]
        [InlineData(.92, true)]
        public void ASectorStrokeIsCompiledFromNinetyPercentOfTheLap(double share, bool compiled)
        {
            var course = Course("lax"); // so long that neither lift is near enough to the line to close the lap
            var line = course.ExampleLine().TakeWhile(s => s.Time <= 7000 * share).ToArray();
            var session = new DrawingSession(course, 4, 0);
            session.RestartSector(0);
            Assert.True(session.Begin(1, line[0].Point, line[0].Time));
            for (int i = 1; i < line.Length; i++) session.Add(line[i].Point, line[i].Time);
            var end = session.End(1, null, line[line.Length - 1].Time);
            Assert.InRange(end.Progress / course.Track.Length, share - .01, share + .01);
            Assert.Equal(compiled, end.Request != null);
        }

        /// <summary>The limit is a quarter of a lap, as in the compiler: a shorter mistake keeps the compiler's own reason.</summary>
        [Theory]
        [InlineData(.2, false)]
        [InlineData(.3, true)]
        public void OnlyALineThatGoesFarBackwardsIsToldTheDirection(double share, bool told)
        {
            var course = Course("coastal-launch");
            var line = course.ExampleLine();
            var back = line.Reverse().Where(s => s.Point.CourseProgress == null).Take((int)(line.Length * share)).ToArray();
            foreach (int sectors in new[] { 1, 2 })
            {
                var session = new DrawingSession(course, sectors, 0);
                session.RestartSector(0);
                Assert.True(session.Begin(1, back[0].Point, 0));
                for (int i = 1; i < back.Length; i++) session.Add(back[i].Point, i * 16);
                var end = session.End(1, null, back.Length * 16);
                string message = end.Message;
                if (end.Request != null)
                {
                    var result = Compiler("coastal-launch").Compile(end.Request.Samples);
                    Assert.False(result.Ok);
                    message = session.Accept(end.Request, result, end.Progress).Message;
                    if (!told) Assert.Equal(result.Message, message);
                }
                Assert.Equal(told, message == DrawingSession.BackwardMessage);
            }
        }

        // ---- U3.3.14 (OI-32): the closed lap

        /// <summary>The example line up to so many metres of road before the finish.</summary>
        private static DrawSample[] LineUpTo(DrawingQueries course, double metresLeft)
        {
            var line = course.ExampleLine();
            int count = line.Length;
            DrawingSectors.Progress(line, course, (index, progress) => { if (progress >= course.Track.Length - metresLeft) count = Math.Min(count, index); });
            return line.Take(count).ToArray();
        }

        private static void Stroke(DrawingSession session, DrawSample[] line, int from, int to)
        {
            if (from == 0) Assert.True(session.Begin(1, line[0].Point, line[0].Time));
            else session.ContinueFrom(session.Samples.Count - 1, 1, line[from].Time, line[from].Point);
            for (int i = from + 1; i < to; i++) session.Add(line[i].Point, line[i].Time);
        }

        private static CompileOutcome Lift(DrawingSession session, DrawSample last)
        {
            var end = session.End(1, null, last.Time);
            // Nothing is closed before the line is accepted.
            Assert.Null(session.Closing);
            Assert.Equal(session.Samples, session.Shown);
            return end.Request == null ? null : session.Accept(end.Request, Compiler("coastal-launch").Compile(end.Request.Samples), end.Progress);
        }

        /// <summary>The finger lifts short of the line and the app closes the lap: the player sees it then, not first in the race.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public void AnEarlyLiftShowsTheClosedLap(int sectors)
        {
            var course = Course("coastal-launch");
            var line = LineUpTo(course, 25);
            var session = new DrawingSession(course, sectors, 0);
            session.RestartSector(0);
            Stroke(session, line, 0, line.Length);
            int revision = session.Revision;
            Assert.Equal(CompileOutcomeKind.Preview, Lift(session, line[line.Length - 1]).Kind);
            var closing = session.Closing.Value;
            var last = session.Samples[session.Samples.Count - 1];
            Assert.Equal(session.Samples.Append(closing), session.Shown);
            // Where the line crossed the gate at the start.
            var gate = session.Preview.Trim.LeadIn[session.Preview.Trim.LeadIn.Count - 1].Point;
            Assert.Equal((gate.X, gate.Z), (closing.Point.X, closing.Point.Z));
            double metres = Math.Sqrt(Math.Pow(last.Point.X - closing.Point.X, 2) + Math.Pow(last.Point.Z - closing.Point.Z, 2));
            Assert.InRange(metres, 10, 40);
            // At the pace of the last metres.
            Assert.InRange((closing.Time - last.Time) / metres, .5 * 7000 / course.Track.Length, 2 * 7000 / course.Track.Length);
            // Only what is shown changes.
            Assert.Equal(line.Length, session.Samples.Count);
            Assert.Equal(revision, session.Revision);
        }

        [Fact]
        public void UndoTakesTheClosedLapBackToTheLineBefore()
        {
            var course = Course("coastal-launch");
            var line = LineUpTo(course, 25);
            int half = line.Length * 6 / 10;
            var session = new DrawingSession(course, 2, 0);
            session.RestartSector(0);
            Stroke(session, line, 0, half);
            Assert.Null(Lift(session, line[half - 1]));
            var before = session.Samples.ToArray();
            for (int round = 0; round < 2; round++)
            {
                Stroke(session, line, half, line.Length);
                Assert.Equal(CompileOutcomeKind.Preview, Lift(session, line[line.Length - 1]).Kind);
                Assert.NotNull(session.Closing);
                Assert.Equal(UndoResult.Continue, session.Undo());
                Assert.Null(session.Closing);
                Assert.Equal(before, session.Shown);
            }
            Stroke(session, line, half, line.Length);
            Assert.NotNull(Lift(session, line[line.Length - 1]).Route);
            Assert.True(session.RestartSector(0));
            Assert.Empty(session.Shown);
        }

        /// <summary>A lap that is not accepted is never closed, and one that crossed the line is shown as it was drawn.</summary>
        [Fact]
        public void OnlyAnAcceptedEarlyLiftIsClosed()
        {
            var course = Course("coastal-launch");
            var whole = course.ExampleLine();
            foreach (int sectors in new[] { 1, 2 })
            {
                foreach (var (line, kind) in new[]
                {
                    (LineUpTo(course, 60), CompileOutcomeKind.Error), (whole.Reverse().ToArray(), CompileOutcomeKind.Error), (whole, CompileOutcomeKind.Preview),
                })
                {
                    var session = new DrawingSession(course, sectors, 0);
                    session.RestartSector(0);
                    var timed = line.Select((s, i) => new DrawSample(s.Point, i * 16)).ToArray();
                    Stroke(session, timed, 0, timed.Length);
                    var outcome = Lift(session, timed[timed.Length - 1]);
                    if (outcome != null) Assert.True(outcome.Kind == kind || sectors > 1 && kind == CompileOutcomeKind.Error && outcome.Kind == CompileOutcomeKind.Sector, $"{sectors} {kind} {outcome.Kind}");
                    else Assert.Equal((2, CompileOutcomeKind.Error), (sectors, kind));
                    Assert.Null(session.Closing);
                    Assert.Equal(session.Samples, session.Shown);
                }
            }
        }
    }
}
