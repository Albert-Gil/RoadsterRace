using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using RoadsterRace.Server;
using Xunit;

namespace RoadsterRace.Room.Tests
{
    /// <summary>The server's JSON reader against the message examples and against bytes no client should send.</summary>
    public sealed class MessageJsonTests
    {
        private static readonly VersionSet Versions = VersionSet.Of(Fixtures.Newport);
        internal static readonly string[] ServerTypes = { "welcome", "reject", "start", "pong", "relay", "press-result", "checksum", "checkpoint", "finish" };

        internal static IEnumerable<(string Name, JsonNode Example)> Examples(string kind) =>
            Directory.GetFiles(Path.Combine(Fixtures.Root, "net", "server", "protocol", kind), "*.json").OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => (Path.GetFileNameWithoutExtension(f), JsonNode.Parse(File.ReadAllText(f))));

        private static ClientMessage Read(string json, out Reject problem) => ClientMessageReader.Read(Encoding.UTF8.GetBytes(json), Versions, out problem);

        [Fact]
        public void ReadsEveryValidClientExample()
        {
            var read = new List<string>();
            foreach (var (name, example) in Examples("valid").Where(e => !ServerTypes.Contains((string)e.Example["t"])))
            {
                var message = Read(example.ToJsonString(), out var problem);
                Assert.Null(problem);
                read.Add(name);
                switch (message)
                {
                    case Join m:
                        Assert.True(Versions.Matches(m.Versions));
                        Assert.Equal(((string)example["room"], (string)example["name"], (string)example["paint"]), (m.Room, m.Name, m.Paint));
                        Assert.Equal(((string)example["circuit"], (int?)example["laps"], (int?)example["seats"]), (m.Circuit, m.Laps, m.Seats));
                        Assert.Equal(((string)example["seatId"], (string)example["seatKey"]), (m.SeatId, m.SeatKey));
                        break;
                    case Line m: Assert.Equal((1, 1, (string)example["samples"]), (m.Round, m.Seat, m.Samples)); break;
                    case Press m: Assert.Equal((1, 1, 412, Ability.Hop, 3), (m.Round, m.Seat, m.Tick, m.Ability, m.Sequence)); break;
                    case Ping m: Assert.Equal(("p42", 123456.5), (m.Id, m.ClientMs)); break;
                    case Resync m: Assert.Equal((1, 900), (m.Round, m.Tick)); break;
                    default: Assert.IsType<Leave>(message); break;
                }
            }
            Assert.Equal(new[] { "join-code", "join-create", "join-reconnect", "leave", "line", "ping", "press", "resync" }, read);
        }

        [Fact]
        public void RefusesEveryInvalidExampleOfAnotherTypeOrField()
        {
            int refused = 0;
            foreach (var (name, example) in Examples("invalid"))
            {
                Read(example["message"].ToJsonString(), out var problem);
                // Messages that only a server sends have a type the server does not read.
                bool fromServer = ServerTypes.Contains((string)example["message"]["t"]);
                // The text of a line is judged with the line, on a worker (ServerTests).
                if (((string)example["detail"]).StartsWith("line: ") && !fromServer) { Assert.Null(problem); continue; }
                Assert.Equal((name, (string)example["expect"], fromServer ? "type" : (string)example["detail"]), (name, problem.Reason, problem.Detail));
                refused++;
            }
            Assert.Equal(33 - 3, refused);
        }

        private const string Envelope = "\"ns\":\"rr-native\",\"v\":2,";

        [Theory]
        [InlineData("", "not JSON")]
        [InlineData("{", "not JSON")]
        [InlineData("[]", "not an object")]
        [InlineData("null", "not an object")]
        [InlineData("{" + Envelope + "\"t\":\"ping\",\"id\":\"a\",\"clientMs\":1e999}", "fields")]
        [InlineData("{" + Envelope + "\"t\":\"ping\",\"id\":\"a\",\"clientMs\":NaN}", "not JSON")]
        [InlineData("{" + Envelope + "\"t\":\"ping\",\"id\":\"\\ud800\",\"clientMs\":1}", "not JSON")]
        [InlineData("{" + Envelope + "\"t\":\"ping\",\"id\":\"\",\"clientMs\":1}", "fields")]
        [InlineData("{" + Envelope + "\"t\":\"ping\",\"id\":7,\"clientMs\":1}", "fields")]
        [InlineData("{" + Envelope + "\"t\":null}", "type")]
        [InlineData("{" + Envelope + "\"t\":\"PING\"}", "type")]
        [InlineData("{" + Envelope + "\"t\":\"press\",\"round\":1,\"seat\":0,\"tick\":9007199254740992,\"ability\":\"hop\",\"sequence\":1}", "fields")]
        [InlineData("{" + Envelope + "\"t\":\"press\",\"round\":1,\"seat\":-1,\"tick\":1,\"ability\":\"hop\",\"sequence\":1}", "fields")]
        [InlineData("{" + Envelope + "\"t\":\"press\",\"round\":1,\"seat\":0,\"tick\":1,\"ability\":\"hop\",\"sequence\":0}", "fields")]
        [InlineData("{" + Envelope + "\"t\":\"join\",\"versions\":[],\"room\":null,\"name\":\"a\",\"paint\":\"b\"}", "fields")]
        [InlineData("{" + Envelope + "\"t\":\"join\",\"versions\":{\"track\":5},\"room\":null,\"name\":\"a\",\"paint\":\"b\"}", "fields")]
        public void RefusesWhatNoClientShouldSend(string json, string detail)
        {
            Assert.Null(Read(json, out var problem));
            Assert.Equal(("bad-message", detail), (problem.Reason, problem.Detail));
        }

        [Fact]
        public void RefusesBytesThatAreNotUtf8AndDeepNesting()
        {
            var bytes = Encoding.UTF8.GetBytes("{" + Envelope + "\"t\":\"ping\",\"id\":\"x\",\"clientMs\":1}");
            bytes[Array.IndexOf(bytes, (byte)'x')] = 0xff;
            Assert.Null(ClientMessageReader.Read(bytes, Versions, out var problem));
            Assert.Equal("not JSON", problem.Detail);
            Assert.Null(Read(new string('[', 100000), out problem));
            Assert.Equal("not JSON", problem.Detail);
        }

        [Fact]
        public void ReadsNumbersAsJavaScriptWritesThem()
        {
            var press = (Press)Read("{" + Envelope + "\"t\":\"press\",\"round\":1.0,\"seat\":0e5,\"tick\":9007199254740991,\"ability\":\"thrust\",\"sequence\":3e0,\"more\":[1]}", out _);
            Assert.Equal((1, 0, 9007199254740991, 3), (press.Round, press.Seat, press.Tick, press.Sequence));
            // A version beyond an int is well formed, and simply another version.
            var join = TestSocket.JoinMessage("A");
            join["versions"]["rules"] = 5000000000;
            join["seats"] = 5000000000;
            var read = (Join)Read(join.ToJsonString(), out _);
            Assert.False(Versions.Matches(read.Versions));
            Assert.Equal(int.MaxValue, read.Seats);
        }

        [Fact]
        public void AnotherProtocolVersionIsToldTheServersVersions()
        {
            Read("{\"ns\":\"rr-native\",\"v\":3,\"t\":\"join\"}", out var problem);
            var reject = Wire.Write(problem);
            Assert.Equal("version-mismatch", (string)reject["reason"]);
            Assert.True(JsonNode.DeepEquals(Examples("valid").Single(e => e.Name == "join-code").Example["versions"], reject["server"]));
        }

        [Fact]
        public void Base64KeepsItsLength()
        {
            string state = Convert.ToBase64String(Enumerable.Repeat((byte)0xfb, 300).ToArray());
            Assert.Contains("+", state);
            string json = Encoding.UTF8.GetString(ServerMessageWriter.Write(new Checkpoint(1, CheckpointReason.Scheduled, 0, "0", state, new long[] { 0 }, new PendingPress[0])));
            Assert.Contains(state, json);
            Assert.DoesNotContain("\\u002", json);
        }
    }
}
