using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Room;

namespace RoadsterRace.Bots
{
    /// <summary>A recorded race: the lines and presses the bots play, and the hashes to compare with.</summary>
    internal sealed class Recording
    {
        public string Id, Circuit, Hashes;
        public int Laps, GridRotation;
        public string[] Lines;
        public (long Tick, Ability Ability)[][] Presses;
        public long Ticks => Hashes.Length / 16 - 1;
        public string Hash(long tick) => Hashes.Substring((int)tick * 16, 16);
    }

    /// <summary>Newport Island and its races from fixtures/net/corpus-u2, and on request the other circuits and races.</summary>
    internal sealed class Recordings
    {
        private string corpus;
        public IReadOnlyDictionary<string, TrackDefinition> Tracks { get; private set; }
        public TrackDefinition Track => Tracks[RoomSetup.LiveCircuit];
        public IReadOnlyList<Recording> Races { get; private set; }

        /// <param name="folder">A folder inside the repository.</param>
        public static Recordings Load(string folder)
        {
            var root = new DirectoryInfo(folder);
            while (root != null && !Directory.Exists(Path.Combine(root.FullName, "fixtures", "net", "corpus-u2"))) root = root.Parent;
            if (root == null) throw new DirectoryNotFoundException("fixtures/net/corpus-u2 not found above " + folder);
            string corpus = Path.Combine(root.FullName, "fixtures", "net", "corpus-u2"), tracks = Path.Combine(root.FullName, "fixtures", "reference", "tracks");
            using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(corpus, "index.json")));
            var checksums = index.RootElement.GetProperty("trackChecksums").EnumerateObject().ToDictionary(e => e.Name, e => e.Value.GetString());
            string Read(string file) => File.ReadAllText(Path.Combine(tracks, file));
            var ids = index.RootElement.GetProperty("list").EnumerateArray().Select(e => e.GetProperty("id").GetString());
            return new Recordings
            {
                corpus = corpus,
                Tracks = TrackCatalog.Load(Read("index.json"), checksums, Read).Circuits.ToDictionary(c => c.Definition.Id, c => c.Definition),
                Races = ids.Where(id => id.StartsWith(RoomSetup.LiveCircuit + "-", StringComparison.Ordinal)).Select(id => LoadRace(Path.Combine(corpus, id + ".json.gz"))).ToArray(),
            };
        }

        /// <param name="race">An ID of fixtures/net/corpus-u2, or a file in the same format (tools/duel-audit/measure-net-sizes.mjs).</param>
        public Recording Race(string race) => LoadRace(race.EndsWith(".json.gz", StringComparison.Ordinal) ? race : Path.Combine(corpus, race + ".json.gz"));

        private static Recording LoadRace(string path)
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var document = JsonDocument.Parse(gzip);
            var race = document.RootElement;
            var lines = race.GetProperty("lines").EnumerateArray().Select(line => DrawnLine.Encode(line.EnumerateArray()
                .Select(p => new DrawSample(new TrackPoint(p.GetProperty("x").GetDouble(), p.GetProperty("z").GetDouble()), p.GetProperty("time").GetDouble())).ToArray())).ToArray();
            var presses = race.GetProperty("presses").EnumerateArray().Select(p => (Seat: p.GetProperty("seat").GetInt32(), Tick: p.GetProperty("tick").GetInt64(),
                Ability: p.GetProperty("ability").GetString() == "hop" ? Ability.Hop : Ability.Thrust)).ToArray();
            return new Recording
            {
                Id = race.GetProperty("id").GetString(), Circuit = race.GetProperty("circuit").GetString(), Hashes = race.GetProperty("hashes").GetString(), Laps = race.GetProperty("laps").GetInt32(), GridRotation = race.GetProperty("gridRotation").GetInt32(),
                Lines = lines, Presses = lines.Select((_, seat) => presses.Where(p => p.Seat == seat).Select(p => (p.Tick, p.Ability)).ToArray()).ToArray(),
            };
        }
    }
}
