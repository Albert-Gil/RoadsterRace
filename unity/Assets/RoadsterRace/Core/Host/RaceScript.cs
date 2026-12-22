using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;

namespace RoadsterRace.Core.Host
{
    /// <summary>One recorded race: the first seats drive the recorded lines with recorded presses, later seats are CPU drivers.</summary>
    public sealed class ScriptedRace
    {
        /// <summary>The fixture set the race comes from: "corpus-u2" or "solo-u2".</summary>
        public string Set { get; internal set; }
        public string Id { get; internal set; }
        /// <summary>One recorded line per human seat.</summary>
        public IReadOnlyList<IReadOnlyList<DrawSample>> Lines { get; internal set; }
        public int Cars { get; internal set; }
        /// <summary>Null for a race without CPU drivers.</summary>
        public Difficulty? Difficulty { get; internal set; }
        public int Seed { get; internal set; }
        public int Laps { get; internal set; }
        public int GridRotation { get; internal set; }
        /// <summary>The recorded length of the race in 60 Hz ticks.</summary>
        public int Ticks { get; internal set; }
        /// <summary>The human presses in recorded order, each applied before the step of its tick.</summary>
        public IReadOnlyList<RecordedPress> Presses { get; internal set; }
        /// <summary>The recorded CPU presses, to compare with the controller's; null for a race without CPU drivers.</summary>
        public IReadOnlyList<RecordedPress> ComputerPresses { get; internal set; }
        /// <summary>Recorded finish time per seat, in race seconds.</summary>
        public IReadOnlyList<double> FinishTimes { get; internal set; }
        /// <summary>Recorded state hashes at ticks 0, <see cref="RaceScript.HashEvery"/>, … and the final tick.</summary>
        public IReadOnlyList<ulong> Hashes { get; internal set; }
    }

    /// <summary>
    /// U2.2 and NET-02.3.2: one circuit and its races baked by unity/Tools/race-script.mjs. Numbers are stored as float64 bits, so the
    /// device reads exactly what was recorded. A file from other rules or another circuit contract is refused.
    /// </summary>
    public sealed class RaceScript
    {
        public TrackDefinition Track { get; private set; }
        public TrackQueries Queries { get; private set; }
        public RouteCompiler Compiler { get; private set; }
        public int HashEvery { get; private set; }
        public IReadOnlyList<ScriptedRace> Races { get; private set; }

        public static RaceScript Read(Stream stream)
        {
            using var reader = new BinaryReader(stream);
            string Text() => Encoding.UTF8.GetString(Bytes(reader, reader.ReadInt32()));
            double? Optional()
            {
                double value = reader.ReadDouble();
                return double.IsNaN(value) ? (double?)null : value;
            }
            void Version(string name, int expected)
            {
                int stored = reader.ReadInt32();
                if (stored != expected) throw new InvalidDataException($"The race script has {name} {stored}, the app {expected}.");
            }

            if (Encoding.ASCII.GetString(Bytes(reader, 4)) != "RRS2") throw new InvalidDataException("Not a race script.");
            Version("rules", VehicleRules.Version);
            Version("compiler", RouteCompiler.CompilerVersion);
            Version("contact rules", ContactRules.Version);
            Version("computer", DriverProfiles.ComputerVersion);
            Version("state hash", StateHash.Version);
            var script = new RaceScript { HashEvery = reader.ReadInt32() };
            string id = Text(), checksum = Text(), index = Text(), contract = Text();
            // Checks the contract's SHA-256 before decoding any geometry.
            var catalog = TrackCatalog.Load(index, new Dictionary<string, string> { [id] = checksum }, _ => contract);
            script.Track = catalog.Circuits[0].Definition;
            script.Queries = new TrackQueries(script.Track);
            script.Compiler = new RouteCompiler(script.Track);

            RecordedPress[] Presses()
            {
                var presses = new RecordedPress[reader.ReadInt32()];
                for (int i = 0; i < presses.Length; i++)
                {
                    int tick = reader.ReadInt32(), seat = reader.ReadByte();
                    presses[i] = new RecordedPress(tick, reader.ReadByte() == 0 ? "hop" : "thrust", seat);
                }
                return presses;
            }
            var sections = new string[reader.ReadInt32()];
            for (int i = 0; i < sections.Length; i++) sections[i] = Text();
            var lines = new DrawSample[reader.ReadInt32()][];
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = new DrawSample[reader.ReadInt32()];
                for (int j = 0; j < lines[i].Length; j++)
                {
                    double x = reader.ReadDouble(), z = reader.ReadDouble();
                    double? y = Optional(), progress = Optional();
                    double time = reader.ReadDouble();
                    int section = reader.ReadInt32();
                    lines[i][j] = new DrawSample(new TrackPoint(x, z, y, section < 0 ? null : sections[section], progress), time);
                }
            }
            var races = new ScriptedRace[reader.ReadInt32()];
            for (int i = 0; i < races.Length; i++)
            {
                var race = races[i] = new ScriptedRace { Set = Text(), Id = Text() };
                var own = new IReadOnlyList<DrawSample>[reader.ReadInt32()];
                for (int j = 0; j < own.Length; j++) own[j] = lines[reader.ReadInt32()];
                race.Lines = own;
                race.Cars = reader.ReadInt32();
                string difficulty = Text();
                if (difficulty.Length > 0) race.Difficulty = DriverProfiles.Parse(difficulty);
                race.Seed = reader.ReadInt32();
                race.Laps = reader.ReadInt32();
                race.GridRotation = reader.ReadInt32();
                race.Ticks = reader.ReadInt32();
                race.Presses = Presses();
                if (race.Difficulty.HasValue) race.ComputerPresses = Presses();
                var times = new double[race.Cars];
                for (int j = 0; j < times.Length; j++) times[j] = reader.ReadDouble();
                race.FinishTimes = times;
                var hashes = new ulong[reader.ReadInt32()];
                for (int j = 0; j < hashes.Length; j++) hashes[j] = reader.ReadUInt64();
                race.Hashes = hashes;
            }
            script.Races = races;
            return script;
        }

        private static byte[] Bytes(BinaryReader reader, int count)
        {
            byte[] bytes = reader.ReadBytes(count);
            if (bytes.Length != count) throw new EndOfStreamException("The race script is truncated.");
            return bytes;
        }
    }
}
