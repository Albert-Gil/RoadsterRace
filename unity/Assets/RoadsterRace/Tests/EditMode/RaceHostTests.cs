using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core;
using RoadsterRace.Core.Host;
using RoadsterRace.Runtime.Newport;
using UnityEngine;

namespace RoadsterRace.Tests.EditMode
{
    public sealed class RaceHostTests
    {
        private static RaceScript s_script;

        internal static byte[] Unpacked()
        {
            using var gzip = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Race/Tahoe").bytes),CompressionMode.Decompress);
            using var raw = new MemoryStream();
            gzip.CopyTo(raw);
            return raw.ToArray();
        }

        internal static RaceScript Script => s_script ??= RaceScript.Read(new MemoryStream(Unpacked()));

        internal static RaceHost Host(ScriptedRace race) => new RaceHost(Script,race,RaceHost.Plan(Script,race));

        [Test]
        public void ClockRunsWholeStepsAtAnyFrameRate()
        {
            foreach (double fps in new[] { 24.0,30,59.94,60,90,120 })
            {
                var clock = new FixedStepClock();
                int steps = 0, frames = (int)Math.Round(fps*20);
                for (int i = 0; i < frames; i++)
                {
                    steps += clock.Advance(1/fps);
                    Assert.That(clock.Alpha,Is.InRange(0,1));
                }
                Assert.That(steps,Is.EqualTo(frames/fps*60).Within(1.01),fps + " fps");
                Assert.AreEqual(0,clock.DroppedSeconds);
            }
            var exact = new FixedStepClock();
            for (int i = 0; i < 6000; i++) Assert.AreEqual(1,exact.Advance(1f/60),"one step per 60 Hz frame, frame " + i);
        }

        [Test]
        public void ClockDropsTimeAfterALongFrameAndIgnoresInvalidTimes()
        {
            var clock = new FixedStepClock();
            Assert.AreEqual(1,clock.Advance(.02));
            Assert.AreEqual(.2,clock.Alpha,1e-9);
            Assert.AreEqual(FixedStepClock.MaxSteps,clock.Advance(1));
            Assert.AreEqual(1.02-7/60.0,clock.DroppedSeconds,1/60.0);
            Assert.Less(clock.Advance(.001),2);
            double alpha = clock.Alpha;
            foreach (double bad in new[] { 0,-1,double.NaN,double.PositiveInfinity }) Assert.AreEqual(0,clock.Advance(bad));
            Assert.AreEqual(alpha,clock.Alpha);
            clock.Reset();
            Assert.AreEqual(0,clock.Alpha);
            Assert.AreEqual(0,clock.DroppedSeconds);
        }

        [Test]
        public void ScriptHoldsTheTahoeRacesAndRefusesDamage()
        {
            CollectionAssert.AreEqual(new[] { "snowy-tahoe-1p-1l","solo-easy-snowy-tahoe-1l","solo-normal-snowy-tahoe-1l","solo-hard-snowy-tahoe-1l" },
                Script.Races.Select(r=>r.Id));
            CollectionAssert.AreEqual(new[] { 1685,1858,1996,1991 },Script.Races.Select(r=>r.Ticks));
            Assert.AreEqual("snowy-tahoe",Script.Track.Id);
            foreach (var race in Script.Races)
            {
                Assert.AreEqual(race.Ticks/60+2-(race.Ticks%60 == 0 ? 1 : 0),race.Hashes.Count);
                Assert.AreEqual(race.Cars,race.FinishTimes.Count);
                Assert.AreEqual(race.Cars > 1,race.Difficulty.HasValue);
            }
            byte[] bytes = Unpacked();
            Assert.Throws<EndOfStreamException>(()=>RaceScript.Read(new MemoryStream(bytes,0,bytes.Length-1)));
            byte[] rules = (byte[])bytes.Clone();
            rules[4]++;
            Assert.Throws<InvalidDataException>(()=>RaceScript.Read(new MemoryStream(rules)));
            byte[] contract = (byte[])bytes.Clone();
            // One digit deep inside the track contract.
            int at = 100000;
            while (contract[at] < '1' || contract[at] > '8') at++;
            contract[at]++;
            StringAssert.Contains("checksum",Assert.Throws<InvalidDataException>(()=>RaceScript.Read(new MemoryStream(contract))).Message);
        }

        [Test]
        public void OneCarRepeatsItsRecordedRaceAtAnyFrameRate()
        {
            var race = Script.Races[0];
            var frames = new System.Random(7);
            foreach (Func<double> frame in new Func<double>[] { () => 1/60.0, () => 1/24.0, () => .001+frames.NextDouble()*.12 })
            {
                var loop = new RaceLoop(Script,new[] { race });
                RaceHost ended = null;
                loop.RaceEnded += host => ended = host;
                Assert.AreEqual(3,loop.CountdownSeconds);
                Assert.AreEqual(0,loop.Host.Tick);
                for (int i = 0; ended == null && i < 100000; i++) loop.Advance(frame());
                Assert.AreEqual(race.Ticks,ended.Tick);
                Assert.IsTrue(ended.Race.Finished);
                Assert.AreEqual(race.FinishTimes[0],ended.Race.Cars[0].State.FinishTime);
                Assert.AreEqual(1,loop.Completed);
                for (int i = 0; loop.Phase == RacePhase.Results && i < 10000; i++) loop.Advance(1/60.0);
                Assert.AreEqual(RacePhase.Countdown,loop.Phase);
                Assert.AreNotSame(ended,loop.Host);
                Assert.AreEqual(0,loop.Host.Tick);
            }
        }

        [Test]
        public void FourCarsRunBackToBackRacesAsRecordedWithStepTimes()
        {
            var races = Script.Races.Where(r=>r.Cars == 4).ToArray();
            var plan = System.Diagnostics.Stopwatch.StartNew();
            var loop = new RaceLoop(Script,races);
            plan.Stop();
            var steps = new Core.Diagnostics.SampleSeries();
            var ended = new System.Collections.Generic.List<RaceHost>();
            loop.Stepped += host => steps.Add(host.StepMicroseconds);
            loop.RaceEnded += ended.Add;
            var frames = new System.Random(11);
            // Four races: the rotation starts again with the first one, on the routes planned once.
            for (int i = 0; ended.Count < 4 && i < 200000; i++) loop.Advance(ended.Count == 1 ? 1/60.0 : .001+frames.NextDouble()*.09);
            Assert.AreEqual(4,ended.Count);
            for (int i = 0; i < 4; i++)
            {
                var host = ended[i];
                Assert.AreSame(races[i%3],host.Script);
                Assert.AreEqual(host.Script.Ticks,host.Tick,host.Script.Id);
                CollectionAssert.AreEqual(host.Script.FinishTimes,host.Race.Cars.Select(c=>c.State.FinishTime.Value),host.Script.Id);
            }
            var s = steps.Summary();
            Assert.AreEqual(ended.Sum(h=>h.Tick),s.Count);
            Assert.Greater(s.P50.Value,0);
            Debug.Log(FormattableString.Invariant($"[U2.2.2] {s.Count} ticks, step us p50 {s.P50:0.0} p95 {s.P95:0.0} p99 {s.P99:0.0} max {s.Max:0.0}; planning three races {plan.ElapsedMilliseconds} ms"));
        }

        private static RaceHost Run(RaceHost host, int until = int.MaxValue)
        {
            while (!host.Finished && host.Tick < until) host.Step();
            return host;
        }

        [Test]
        public void EveryRaceMatchesItsRecordedHashes()
        {
            var lines = new System.Collections.Generic.List<string>();
            foreach (var race in Script.Races)
            {
                var host = Host(race);
                Assert.IsFalse(host.Check.Matches,"not before the end");
                Run(host);
                Assert.IsTrue(host.Check.Matches,race.Id + " first differs at " + host.Check.FirstMismatchTick);
                Assert.IsNull(host.Check.FirstMismatchTick);
                Assert.AreEqual(race.Hashes.Count,host.Check.Compared);
                Assert.AreEqual(host.Race.Hash(),host.Check.Hash);
                Assert.AreEqual(host.Check.ExpectedHash,host.Check.Hash);
                lines.Add(race.Id + " " + host.Check.Hash);
            }
            Debug.Log("[U2.2.3] " + string.Join(", ",lines));
        }

        [Test]
        public void TheCheckFindsASmallDifferenceAWrongHashAndAWrongLength()
        {
            var race = Script.Races[2];
            var host = Run(Host(race),500);
            Assert.IsNull(host.Check.FirstMismatchTick);
            // One unit in the last place of one CPU car's speed.
            var state = host.Race.Cars[2].State;
            state.Speed = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(state.Speed)+1);
            Run(host);
            Assert.AreEqual(540,host.Check.FirstMismatchTick);
            Assert.IsFalse(host.Check.Matches);
            Assert.AreNotEqual(host.Check.ExpectedHash,host.Check.Hash);

            // The file ends with the final hash of the last race.
            byte[] bytes = Unpacked();
            bytes[bytes.Length-1] ^= 1;
            var damaged = RaceScript.Read(new MemoryStream(bytes));
            var last = damaged.Races.Last();
            var wrong = Run(new RaceHost(damaged,last,RaceHost.Plan(damaged,last)));
            Assert.AreEqual(last.Ticks,wrong.Check.FirstMismatchTick);
            Assert.IsFalse(wrong.Check.Matches);

            // A car that never finishes ends the race at twice the recorded length.
            var stuck = Run(Host(Script.Races[0]),1600);
            stuck.Race.Cars[0].State.RecoveringUntil = 1e9;
            Run(stuck);
            Assert.AreEqual(2*Script.Races[0].Ticks,stuck.Tick);
            Assert.IsFalse(stuck.Check.Matches);
            Assert.AreEqual(1620,stuck.Check.FirstMismatchTick);
        }

        [Test]
        public void PosesInterpolateBetweenTicksWithoutTouchingTheRace()
        {
            var host = Host(Script.Races[0]);
            for (int i = 0; i < 400; i++) host.Step();
            string hash = host.Race.Hash();
            var before = host.Pose(0,1);
            host.Step();
            var after = host.Pose(0,1);
            Assert.AreEqual(before.X,host.Pose(0,0).X);
            Assert.AreEqual(before.Heading,host.Pose(0,0).Heading);
            Assert.AreEqual((before.X+after.X)/2,host.Pose(0,.5).X,1e-4);
            Assert.AreEqual((before.Z+after.Z)/2,host.Pose(0,.5).Z,1e-4);
            Assert.AreNotEqual(before.Z,after.Z);
            Assert.Greater(after.Distance,before.Distance);
            Assert.AreEqual((float)host.Race.Cars[0].State.Elevation,after.Y);
            Assert.AreNotEqual(hash,host.Race.Hash());
            string now = host.Race.Hash();
            for (int i = 0; i < 50; i++) host.Pose(0,i/50.0);
            Assert.AreEqual(now,host.Race.Hash());
        }

        [Test]
        public void ARecoverySnapsInsteadOfSliding()
        {
            var host = Host(Script.Races[0]);
            for (int i = 0; i < 400; i++) host.Step();
            var state = host.Race.Cars[0].State;
            var position = state.Position;
            position.X += 30;
            state.Position = position;
            host.Step();
            Assert.AreEqual(host.Pose(0,1).X,host.Pose(0,0).X);
            Assert.AreEqual(host.Pose(0,1).Z,host.Pose(0,.3).Z);
        }

        [Test]
        public void TyresRestOnTheGroundAsInTheBakedReplay()
        {
            // The replay's fits were baked by the web code against the drawn snow. The live fit must agree with them.
            var course = Course.Load(true);
            var replay = new Replay(course.ticks,course.every,course.cars);
            var tyres = Tyres(course.scale);
            var tilt = new System.Collections.Generic.List<float>();
            var height = new System.Collections.Generic.List<float>();
            int count = course.cars[0].x.Length;
            for (int seat = 0; seat < 4; seat++)
                for (int i = 0; i < count-1; i++)
                {
                    var pose = replay.Sample(seat,i*course.every/60.0);
                    var baked = course.fits[seat*count+i];
                    var live = SurfaceFit.On(Script.Queries,pose.X,pose.Y,pose.Z,pose.Heading,tyres,course.lift).Body;
                    tilt.Add(Mathf.Max(Mathf.Abs(live.x-baked.x),Mathf.Abs(live.z-baked.z))*Mathf.Rad2Deg);
                    height.Add(Mathf.Abs(live.w-baked.w));
                }
            tilt.Sort();
            height.Sort();
            string figures = $"tilt degrees p50 {tilt[tilt.Count/2]:0.000} p95 {tilt[tilt.Count*95/100]:0.000} max {tilt.Last():0.000}; "
                + $"ground metres p50 {height[height.Count/2]:0.000} p95 {height[height.Count*95/100]:0.000} max {height.Last():0.000}";
            Debug.Log("[U2.2.1] " + figures);
            Assert.Less(tilt[tilt.Count*95/100],2,figures);
            Assert.Less(height[height.Count*95/100],.15f,figures);
        }

        private static Vector3[] Tyres(float scale)
        {
            var meshes = new SceneMeshes();
            var parts = meshes.Read("Roadster","Body","Fixed brakes","Front left","Front right","Rear left","Rear right");
            var tyres = parts.Skip(2).Select(p => new Vector3(p.Pivot.x,p.Pivot.y-p.Radius,p.Pivot.z)*scale).ToArray();
            foreach (var part in parts) UnityEngine.Object.DestroyImmediate(part.Mesh);
            UnityEngine.Object.DestroyImmediate(meshes.Surface);
            return tyres;
        }
    }
}
