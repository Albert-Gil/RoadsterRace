using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.State;
using Xunit;

namespace RoadsterRace.Game.Tests
{
    // U3.1.3: a race prepared on the worker is the recorded race, and Restart repeats it.
    public sealed class RaceWorkerTests
    {
        private static readonly Lazy<RaceScript> Newport =
            new Lazy<RaceScript>(() => RaceSessionTests.Pack(RaceSessionTests.Packs().Single(p => p.Contains("coastal-launch"))));
        private static ScriptedRace Solo => Newport.Value.Races.First(r => r.Id == "solo-normal-coastal-launch-1l");

        private static ulong Run(RaceSession session, ScriptedRace race)
        {
            foreach (var press in race.Presses) session.Press((int)press.Tick, press.Seat, press.Ability == "hop" ? Ability.Hop : Ability.Thrust);
            while (session.Phase != RacePhase.Results) session.Advance(1 / 60.0);
            return StateHash.Compute(session.Race.Snapshot());
        }

        [Fact]
        public async Task ItBuildsTheRecordedRaceAndTheSameOneForARestart()
        {
            var race = Solo;
            using var worker = new RaceWorker();
            var line = await worker.Compile(Newport.Value.Track, race.Lines[0]);
            Assert.True(line.Ok, line.Message);
            var session = await worker.Prepare(new RaceSetup(Newport.Value.Track, line.Route)
            {
                Rivals = race.Cars - 1, Difficulty = race.Difficulty.Value, Seed = race.Seed, Laps = race.Laps, GridRotation = race.GridRotation,
            });
            Assert.Equal(1, session.Plan.Humans);
            // The places are ready with the race, on its first tick.
            var order = new Standing[race.Cars];
            session.Standings.Fill(order);
            Assert.Equal(Enumerable.Range(0, race.Cars), order.Select(s => s.Player).Order());
            Assert.Equal(race.Hashes[^1], Run(session, race));
            var again = await worker.Restart(session.Plan);
            Assert.NotSame(session.Race, again.Race);
            Assert.NotSame(session.Standings, again.Standings);
            Assert.Equal(0, again.Tick);
            Assert.Equal(race.Hashes[^1], Run(again, race));
            Assert.Equal(race.Hashes[^1], StateHash.Compute(session.Race.Snapshot()));
        }

        [Fact]
        public async Task ARejectedLineAndAFailureComeBackToTheCaller()
        {
            var track = Newport.Value.Track;
            using var worker = new RaceWorker();
            var half = await worker.Compile(track, Solo.Lines[0].Take(Solo.Lines[0].Count / 2).ToArray());
            Assert.False(half.Ok);
            Assert.NotEmpty(half.Message);
            await Assert.ThrowsAnyAsync<Exception>(() => worker.Prepare(new RaceSetup(track, new CompiledRoute[1])));
            // The thread goes on after a failure, and after the player went Home.
            Assert.True((await worker.Compile(track, Solo.Lines[0])).Ok);
            await worker.Forget();
            Assert.True((await worker.Compile(track, Solo.Lines[0])).Ok);
        }

        [Fact]
        public async Task CanceledAndDisposedWorkNeverReturnsARace()
        {
            var track = Newport.Value.Track;
            var worker = new RaceWorker();
            var line = (await worker.Compile(track, Solo.Lines[0])).Route;
            using var cancel = new CancellationTokenSource();
            var busy = worker.Prepare(new RaceSetup(track, line) { Rivals = 3 });
            var canceled = worker.Prepare(new RaceSetup(track, line) { Rivals = 3 }, cancel.Token);
            cancel.Cancel();
            Assert.Equal(4, (await busy).Race.Cars.Count);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceled);
            var running = worker.Prepare(new RaceSetup(track, line) { Rivals = 3 });
            var waiting = worker.Prepare(new RaceSetup(track, line) { Rivals = 3 });
            worker.Dispose();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
            await Task.WhenAny(running);
        }
    }
}
