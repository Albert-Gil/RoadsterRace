using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using UnityEngine;
using UnityEngine.Profiling;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>
    /// U3.1.3 on Unity's own runtime. The .NET tests cover the session's rules and all 34 Solo races; here a few of them, or
    /// all when ROADSTER_SOLO_ALL is set.
    /// </summary>
    public sealed class RaceSessionTests
    {
        private const double Frame = 1/60.0;
        private static readonly string[] Few = { "solo-normal-coastal-launch-1l","solo-hard-snowy-tahoe-1l" };

        private static string[] Circuits => Resources.LoadAll<TextAsset>("Corpus").Select(a => a.name).Where(n => n != "Q146").ToArray();

        private static RaceScript Read(string circuit)
        {
            using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Corpus/" + circuit).bytes),CompressionMode.Decompress);
            return RaceScript.Read(stream);
        }

        private static RacePlan Plan(RaceScript script,ScriptedRace race) =>
            new RacePlan(script.Track,script.Queries,RaceHost.Plan(script,race),race.Lines.Count,race.Laps,race.GridRotation);

        private static Ability Kind(RecordedPress press) => press.Ability == "hop" ? Ability.Hop : Ability.Thrust;

        [Test, Timeout(1800000)]
        public void PlayedPressesRepeatTheSoloRacesAtEveryTick()
        {
            bool all = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROADSTER_SOLO_ALL"));
            int races = 0, hashes = 0;
            foreach (string circuit in Circuits)
            {
                if (!all && !Few.Any(id => id.Contains(circuit))) continue;
                var script = Read(circuit);
                foreach (var race in script.Races.Where(r => r.Set == "solo-u2" && (all || Few.Contains(r.Id))))
                {
                    var session = new RaceSession(Plan(script,race));
                    int next = 0;
                    while (session.Phase != RacePhase.Results)
                    {
                        for (; session.Phase == RacePhase.Racing && next < race.Presses.Count && race.Presses[next].Tick == session.Tick; next++)
                            session.Press(race.Presses[next].Seat,Kind(race.Presses[next]));
                        if (session.Phase == RacePhase.Racing) { Compare(session,race); hashes++; }
                        Assert.AreEqual(1,session.Advance(Frame));
                    }
                    Compare(session,race);
                    hashes++;
                    Assert.AreEqual(race.Ticks,session.Tick,race.Id);
                    CollectionAssert.AreEqual(race.FinishTimes,session.Race.Cars.Select(c => c.State.FinishTime.Value),race.Id);
                    races++;
                }
            }
            Assert.AreEqual(all ? 34 : Few.Length,races);
            Debug.Log($"[U3.1.3] {races} Solo races played, {hashes} tick hashes equal to the recording");
        }

        private static void Compare(RaceSession session,ScriptedRace race)
        {
            if (race.Hashes[session.Tick] != StateHash.Compute(session.Race.Snapshot())) Assert.Fail(race.Id + " differs at tick " + session.Tick);
        }

        [Test]
        public void AWarmedTickOfASessionAllocatesNothing()
        {
            var race = RaceHostTests.Script.Races.First(r => r.Id == "solo-normal-snowy-tahoe-1l");
            var plan = Plan(RaceHostTests.Script,race);
            var recorder = Recorder.Get("GC.Alloc");
            Assert.IsTrue(recorder.isValid);
            int ticks = 0, events = 0, allocations = 0, deliberate = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                var session = new RaceSession(plan);
                foreach (var press in race.Presses) session.Press((int)press.Tick,press.Seat,Kind(press));
                session.Happened += _ => events++;
                session.Stepped += _ => ticks++;
                Action tick = () =>
                {
                    session.Press(0,Ability.Thrust);
                    session.Advance(Frame);
                    session.Pose(0);
                };
                Action spoiled = () =>
                {
                    tick();
                    RaceAllocationTests.Allocate();
                };
                while (session.Phase == RacePhase.Countdown) session.Advance(Frame);
                ticks = events = allocations = deliberate = 0;
                while (session.Phase == RacePhase.Racing)
                    // Every 100th tick allocates once on purpose, so a count of zero elsewhere means something.
                    if (session.Tick%100 == 99) deliberate += RaceAllocationTests.Allocations(recorder,spoiled);
                    else allocations += RaceAllocationTests.Allocations(recorder,tick);
            }
            Assert.Greater(events,0);
            Assert.AreEqual(ticks/100,deliberate,"the deliberate allocations are counted");
            Assert.AreEqual(0,allocations,"allocations in " + ticks + " ticks");
            Debug.Log($"[U3.1.3] 0 allocations in {ticks} session ticks with {events} events; {deliberate} deliberate ones counted");
        }
    }
}
