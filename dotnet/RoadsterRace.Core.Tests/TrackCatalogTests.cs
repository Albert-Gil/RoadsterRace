using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using RoadsterRace.Core.Track;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Core.Tests
{
    public sealed class TrackCatalogTests
    {
        private readonly ITestOutputHelper _output;
        private static readonly string TrackDirectory = Path.Combine(AppContext.BaseDirectory, "tracks");
        private static readonly string Index = ReadTrack("index.json");

        public TrackCatalogTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void ImportsEveryCircuitAndMatchesEveryContractField()
        {
            var checksums = ReadChecksums();
            var catalog = TrackCatalog.Load(Index, checksums, ReadTrack);
            using var index = JsonDocument.Parse(Index);
            var entries = index.RootElement.GetProperty("circuits").EnumerateArray().ToArray();
            Assert.Equal(10, entries.Length);
            Assert.Equal(entries.Length, catalog.Circuits.Count);
            Assert.Equal(index.RootElement.GetProperty("defaultPhoneDrawingSectors").GetInt32(), catalog.DefaultPhoneDrawingSectors);
            Match(index.RootElement.GetProperty("gateRules"), catalog.GateRules, "gateRules");

            var terrainCircuits = new List<string>();
            for (int i = 0; i < entries.Length; i++)
            {
                var imported = catalog.Circuits[i];
                string id = entries[i].GetProperty("id").GetString();
                Assert.Equal(id, imported.Definition.Id);
                Assert.Equal(checksums[id], imported.Checksum);

                using var contract = JsonDocument.Parse(ReadTrack(entries[i].GetProperty("file").GetString()));
                var root = contract.RootElement;
                Assert.Equal(root.GetProperty("phoneDrawingSectors").GetInt32(), imported.PhoneDrawingSectors);
                Match(root.GetProperty("track"), imported.Definition, id);
                var derived = root.GetProperty("derived");
                Match(derived.GetProperty("roadEdges"), imported.RoadEdges, id + ".roadEdges");
                Match(derived.GetProperty("branchEdges"), imported.BranchEdges, id + ".branchEdges");
                if (imported.Definition.Terrain != null) terrainCircuits.Add(id);
                _output.WriteLine($"{id}: {imported.Checksum}, {imported.Definition.Barriers.Count} barriers");
            }
            Assert.Equal(new[] { "snowy-tahoe", "capitan-yosemite" }, terrainCircuits);
        }

        [Fact]
        public void AcceptsCrLfWithTheSameIndexedDigests()
        {
            var checksums = ReadChecksums();
            var catalog = TrackCatalog.Load(Index, checksums, file => ReadTrack(file).Replace("\r\n", "\n").Replace("\n", "\r\n"));
            Assert.Equal(10, catalog.Circuits.Count);
            Assert.All(catalog.Circuits, track => Assert.Equal(checksums[track.Definition.Id], track.Checksum));
        }

        [Fact]
        public void RejectsOneChangedBarrierCoordinate()
        {
            const string id = "coastal-launch";
            var error = Assert.Throws<InvalidDataException>(() => TrackCatalog.Load(Index, ReadChecksums(), file =>
            {
                string content = ReadTrack(file);
                if (file != id + ".json") return content;
                var coordinate = Regex.Match(content, @"""footprint"":\s*\[\s*\{\s*""x"":\s*([^,]+)").Groups[1];
                Assert.True(coordinate.Success);
                return content.Remove(coordinate.Index, coordinate.Length).Insert(coordinate.Index, "1234.5");
            }));
            Assert.Contains($"Canonical track checksum mismatch for {id}", error.Message);
        }

        [Fact]
        public void RejectsARegistryVersionMismatchEvenWithIntactTrackFiles()
        {
            string index = Index.Replace(@"""id"": ""coastal-launch"", ""version"": 8", @"""id"": ""coastal-launch"", ""version"": 9");
            var error = Assert.Throws<InvalidDataException>(() => TrackCatalog.Load(index, ReadChecksums(), ReadTrack));
            Assert.Contains("Track contract identity disagrees with the index for coastal-launch", error.Message);
        }

        private static string ReadTrack(string file) => File.ReadAllText(Path.Combine(TrackDirectory, file));

        private static Dictionary<string, string> ReadChecksums()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "corpus-u2", "index.json");
            using var corpus = JsonDocument.Parse(File.ReadAllText(path));
            return corpus.RootElement.GetProperty("trackChecksums").EnumerateObject()
                .ToDictionary(entry => entry.Name, entry => entry.Value.GetString(), StringComparer.Ordinal);
        }

        // Compare with a separate JSON reader so the digest check cannot hide a lossy decoder or an omitted field.
        private static void Match(JsonElement expected, object actual, string path)
        {
            Assert.True(actual != null, $"Missing {path}");
            switch (actual)
            {
                case double number:
                    long expectedBits = BitConverter.DoubleToInt64Bits(expected.GetDouble());
                    Assert.True(BitConverter.DoubleToInt64Bits(number) == expectedBits, $"Different number bits at {path}");
                    return;
                case int integer:
                    Assert.Equal(expected.GetInt32(), integer);
                    return;
                case bool flag:
                    Assert.Equal(expected.GetBoolean(), flag);
                    return;
                case string text:
                    Assert.Equal(expected.GetString(), text);
                    return;
                case ProfileSample sample:
                    Match(expected, new[] { sample.Distance, sample.Value }, path);
                    return;
                case RoadEdges edges:
                    Match(expected, new[] { edges.Left, edges.Right }, path);
                    return;
                case IDictionary map:
                    Assert.Equal(expected.EnumerateObject().Count(), map.Count);
                    foreach (var entry in expected.EnumerateObject())
                        Match(entry.Value, map[entry.Name], $"{path}.{entry.Name}");
                    return;
                case IEnumerable sequence:
                    var items = sequence.Cast<object>().ToArray();
                    Assert.Equal(expected.GetArrayLength(), items.Length);
                    for (int i = 0; i < items.Length; i++)
                        Match(expected[i], items[i], $"{path}[{i}]");
                    return;
            }

            var fields = expected.EnumerateObject().ToDictionary(entry => entry.Name, entry => entry.Value);
            if (actual is TerrainSurface terrain)
            {
                MatchHeights(fields["heights"], terrain);
                fields.Remove("heights");
            }
            foreach (var property in actual.GetType().GetProperties())
            {
                string name = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
                var value = property.GetValue(actual);
                if (fields.Remove(name, out var field))
                    Match(field, value, $"{path}.{name}");
                else
                    Assert.Null(value);
            }
            Assert.True(fields.Count == 0, $"Unimported fields at {path}: {string.Join(", ", fields.Keys)}");
        }

        private static void MatchHeights(JsonElement expected, TerrainSurface terrain)
        {
            var bytes = Convert.FromBase64String(expected.GetProperty("data").GetString());
            Assert.Equal(expected.GetProperty("count").GetInt32(), terrain.Cols * terrain.Rows);
            Assert.Equal(bytes.Length, terrain.Cols * terrain.Rows * sizeof(float));
            using var reader = new BinaryReader(new MemoryStream(bytes));
            for (int row = 0; row < terrain.Rows; row++)
            {
                for (int col = 0; col < terrain.Cols; col++)
                {
                    double reference = reader.ReadSingle();
                    double imported = terrain.ReadHeight(col, row);
                    Assert.Equal(BitConverter.DoubleToInt64Bits(reference), BitConverter.DoubleToInt64Bits(imported));
                }
            }
        }
    }
}
