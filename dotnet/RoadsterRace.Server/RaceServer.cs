using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;
using RoadsterRace.Core.Track;
using RoadsterRace.Room;

namespace RoadsterRace.Server
{
    /// <summary>What the rooms and connections of one server share.</summary>
    internal sealed class ServerParts
    {
        public ServerOptions Options;
        public ServerStats Stats;
        public ServerLog Log;
        public LineWorkers Lines;
        public JoinLimiter Limiter;
    }

    /// <summary>
    /// The prototype race server (NET-03.1.3): `/race` for the WebSocket of docs/NET_PROTOCOL_V1.md, `/health` and `/stats` as
    /// JSON. It listens on this PC only and reads no setting or secret from anywhere else.
    /// </summary>
    public sealed class RaceServer : IAsyncDisposable
    {
        // Without 0 and O, 1, I and L, so that a code can be read out.
        private const string CodeLetters = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
        private const int CodeLength = 6;

        private readonly ServerParts parts;
        private readonly TrackDefinition track;
        private readonly VersionSet versions;
        private readonly ConcurrentDictionary<string, RoomHost> rooms = new ConcurrentDictionary<string, RoomHost>(StringComparer.OrdinalIgnoreCase);
        private readonly object opening = new object();
        private WebApplication app;
        private int lastConnection;

        private RaceServer(ServerOptions options, TrackDefinition track, TextWriter log)
        {
            this.track = track;
            versions = VersionSet.Of(track);
            parts = new ServerParts { Options = options, Stats = new ServerStats(), Log = new ServerLog(log) };
            parts.Limiter = new JoinLimiter(options.MaxWrongGuesses, options.GuessWindow, options.Time);
            parts.Lines = new LineWorkers(options.LineWorkers, parts.Stats, parts.Log);
        }

        public int Port { get; private set; }
        public string Address => $"ws://127.0.0.1:{Port}/race";
        internal ServerParts Parts => parts;
        internal int OpenRooms => rooms.Count;

        /// <param name="track">The one circuit that players can choose (<see cref="LoadTrack"/>).</param>
        /// <param name="log">Gets one JSON line per event, without anything about players.</param>
        public static async Task<RaceServer> StartAsync(ServerOptions options, TrackDefinition track, TextWriter log)
        {
            FineTimer.Use();
            var server = new RaceServer(options, track, log);
            // The empty builder reads no environment variables, files or arguments, so nothing can open the server to the network.
            var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
            builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
            {
                kestrel.AddServerHeader = false;
                kestrel.Listen(IPAddress.Loopback, options.Port);
            });
            if (options.SendBufferBytes is int size)
                builder.WebHost.UseSockets(sockets => sockets.CreateBoundListenSocket = endpoint =>
                {
                    // The accepted sockets inherit it.
                    var listener = SocketTransportOptions.CreateDefaultBoundListenSocket(endpoint);
                    listener.SendBufferSize = size;
                    return listener;
                });
            var app = server.app = builder.Build();
            app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = options.KeepAliveInterval, KeepAliveTimeout = options.KeepAliveTimeout });
            app.Run(server.Handle);
            await app.StartAsync();
            server.Port = new Uri(app.Urls.Single()).Port;
            server.parts.Log.Event("server-ready", ("port", server.Port), ("lineWorkers", options.LineWorkers));
            return server;
        }

        /// <summary>Newport Island from the canonical circuits next to the program, checked against their checksums.</summary>
        public static TrackDefinition LoadTrack()
        {
            string folder = Path.Combine(AppContext.BaseDirectory, "tracks");
            using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "checksums", "index.json")));
            var checksums = index.RootElement.GetProperty("trackChecksums").EnumerateObject().ToDictionary(e => e.Name, e => e.Value.GetString());
            string Read(string file) => File.ReadAllText(Path.Combine(folder, file));
            return TrackCatalog.Load(Read("index.json"), checksums, Read).Circuits.Single(c => c.Definition.Id == RoomSetup.LiveCircuit).Definition;
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var room in rooms.Values)
                if (parts.Options.ManualClock) room.End(WebSocketCloseStatus.EndpointUnavailable, "server-stopping"); else room.Stop();
            var patience = Stopwatch.StartNew();
            while (!rooms.IsEmpty && patience.Elapsed < TimeSpan.FromSeconds(2)) await Task.Delay(5);
            using var limit = new CancellationTokenSource(parts.Options.CloseTimeout);
            await app.StopAsync(limit.Token);
            await app.DisposeAsync();
            parts.Lines.Dispose();
        }

        // ---- HTTP.

        private Task Handle(HttpContext context)
        {
            switch (context.Request.Path.Value)
            {
                case "/race": return HandleSocket(context);
                case "/health": return Json(context, Health());
                case "/stats": return Json(context, parts.Stats.Snapshot(rooms.Count, parts.Lines.Waiting));
                default: context.Response.StatusCode = StatusCodes.Status404NotFound; return Task.CompletedTask;
            }
        }

        private static Task Json(HttpContext context, JsonObject body)
        {
            context.Response.ContentType = "application/json";
            context.Response.Headers.CacheControl = "no-store";
            return context.Response.WriteAsync(body.ToJsonString());
        }

        private JsonObject Health() => new JsonObject
        {
            ["ok"] = true, ["protocol"] = versions.Protocol, ["rules"] = versions.Rules, ["compiler"] = versions.Compiler, ["contact"] = versions.Contact,
            ["stateHash"] = versions.StateHash, ["track"] = new JsonObject { ["id"] = versions.TrackId, ["version"] = versions.TrackVersion },
            ["minSeats"] = RoomSetup.MinLiveSeats, ["maxSeats"] = RoomSetup.MaxLiveSeats, ["maxLaps"] = RoomSetup.MaxLaps,
        };

        private async Task HandleSocket(HttpContext context)
        {
            string address = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            int refusal = !context.WebSockets.IsWebSocketRequest ? StatusCodes.Status400BadRequest
                // Only a browser sends this. The game is no web page, so a page that finds this port has no business here.
                : context.Request.Headers.Origin.Count > 0 ? StatusCodes.Status403Forbidden
                : parts.Limiter.Blocked(address) ? StatusCodes.Status429TooManyRequests : 0;
            if (refusal != 0) { context.Response.StatusCode = refusal; return; }
            var stats = parts.Stats;
            try
            {
                if (Interlocked.Increment(ref stats.Connections) > parts.Options.MaxConnections)
                {
                    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                    return;
                }
                using var socket = await context.WebSockets.AcceptWebSocketAsync();
                Interlocked.Increment(ref stats.ConnectionsOpened);
                var connection = new Connection(Interlocked.Increment(ref lastConnection), address, socket, parts);
                using var late = new Timer(_ => { if (connection.Room == null) connection.Close(WebSocketCloseStatus.PolicyViolation, "no-join"); },
                    null, parts.Options.MaxWaitForJoin, parts.Options.MaxWaitForJoin);
                await connection.Run(Receive, c => c.Room?.Post(RoomInput.Dropped(c.Id), c, 0));
            }
            finally { Interlocked.Decrement(ref stats.Connections); }
        }

        // ---- Messages, on the receiving task of their connection.

        private void Receive(Connection from, ReadOnlyMemory<byte> json)
        {
            var message = ClientMessageReader.Read(json, versions, out var problem);
            if (problem != null) { from.Refuse(problem); return; }
            if (message is Join join) { HandleJoin(from, join, json.Length); return; }
            var room = from.Room;
            if (message is Ping ping && from.HasStart && room != null && room.TryReadClock(Stopwatch.GetTimestamp(), out long tick, out double fraction))
            {
                from.Send(new Pong(ping.Id, ping.ClientMs, tick, fraction));
                return;
            }
            if (room != null) { if (from.Waits(json.Length)) room.Post(RoomInput.Received(from.Id, message), from, json.Length); }
            // Without a seat there is nothing to answer, except that a line or a press names a seat this connection does not have.
            else if (message is Line || message is Press) from.Refuse(new Reject(RejectReason.NotYourSeat));
        }

        private void HandleJoin(Connection from, Join join, int bytes)
        {
            if (from.Room != null) { from.Refuse(new Reject(RejectReason.BadMessage, "already joined")); return; }
            if (parts.Limiter.Blocked(from.Address)) { from.Close(WebSocketCloseStatus.PolicyViolation, "too-many-attempts"); return; }
            RoomHost room;
            if (join.Room == null)
            {
                room = Create(join, out var refusal);
                if (room == null) { from.Refuse(refusal); return; }
            }
            else if (!rooms.TryGetValue(join.Room, out room))
            {
                parts.Limiter.Wrong(from.Address);
                from.Refuse(new Reject(RejectReason.RoomNotFound));
                return;
            }
            from.Room = room;
            from.Waits(bytes);
            if (!room.Post(RoomInput.Received(from.Id, join), from, bytes))
            {
                from.Room = null;
                from.Taken(bytes);
                from.Refuse(new Reject(RejectReason.RoomNotFound));
            }
            else if (join.Room == null && !parts.Options.ManualClock) room.RunOwnThread();
        }

        /// <summary>The room a `join` without a code asks for. All checks come first, so a refused join leaves no room behind.</summary>
        private RoomHost Create(Join join, out Reject refusal)
        {
            refusal = null;
            if (!versions.Matches(join.Versions)) { refusal = new Reject(RejectReason.VersionMismatch, null, versions); return null; }
            // A new room has no seat to return to.
            if (join.SeatId != null || join.SeatKey != null) { refusal = new Reject(RejectReason.NotYourSeat); return null; }
            lock (opening)
            {
                if (rooms.Count >= parts.Options.MaxRooms) { refusal = new Reject(RejectReason.RoomFull, "too many rooms"); return null; }
                string code;
                do code = RandomNumberGenerator.GetString(CodeLetters, CodeLength); while (rooms.ContainsKey(code));
                var setup = RoomSetup.FromJoin(join, code, track, out string wrong);
                if (setup == null) { refusal = new Reject(RejectReason.BadMessage, wrong); return null; }
                return Open(setup, new RaceRoom(setup), Stopwatch.GetTimestamp());
            }
        }

        /// <summary>
        /// Adds a room without running it. Tests and measurements inside the process use this for any circuit and rotation;
        /// no message or option reaches it.
        /// </summary>
        internal RoomHost Open(RoomSetup setup, RaceRoom room, long now)
        {
            var host = new RoomHost(setup.Code, room, now, parts, over => rooms.TryRemove(over.Code, out _));
            if (!rooms.TryAdd(setup.Code, host)) throw new InvalidOperationException("The room code is taken.");
            Interlocked.Increment(ref parts.Stats.RoomsOpened);
            parts.Log.Event("room-opened", ("seats", setup.Seats), ("laps", setup.Laps));
            return host;
        }
    }
}
