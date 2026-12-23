using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Drawings;
using Xunit;
using static RoadsterRace.Game.Tests.NativeVectors;

namespace RoadsterRace.Game.Tests
{
    // U3.2.1: sectors, partial lines and ramp warnings against sectors, partial-line and ramp-warnings.json.gz.
    public sealed class DrawingSectorTests
    {
        [Fact]
        public void EverySectorRuleGivesTheWebsAnswer()
        {
            var (shared, cases) = Load("sectors");
            Assert.Equal(139, cases.Count);
            var browserOnly = new List<string>();
            foreach (var c in cases)
            {
                var input = c.Input;
                double In(string name) => Number(input.GetProperty(name));
                string track = Missing(Get(input, "trackId")) ? null : input.GetProperty("trackId").GetString();
                switch (c.Function)
                {
                    case "drawingSectors":
                        var split = DrawingSectors.Split(Course(track), In("count"));
                        Assert.Equal(c.Expected.GetArrayLength(), split.Length);
                        for (int i = 0; i < split.Length; i++)
                        {
                            Assert.Equal(c.Expected[i].GetProperty("index").GetInt32(), split[i].Index);
                            Same(c.Expected[i].GetProperty("from"), split[i].From, c.Id);
                            Same(c.Expected[i].GetProperty("to"), split[i].To, c.Id);
                        }
                        break;
                    case "sectorAt":
                        Assert.Equal(c.Expected.GetInt32(), DrawingSectors.At(DrawingSectors.Split(Course(track), In("count")), In("progress")).Index);
                        break;
                    case "drawnProgress":
                        var visits = new List<(int Index, double Progress)>();
                        Same(c.Expected.GetProperty("progress"), DrawingSectors.Progress(Samples(input.GetProperty("points")), Course(track), (i, p) => visits.Add((i, p))), c.Id);
                        var wanted = c.Expected.GetProperty("visits");
                        Assert.Equal(wanted.GetArrayLength(), visits.Count);
                        for (int i = 0; i < visits.Count; i++)
                        {
                            Assert.Equal(wanted[i][0].GetInt32(), visits[i].Index);
                            Same(wanted[i][1], visits[i].Progress, c.Id + " visit " + i);
                        }
                        break;
                    case "upcomingCourse":
                        var ahead = DrawingSectors.Upcoming(Course(track), In("from"), In("ahead"), Missing(Get(input, "step")) ? 4 : In("step"));
                        SameSamples(c.Expected, ahead.Select(p => new DrawSample(p, 0)).ToArray(), c.Id);
                        break;
                    case "joinSectorTail":
                        var line = Samples(input.GetProperty("samples")).ToList();
                        Same(c.Expected.GetProperty("msPerMetre"), DrawingSectors.JoinTail(line, input.GetProperty("preserved").GetInt32()), c.Id);
                        SameSamples(c.Expected.GetProperty("samples"), line, c.Id);
                        break;
                    case "sectorSampleDuration":
                        Same(c.Expected, DrawingSectors.SampleDuration(In("rawMs"), In("zoom"), In("metres"), In("fromJoin"), Missing(Get(input, "incoming")) ? (double?)null : In("incoming")), c.Id);
                        break;
                    case "phoneSizedTouchScreen":
                        // The address-bar switch and the rule for automated browsers have no meaning in an app.
                        if (!Missing(Get(input, "search")) || !Missing(Get(input, "webdriver"))) { browserOnly.Add(c.Id); break; }
                        Assert.Equal(c.Expected.GetBoolean(), DrawingSectors.PhoneSized(!Missing(Get(input, "coarse")) && input.GetProperty("coarse").GetBoolean(), In("width"), In("height")));
                        break;
                    case "sectorCount":
                        var mode = Enum.Parse<DrawingMode>(input.GetProperty("drawingMode").GetString(), true);
                        Assert.True(c.Expected.GetInt32() == DrawingSectors.Count(Circuit(input.GetProperty("circuitId").GetString()).PhoneDrawingSectors, mode,
                            input.GetProperty("phone").GetBoolean(), input.GetProperty("tutorial").GetBoolean()), c.Id);
                        break;
                    default: throw new InvalidOperationException(c.Id);
                }
            }
            Assert.Equal(new[] { "phone/forced-on", "phone/forced-off", "phone/automated-browser" }, browserOnly);
            var authored = shared.GetProperty("phoneDrawingSectors");
            foreach (var circuit in Circuits)
                Assert.Equal(authored.TryGetProperty(circuit.Definition.Id, out var count) ? count.GetInt32() : 1, circuit.PhoneDrawingSectors);
        }

        [Fact]
        public void EveryPartialLineIsCompletedAsOnTheWeb()
        {
            var (shared, cases) = Load("partial-line");
            Assert.Equal(22, cases.Count);
            Same(shared.GetProperty("minimumShare"), PartialLine.MinimumShare, "share");
            foreach (var c in cases)
            {
                Assert.Equal("completeWithReference", c.Function);
                string track = c.Input.GetProperty("trackId").GetString();
                var line = PartialLine.Complete(Samples(c.Input.GetProperty("samples")), Course(track));
                Assert.True(Missing(c.Expected) == (line == null), c.Id);
                if (line == null) continue;
                SameSamples(c.Expected.GetProperty("samples"), line, c.Id);
                SameCompiled(c.Expected.GetProperty("compiled"), Compiler(track).Compile(line), c.Id);
            }
        }

        [Fact]
        public void TheExampleLineIsTheCompilersPracticeLine()
        {
            foreach (var circuit in Circuits)
            {
                string id = circuit.Definition.Id;
                var line = Course(id).ExampleLine();
                Assert.Equal(Compiler(id).PracticeSamples(7, false), line);
                Assert.True(Compiler(id).Compile(line).Ok, id);
            }
        }

        // ---------------------------------------------------------------------------------------------- ramp warnings

        private static void Set(object target, string property, object value) =>
            target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance).GetSetMethod(true).Invoke(target, new[] { value });

        // Only Core builds routes, so a recorded one is put together here.
        private static CompiledRoute Route(JsonElement recorded, double? speed)
        {
            var route = new CompiledRoute();
            Set(route, "TrackId", recorded.GetProperty("trackId").GetString());
            Set(route, "Length", recorded.GetProperty("length").GetDouble());
            Set(route, "Points", recorded.GetProperty("points").EnumerateArray()
                .Select(p => new RoutePoint(new TrackPoint(p[0].GetDouble(), p[1].GetDouble()), p[2].GetDouble(), speed ?? p[3].GetDouble(), p[4].GetDouble())).ToArray());
            var crossings = recorded.GetProperty("crossings");
            if (Missing(crossings)) return route;
            Set(route, "Crossings", crossings.EnumerateArray().Select(c =>
            {
                var crossing = new DeckCrossing();
                Set(crossing, "Id", c.GetProperty("id").GetString());
                Set(crossing, "EntryDistance", c.GetProperty("entryDistance").GetDouble());
                Set(crossing, "ExitDistance", c.GetProperty("exitDistance").GetDouble());
                Set(crossing, "Activation", c.GetProperty("activation").GetString());
                return crossing;
            }).ToArray());
            return route;
        }

        private static ClearingTable Table(JsonElement table) => new ClearingTable(table.GetProperty("rules").GetInt32(),
            table.GetProperty("tracks").EnumerateObject().ToDictionary(t => t.Name, t => (t.Value.GetProperty("version").GetInt32(),
                (IReadOnlyDictionary<string, double>)t.Value.GetProperty("crossings").EnumerateObject().ToDictionary(s => s.Name, s => s.Value.GetDouble()))));

        [Fact]
        public void EveryRampWarningMatchesTheWeb()
        {
            var (shared, cases) = Load("ramp-warnings");
            Assert.Equal(31, cases.Count);
            Same(shared.GetProperty("margins").GetProperty("speed"), RampWarnings.SpeedMargin, "margin");
            Same(shared.GetProperty("margins").GetProperty("approach"), RampWarnings.Approach, "approach");
            int warned = 0;
            foreach (var c in cases)
            {
                var table = Table(Missing(Get(c.Input, "table")) ? shared.GetProperty("table") : c.Input.GetProperty("table"));
                if (c.Function == "clearingSpeeds")
                {
                    var speeds = table.For(Circuit(c.Input.GetProperty("trackId").GetString()).Definition);
                    Assert.True(Missing(c.Expected) == (speeds == null), c.Id);
                    if (speeds != null) SameSpeeds(c.Expected, speeds);
                    continue;
                }
                Assert.Equal("rampWarnings", c.Function);
                var recorded = shared.GetProperty("routes").GetProperty(c.Input.GetProperty("route").GetString());
                var everywhere = Get(c.Input, "desiredSpeedEverywhere");
                var found = RampWarnings.Find(Route(recorded, Missing(everywhere) ? (double?)null : Number(everywhere)), Circuit(recorded.GetProperty("trackId").GetString()).Definition, table);
                Assert.True(c.Expected.GetArrayLength() == found.Count, $"{c.Id}: expected {c.Expected.GetArrayLength()} warnings, got {found.Count}");
                for (int i = 0; i < found.Count; i++)
                {
                    Same(c.Expected[i].GetProperty("id"), found[i].Id, c.Id);
                    Same(c.Expected[i].GetProperty("kind"), found[i].Hop ? "hop" : "ramp", c.Id);
                    SamePoint(c.Expected[i].GetProperty("point"), found[i].Point, c.Id);
                    Same(c.Expected[i].GetProperty("needed"), found[i].Needed, c.Id);
                    Same(c.Expected[i].GetProperty("drawn"), found[i].Drawn, c.Id);
                    warned++;
                }
            }
            Assert.True(warned > 0);
        }

        private static void SameSpeeds(JsonElement expected, IReadOnlyDictionary<string, double> actual)
        {
            Assert.Equal(expected.EnumerateObject().Count(), actual.Count);
            foreach (var speed in expected.EnumerateObject()) Same(speed.Value, actual[speed.Name], speed.Name);
        }

        /// <summary>The copied speeds are the ones the web ships now.</summary>
        [Fact]
        public void TheClearingTableIsTheWebs()
        {
            using var web = JsonDocument.Parse(System.IO.File.ReadAllText(FilePath("src", "content", "ramp-clearing.json")));
            var table = web.RootElement;
            Assert.Equal(table.GetProperty("rules").GetInt32(), ClearingTable.Current.Rules);
            Assert.Equal(table.GetProperty("tracks").EnumerateObject().Count(), ClearingTable.Current.Tracks.Count);
            foreach (var track in table.GetProperty("tracks").EnumerateObject())
            {
                Assert.Equal(track.Value.GetProperty("version").GetInt32(), ClearingTable.Current.Tracks[track.Name].Version);
                SameSpeeds(track.Value.GetProperty("crossings"), ClearingTable.Current.For(Circuit(track.Name).Definition));
            }
        }
    }
}
