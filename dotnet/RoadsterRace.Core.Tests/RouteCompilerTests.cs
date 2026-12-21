using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using Xunit;

namespace RoadsterRace.Core.Tests
{
    // NET-02.2a.5: compiler v21 stage B against every U0.4 compile request (drawing-route.mjs).
    public sealed class RouteCompilerTests
    {
        internal static string Read(string dir, string file) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, dir, file));

        internal static Dictionary<string, RouteCompiler> Compilers()
        {
            using var index = JsonDocument.Parse(Read("corpus-u2", "index.json"));
            var hashes = index.RootElement.GetProperty("trackChecksums").EnumerateObject()
                .ToDictionary(e => e.Name, e => e.Value.GetString());
            var catalog = TrackCatalog.Load(Read("tracks", "index.json"), hashes, file => Read("tracks", file));
            return catalog.Circuits.ToDictionary(c => c.Definition.Id, c => new RouteCompiler(c.Definition));
        }

        internal static DrawSample Decode(JsonElement row)
        {
            double? Optional(int i) => row[i].ValueKind == JsonValueKind.Null ? null : row[i].GetDouble();
            var point = new TrackPoint(row[0].GetDouble(), row[1].GetDouble(), Optional(4), row[6].GetString(), Optional(5));
            return new DrawSample(point, row[2].GetDouble(), Optional(3));
        }

        // Same byte stream as fingerprint() in drawing-route.mjs.
        internal static string Fingerprint(RouteResult result, Func<RoutePoint, RoutePoint> point = null,
            Func<RouteHazard, double> hazardFrom = null)
        {
            using var bytes = new MemoryStream();
            using var writer = new BinaryWriter(bytes);
            void Number(double? x) => writer.Write(x.HasValue ? BitConverter.DoubleToInt64Bits(x.Value) : 0x7ff8000000000000L);
            void Text(string t)
            {
                byte[] b = Encoding.UTF8.GetBytes(t ?? "");
                Number(b.Length);
                writer.Write(b);
            }
            void List<T>(IReadOnlyList<T> items, Action<T> write)
            {
                Number(items == null ? -1 : items.Count);
                if (items != null) foreach (var item in items) write(item);
            }
            void Sample(DrawSample s) { Number(s.Point.X); Number(s.Point.Z); Number(s.Time); }
            Number(result.Ok ? 1 : 0);
            if (!result.Ok)
            {
                Text(result.Message);
                Number(result.Point?.X);
                Number(result.Point?.Z);
            }
            else
            {
                var r = result.Route;
                List(result.Drawing.LeadIn, Sample);
                List(result.Drawing.Tail, Sample);
                Number(result.Drawing.Joined ? 1 : 0);
                Number(r.Version);
                Text(r.TrackId);
                Number(r.TrackVersion);
                Number(r.Length);
                Number(r.DrawingDuration);
                Number(r.RemovedPoints);
                Number(r.RemovedSeconds);
                List(r.Points, original =>
                {
                    var p = point == null ? original : point(original);
                    Number(p.Point.X); Number(p.Point.Z); Number(p.Point.Y); Number(p.Point.CourseProgress);
                    Text(p.Point.SectionId);
                    Number(p.Distance); Number(p.DesiredSpeed); Number(p.Curvature);
                });
                List(r.Jumps, Text);
                List(r.Crossings, c => { Text(c.Id); Number(c.EntryDistance); Number(c.ExitDistance); Text(c.Activation); });
                List(r.HopShortcuts, h => { Text(h.Id); Number(h.EntryDistance); Number(h.ExitDistance); });
                List(r.Hazards, h => { Number(hazardFrom == null ? h.From : hazardFrom(h)); Number(h.To); Number(h.Course); Text(h.Kind); });
            }
            return Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray()));
        }

        private sealed class Case
        {
            public string Id, Name, Hash;
            public int Step;
            public bool Ok;
            public int[] Counts;
            public DrawSample[] Input;
        }

        private static List<Case> Cases()
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "drawing-route.json.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            return doc.RootElement.EnumerateArray().Select(e => new Case
            {
                Id = e.GetProperty("id").GetString(), Name = e.GetProperty("name").GetString(),
                Step = e.GetProperty("step").GetInt32(), Ok = e.GetProperty("ok").GetBoolean(),
                Hash = e.GetProperty("hash").GetString(),
                Counts = e.GetProperty("counts").ValueKind == JsonValueKind.Null ? null :
                    e.GetProperty("counts").EnumerateArray().Select(x => x.GetInt32()).ToArray(),
                Input = e.GetProperty("input").EnumerateArray().Select(Decode).ToArray(),
            }).ToList();
        }

        private static int[] Counts(RouteResult r) => !r.Ok ? null : new[] { r.Route.Points.Count,
            r.Route.Hazards?.Count ?? 0, r.Route.Jumps?.Count ?? 0, r.Route.HopShortcuts?.Count ?? 0 };

        [Fact]
        public void MatchesEveryU04CompileRequestUnderSharedMath()
        {
            var compilers = Compilers();
            var cases = Cases();
            var last = new Dictionary<string, RouteResult>();
            int accepted = 0, hazardRoutes = 0, points = 0;
            Assert.Equal(183, cases.Count);
            foreach (var c in cases)
            {
                string label = c.Id + "/" + c.Name + "#" + c.Step;
                var result = compilers[c.Id].Compile(c.Input);
                Assert.True(result.Ok == c.Ok, label + " outcome " + result.Message);
                Assert.Equal(c.Counts, Counts(result));
                Assert.True(Fingerprint(result) == c.Hash, label + " stage B digest");
                last[c.Id + "/" + c.Name] = result;
                if (!result.Ok) continue;
                accepted++;
                points += result.Route.Points.Count;
                if (result.Route.Hazards != null) hazardRoutes++;
            }
            Assert.Equal(124, accepted);
            Assert.Equal(18, hazardRoutes);
            Assert.Equal(124156, points);

            // The U0.4 index lists hazards, approved jumps and Hop lanes for each case's final route.
            using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "drawing-index.json")));
            int checkedCases = 0;
            foreach (var circuit in index.RootElement.GetProperty("circuits").EnumerateArray())
                foreach (var item in circuit.GetProperty("cases").EnumerateArray())
                {
                    string key = circuit.GetProperty("id").GetString() + "/" + item.GetProperty("case").GetString();
                    if (!last.TryGetValue(key, out var result) || !result.Ok) continue;
                    checkedCases++;
                    Assert.True(item.GetProperty("hazards").GetInt32() == (result.Route.Hazards?.Count ?? 0), key + " hazards");
                    Assert.Equal(item.GetProperty("jumps").EnumerateArray().Select(j => j.GetString()),
                        result.Route.Jumps ?? Array.Empty<string>());
                    Assert.Equal(item.GetProperty("hopShortcuts").EnumerateArray().Select(j => j.GetString()),
                        (result.Route.HopShortcuts ?? Array.Empty<HopTraversal>()).Select(h => h.Id));
                }
            Assert.True(checkedCases >= 90, "checked " + checkedCases);
        }

        [Fact]
        public void DigestDetectsOneBitPointAndHazardChanges()
        {
            var compilers = Compilers();
            var c = Cases().First(x => x.Ok && x.Counts[1] > 0);
            var result = compilers[c.Id].Compile(c.Input);
            Assert.Equal(c.Hash, Fingerprint(result));
            double Bit(double x) => BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(x) ^ 1);
            Assert.NotEqual(c.Hash, Fingerprint(result, p => p.Distance == result.Route.Points[7].Distance ?
                new RoutePoint(new TrackPoint(Bit(p.Point.X), p.Point.Z, p.Point.Y, p.Point.SectionId, p.Point.CourseProgress),
                    p.Distance, p.DesiredSpeed, p.Curvature) : p));
            Assert.NotEqual(c.Hash, Fingerprint(result, hazardFrom: h => Bit(h.From)));
        }

        [Fact]
        public void LapChecksRejectWrongWayShortAndInterruptedStrokes()
        {
            var compiler = Compilers()["coastal-launch"];
            var c = Cases().First(x => x.Id == "coastal-launch" && x.Name == "clean");
            Assert.True(compiler.Compile(c.Input).Ok);
            var reversed = c.Input.Reverse().Select((s, i) => new DrawSample(s.Point, i * 16.0)).ToArray();
            Assert.False(compiler.Compile(reversed).Ok);
            Assert.Equal("Start on the line or just behind it. Draw one lap.", compiler.Compile(c.Input.Take(11).ToArray()).Message);
            var broken = c.Input.ToArray();
            broken[5] = new DrawSample(broken[5].Point, double.NaN);
            Assert.Equal("The drawing was interrupted. Please redraw your lap.", compiler.Compile(broken).Message);
        }

        // NET-02.2a.5.1 (OI-17, Q160 A): an early lift closes with up to 40 m of road left to the line, even when the
        // synthetic closing step is over 32 m. Launchsite clean#0 prefixes from the NET-02.2a.5 review (road left
        // 47.09, 42.45, 37.40, 33.30 and 31.89 m); a recorded 40 m mid-lap gap is still lost contact.
        [Fact]
        public void EarlyLiftClosesWithFortyMetresOfRoadLeft()
        {
            var compiler = Compilers()["orbital-launchyard"];
            var clean = Cases().First(x => x.Id == "orbital-launchyard" && x.Name == "clean").Input;
            const string incomplete = "Complete one lap and finish anywhere across the start/finish line.";
            foreach (var (count, ok) in new[] { (440, false), (444, false), (448, true), (451, true), (452, true) })
            {
                var result = compiler.Compile(clean.Take(count).ToArray());
                Assert.True(result.Ok == ok, count + ": " + result.Message);
                if (!ok) Assert.Equal(incomplete, result.Message);
            }
            int from = clean.Length / 2 + 1, to = from;
            while (Math.Sqrt(Math.Pow(clean[to].Point.X - clean[from].Point.X, 2) + Math.Pow(clean[to].Point.Z - clean[from].Point.Z, 2)) < 40) to++;
            var gap = clean.Take(from + 1).Concat(clean.Skip(to)).ToArray();
            Assert.Equal("Part of your line is missing. Draw one continuous lap.", compiler.Compile(gap).Message);
            var lifted = clean.Take(from + 1).Concat(clean.Skip(to).Take(448 - to)).ToArray();
            Assert.Equal("Part of your line is missing. Draw one continuous lap.", compiler.Compile(lifted).Message);
        }
    }
}
