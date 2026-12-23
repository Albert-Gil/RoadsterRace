using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using Xunit;
using Xunit.Abstractions;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;

namespace RoadsterRace.Core.Tests
{
    // NET-02.2c.1: standings, shared ranks, lap times and finish times against fixtures/net/rules-u2/standings.json.gz,
    // which tools/duel-audit/record-rules-u2.mjs builds from LocalRace.standings() under the Q146 twin: every tick of the
    // 80 U2 races (10 single-car, 36 multi-car, 34 Solo) and hand-built and seeded tie cases.
    public sealed class RulesStandingsTests
    {
        private readonly ITestOutputHelper output;
        public RulesStandingsTests(ITestOutputHelper output) => this.output = output;

        private static double? Optional(JsonElement e, string name) =>
            e.GetProperty(name).ValueKind == JsonValueKind.Null ? (double?)null : e.GetProperty(name).GetDouble();

        private static long Bits(double? value) => value.HasValue ? BitConverter.DoubleToInt64Bits(value.Value) : 0x7ff8000000000000L;

        private static string Row(int player, int rank, bool finished, double? finishTime, double progress) =>
            $"p{player} #{rank} {(finished ? "finished" : "racing")} t={Bits(finishTime):x16} d={Bits(progress):x16}";

        private static string[] Expected(JsonElement standings) => standings.EnumerateArray().Select(e => Row(
            e.GetProperty("player").GetInt32(), e.GetProperty("rank").GetInt32(), e.GetProperty("finished").GetBoolean(),
            Optional(e, "finishTime"), e.GetProperty("progress").GetDouble())).ToArray();

        private static string[] Actual(Standing[] standings) =>
            standings.Select(s => Row(s.Player, s.Rank, s.Finished, s.FinishTime, s.Progress)).ToArray();

        /// <summary>pushStandings in tools/duel-audit/net-rules.ts, fed into FNV-1a 64.</summary>
        private static ulong Feed(ulong hash, Standing[] standings)
        {
            void Byte(int value) => hash = unchecked((hash ^ (byte)value) * 0x100000001b3UL);
            foreach (var s in standings)
            {
                Byte(s.Player); Byte(s.Rank); Byte(s.Finished ? 1 : 0);
                foreach (long bits in new[] { Bits(s.Progress), Bits(s.FinishTime) })
                    for (int shift = 0; shift < 64; shift += 8) Byte((int)(bits >> shift));
            }
            return hash;
        }

        /// <summary>Replays one recording, calling <paramref name="each"/> with the race at every tick, the last included.</summary>
        internal static LocalRace Replay(string source, string id, Dictionary<string, G.Circuit> circuits, Action<LocalRace> each)
        {
            LocalRace race;
            ReplayResult result;
            if (source == "solo-u2")
            {
                var recorded = SoloReplayTests.Load(id);
                (race, _) = SoloReplayTests.Build(recorded, circuits);
                var computers = SoloReplayTests.ComputerStep(race, new List<(double, int, string)>());
                result = FirstDivergence.ReplayFullRace(race, recorded.Hashes, recorded.HumanPresses, recorded.Ticks,
                    () => { each(race); computers(); });
            }
            else
            {
                var recorded = MultiCarReplayTests.Load(id);
                race = MultiCarReplayTests.Build(recorded, circuits);
                result = FirstDivergence.ReplayFullRace(race, recorded.Hashes, recorded.Presses, recorded.Ticks, () => each(race));
            }
            Assert.True(result.Matches, result.Incomplete ?? RaceReplayTests.Report(id, result.Divergence));
            each(race);
            return race;
        }

        [Fact]
        public void MatchesStandingsAtEveryTickAndLapTimesOfTheEightyRaces()
        {
            var circuits = G.Circuits();
            using var vectors = ComputerTests.Gz("rules-u2", "standings.json.gz");
            var races = vectors.RootElement.GetProperty("races").EnumerateArray().ToList();
            var failures = new List<string>();
            int standingsCompared = 0, sharedRanks = 0;
            foreach (var expected in races)
            {
                string id = expected.GetProperty("id").GetString();
                var samples = expected.GetProperty("samples").EnumerateArray()
                    .ToDictionary(s => s.GetProperty("tick").GetDouble(), s => Expected(s.GetProperty("standings")));
                RaceStandings rules = null;
                ulong digest = 0xcbf29ce484222325UL;
                int matchedSamples = 0;
                string first = null;
                var race = Replay(expected.GetProperty("source").GetString(), id, circuits, r =>
                {
                    rules ??= new RaceStandings(r);
                    var standings = rules.Standings();
                    digest = Feed(digest, standings);
                    standingsCompared++;
                    if (standings.Select(s => s.Rank).Distinct().Count() < standings.Length) sharedRanks++;
                    if (!samples.TryGetValue(r.Tick, out var sample)) return;
                    matchedSamples++;
                    if (first == null && !sample.SequenceEqual(Actual(standings)))
                        first = $"{id} tick {r.Tick}: {string.Join(", ", Actual(standings))} instead of {string.Join(", ", sample)}";
                });
                if (first != null) { failures.Add(first); continue; }
                Assert.Equal(samples.Count, matchedSamples);
                Assert.Equal(expected.GetProperty("ticks").GetDouble(), race.Tick);
                if (digest.ToString("x16") != expected.GetProperty("digest").GetString()) failures.Add($"{id}: a tick between samples differs");
                Assert.Equal(Expected(expected.GetProperty("final")), Actual(rules.Standings()));
                var laps = expected.GetProperty("lapTimes").EnumerateArray().ToList();
                for (int seat = 0; seat < race.Cars.Count; seat++)
                    Assert.Equal(laps[seat].EnumerateArray().Select(t => Bits(t.GetDouble())), race.Cars[seat].State.LapTimes.Select(t => Bits(t)));
            }
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.Equal(80, races.Count);
            output.WriteLine($"{races.Count} races, {standingsCompared} ticks of standings, {sharedRanks} with a shared rank");
        }

        [Fact]
        public void FillsTheCallersArrayAtEveryTickWithoutAllocating()
        {
            // AUD-01.1.6.1: what a race screen does, over a race whose cars finish at different ticks.
            RaceStandings rules = null;
            Standing[] kept = null;
            long allocated = 0;
            int ticks = 0, finishedAndRacing = 0;
            Replay("solo-u2", "solo-hard-snowy-tahoe-1l", G.Circuits(), race =>
            {
                rules ??= new RaceStandings(race);
                kept ??= new Standing[race.Cars.Count];
                if (ticks++ == 0) rules.Fill(kept);
                GC.Collect(0); // see AllocationTests: leaves this thread no open allocation block to be counted
                long before = GC.GetAllocatedBytesForCurrentThread();
                rules.Fill(kept);
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                Assert.Equal(Actual(rules.Standings()), Actual(kept));
                if (kept.Any(s => s.Finished) && kept.Any(s => !s.Finished)) finishedAndRacing++;
            });
            Assert.Equal(0, allocated);
            Assert.True(ticks > 1000 && finishedAndRacing > 0);
            Assert.Throws<ArgumentException>(() => rules.Fill(new Standing[3]));
            Assert.Throws<ArgumentException>(() => rules.Fill(new Standing[5]));
            Assert.Throws<ArgumentNullException>(() => rules.Fill(null));
        }

        [Fact]
        public void MatchesTheTieBoundaryCases()
        {
            var circuits = G.Circuits();
            using var vectors = ComputerTests.Gz("rules-u2", "standings.json.gz");
            var built = new Dictionary<string, (LocalRace Race, RaceStandings Rules)>();
            int cases = 0, shared = 0, bankerDiffers = 0;
            foreach (var c in vectors.RootElement.GetProperty("cases").EnumerateArray())
            {
                string name = c.GetProperty("name").GetString(), source = c.GetProperty("race").GetString();
                int[] lines = c.GetProperty("lines").EnumerateArray().Select(l => l.GetInt32()).ToArray();
                string key = source + ":" + string.Join(",", lines);
                if (!built.TryGetValue(key, out var pair))
                {
                    var recorded = MultiCarReplayTests.Load(source);
                    var original = recorded.Lines;
                    recorded.Lines = lines.Select(i => original[i]).ToList();
                    var race = MultiCarReplayTests.Build(recorded, circuits);
                    built[key] = pair = (race, new RaceStandings(race));
                }
                var cars = c.GetProperty("cars").EnumerateArray().ToList();
                for (int i = 0; i < cars.Count; i++)
                {
                    var state = pair.Race.Cars[i].State;
                    state.Distance = cars[i].GetProperty("distance").GetDouble();
                    state.Finished = cars[i].GetProperty("finished").GetBoolean();
                    state.FinishTime = Optional(cars[i], "finishTime");
                }
                var standings = pair.Rules.Standings();
                Assert.True(Expected(c.GetProperty("standings")).SequenceEqual(Actual(standings)),
                    $"{name}: {string.Join(", ", Actual(standings))}");
                if (standings.Select(s => s.Rank).Distinct().Count() < standings.Length) shared++;
                if (standings.Any(s => s.Finished && Math.Round(s.FinishTime.Value * 100) != RaceStandings.Hundredths(s.FinishTime.Value)))
                    bankerDiffers++;
                cases++;
            }
            // Negative control: the platform's banker's rounding must disagree somewhere in these cases.
            Assert.True(bankerDiffers > 0, "no case separates JavaScript rounding from banker's rounding");
            Assert.True(shared > 0);
            output.WriteLine($"{cases} cases, {shared} with a shared rank, {bankerDiffers} where banker's rounding differs");
        }
    }
}
