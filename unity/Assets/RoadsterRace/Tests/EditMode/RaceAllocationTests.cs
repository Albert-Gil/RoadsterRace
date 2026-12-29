using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Tests.PlayMode;
using Unity.Profiling;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>
    /// AUD-01.1.6 (audit finding F3): after one warm-up race, a tick of a four-car Tahoe race allocates no managed memory in
    /// Unity either. The .NET tests cover all 80 races, but that compiler removes allocations Unity's Mono makes. Planning and building a race are not part of
    /// a tick. Every 60th tick RaceHost also compares the race with its recording: a diagnostic, counted apart.
    /// </summary>
    public sealed class RaceAllocationTests
    {
        private static ScriptedRace[] FourCarRaces => RaceHostTests.Script.Races.Where(r=>r.Cars == 4).ToArray();

        private static RaceHost Build(ScriptedRace race,CompiledRoute[] routes) => new RaceHost(RaceHostTests.Script,race,routes);

        /// <summary>The next step also checks the recording (RaceHashCheck).</summary>
        private static bool Checks(RaceHost host) =>
            (host.Tick+1)%RaceHostTests.Script.HashEvery == 0 || host.Tick+1 == host.Script.Ticks;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Allocate() => GC.KeepAlive(new byte[64]);

        [UnityTest, Timeout(1800000)]
        public IEnumerator WarmedTicksOfFourCarRacesAllocateNothing()
        {
            foreach (var race in FourCarRaces)
            {
                var routes = RaceHost.Plan(RaceHostTests.Script,race);
                for (var warm = Build(race,routes); !warm.Finished;) warm.Step();
                var host = Build(race,routes);
                Action step = host.Step;
                var meter = new AllocationMeter();
                yield return meter.Open();
                var checks = new List<int>();
                int ticks = 0;
                while (!host.Finished)
                {
                    bool check = Checks(host);
                    int block = meter.Run(step);
                    ticks++;
                    Assert.AreEqual(check,host.HashMicroseconds.HasValue);
                    if (check) checks.Add(block);
                }
                int planted = meter.Run(Allocate);
                yield return meter.Read();
                meter.Close();
                Assert.IsTrue(host.Check.Matches,race.Id);
                int inChecks = checks.Sum(meter.Count);
                meter.AssertNothingBut(planted,"RaceAllocationTests.Allocate",race.Id + ": allocations in a step",checks);
                Assert.Greater(inChecks,checks.Count,"the recording check allocates, so the count is live during the race");
                Debug.Log($"[AUD-01.1.6] {race.Id}: 0 allocations in {ticks-checks.Count} ticks; {inChecks} in the {checks.Count} ticks that check the recording");
            }
        }

        /// <summary>
        /// The other circuits run code that Tahoe does not (decks, road sections, ramps, Hop lanes). One Solo race of each
        /// circuit, or all 80 races (about ten minutes) when ROADSTER_PROFILE_OUT is set.
        /// </summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator WarmedRacesOfEveryCircuitAllocateNothing()
        {
            bool every = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROADSTER_PROFILE_OUT"));
            var meter = new AllocationMeter();
            yield return meter.Open();
            var measured = new List<string>();
            var circuits = new HashSet<string>();
            int races = 0, ticks = 0;
            foreach (var pack in Resources.LoadAll<TextAsset>("Corpus").Where(a=>a.name != "Q146"))
            {
                using var raw = new MemoryStream();
                using (var gzip = new GZipStream(new MemoryStream(pack.bytes),CompressionMode.Decompress)) gzip.CopyTo(raw);
                raw.Position = 0;
                var script = RaceScript.Read(raw);
                circuits.Add(script.Track.Id);
                var chosen = every ? script.Races : new[] { script.Races.First(r=>r.Difficulty.HasValue) };
                foreach (var race in chosen)
                {
                    var routes = RaceHost.Plan(script,race);
                    LocalRace run = null;
                    for (int pass = 0; pass < 2; pass++)
                    {
                        run = new LocalRace(routes,script.Track,script.Queries,race.Laps,race.GridRotation);
                        var computers = race.Difficulty.HasValue ? new ComputerController(run) : null;
                        var rules = new RaceStandings(run);
                        var places = new Standing[race.Cars];
                        int press = 0;
                        Action whole = ()=>
                        {
                            while (!run.Finished && run.Tick < race.Ticks)
                            {
                                for (; press < race.Presses.Count && race.Presses[press].Tick <= run.Tick; press++)
                                    if (race.Presses[press].Ability == "hop") run.PressHop(race.Presses[press].Seat);
                                    else run.PressThrust(race.Presses[press].Seat);
                                computers?.Step();
                                run.Step();
                                run.DrainEvents();
                                rules.Fill(places); // as a race screen does (AUD-01.1.6.1)
                            }
                        };
                        if (pass == 0) whole();
                        else
                        {
                            Assert.AreEqual(measured.Count,meter.Run(whole));
                            measured.Add(race.Id);
                        }
                    }
                    Assert.AreEqual(race.Hashes[race.Hashes.Count-1],StateHash.Compute(run.Snapshot()),race.Id);
                    races++;
                    ticks += race.Ticks;
                }
                yield return meter.Read();
            }
            int planted = meter.Run(Allocate);
            yield return meter.Read();
            meter.Close();
            meter.AssertNothingBut(planted,"RaceAllocationTests.Allocate","whole races; block n is race n of " + string.Join(" ",measured));
            Assert.AreEqual(10,circuits.Count);
            Debug.Log($"[AUD-01.1.6] {races} races on {circuits.Count} circuits: 0 allocations in {ticks} ticks");
        }

        private static readonly ProfilerMarker s_control = new ProfilerMarker("RR control allocation");
        private static readonly ProfilerMarker s_warm = new ProfilerMarker("RR warm-up race");
        private static readonly ProfilerMarker s_tick = new ProfilerMarker("RR race tick");
        private static readonly ProfilerMarker s_check = new ProfilerMarker("RR race tick with recording check");

        /// <summary>
        /// A Unity Profiler capture of the same races: set ROADSTER_PROFILE_OUT to a .data path. It writes the capture there and
        /// the bytes and calls the Profiler shows per marker next to it (.json).
        /// </summary>
        [UnityTest]
        public IEnumerator ProfilerCaptureWhenAsked()
        {
            string path = Environment.GetEnvironmentVariable("ROADSTER_PROFILE_OUT");
            if (string.IsNullOrEmpty(path)) yield break;
            var races = FourCarRaces;
            var routes = races.Select(race=>RaceHost.Plan(RaceHostTests.Script,race)).ToArray();
            int ticks = 0, checkTicks = 0;
            var sites = new Dictionary<string,(double Bytes,int Count)>(StringComparer.Ordinal);
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.memoryRecordMode = ProfilerMemoryRecordMode.GCAlloc;
            ProfilerDriver.profileEditor = true;
            ProfilerDriver.enabled = true;
            yield return null;
            yield return null;
            using (s_control.Auto()) Allocate();
            yield return null;
            for (int r = 0; r < races.Length; r++)
            {
                using (s_warm.Auto()) for (var warm = Build(races[r],routes[r]); !warm.Finished;) warm.Step();
                yield return null;
                var host = Build(races[r],routes[r]);
                while (!host.Finished)
                {
                    for (int i = 0; i < 60 && !host.Finished; i++)
                    {
                        bool checks = Checks(host);
                        if (checks) { s_check.Begin(); host.Step(); s_check.End(); checkTicks++; }
                        else { s_tick.Begin(); host.Step(); s_tick.End(); ticks++; }
                    }
                    yield return null;
                }
                Assert.IsTrue(host.Check.Matches,races[r].Id);
            }
            // The Profiler hands over a frame some updates after it ended: wait until it has frames from after the last tick.
            for (int i = 0, last = ProfilerDriver.lastFrameIndex+5; i < 1000 && ProfilerDriver.lastFrameIndex < last; i++) yield return null;
            ProfilerDriver.enabled = false;
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.memoryRecordMode = ProfilerMemoryRecordMode.None;
            var totals = new SortedDictionary<string,(double Bytes,double Calls)>(StringComparer.Ordinal);
            for (int frame = ProfilerDriver.firstFrameIndex; frame >= 0 && frame <= ProfilerDriver.lastFrameIndex; frame++)
            {
                using var view = ProfilerDriver.GetHierarchyFrameDataView(frame,0,HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                    HierarchyFrameDataView.columnGcMemory,false);
                if (view != null && view.valid) Sum(view,view.GetRootItemID(),totals);
                using var raw = ProfilerDriver.GetRawFrameDataView(frame,0);
                if (raw != null && raw.valid) Sites(raw,sites);
            }
            ProfilerDriver.SaveProfile(path);
            foreach (var site in sites.OrderByDescending(site=>site.Value.Bytes).Take(20))
                Debug.Log(FormattableString.Invariant($"[AUD-01.1.6] {site.Value.Bytes:0} B, {site.Value.Count} times: {site.Key}"));
            string json = "{\n" + string.Join(",\n",totals.Select(t=>FormattableString.Invariant(
                $"  \"{t.Key}\": {{ \"gcAllocBytes\": {t.Value.Bytes:0}, \"calls\": {t.Value.Calls:0} }}"))) + "\n}\n";
            File.WriteAllText(Path.ChangeExtension(path,".json"),json);
            Debug.Log("[AUD-01.1.6] Unity Profiler " + Application.unityVersion + "\n" + json);
            (double Bytes,double Calls) Total(string marker) => totals.TryGetValue(marker,out var t) ? t : (-1,0);
            Assert.Greater(Total("RR control allocation").Bytes,63,"the capture shows a deliberate allocation");
            Assert.AreEqual(ticks,Total("RR race tick").Calls,"every measured tick is in the capture");
            Assert.AreEqual(checkTicks,Total("RR race tick with recording check").Calls);
            Assert.Greater(Total("RR race tick with recording check").Bytes,0);
            Assert.AreEqual(0,Total("RR race tick").Bytes,"bytes allocated by the race ticks");
        }

        /// <summary>Who allocates inside the race ticks: the nearest methods of each allocation.</summary>
        private static void Sites(RawFrameDataView view,Dictionary<string,(double Bytes,int Count)> sites)
        {
            int marker = view.GetMarkerId("GC.Alloc"), tick = view.GetMarkerId("RR race tick"), end = 0;
            var stack = new List<ulong>();
            for (int i = 0; i < view.sampleCount; i++)
            {
                int id = view.GetSampleMarkerId(i);
                if (id == tick) end = i+view.GetSampleChildrenCountRecursive(i);
                if (id != marker || i > end) continue;
                view.GetSampleCallstack(i,stack);
                string site = string.Join(" < ",stack.Select(a=>view.ResolveMethodInfo(a).methodName).Where(m=>!string.IsNullOrEmpty(m)).Take(5));
                sites.TryGetValue(site,out var t);
                sites[site] = (t.Bytes+view.GetSampleMetadataAsLong(i,0),t.Count+1);
            }
        }

        private static void Sum(HierarchyFrameDataView view,int item,SortedDictionary<string,(double Bytes,double Calls)> totals)
        {
            var children = new List<int>();
            view.GetItemChildren(item,children);
            foreach (int child in children)
            {
                string name = view.GetItemName(child);
                if (!name.StartsWith("RR ",StringComparison.Ordinal)) { Sum(view,child,totals); continue; }
                totals.TryGetValue(name,out var t);
                totals[name] = (t.Bytes+view.GetItemColumnDataAsDouble(child,HierarchyFrameDataView.columnGcMemory),
                    t.Calls+view.GetItemColumnDataAsDouble(child,HierarchyFrameDataView.columnCalls));
            }
        }
    }
}
