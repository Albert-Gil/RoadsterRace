using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;
using RoadsterRace.Server;
using Xunit;

namespace RoadsterRace.Room.Tests
{
    /// <summary>Sockets and real time: never at the same time as the tests that load every processor core.</summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class SocketCollection { public const string Name = "sockets"; }

    /// <summary>One client socket of a test: raw JSON in both directions, without any client logic.</summary>
    internal sealed class TestSocket : IAsyncDisposable
    {
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);
        private readonly ClientWebSocket socket = new ClientWebSocket();
        private readonly List<JsonObject> received = new List<JsonObject>();
        private Task reading = Task.CompletedTask;
        public readonly List<string> Raw = new List<string>();
        /// <summary>The newest `welcome`.</summary>
        public JsonObject Welcome { get; private set; }
        public WebSocketCloseStatus? Closed => socket.CloseStatus;

        /// <param name="reads">False for a player whose phone takes nothing from the network after its `welcome`.</param>
        public static async Task<TestSocket> Connect(RaceServer server, bool reads = true)
        {
            var player = new TestSocket();
            if (reads) await player.socket.ConnectAsync(new Uri(server.Address), CancellationToken.None);
            else
            {
                var handler = new SocketsHttpHandler
                {
                    ConnectCallback = async (context, cancel) =>
                    {
                        var tcp = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true, ReceiveBufferSize = 4096 };
                        await tcp.ConnectAsync(context.DnsEndPoint, cancel);
                        return new NetworkStream(tcp, ownsSocket: true);
                    },
                };
                await player.socket.ConnectAsync(new Uri(server.Address), new HttpMessageInvoker(handler), CancellationToken.None);
            }
            player.reading = player.Read(reads);
            return player;
        }

        private async Task Read(bool afterWelcome)
        {
            var buffer = new byte[1 << 16];
            var message = new MemoryStream();
            try
            {
                while (afterWelcome || Welcome == null)
                {
                    var part = await socket.ReceiveAsync(buffer, CancellationToken.None);
                    if (part.MessageType == WebSocketMessageType.Close)
                    {
                        if (socket.State == WebSocketState.CloseReceived) await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                        break;
                    }
                    message.Write(buffer, 0, part.Count);
                    if (!part.EndOfMessage) continue;
                    string text = Encoding.UTF8.GetString(message.ToArray());
                    message.SetLength(0);
                    var json = JsonNode.Parse(text).AsObject();
                    lock (received) { received.Add(json); Raw.Add(text); if ((string)json["t"] == "welcome") Welcome = json; }
                }
            }
            catch (WebSocketException) { }
        }

        public Task Send(JsonNode message) => SendText(message.ToJsonString());
        public Task SendText(string text) => SendBytes(Encoding.UTF8.GetBytes(text));
        public Task SendBytes(byte[] bytes, WebSocketMessageType type = WebSocketMessageType.Text, bool end = true) => socket.SendAsync(bytes, type, end, CancellationToken.None);

        public JsonObject[] Of(string type) { lock (received) return received.Where(m => (string)m["t"] == type).ToArray(); }
        public JsonObject Last(string type) { lock (received) return received.LastOrDefault(m => (string)m["t"] == type); }
        public string[] Types() { lock (received) return received.Select(m => (string)m["t"]).ToArray(); }

        /// <summary>The n-th message of a type, waiting for it.</summary>
        public async Task<JsonObject> Next(string type, int n = 1)
        {
            await Until(() => Of(type).Length >= n, $"{type} {n}");
            return Of(type)[n - 1];
        }

        /// <summary>Waits until the server has closed or cut this connection.</summary>
        public async Task Ended() => Assert.Same(reading, await Task.WhenAny(reading, Task.Delay(Patience)));

        public static async Task Until(Func<bool> done, string what)
        {
            var waited = Stopwatch.StartNew();
            while (!done()) { Assert.True(waited.Elapsed < Patience, "no " + what); await Task.Delay(1); }
        }

        /// <summary>Gone without a word, like a phone that loses its network.</summary>
        public void Drop() => socket.Abort();
        public ValueTask DisposeAsync() { socket.Dispose(); return default; }

        public static JsonObject Message(string type, params (string Name, JsonNode Value)[] fields)
        {
            var m = new JsonObject { ["ns"] = "rr-native", ["v"] = 2, ["t"] = type };
            foreach (var (name, value) in fields) m[name] = value;
            return m;
        }

        /// <param name="track">The circuit of a room that a test opened itself; a client can only know the live one.</param>
        public static JsonObject JoinMessage(string room, JsonObject identity = null, string circuit = null, int seats = 2, int laps = 1, TrackDefinition track = null)
        {
            var m = Message("join", ("versions", Example("valid", "join-code")["versions"].DeepClone()), ("room", room), ("name", "Zyxwena"), ("paint", "ember"));
            if (room == null) { m["circuit"] = circuit ?? "coastal-launch"; m["seats"] = seats; m["laps"] = laps; }
            if (track != null) m["versions"]["track"] = new JsonObject { ["id"] = track.Id, ["version"] = track.Version };
            if (identity != null) { m["seatId"] = (string)identity["seatId"]; m["seatKey"] = (string)identity["seatKey"]; }
            return m;
        }

        public static JsonNode Example(string kind, string name) => Fixtures.Json("net", "server", "protocol", kind, name + ".json");
    }

    /// <summary>A server on real sockets whose rooms run only when the test says so. Nothing here depends on how fast it runs.</summary>
    internal sealed class ServerTable : IAsyncDisposable
    {
        public RaceServer Server;
        public readonly StringWriter Log = new StringWriter();

        public static async Task<ServerTable> Start(Action<ServerOptions> change = null)
        {
            var table = new ServerTable();
            // Rooms run as fast as they can here, which a limit meant for real time would take for a slow reader.
            var options = new ServerOptions { Port = 0, ManualClock = true, MaxUnsentBytes = 1 << 28 };
            change?.Invoke(options);
            table.Server = await RaceServer.StartAsync(options, Fixtures.Newport, table.Log);
            return table;
        }

        /// <summary>Any race of the corpus, as in <see cref="RaceServer.Open"/>.</summary>
        public ServerRace Open(string code, RecordedRace race, Timing timing = null, int countdown = 10, Func<RoomSetup, RaceRoom> create = null)
        {
            var setup = new RoomSetup(code, Fixtures.Tracks[race.Circuit], race.Lines.Length, race.Laps, race.GridRotation, timing, countdown);
            return new ServerRace(this, race, Server.Open(setup, create == null ? new RaceRoom(setup) : create(setup), 0));
        }

        public async Task<string> Http(string path)
        {
            using var http = new HttpClient();
            return await http.GetStringAsync($"http://127.0.0.1:{Server.Port}{path}");
        }

        public ValueTask DisposeAsync() => Server.DisposeAsync();
    }

    /// <summary>One room of a <see cref="ServerTable"/> playing a recorded race over sockets.</summary>
    internal sealed class ServerRace
    {
        private readonly ServerTable table;
        public readonly RecordedRace Race;
        public readonly RoomHost Host;
        public readonly TestSocket[] Players;
        private readonly long[] sequence;
        private (long Messages, long Lost) expected;

        public ServerRace(ServerTable table, RecordedRace race, RoomHost host)
        {
            this.table = table; Race = race; Host = host;
            Players = new TestSocket[race.Lines.Length];
            sequence = new long[race.Lines.Length];
        }

        public LocalRace Live => Host.Room.Race;
        public long Tick => (long)Live.Tick;

        /// <summary>Counts messages the test sent itself, which the next boundary then waits for.</summary>
        public void Expect(int messages) => expected.Messages += messages;

        /// <summary>
        /// Runs one boundary once everything the test sent has arrived. A connection that ends reaches the room at a time of its
        /// own, so it is counted apart: otherwise it could pass for a message that is still on its way.
        /// </summary>
        public async Task Step(int messages = 0, int lost = 0)
        {
            expected.Messages += messages;
            expected.Lost += lost;
            await TestSocket.Until(() => { var now = Host.Posted; return now.Messages >= expected.Messages && now.Lost >= expected.Lost; }, $"{expected} in the room");
            expected = Host.Posted;
            Host.Pump(Host.NextDue);
        }

        public async Task Join(int seat, bool reads = true)
        {
            Players[seat] = await TestSocket.Connect(table.Server, reads);
            await Players[seat].Send(TestSocket.JoinMessage(Host.Code, track: Fixtures.Tracks[Race.Circuit]));
            await Step(1);
            await Players[seat].Next("welcome");
        }

        public async Task<TestSocket> Rejoin(int seat, JsonObject identity)
        {
            Players[seat] = await TestSocket.Connect(table.Server);
            await Players[seat].Send(TestSocket.JoinMessage(Host.Code, identity, track: Fixtures.Tracks[Race.Circuit]));
            await Step(1);
            return Players[seat];
        }

        /// <summary>Joins everybody, sends the lines and stops at the boundary that sent `start`.</summary>
        public async Task Start(params int[] notReading)
        {
            for (int seat = 0; seat < Players.Length; seat++) await Join(seat, !notReading.Contains(seat));
            for (int seat = 0; seat < Players.Length; seat++) await SendLine(seat);
            await Step(Players.Length);
            // The checked lines come back from the workers.
            await Step(Players.Length);
            Assert.Equal(1, Host.Room.Round);
        }

        public Task SendLine(int seat) => Players[seat].Send(TestSocket.Message("line", ("round", 1), ("seat", seat), ("samples", Race.Lines[seat])));

        public Task Press(int seat, long tick, Ability ability) => Players[seat].Send(TestSocket.Message("press",
            ("round", 1), ("seat", seat), ("tick", tick), ("ability", Abilities.Name(ability)), ("sequence", ++sequence[seat])));

        /// <summary>
        /// Plays on until a tick, or to the end. Each press goes out for the boundary that simulates its tick. Returns the first
        /// tick whose state is not the expected one, or -1.
        /// </summary>
        /// <param name="paced">Seats that must keep up: they need a checksum for every tick.</param>
        public async Task<long> Play(long until = long.MaxValue, Func<int, bool> presses = null, Func<long, string> hash = null, int[] paced = null)
        {
            hash ??= Race.Hash;
            long wrong = -1;
            while (Host.Room.Clock < until && !Host.Room.Finished)
            {
                var due = Race.Presses.Where(p => p.Tick == Host.Room.Clock && (presses == null || presses(p.Seat))).ToList();
                foreach (var (tick, seat, ability) in due) await Press(seat, tick, ability);
                await Step(due.Count);
                if (wrong < 0 && Live.Hash() != hash(Tick)) wrong = Tick;
                // The room runs far faster than real time here, so a limit in bytes per connection needs waiting readers.
                if (paced != null && Tick > 0 && Tick % 20 == 0)
                    foreach (int seat in paced) await TestSocket.Until(() => (long?)Players[seat].Last("checksum")?["tick"] == Tick, $"checksum {Tick}");
            }
            return wrong;
        }
    }
}
