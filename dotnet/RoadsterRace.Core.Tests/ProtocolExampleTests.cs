using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Simulation;
using Xunit;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;

namespace RoadsterRace.Core.Tests
{
    // NET-03.1.1: the parts of the protocol version 2 fixtures (fixtures/net/server) that only C# can check, because only
    // C# reads the compact checkpoint: a receiver's restore into scratch state (docs/NET_PROTOCOL_V1.md section 7.1). The
    // message fields are checked in tests/unit/net-server.test.ts.
    public sealed class ProtocolExampleTests
    {
        private const string Race = "coastal-launch-2p-1l";
        private static string Fixtures => Path.GetFullPath(Path.Combine(CoreSourceTree.Root(), "..", "..", "..", "..", "fixtures", "net", "server"));

        private static JsonElement Read(string path)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Fixtures, path)));
            return doc.RootElement.Clone();
        }

        // Section 7.1, steps 2 and 4, on a race that is not live. Null when the checkpoint may be adopted.
        private static string Problem(JsonElement message, LocalRace scratch)
        {
            byte[] state = Convert.FromBase64String(message.GetProperty("state").GetString());
            try { CompactCheckpoint.Restore(scratch, state); }
            catch (FormatException) { return "restore"; }
            if (scratch.Hash() != message.GetProperty("hash").GetString()) return "hash";
            if (scratch.Tick != message.GetProperty("tick").GetDouble()) return "state tick";
            return scratch.Snapshot().Cars.Any(car => car.QueuedHop || car.QueuedThrust) ? "queued press in state" : null;
        }

        [Fact]
        public void TheCheckpointExampleRestoresToItsHashAndRunsOnAsRecorded()
        {
            var recorded = MultiCarReplayTests.Load(Race);
            var race = MultiCarReplayTests.Build(recorded, G.Circuits());
            var message = Read(Path.Combine("protocol", "valid", "checkpoint.json"));
            Assert.Null(Problem(message, race));
            var pending = message.GetProperty("pending").EnumerateArray()
                .Select(p => (Tick: p.GetProperty("tick").GetDouble(), Seat: p.GetProperty("seat").GetInt32(), Ability: p.GetProperty("ability").GetString()));
            var later = recorded.Presses.Where(p => p.Tick > race.Tick).Select(p => (p.Tick, p.Seat, p.Ability));
            var presses = pending.Concat(later).ToLookup(p => p.Tick);
            while (race.Tick < recorded.Ticks)
            {
                foreach (var (_, seat, ability) in presses[race.Tick]) { if (ability == "hop") race.PressHop(seat); else race.PressThrust(seat); }
                race.Step();
                Assert.Equal(recorded.Hashes.Substring((int)race.Tick * 16, 16), race.Hash());
            }
        }

        [Fact]
        public void OnlyARestoreRefusesTheMarkedExamples()
        {
            var circuits = G.Circuits();
            var recorded = MultiCarReplayTests.Load(Race);
            var checkedExamples = new List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(Fixtures, "protocol", "invalid"), "*.json"))
            {
                var example = Read(file);
                if (!example.TryGetProperty("needs", out var needs)) continue;
                Assert.Equal("restore", needs.GetString());
                Assert.Equal(example.GetProperty("detail").GetString(), Problem(example.GetProperty("message"), MultiCarReplayTests.Build(recorded, circuits)));
                checkedExamples.Add(Path.GetFileNameWithoutExtension(file));
            }
            checkedExamples.Sort(StringComparer.Ordinal);
            Assert.Equal(new[] { "checkpoint-altered-and-resealed", "checkpoint-altered-state", "checkpoint-cut-state", "checkpoint-queued-hop",
                "checkpoint-tick-mismatch" }, checkedExamples);
        }

        [Fact]
        public void EveryTraceLineDecodesToTheRecordedNumbers()
        {
            foreach (var entry in Read(Path.Combine("traces", "index.json")).GetProperty("list").EnumerateArray())
            {
                using var file = File.OpenRead(Path.Combine(Fixtures, "traces", entry.GetProperty("file").GetString()));
                using var gzip = new GZipStream(file, CompressionMode.Decompress);
                using var trace = JsonDocument.Parse(gzip);
                var recorded = MultiCarReplayTests.Load(entry.GetProperty("race").GetString());
                var lines = trace.RootElement.GetProperty("lines").EnumerateArray().Select(l => Convert.FromBase64String(l.GetString())).ToArray();
                Assert.Equal(recorded.Lines.Count, lines.Length);
                for (int seat = 0; seat < lines.Length; seat++)
                {
                    var expected = recorded.Lines[seat].SelectMany(p => new[] { p.Point.X, p.Point.Z, p.Time }).Select(BitConverter.DoubleToInt64Bits);
                    // Three little-endian float64 numbers per sample: x, z, ms.
                    var actual = Enumerable.Range(0, lines[seat].Length / 8)
                        .Select(i => System.Buffers.Binary.BinaryPrimitives.ReadInt64LittleEndian(lines[seat].AsSpan(i * 8, 8)));
                    Assert.Equal(expected, actual);
                }
            }
        }
    }
}
