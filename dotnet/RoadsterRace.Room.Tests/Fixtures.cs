using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;
using RoadsterRace.Server;

namespace RoadsterRace.Room.Tests
{
    /// <summary>The recorded files these tests compare with, read from the repository's fixtures folder.</summary>
    internal static class Fixtures
    {
        public static readonly string Root = FindRoot();
        private static readonly Lazy<Dictionary<string, TrackDefinition>> LoadedTracks = new Lazy<Dictionary<string, TrackDefinition>>(LoadTracks);

        /// <summary>The published circuits, shared read-only by every room, as a server does.</summary>
        public static IReadOnlyDictionary<string, TrackDefinition> Tracks => LoadedTracks.Value;
        public static TrackDefinition Newport => Tracks[RoomSetup.LiveCircuit];

        private static string FindRoot()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
                if (Directory.Exists(Path.Combine(dir.FullName, "fixtures", "net", "corpus-u2"))) return Path.Combine(dir.FullName, "fixtures");
            throw new DirectoryNotFoundException("fixtures/net/corpus-u2 not found above " + AppContext.BaseDirectory);
        }

        public static JsonNode Json(params string[] path)
        {
            string file = Path.Combine(path.Prepend(Root).ToArray());
            if (!file.EndsWith(".gz", StringComparison.Ordinal)) return JsonNode.Parse(File.ReadAllText(file));
            using var stream = File.OpenRead(file);
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            return JsonNode.Parse(gzip);
        }

        private static Dictionary<string, TrackDefinition> LoadTracks()
        {
            var checksums = Json("net", "corpus-u2", "index.json")["trackChecksums"].AsObject().ToDictionary(e => e.Key, e => (string)e.Value);
            string Read(string name) => File.ReadAllText(Path.Combine(Root, "reference", "tracks", name));
            return TrackCatalog.Load(Read("index.json"), checksums, Read).Circuits.ToDictionary(c => c.Definition.Id, c => c.Definition);
        }

        /// <summary>A race that nobody else uses, compiled from lines in their wire form.</summary>
        public static LocalRace Scratch(string circuit, IReadOnlyList<string> lines, int laps, int gridRotation)
        {
            var track = Tracks[circuit];
            var compiler = new RouteCompiler(track);
            var routes = lines.Select(line => compiler.Compile(DrawnLine.Decode(line, out _)).Route).ToArray();
            return new LocalRace(routes, track, new TrackQueries(track), laps, gridRotation);
        }
    }

    /// <summary>A race of fixtures/net/corpus-u2, with its lines cut to what a `line` message carries.</summary>
    internal sealed class RecordedRace
    {
        public string Id, Circuit, Hashes;
        public int Laps, GridRotation;
        public long Ticks;
        public string[] Lines;
        public List<(long Tick, int Seat, Ability Ability)> Presses;
        public double[] FinishTimes;

        public static string[] Ids() => Fixtures.Json("net", "corpus-u2", "index.json")["list"].AsArray().Select(e => (string)e["id"]).ToArray();

        public static RecordedRace Load(string id) => LoadFile(Path.Combine(Fixtures.Root, "net", "corpus-u2", id + ".json.gz"));

        /// <summary>A file in the same format, such as the six-lap races of tools/duel-audit/measure-net-sizes.mjs.</summary>
        public static RecordedRace LoadFile(string path)
        {
            var root = Fixtures.Json(path);
            return new RecordedRace
            {
                Id = (string)root["id"], Circuit = (string)root["circuit"], Hashes = (string)root["hashes"], Laps = (int)root["laps"],
                GridRotation = (int)root["gridRotation"], Ticks = (long)root["ticks"],
                Lines = root["lines"].AsArray().Select(line => DrawnLine.Encode(line.AsArray()
                    .Select(p => new DrawSample(new TrackPoint((double)p["x"], (double)p["z"]), (double)p["time"])).ToArray())).ToArray(),
                Presses = root["presses"].AsArray().Select(p => ((long)p["tick"], (int)p["seat"], Wire.Ability((string)p["ability"]))).ToList(),
                FinishTimes = root["summary"]["finishTimes"]?.AsArray().Select(f => (double)f).ToArray(),
            };
        }

        public string Hash(long tick) => Hashes.Substring((int)tick * 16, 16);
    }

    /// <summary>Messages through the server's own JSON reader and writer, so every comparison with a recording checks those too.</summary>
    internal static class Wire
    {
        public static Ability Ability(string name) => name == "hop" ? Room.Ability.Hop : name == "thrust" ? Room.Ability.Thrust : throw new FormatException(name);

        public static ClientMessage Read(JsonNode m)
        {
            var message = ClientMessageReader.Read(JsonSerializer.SerializeToUtf8Bytes(m), VersionSet.Of(Fixtures.Newport), out var problem);
            return problem == null ? message : throw new FormatException(problem.Detail);
        }

        public static JsonNode Write(ServerMessage message) => JsonNode.Parse(ServerMessageWriter.Write(message));
    }

    /// <summary>One room and the sockets of its players, driven boundary by boundary.</summary>
    internal sealed class Table
    {
        public readonly RaceRoom Room;
        private readonly TrackDefinition track;
        private readonly List<RoomInput> next = new List<RoomInput>();
        /// <summary>What the last boundary sent and closed.</summary>
        public RoomOutput Last = new RoomOutput();
        /// <summary>Line jobs are handed back at the boundary after the one that asked for them, unless a test keeps them.</summary>
        public bool HoldJobs;
        public readonly List<LineJob> Held = new List<LineJob>();
        /// <summary>The newest welcome on each connection.</summary>
        public readonly Dictionary<int, Welcome> Welcomes = new Dictionary<int, Welcome>();

        public Table(RaceRoom room, TrackDefinition track) { Room = room; this.track = track; }

        public Table Send(int connection, ClientMessage message) { next.Add(RoomInput.Received(connection, message)); return this; }
        public Table Drop(int connection) { next.Add(RoomInput.Dropped(connection)); return this; }
        public Table Return(LineJob job) { job.Run(); next.Add(RoomInput.Checked(job)); return this; }
        public Table Join(int connection, Welcome identity = null, VersionSet versions = null) =>
            Send(connection, new Join(versions ?? VersionSet.Of(track), "room", "Ana", "ember", seatId: identity?.SeatId, seatKey: identity?.SeatKey));

        public RoomOutput Advance()
        {
            var batch = next.ToArray();
            next.Clear();
            Last = Room.Advance(batch);
            foreach (var sent in Last.Sent) if (sent.Message is Welcome w) Welcomes[sent.Connection] = w;
            foreach (var job in Last.Jobs) { if (HoldJobs) Held.Add(job); else Return(job); }
            return Last;
        }

        public IEnumerable<ServerMessage> To(int connection) => Last.Sent.Where(s => s.Connection == connection).Select(s => s.Message);

        /// <summary>Joins connections 1 to n, sends their lines and stops at the boundary that sent `start`.</summary>
        public Table StartRace(IReadOnlyList<string> lines)
        {
            for (int i = 0; i < lines.Count; i++) Join(i + 1);
            Advance();
            for (int i = 0; i < lines.Count; i++) Send(i + 1, new Line(1, i, lines[i]));
            Advance();
            Advance();
            return this;
        }
    }
}
