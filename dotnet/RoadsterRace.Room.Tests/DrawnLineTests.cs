using System;
using System.IO;
using System.Linq;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using Xunit;

namespace RoadsterRace.Room.Tests
{
    // Section 5.1: the base64 float64 form of a drawn line. CorpusRaceTests compiles and races all 46 recordings from it.
    public sealed class DrawnLineTests
    {
        private static DrawSample Sample(double x, double z, double ms) => new DrawSample(new TrackPoint(x, z), ms);

        [Fact]
        public void KeepsEveryBitOfUnusualNumbers()
        {
            var samples = new[] { Sample(-0.0, 5e-324, 0), Sample(0.1 + 0.2, -1499.9999999999998, 16.666666666666668), Sample(double.MaxValue, -double.Epsilon, 3600000) };
            string text = DrawnLine.Encode(samples);
            Assert.Equal(samples.Length * DrawnLine.SampleChars, text.Length);
            var back = DrawnLine.Decode(text, out string problem);
            Assert.Null(problem);
            static long[] Bits(DrawSample[] line) => line.SelectMany(p => new[] { p.Point.X, p.Point.Z, p.Time }).Select(BitConverter.DoubleToInt64Bits).ToArray();
            Assert.Equal(Bits(samples), Bits(back));
        }

        [Fact]
        public void WritesTheTextThatTypeScriptRecorded()
        {
            foreach (var entry in Fixtures.Json("net", "server", "traces", "index.json")["list"].AsArray())
            {
                var trace = Fixtures.Json("net", "server", "traces", (string)entry["file"]);
                Assert.Equal(trace["lines"].AsArray().Select(l => (string)l), RecordedRace.Load((string)trace["race"]).Lines);
            }
        }

        [Fact]
        public void RefusesTheInvalidExamplesForTheirStatedReason()
        {
            int read = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(Fixtures.Root, "net", "server", "protocol", "invalid"), "line-*.json"))
            {
                var example = Fixtures.Json("net", "server", "protocol", "invalid", Path.GetFileName(file));
                // The version 1 form is a JSON array, which the message reader refuses.
                if (example["message"]["samples"] is not System.Text.Json.Nodes.JsonValue samples) continue;
                Assert.Null(DrawnLine.Decode((string)samples, out string problem));
                Assert.Equal((string)example["detail"], problem);
                read++;
            }
            Assert.Equal(3, read);
        }

        [Theory]
        [InlineData(null, "line: not text")]
        [InlineData("", "line: length")]
        [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA ", "line: not base64")]
        [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\n", "line: not base64")]
        [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=", "line: not base64")]
        [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAA-_", "line: not base64")]
        public void RefusesTextThatIsNotALine(string text, string expected)
        {
            Assert.Null(DrawnLine.Decode(text, out string problem));
            Assert.Equal(expected, problem);
        }

        [Fact]
        public void ChecksTheLengthBeforeAnythingElse()
        {
            Assert.Equal(DrawnLine.MaxSamples, DrawnLine.Decode(new string('A', DrawnLine.MaxSamples * DrawnLine.SampleChars), out _).Length);
            Assert.Null(DrawnLine.Decode(new string('*', (DrawnLine.MaxSamples + 1) * DrawnLine.SampleChars), out string problem));
            Assert.Equal("line: too many samples", problem);
        }

        [Fact]
        public void KeepsTheLiveRoomsBoundsOnValues()
        {
            var track = Fixtures.Newport;
            var good = new[] { Sample(0, 0, 0), Sample(1, 0, 10), Sample(2, 0, 10), Sample(1500, 0, 3600000) };
            string Problem(int at, DrawSample sample) { var line = good.ToArray(); line[at] = sample; return DrawnLine.BoundsProblem(line, track); }
            Assert.Null(DrawnLine.BoundsProblem(good, track));
            Assert.Equal("line: too few samples", DrawnLine.BoundsProblem(good.Take(3).ToArray(), track));
            Assert.Equal("line: position", Problem(3, Sample(1500.1, 0, 20)));
            Assert.Equal("line: position", Problem(3, Sample(0, -1500.1, 20)));
            Assert.Equal("line: time", Problem(0, Sample(0, 0, -1)));
            Assert.Equal("line: time", Problem(2, Sample(2, 0, 9)));
            Assert.Equal("line: time", Problem(3, Sample(0, 0, 3600001)));
            var far = Enumerable.Range(0, 40).Select(i => Sample(i % 2 == 0 ? -1500 : 1500, 0, i)).ToArray();
            Assert.Equal("line: too long", DrawnLine.BoundsProblem(far, track));
        }
    }
}
