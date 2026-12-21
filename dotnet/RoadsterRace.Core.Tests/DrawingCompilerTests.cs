using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using Xunit;

namespace RoadsterRace.Core.Tests
{
    public sealed class DrawingCompilerTests
    {
        private static DrawSample Sample(double x, double time) => new DrawSample(new TrackPoint(x, 0), time);

        [Fact]
        public void PauseBoundUsesAnAnchorAndKeepsReleaseAndEqualTimestamps()
        {
            var input = new[] { Sample(0, 0), Sample(.2, 200), Sample(.35, 900), Sample(.36, 900),
                Sample(.36, 1500), Sample(1, 1500), Sample(1, 1600) };
            var result = DrawingPace.CompressPauses(input);
            Assert.Equal(new double[] { 0, 200, 400, 400, 800, 800, 900 }, result.Select(p => p.Time));
            Assert.Equal(1600, input[6].Time);
            Assert.Throws<ArgumentException>(() => DrawingPace.Resample(new[] { Sample(0, 2), Sample(1, 1) }));
            Assert.Throws<ArgumentException>(() => DrawingPace.Resample(new[] { Sample(0, double.NaN) }));
        }

        [Fact]
        public void PaceUsesExactWindowEndpointsAndCircuitFraction()
        {
            var line = new[] { Sample(0, 0), Sample(6, 100), Sample(18, 500) };
            var speeds = DrawingPace.GestureSpeeds(line, 600);
            Assert.Equal(DrawingPace.PaceToSpeed(40, 600), speeds[1], 12);
            Assert.Equal(DrawingPace.PaceToSpeed(80, 1200), speeds[1], 12);
            Assert.Equal(9, DrawingPace.PaceToSpeed(0, 600));
            Assert.Equal(30.5, DrawingPace.PaceToSpeed(200, 600));
            var spaced = DrawingPace.Resample(new[] { Sample(0, 0), Sample(2.5, 300) });
            Assert.Equal(4, spaced.Length);
            Assert.Equal(100, spaced[1].Time, 12);
            Assert.Equal(300, spaced[3].Time);
            Assert.Single(DrawingPace.Resample(new[] { Sample(2, 0), Sample(2, 300) }));
            Assert.Empty(DrawingPace.Resample(Array.Empty<DrawSample>()));
        }

        private static string Read(string dir, string file) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, dir, file));

        private static TrackCatalog Catalog()
        {
            using var index = JsonDocument.Parse(Read("corpus-u2", "index.json"));
            var hashes = index.RootElement.GetProperty("trackChecksums").EnumerateObject()
                .ToDictionary(e => e.Name, e => e.Value.GetString());
            return TrackCatalog.Load(Read("tracks", "index.json"), hashes, file => Read("tracks", file));
        }

        [Fact]
        public void BacktrackingDoesNotBecomeABrakingPause()
        {
            var track = Catalog().Circuits.Single(c => c.Definition.Id == "coastal-launch").Definition;
            var compiler = new DrawingCompiler(track);
            DrawSample[] Straight(params int[] offsets) => offsets.Select((x, i) =>
                new DrawSample(new TrackPoint(track.Start.X + x, track.Start.Z), i * 100)).ToArray();
            var clean = compiler.Prepare(Straight(0, 4, 8, 12));
            var corrected = compiler.Prepare(Straight(0, 4, 8, 4, 8, 12));
            Assert.Equal(2, corrected.RemovedPoints);
            Assert.Equal(.2, corrected.RemovedSeconds);
            Assert.Equal(.5, corrected.DrawingDuration);
            Assert.Equal(clean.Samples, corrected.Samples);
            Assert.Equal(clean.Speeds, corrected.Speeds);
        }

        [Fact]
        public void BranchIndexKeepsCanonicalStationsButRejectsMainRoadAnnotations()
        {
            var tracks = Catalog().Circuits.ToDictionary(c => c.Definition.Id, c => c.Definition);
            var tahoe = tracks["snowy-tahoe"];
            var queries = new TrackQueries(tahoe);
            foreach (int i in new[] { 12, 17, 18, 19, 20 })
            {
                var p = tahoe.HopShortcuts[0].Branch[i];
                var r = queries.LocateRoad(p);
                Assert.Equal("forestry-trail", r.BranchId);
                Assert.Equal(p.CourseProgress.Value, r.Progress);
            }

            // At LAX both roads coincide. Isolate the branch to exercise its
            // own distance mapping rather than the earlier main-road segment.
            var hops = tracks["lax"].HopShortcuts;
            var branchOnly = new SegmentGrid(Array.Empty<TrackPoint>(), Array.Empty<double>(), hops);
            var point = hops[0].Branch[6];
            Assert.NotEqual(point.CourseProgress.Value, branchOnly.Project(point).Progress);
            Assert.Equal(841.6522852636427, branchOnly.Project(point).Progress);
        }

        private static DrawSample Decode(JsonElement row)
        {
            double? Optional(int i) => row[i].ValueKind == JsonValueKind.Null ? null : row[i].GetDouble();
            var point = new TrackPoint(row[0].GetDouble(), row[1].GetDouble(), Optional(3), row[5].GetString(), Optional(4));
            return new DrawSample(point, row[2].GetDouble(), Optional(6));
        }

        // Match drawing-stage.mjs including negative zero and the canonical absent-value bits.
        private static string Fingerprint((DrawSample[] Samples, double[] Speeds, double DrawingDuration,
            int RemovedPoints, double RemovedSeconds) result)
        {
            using var bytes = new MemoryStream();
            using var writer = new BinaryWriter(bytes);
            void Number(double? x) => writer.Write(x.HasValue ? BitConverter.DoubleToInt64Bits(x.Value) : 0x7ff8000000000000L);
            Number(result.DrawingDuration);
            Number(result.RemovedPoints);
            Number(result.RemovedSeconds);
            for (int i = 0; i < result.Samples.Length; i++)
            {
                var s = result.Samples[i];
                Number(s.Point.X);
                Number(s.Point.Z);
                Number(s.Time);
                Number(result.Speeds[i]);
                Number(s.Point.Y);
                Number(s.Point.CourseProgress);
                byte[] id = Encoding.UTF8.GetBytes(s.Point.SectionId ?? "");
                Number(id.Length);
                writer.Write(id);
                Number(s.InputTime);
            }
            return Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray()));
        }

        [Fact]
        public void MatchesEveryCountedU04StrokeUnderSharedMath()
        {
            var compilers = Catalog().Circuits.ToDictionary(c => c.Definition.Id, c => new DrawingCompiler(c.Definition));
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "drawing-stage.json.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            int total = 0, repairs = 0;
            Assert.Equal(144, doc.RootElement.GetArrayLength());
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                string id = e.GetProperty("id").GetString();
                string label = id + "/" + e.GetProperty("name").GetString();
                var input = e.GetProperty("input").EnumerateArray().Select(Decode).ToArray();
                var result = compilers[id].Prepare(input);
                Assert.True(result.Samples.Length == e.GetProperty("count").GetInt32(), label + " sample count");
                Assert.True(Fingerprint(result) == e.GetProperty("hash").GetString(), label + " stage A digest");
                total += result.Samples.Length;
                if (result.RemovedPoints > 0) repairs++;
            }
            Assert.Equal(91569, total);
            Assert.Equal(65, repairs);
        }
    }
}
