using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Track;
using Xunit;

namespace RoadsterRace.Core.Tests
{
    public sealed class GeometryTests
    {
        private static string Read(string dir, string file) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory,dir,file));

        private static void Check(JsonElement expected, string label, params object[] values)
        {
            Assert.Equal(expected.GetArrayLength(),values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                var e = expected[i];
                bool match = values[i] switch
                {
                    null => e.ValueKind == JsonValueKind.Null,
                    double d => e.ValueKind == JsonValueKind.Number &&
                        BitConverter.DoubleToInt64Bits(d) == BitConverter.DoubleToInt64Bits(e.GetDouble()),
                    string s => e.GetString() == s,
                    bool b => e.GetBoolean() == b,
                    _ => throw new InvalidOperationException()
                };
                if (!match) Assert.Fail($"{label}, field {i}: expected {e.GetRawText()}, got {values[i]}");
            }
        }

        private static double? Number(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : e.GetDouble();

        [Fact]
        public void DetectsOneBitAndSignedZeroChanges()
        {
            using var expected = JsonDocument.Parse("[1,-0]");
            Check(expected.RootElement,"control",1d,-0d);
            Assert.Throws<Xunit.Sdk.FailException>(() => Check(expected.RootElement,"ulp",Math.BitIncrement(1d),-0d));
            Assert.Throws<Xunit.Sdk.FailException>(() => Check(expected.RootElement,"sign",1d,0d));
        }

        [Fact]
        public void EqualDistanceInAdjacentCellKeepsEarlierSegment()
        {
            // x=16 starts in the cell with the return leg at x=17. The outbound leg
            // at x=15 is visited later, but wins the tie. Pad with degenerate segments.
            var points = new[] {new TrackPoint(15,0),new TrackPoint(15,20),
                new TrackPoint(17,20),new TrackPoint(17,0),new TrackPoint(0,0)}
                .Concat(Enumerable.Repeat(new TrackPoint(0,0),30)).ToArray();
            var grid = new SegmentGrid(points,Enumerable.Range(0,points.Length).Select(i => (double)i).ToArray());
            var r = grid.Project(new TrackPoint(16,10));
            Assert.Equal(1d,r.Distance);
            Assert.Equal(.5,r.Progress);
            Assert.Equal(15d,r.Point.X);
        }

        [Fact]
        public void MatchesTwinQueriesBitForBit()
        {
            using var index = JsonDocument.Parse(Read("corpus-u2","index.json"));
            var hashes = index.RootElement.GetProperty("trackChecksums").EnumerateObject()
                .ToDictionary(e => e.Name,e => e.Value.GetString());
            var tracks = TrackCatalog.Load(Read("tracks","index.json"),hashes,file => Read("tracks",file));
            int probes = 0, edges = 0, contacts = 0;
            foreach (var circuit in tracks.Circuits)
            {
                var t = circuit.Definition;
                var q = new TrackQueries(t);
                using var doc = JsonDocument.Parse(Read("query-vectors",t.Id+".json"));
                var root = doc.RootElement;
                Assert.Equal(t.Id,root.GetProperty("id").GetString());
                Assert.Equal(circuit.Checksum,root.GetProperty("checksum").GetString());
                foreach (var e in root.GetProperty("edges").EnumerateArray())
                {
                    string key = e[0].GetString();
                    int i = e[1].GetInt32();
                    var h = key == "" ? null : t.HopShortcuts.Single(b => b.Id == key);
                    TrackPoint Edge(int side) => TrackQueries.RoadEdge(h?.Branch ?? t.Centerline,i,
                        h?.Width ?? t.RoadWidth,side,h == null);
                    var a = Edge(-1);
                    var b = Edge(1);
                    Check(e,t.Id+" edge",key,(double)i,a.X,a.Z,b.X,b.Z);
                    edges++;
                }
                int row = 0;
                foreach (var pair in root.GetProperty("rows").EnumerateArray())
                {
                    var v = pair[0];
                    var p = new TrackPoint(v[0].GetDouble(),v[1].GetDouble(),Number(v[2]),v[3].GetString(),Number(v[4]));
                    double heading = v[5].GetDouble(), elevation = v[7].GetDouble();
                    string permit = v[9].GetString();
                    var near = q.Centerline.Project(p);
                    var r = q.LocateRoad(p);
                    var s = q.SampleSurface(p);
                    var hit = q.BarrierContact(p,heading,v[6].GetDouble(),elevation,v[8].GetBoolean(),
                        permit == null ? null : new[] {permit});
                    Check(pair[1],$"{t.Id} row {row++}",
                        near.Distance,near.Progress,near.Point.X,near.Point.Z,
                        r.Distance,r.Progress,r.Score,r.Point.X,r.Point.Z,r.BranchId,r.Section?.Id,r.Height,r.SupportWidth,
                        q.RoadHeight(r.Progress),q.RoadGrade(r.Progress),q.RoadSupportWidth(r.Progress),
                        t.Terrain == null ? null : q.SampleTerrain(p),q.GroundHeight(p),q.Supported(p),
                        q.VehicleSupported(p,heading),q.SupportBelow(p,elevation),
                        s.SandAmount,s.Grip,s.Response,s.Drag,s.Surface,
                        hit?.Barrier.Id,hit?.Depth,hit?.Point.X,hit?.Point.Z,hit?.Normal.X,hit?.Normal.Z);
                    probes++;
                    if (hit.HasValue) contacts++;
                }
            }
            Assert.Equal((1437,88,855),(probes,edges,contacts));
        }
    }
}
