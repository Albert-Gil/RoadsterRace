using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using Xunit;
using Xunit.Abstractions;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;

namespace RoadsterRace.Core.Tests
{
    // NET-02.5.3: Solo parity. Every race of fixtures/net/solo-u2 (one human plus three CPU drivers, contact v3 with the
    // 3 s ghost, Q173 A) is replayed from its header and human line only: the CPU routes come from ComputerPlanner, and
    // the CPU decisions from ComputerController, called each tick after the human presses and before the step (Q180 A).
    // Each race must match every tick hash, its CPU route digests, every CPU press in order, its stored snapshots field by
    // field, every finish time bit for bit and its event counts.
    public sealed class SoloReplayTests
    {
        private readonly ITestOutputHelper output;
        public SoloReplayTests(ITestOutputHelper output) => this.output = output;

        internal sealed class Recorded
        {
            public string Id, Circuit, Hashes;
            public Difficulty Difficulty;
            public int Seed, Laps, GridRotation;
            public double Ticks;
            public DrawSample[] Line;
            public string[] Digests;
            public List<RecordedPress> HumanPresses = new List<RecordedPress>();
            public List<(double Tick, int Seat, string Ability)> ComputerPresses = new List<(double, int, string)>();
            public List<(double Tick, RaceSnapshot State)> Snapshots = new List<(double, RaceSnapshot)>();
            public double?[] FinishTimes;
            public int Contacts, Recoveries, HazardCrashes, Hops, Thrusts;
        }

        internal static string[] Races()
        {
            using var index = JsonDocument.Parse(RouteCompilerTests.Read("solo-u2", "index.json"));
            return index.RootElement.GetProperty("list").EnumerateArray().Select(e => e.GetProperty("id").GetString()).ToArray();
        }

        internal static Recorded Load(string id)
        {
            using var doc = ComputerTests.Gz("solo-u2", id + ".json.gz");
            var root = doc.RootElement;
            var versions = root.GetProperty("versions");
            Assert.Equal(VehicleRules.Version, versions.GetProperty("rules").GetInt32());
            Assert.Equal(RouteCompiler.CompilerVersion, versions.GetProperty("compiler").GetInt32());
            Assert.Equal(ContactRules.Version, versions.GetProperty("contact").GetInt32());
            Assert.Equal(DriverProfiles.ComputerVersion, versions.GetProperty("computer").GetInt32());
            Assert.Equal(StateHash.Version, versions.GetProperty("stateHash").GetInt32());
            Assert.Equal("solo-race", root.GetProperty("kind").GetString());
            double? Optional(JsonElement e, string name) =>
                e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? ComputerTests.Number(v) : (double?)null;
            var r = new Recorded
            {
                Id = root.GetProperty("id").GetString(), Circuit = root.GetProperty("circuit").GetString(),
                Difficulty = DriverProfiles.Parse(root.GetProperty("difficulty").GetString()), Seed = root.GetProperty("seed").GetInt32(),
                Laps = root.GetProperty("laps").GetInt32(), GridRotation = root.GetProperty("gridRotation").GetInt32(),
                Ticks = root.GetProperty("ticks").GetDouble(), Hashes = root.GetProperty("hashes").GetString(),
                Line = root.GetProperty("line").EnumerateArray().Select(e => new DrawSample(new TrackPoint(ComputerTests.Number(e.GetProperty("x")),
                    ComputerTests.Number(e.GetProperty("z")), Optional(e, "y"),
                    e.TryGetProperty("sectionId", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null,
                    Optional(e, "courseProgress")), ComputerTests.Number(e.GetProperty("time")), Optional(e, "inputTime"))).ToArray(),
            };
            var routes = root.GetProperty("routes").EnumerateArray().ToList();
            Assert.Equal(new[] { "human", "computer", "computer", "computer" }, routes.Select(e => e.GetProperty("controller").GetString()));
            r.Digests = routes.Select(e => e.GetProperty("digest").GetString()).ToArray();
            foreach (var p in root.GetProperty("presses").EnumerateArray())
            {
                double tick = p.GetProperty("tick").GetDouble();
                int seat = p.GetProperty("seat").GetInt32();
                string ability = p.GetProperty("ability").GetString();
                if (p.GetProperty("source").GetString() == "human") r.HumanPresses.Add(new RecordedPress(tick, ability, seat));
                else r.ComputerPresses.Add((tick, seat, ability));
            }
            foreach (var s in root.GetProperty("snapshots").EnumerateArray())
                r.Snapshots.Add((s.GetProperty("tick").GetDouble(), RaceReplayTests.DecodeSnapshot(s.GetProperty("state"))));
            var summary = root.GetProperty("summary");
            r.FinishTimes = summary.GetProperty("finishTimes").EnumerateArray()
                .Select(f => f.ValueKind == JsonValueKind.Null ? (double?)null : f.GetDouble()).ToArray();
            r.Contacts = summary.GetProperty("contacts").GetInt32();
            r.Recoveries = summary.GetProperty("recoveries").GetInt32();
            r.HazardCrashes = summary.GetProperty("hazardCrashes").GetInt32();
            r.Hops = summary.GetProperty("hops").GetInt32();
            r.Thrusts = summary.GetProperty("thrusts").GetInt32();
            Assert.Equal(r.ComputerPresses.Count, summary.GetProperty("computerPresses").GetInt32());
            Assert.Equal(16 * (r.Ticks + 1), r.Hashes.Length);
            return r;
        }

        /// <summary>routeDigest in tools/duel-audit/net-solo.ts: SHA-256 of the route header and points as little-endian binary.</summary>
        internal static string RouteDigest(CompiledRoute route)
        {
            using var bytes = new MemoryStream();
            using var writer = new BinaryWriter(bytes);
            // JavaScript writes NaN as 0x7ff8000000000000; .NET's double.NaN carries the sign bit, so write the bits.
            void Number(double? x) => writer.Write(x.HasValue ? BitConverter.DoubleToInt64Bits(x.Value) : 0x7ff8000000000000L);
            void Text(string t)
            {
                if (t == null) { Number(-1); return; }
                byte[] b = Encoding.UTF8.GetBytes(t);
                Number(b.Length);
                writer.Write(b);
            }
            Number(route.Version); Number(route.TrackVersion); Number(route.Length); Number(route.Points.Count);
            foreach (var p in route.Points)
            {
                Number(p.Point.X); Number(p.Point.Z); Number(p.Point.Y); Number(p.Point.CourseProgress);
                Number(p.Distance); Number(p.DesiredSpeed); Number(p.Curvature);
                Text(p.Point.SectionId);
            }
            writer.Flush();
            return Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray()));
        }

        /// <summary>The four routes (the human line compiled, then ComputerPlanner for opponents 0-2) and the race.</summary>
        internal static (LocalRace Race, CompiledRoute[] Routes) Build(Recorded r, Dictionary<string, G.Circuit> circuits)
        {
            var circuit = circuits[r.Circuit];
            var human = circuit.Compiler.Compile(r.Line);
            Assert.True(human.Ok, $"{r.Id} human line {human.Message}");
            var routes = new[] { human.Route }.Concat(Enumerable.Range(0, 3)
                .Select(i => ComputerPlanner.Plan(circuit.Compiler, r.Difficulty, i, r.Seed))).ToArray();
            return (new LocalRace(routes, circuit.Track, circuit.Queries, r.Laps, r.GridRotation), routes);
        }

        /// <summary>The per-tick CPU step for a replay, logging every press the controller issues with its tick.</summary>
        internal static Action ComputerStep(LocalRace race, List<(double Tick, int Seat, string Ability)> log)
        {
            var controller = new ComputerController(race);
            var pressed = new List<(int Seat, string Ability)>();
            return () =>
            {
                pressed.Clear();
                controller.Step(pressed);
                foreach (var (seat, ability) in pressed) log.Add((race.Tick, seat, ability));
            };
        }

        [Fact]
        public void MatchesEveryTickCpuPressAndRouteOfTheSoloRaces()
        {
            var circuits = G.Circuits();
            var ids = Races();
            double totalTicks = 0;
            int contacts = 0, recoveries = 0, hops = 0, thrusts = 0, cpuPresses = 0, cpuHops = 0;
            var failures = new List<string>();
            foreach (string id in ids)
            {
                var r = Load(id);
                var (race, routes) = Build(r, circuits);
                var digests = routes.Select(RouteDigest).ToArray();
                if (!digests.SequenceEqual(r.Digests))
                {
                    failures.Add($"{id}: route digests differ at seats " +
                        string.Join(",", Enumerable.Range(0, 4).Where(i => digests[i] != r.Digests[i])));
                    continue;
                }
                var log = new List<(double Tick, int Seat, string Ability)>();
                var result = FirstDivergence.ReplayFullRace(race, r.Hashes, r.HumanPresses, r.Ticks, ComputerStep(race, log));
                if (!result.Matches) { failures.Add(result.Incomplete ?? RaceReplayTests.Report(id, result.Divergence)); continue; }
                if (!log.SequenceEqual(r.ComputerPresses))
                {
                    int at = Enumerable.Range(0, Math.Min(log.Count, r.ComputerPresses.Count)).FirstOrDefault(i => log[i] != r.ComputerPresses[i]);
                    failures.Add($"{id}: CPU presses differ ({log.Count} vs {r.ComputerPresses.Count} recorded, first at {at})");
                    continue;
                }
                for (int seat = 0; seat < race.Cars.Count; seat++)
                {
                    double? expected = r.FinishTimes[seat], actual = race.Cars[seat].State.FinishTime;
                    Assert.True(expected.HasValue && actual.HasValue && ComputerTests.Same(expected.Value, actual.Value), $"{id} seat {seat} finish time");
                }
                int Count(string type) => result.Events.Count(e => e.Type == type);
                int crashes = result.Events.Count(e => e.Type == "recovery" && (e.Penalty ?? 0) > 0);
                Assert.Equal((r.Contacts, r.Recoveries, r.HazardCrashes, r.Hops, r.Thrusts),
                    (Count("car-impact"), Count("recovery"), crashes, Count("hop"), Count("thrust")));
                Assert.Equal(r.Laps * race.Cars.Count, Count("finish") + Count("lap"));
                totalTicks += r.Ticks;
                contacts += Count("car-impact"); recoveries += Count("recovery"); hops += Count("hop"); thrusts += Count("thrust");
                cpuPresses += log.Count;
                cpuHops += log.Count(p => p.Ability == "hop");
                output.WriteLine($"{id}: {r.Ticks} ticks, {log.Count} CPU presses, {Count("car-impact")} impacts, {Count("recovery")} recoveries");
            }
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.Equal(34, ids.Length);
            output.WriteLine($"{ids.Length} races, {totalTicks} ticks, {contacts} impacts, {recoveries} recoveries, {hops} Hops, {thrusts} Thrusts, " +
                $"{cpuPresses} CPU presses ({cpuHops} Hops), {3 * ids.Length} CPU routes");
        }

        [Fact]
        public void MatchesTheControllerDecisionsInTheMultiCarCorpusTraffic()
        {
            // controller.mjs: every seat's Hop, Thrust and pace-limit decision at every tick of the 36 multi-car corpus-2
            // races, asked before the tick's recorded presses; the races themselves run as recorded.
            var circuits = G.Circuits();
            using var vectors = ComputerTests.Gz("controller.json.gz");
            var failures = new List<string>();
            int decisions = 0, hops = 0, trafficLimits = 0;
            foreach (var expected in vectors.RootElement.GetProperty("races").EnumerateArray())
            {
                string id = expected.GetProperty("id").GetString();
                var r = MultiCarReplayTests.Load(id);
                var race = MultiCarReplayTests.Build(r, circuits);
                var controller = new ComputerController(race);
                var presses = r.Presses.ToLookup(p => p.Tick);
                var hop = new StringBuilder();
                var thrust = new StringBuilder();
                int finite = 0, traffic = 0;
                using var pace = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[8];
                bool sameRace = race.Hash() == r.Hashes.Substring(0, 16);
                while (sameRace && !race.Finished && race.Tick < r.Ticks)
                {
                    for (int seat = 0; seat < race.Cars.Count; seat++)
                    {
                        hop.Append(controller.ShouldHop(seat) ? '1' : '0');
                        thrust.Append(controller.ShouldThrust(seat) ? '1' : '0');
                        double limit = controller.PaceLimit(seat);
                        System.Buffers.Binary.BinaryPrimitives.WriteDoubleLittleEndian(buffer, limit);
                        pace.AppendData(buffer);
                        if (double.IsFinite(limit)) finite++;
                        if (controller.Traffic(seat).HasValue && race.Cars[seat].State.Movement == "grounded") traffic++;
                    }
                    foreach (var p in presses[race.Tick]) { if (p.Ability == "hop") race.PressHop(p.Seat); else race.PressThrust(p.Seat); }
                    race.Step();
                    race.DrainEvents();
                    sameRace = race.Hash() == r.Hashes.Substring((int)race.Tick * 16, 16);
                }
                if (!sameRace) { failures.Add($"{id}: the race diverged at tick {race.Tick}"); continue; }
                string Mismatch(string name, string actual, string stored)
                {
                    if (actual == stored) return null;
                    int at = Enumerable.Range(0, Math.Min(actual.Length, stored.Length)).FirstOrDefault(i => actual[i] != stored[i]);
                    return $"{id}: {name} decision {at / race.Cars.Count} (tick) seat {at % race.Cars.Count}";
                }
                var problems = new[]
                {
                    Mismatch("hop", hop.ToString(), expected.GetProperty("hop").GetString()),
                    Mismatch("thrust", thrust.ToString(), expected.GetProperty("thrust").GetString()),
                    Convert.ToHexStringLower(pace.GetHashAndReset()) == expected.GetProperty("pace").GetString() ? null : $"{id}: pace limits",
                    finite == expected.GetProperty("finite").GetInt32() && traffic == expected.GetProperty("traffic").GetInt32() ? null : $"{id}: pace counts",
                }.Where(p => p != null);
                failures.AddRange(problems);
                decisions += hop.Length;
                hops += hop.ToString().Count(c => c == '1');
                trafficLimits += traffic;
            }
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.Equal(36, vectors.RootElement.GetProperty("races").GetArrayLength());
            output.WriteLine($"{decisions} seat-ticks: Hop, Thrust and pace limit each; {hops} Hop decisions, {trafficLimits} traffic limits");
        }

        [Fact]
        public void MatchesTheSyntheticHopPredictions()
        {
            // controller.mjs "hop": a slower car 9.9 m ahead on each circuit's opponent-0 CPU line, past the ghost.
            var circuits = G.Circuits();
            using var vectors = ComputerTests.Gz("controller.json.gz");
            var failures = new List<string>();
            int decisions = 0, yes = 0;
            foreach (var expected in vectors.RootElement.GetProperty("hop").EnumerateArray())
            {
                var circuit = circuits[expected.GetProperty("circuit").GetString()];
                var difficulty = DriverProfiles.Parse(expected.GetProperty("difficulty").GetString());
                var route = ComputerPlanner.Plan(circuit.Compiler, difficulty, 0, 20261213);
                var race = new LocalRace(new[] { route, route }, circuit.Track, circuit.Queries, 1, 0);
                var snapshot = race.Snapshot();
                snapshot.Tick = 600;
                race.Restore(snapshot);
                var controller = new ComputerController(race);
                void Place(RaceState state, double distance, double speed)
                {
                    var p = RouteSampler.Sample(route, distance);
                    state.Position = new StatePoint { X = p.Point.X, Z = p.Point.Z };
                    state.Heading = p.Heading;
                    state.Velocity = new StatePoint { X = Determinism.SharedMath.Sin(p.Heading) * speed, Z = Determinism.SharedMath.Cos(p.Heading) * speed };
                    state.Speed = speed;
                    state.Distance = distance;
                    state.Movement = "grounded";
                    state.Elevation = circuit.Queries.GroundHeight(new TrackPoint(p.Point.X, p.Point.Z));
                }
                var bits = new StringBuilder();
                foreach (double speed in new double[] { 14, 24, 34 })
                    for (double d = 0; d < route.Length; d += 8)
                    {
                        Place(race.Cars[0].State, d, speed);
                        Place(race.Cars[1].State, d + 9.9, speed - 2);
                        bits.Append(controller.ShouldHop(0) ? '1' : '0');
                    }
                string stored = expected.GetProperty("bits").GetString(), actual = bits.ToString();
                if (actual != stored)
                {
                    int at = Enumerable.Range(0, Math.Min(actual.Length, stored.Length)).FirstOrDefault(i => actual[i] != stored[i]);
                    failures.Add($"{circuit.Track.Id}/{difficulty}: Hop decision {at} of {stored.Length} (C# {actual.Length})");
                }
                decisions += stored.Length;
                yes += stored.Count(c => c == '1');
            }
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.Equal(30, vectors.RootElement.GetProperty("hop").GetArrayLength());
            output.WriteLine($"{decisions} synthetic Hop predictions ({yes} Hop)");
        }

        [Fact]
        public void MatchesEveryStoredSoloSnapshotFieldByField()
        {
            var circuits = G.Circuits();
            int compared = 0;
            foreach (string id in Races())
            {
                var r = Load(id);
                var (race, _) = Build(r, circuits);
                var computers = ComputerStep(race, new List<(double, int, string)>());
                var presses = r.HumanPresses.ToLookup(p => p.Tick);
                foreach (var (tick, stored) in r.Snapshots)
                {
                    while (!race.Finished && race.Tick < tick)
                    {
                        foreach (var p in presses[race.Tick]) { if (p.Ability == "hop") race.PressHop(p.Seat); else race.PressThrust(p.Seat); }
                        computers();
                        race.Step();
                    }
                    Assert.Equal(tick, race.Tick);
                    var differences = SnapshotDiff.Compare(stored, race.Snapshot());
                    Assert.True(differences.Count == 0, $"{id} tick {tick}: " + string.Join("; ", differences.Take(8)));
                    compared++;
                }
            }
            output.WriteLine($"{compared} snapshots");
        }
    }
}
