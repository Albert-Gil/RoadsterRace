using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Vehicle;
using RoadsterRace.Game.Progression;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Game.Tests
{
    /// <summary>U3.5.1.1: the medals of a race that is really played, stored only when nobody is racing.</summary>
    public sealed class RaceMedalsTests : IDisposable
    {
        private const double Frame = 1 / 60.0;
        private readonly string _path = Path.Combine(Path.GetTempPath(), "roadster-medals-" + Guid.NewGuid().ToString("N"));
        private readonly ITestOutputHelper _output;

        public RaceMedalsTests(ITestOutputHelper output) => _output = output;

        public void Dispose()
        {
            if (Directory.Exists(_path)) Directory.Delete(_path, true);
        }

        private MedalStore Store() => new MedalStore(new SaveFolder(_path));
        private string[] Files() => Directory.Exists(_path) ? Directory.GetFiles(_path) : new string[0];

        private static IEnumerable<(RaceScript Script, ScriptedRace Race)> Races(Func<ScriptedRace, bool> wanted) =>
            RaceSessionTests.Packs().Select(RaceSessionTests.Pack).SelectMany(s => s.Races.Where(wanted).Select(r => (s, r)));

        private static RaceSession Session(RacePlan plan, ScriptedRace race)
        {
            var session = new RaceSession(plan);
            foreach (var press in race.Presses.Where(p => p.Seat < plan.Humans))
                session.Press((int)press.Tick, press.Seat, press.Ability == "hop" ? Ability.Hop : Ability.Thrust);
            return session;
        }

        private static RacePlan Laps(RacePlan one, int laps) => new RacePlan(one.Track, one.Queries, one.Routes, one.Humans, laps, one.GridRotation);

        /// <summary>Every stored Solo Race and every one of several people: the medals are what the race's own events and places say.</summary>
        [Fact]
        public void AStoredRaceGivesTheMedalsThatItsPeopleEarned()
        {
            int clean = 0, dirty = 0, cpuOnly = 0, won = 0, wonOnEasy = 0, races = 0;
            foreach (var (script, race) in Races(r => r.Cars > 1))
            {
                races++;
                var plan = RaceSessionTests.Plan(script, race);
                var session = Session(plan, race);
                var mode = race.Difficulty.HasValue ? GameMode.SoloRace : GameMode.Multiplayer;
                var medals = new RaceMedals(session, Store(), mode, race.Difficulty);
                bool mine = false, cpu = false;
                session.Happened += e =>
                {
                    if (!(e.Event.Lap is LapSummary lap) || lap.BarrierContacts + lap.CarContacts + lap.Recoveries > 0) return;
                    if (e.Player < plan.Humans) mine = true; else cpu = true;
                };
                while (session.Phase != RacePhase.Results) session.Advance(Frame);
                Assert.Empty(Files());
                medals.Save();

                bool first = session.Standings.Standings().Single(s => s.Player == 0).Rank == 1;
                var expected = Medals.Finish;
                if (mine) expected |= Medals.Clean;
                if (first && mode == GameMode.SoloRace && race.Difficulty != Difficulty.Easy) expected |= Medals.Rival;
                Assert.Equal((race.Id, expected), (race.Id, Store().Collection.Of(plan.Track.Id)));
                Assert.Equal(mine, medals.CleanLap);
                if (mine) clean++; else dirty++;
                if (cpu && !mine) cpuOnly++;
                if ((expected & Medals.Rival) != 0) won++;
                if (first && race.Difficulty == Difficulty.Easy) wonOnEasy++;
                Directory.Delete(_path, true);
            }
            _output.WriteLine($"{races} races: {clean} with a clean lap of a person, {dirty} without, {cpuOnly} where only a CPU car had one, {won} rival medals, {wonOnEasy} won on Easy");
            Assert.True(clean > 0 && dirty > 0 && cpuOnly > 0, "the races do not cover every case");
        }

        /// <summary>No stored race is won by its person, so here the person gets the line of a CPU driver, and thrust. Only a win on Normal or Hard counts.</summary>
        [Fact]
        public void AWonSoloRaceGivesTheRivalMedalExceptOnEasy()
        {
            int won = 0, lost = 0;
            foreach (var (script, race) in Races(r => r.Set == "solo-u2" && r.Difficulty.HasValue).Take(6))
            {
                var plan = RaceSessionTests.Plan(script, race);
                var routes = plan.Routes.Skip(1).Append(plan.Routes[0]).ToArray();
                var session = new RaceSession(new RacePlan(plan.Track, plan.Queries, routes, 1, 3, 0));
                var cases = new (GameMode Mode, Difficulty? Level, bool Counts)[]
                {
                    (GameMode.SoloRace, Difficulty.Easy, false), (GameMode.SoloRace, Difficulty.Normal, true), (GameMode.SoloRace, Difficulty.Hard, true), (GameMode.TimeTrial, null, false),
                };
                var all = cases.Select((c, i) => (Store: new MedalStore(new SaveFolder(Path.Combine(_path, race.Id + i))), Case: c)).ToArray();
                var medals = all.Select(m => new RaceMedals(session, m.Store, m.Case.Mode, m.Case.Level)).ToArray();
                while (session.Phase != RacePhase.Results)
                {
                    if (session.Tick % 300 == 0) session.Press(0, Ability.Thrust);
                    session.Advance(Frame);
                }
                bool first = session.Standings.Standings().Single(s => s.Player == 0).Rank == 1;
                if (first) won++; else lost++;
                for (int i = 0; i < all.Length; i++)
                {
                    medals[i].Save();
                    Assert.Equal((race.Id, i, first && all[i].Case.Counts), (race.Id, i, (all[i].Store.Collection.Of(plan.Track.Id) & Medals.Rival) != 0));
                }
            }
            _output.WriteLine($"races: {won} won, {lost} lost");
            Assert.True(won > 0 && lost > 0, $"{won} won, {lost} lost: not every case");
        }

        /// <summary>A clean lap counts at the next pause, the finish only at the finish, and nothing is written twice or while racing.</summary>
        [Fact]
        public void ACleanLapIsKeptAtAPauseAndTheFinishAtTheEnd()
        {
            var (script, race) = Races(r => r.Cars == 1 && r.Id.StartsWith("coastal-launch")).First();
            var plan = Laps(RaceSessionTests.Plan(script, race), 3);
            var session = new RaceSession(plan);
            var medals = new RaceMedals(session, Store(), GameMode.TimeTrial, null);
            string id = plan.Track.Id;
            medals.Save();
            Assert.Empty(Files());
            while (session.Race.Cars[0].State.LapTimes.Length < 1)
            {
                session.Advance(Frame);
                Assert.False(medals.CleanLap && session.Race.Cars[0].State.LapTimes.Length < 1);
            }
            Assert.True(medals.CleanLap, "the recorded line has no clean lap");
            Assert.Empty(Files());
            session.Pause();
            medals.Save();
            Assert.Equal(Medals.Clean, Store().Collection.Of(id));

            // Nothing new: the file stays as it is.
            string file = Files().Single();
            File.WriteAllText(file, "x");
            medals.Save();
            Assert.Equal("x", File.ReadAllText(file));
            File.Delete(file);

            session.Resume();
            while (session.Phase != RacePhase.Results) session.Advance(Frame);
            Assert.Empty(Files());
            medals.Save();
            Assert.Equal(Medals.Clean | Medals.Finish, Store().Collection.Of(id));
            File.WriteAllText(file, "x");
            medals.Save();
            Assert.Equal("x", File.ReadAllText(file));
        }

        /// <summary>The tutorial earns nothing, however well it is driven.</summary>
        [Fact]
        public void TheTutorialEarnsNothing()
        {
            var (script, race) = Races(r => r.Cars == 1 && r.Id.StartsWith("coastal-launch")).First();
            var session = Session(RaceSessionTests.Plan(script, race), race);
            var medals = new RaceMedals(session, Store(), GameMode.Tutorial, null);
            while (session.Phase != RacePhase.Results) session.Advance(Frame);
            medals.Save();
            Assert.Empty(Files());
        }

        /// <summary>The rule of 0 bytes while racing (Q216 A), in a race with clean laps.</summary>
        [Fact]
        public void ACleanLapAllocatesNothingWhileRacing()
        {
            var (script, race) = Races(r => r.Cars == 1 && r.Id.StartsWith("coastal-launch")).First();
            var plan = Laps(RaceSessionTests.Plan(script, race), 3);
            long bytes = 0;
            for (int pass = 0; pass < 3; pass++)
            {
                var session = new RaceSession(plan);
                var medals = new RaceMedals(session, Store(), GameMode.TimeTrial, null);
                while (session.Phase == RacePhase.Countdown) session.Advance(Frame);
                bytes = 0;
                while (session.Phase == RacePhase.Racing)
                {
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    session.Advance(Frame);
                    bytes += GC.GetAllocatedBytesForCurrentThread() - before;
                }
                Assert.True(medals.CleanLap);
            }
            Assert.Equal(0, bytes);
        }
    }
}
