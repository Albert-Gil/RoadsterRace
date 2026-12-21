using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using RoadsterRace.Core.State;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Core.Tests
{
    public sealed class StateHashTests
    {
        private readonly ITestOutputHelper _output;
        private static readonly JsonSerializerOptions SnapshotOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            Converters = { new SnapshotNumberConverter() },
        };

        public StateHashTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void MatchesTypeScriptEdgeVectors()
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "statehash-v1.json"));
            using var document = JsonDocument.Parse(file);
            var root = document.RootElement;
            Assert.Equal(StateHash.Version, root.GetProperty("stateHashVersion").GetInt32());
            var vectors = root.GetProperty("vectors").EnumerateArray().ToArray();
            Assert.Equal(5, vectors.Length);
            Assert.Equal(vectors.Length, vectors.Select(vector => vector.GetProperty("hash").GetString()).Distinct().Count());
            foreach (var vector in vectors)
            {
                var snapshot = ReadSnapshot(vector.GetProperty("snapshot"));
                string id = vector.GetProperty("id").GetString();
                string expected = vector.GetProperty("hash").GetString();
                AssertMatch(snapshot, expected, id);

                if (id == "typed-fields-and-ordered-contacts")
                {
                    snapshot.Cars[1].CollisionNearbyUntil = BitConverter.Int64BitsToDouble(unchecked((long)0xfff8000000000032UL));
                    AssertMatch(snapshot, expected, "noncanonical NaN payload");
                    snapshot.Cars[1].V++;
                    AssertMatch(snapshot, expected, "checkpoint version is carried separately");
                    snapshot.Cars[1].State.Heading = Math.BitIncrement(snapshot.Cars[1].State.Heading);
                    Assert.NotEqual(expected, StateHash.ComputeHex(snapshot));
                }
            }
        }

        [Fact]
        public void MatchesEveryStoredCorpusSnapshot()
        {
            // The ten single-car races (82 snapshots, NET-02.2a.1) and, since NET-02.2b.4, the 36 multi-car races, whose
            // snapshots carry contact counts, impact and scrape times and ghost pairs (342 snapshots).
            var files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "corpus-u2"), "*.json.gz");
            Assert.Equal(46, files.Length);
            int total = 0;
            foreach (string path in files)
            {
                using var file = File.OpenRead(path);
                using var gzip = new GZipStream(file, CompressionMode.Decompress);
                using var document = JsonDocument.Parse(gzip);
                var race = document.RootElement;
                Assert.Equal(StateHash.Version, race.GetProperty("versions").GetProperty("stateHash").GetInt32());
                string hashes = race.GetProperty("hashes").GetString();
                foreach (var row in race.GetProperty("snapshots").EnumerateArray())
                {
                    int tick = row.GetProperty("tick").GetInt32();
                    var snapshot = ReadSnapshot(row.GetProperty("state"));
                    Assert.Equal(tick, snapshot.Tick);
                    Assert.Equal(race.GetProperty("lines").GetArrayLength(), snapshot.Cars.Length);
                    AssertMatch(snapshot, hashes.Substring(tick * 16, 16), $"{Path.GetFileName(path)} tick {tick}");
                    total++;
                }
            }
            Assert.Equal(82 + 342, total);
            _output.WriteLine($"stateHash v1 matched {total} stored snapshots in {files.Length} races.");
        }

        private static void AssertMatch(RaceSnapshot snapshot, string expected, string scenario)
        {
            string actual = StateHash.ComputeHex(snapshot);
            Assert.True(actual == expected, $"{scenario}: expected {expected}, got {actual}");
        }

        private static RaceSnapshot ReadSnapshot(JsonElement value)
        {
            var contacts = value.GetProperty("contacts");
            var ghostPairs = contacts.GetProperty("ghostPairs");
            var snapshot = new RaceSnapshot
            {
                Tick = value.GetProperty("tick").Deserialize<double>(SnapshotOptions),
                Contacts = new ContactState { Count = contacts.GetProperty("count").Deserialize<double>(SnapshotOptions) },
                Cars = value.GetProperty("cars").Deserialize<RacerCheckpoint[]>(SnapshotOptions),
            };
            foreach (var entry in contacts.GetProperty("lastImpact").EnumerateArray().Reverse())
                snapshot.Contacts.LastImpact.Add(entry[0].GetString(), entry[1].Deserialize<double>(SnapshotOptions));
            foreach (var entry in contacts.GetProperty("lastScrape").EnumerateArray().Reverse())
                snapshot.Contacts.LastScrape.Add(entry[0].GetString(), entry[1].Deserialize<double>(SnapshotOptions));
            if (ghostPairs.ValueKind != JsonValueKind.Null)
                snapshot.Contacts.GhostPairs = ghostPairs.EnumerateArray().Reverse().Select(key => key.GetString()).ToHashSet(StringComparer.Ordinal);
            return snapshot;
        }

        private sealed class SnapshotNumberConverter : JsonConverter<double>
        {
            public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Number) return reader.GetDouble();
                return reader.GetString() switch
                {
                    "-0" => -0.0,
                    "Infinity" => double.PositiveInfinity,
                    "-Infinity" => double.NegativeInfinity,
                    "NaN" => double.NaN,
                    _ => throw new JsonException("Invalid snapshot number"),
                };
            }

            public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options) =>
                throw new NotSupportedException();
        }
    }
}
