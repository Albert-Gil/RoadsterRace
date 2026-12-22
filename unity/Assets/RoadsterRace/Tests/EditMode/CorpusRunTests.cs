using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using UnityEngine;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>
    /// NET-02.3.2. The suite replays a few races. ROADSTER_CORPUS_OUT=FILE makes the full test replay all 80 and write the
    /// export there, for unity/Tools/corpus-result.mjs (several minutes on the Editor's Mono runtime).
    /// </summary>
    public sealed class CorpusRunTests
    {
        // A recovery with two lines, a circuit with elevated sections, a Solo race with CPU drivers, and the race that found Q185.
        private static readonly string[] Few = { "coastal-launch-2p-1l-hazard","san-diego-fleet-1p-1l","solo-normal-coastal-launch-1l","snowy-tahoe-1p-1l" };

        private static List<KeyValuePair<string,byte[]>> Packs() =>
            Resources.LoadAll<TextAsset>("Corpus").Select(a => new KeyValuePair<string,byte[]>(a.name,a.bytes)).ToList();

        private static byte[] Unpack(byte[] bytes)
        {
            using var gzip = new GZipStream(new MemoryStream(bytes),CompressionMode.Decompress);
            using var raw = new MemoryStream();
            gzip.CopyTo(raw);
            return raw.ToArray();
        }

        private static byte[] Pack(byte[] raw)
        {
            using var stream = new MemoryStream();
            using (var gzip = new GZipStream(stream,CompressionMode.Compress)) gzip.Write(raw,0,raw.Length);
            return stream.ToArray();
        }

        private static CorpusRun Execute(List<KeyValuePair<string,byte[]>> packs, Func<string,bool> only, Action<string> save = null)
        {
            var runtime = new[]
            {
                new KeyValuePair<string,string>("scriptingBackend","mono"),
                new KeyValuePair<string,string>("architecture",System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString()),
            };
            var run = new CorpusRun(packs,runtime,only,save);
            var thread = new Thread(run.Execute,8*1024*1024) { IsBackground = true };
            thread.Start();
            thread.Join();
            Assert.IsTrue(run.Ended);
            return run;
        }

        [Test]
        public void PacksHoldEveryRaceWithEveryTickHash()
        {
            var packs = Packs();
            Assert.AreEqual(11,packs.Count);
            var races = new List<ScriptedRace>();
            int hashes = 0;
            foreach (var pack in packs.Where(p => p.Key != "Q146"))
            {
                var script = RaceScript.Read(new MemoryStream(Unpack(pack.Value)));
                Assert.AreEqual(pack.Key,script.Track.Id);
                Assert.AreEqual(1,script.HashEvery);
                foreach (var race in script.Races)
                {
                    Assert.AreEqual(race.Ticks+1,race.Hashes.Count,race.Id);
                    Assert.AreEqual(race.Set == "solo-u2",race.Difficulty.HasValue);
                    Assert.AreEqual(race.Cars,race.Lines.Count+(race.Difficulty.HasValue ? 3 : 0));
                    hashes += race.Hashes.Count;
                }
                races.AddRange(script.Races);
            }
            Assert.AreEqual(46,races.Where(r => r.Set == "corpus-u2").Select(r => r.Id).Distinct().Count());
            Assert.AreEqual(34,races.Where(r => r.Set == "solo-u2").Select(r => r.Id).Distinct().Count());
            Assert.AreEqual(80,races.Count);
            Assert.AreEqual(194615,hashes);
            Assert.AreEqual(195,races.Sum(r => r.ComputerPresses?.Count ?? 0));
            Assert.IsTrue(races.Any(r => r.Lines.Any(l => l.Any(s => s.Point.SectionId != null))),"section names reach the samples");
        }

        [Test]
        public void AFewRacesMatchAndTheNegativeControlIsReported()
        {
            var saves = new List<string>();
            var run = Execute(Packs(),Few.Contains,saves.Add);
            CollectionAssert.AreEquivalent(Few,run.Outcomes.Select(o => o.Id));
            foreach (var o in run.Outcomes) Assert.AreEqual("match",o.Status,o.Id + " " + o.Tick + " " + o.Detail);
            Assert.AreEqual(Few.Length,run.Done);
            Assert.AreEqual(0,run.Failed);
            Assert.Greater(run.Outcomes.Single(o => o.Set == "solo-u2").ComputerPresses,0);
            CollectionAssert.AreEqual(new[] { "divergence","divergence","cpu-presses","error" },run.Control.Select(o => o.Status));
            Assert.AreEqual(100,run.Control[0].Tick);
            Assert.AreEqual(100,run.Control[1].Tick);
            Assert.AreEqual(11328,run.VectorRows);
            Assert.AreEqual(0,run.VectorMismatches);
            // A short run can never pass as a full one.
            Assert.IsFalse(run.Passed);
            Assert.AreEqual(3,run.Problems.Count,string.Join("; ",run.Problems));
            Assert.AreEqual(10,saves.Count,"one save per circuit");
            StringAssert.Contains("\"complete\": false",saves[0]);
            StringAssert.Contains("\"filtered\": true",run.ToJson(true,null));
        }

        [Test]
        public void ADamagedHashIsADivergenceWithBothCheckpointsAndADamagedPackIsAProblem()
        {
            var packs = Packs();
            int at = packs.FindIndex(p => p.Key == "coastal-launch");
            byte[] raw = Unpack(packs[at].Value);
            // The pack ends with the final hash of its last race.
            var last = RaceScript.Read(new MemoryStream(raw)).Races.Last();
            byte[] hash = (byte[])raw.Clone();
            hash[hash.Length-1] ^= 1;
            packs[at] = new KeyValuePair<string,byte[]>("coastal-launch",Pack(hash));
            var outcome = Execute(packs,id => id == last.Id).Outcomes.Single();
            Assert.AreEqual("divergence",outcome.Status);
            Assert.AreEqual(last.Ticks,outcome.Tick);
            Assert.AreEqual(last.Hashes.Last().ToString("x16"),outcome.Actual);
            Assert.AreEqual(outcome.Actual,outcome.FinalHash);
            Assert.IsNotEmpty(outcome.Checkpoint);
            Assert.IsNotEmpty(outcome.PreviousCheckpoint);
            Assert.AreNotEqual(outcome.Checkpoint,outcome.PreviousCheckpoint);

            packs[at] = new KeyValuePair<string,byte[]>("coastal-launch",Pack(raw.Take(raw.Length-1).ToArray()));
            var run = Execute(packs,id => false);
            Assert.IsTrue(run.Problems.Any(p => p.StartsWith("coastal-launch: no race ran")),string.Join("; ",run.Problems));
            Assert.IsTrue(run.Problems.Any(p => p.StartsWith("negative control")));
        }

        /// <summary>Q185. Unity's double.Parse gets 13 of these wrong. The digest was made with Node's Number(), as float64 little endian.</summary>
        [Test]
        public void EveryTrackContractNumberIsReadToTheNearestDouble()
        {
            var method = typeof(RoadsterRace.Core.Track.TrackCatalog).Assembly.GetType("RoadsterRace.Core.Track.TrackContractReader",true)
                .GetMethod("ParseNumber",BindingFlags.Static | BindingFlags.NonPublic);
            var parse = (Func<string,double>)Delegate.CreateDelegate(typeof(Func<string,double>),method);
            string Bits(string text) => BitConverter.DoubleToInt64Bits(parse(text)).ToString("x16");
            Assert.AreEqual("c05ba6ec56b31d7b",Bits("-110.6081749676868"));
            Assert.AreEqual("404ebef23fddedc5",Bits("61.49176786743514"));
            Assert.AreEqual("8000000000000000",Bits("-0"));
            // Ties go to even, also from the odd neighbour; the smallest normal and subnormal numbers.
            Assert.AreEqual("4340000000000000",Bits("9007199254740993"));
            Assert.AreEqual("4340000000000002",Bits("9007199254740995"));
            Assert.AreEqual("0010000000000000",Bits("2.2250738585072014e-308"));
            Assert.AreEqual("0000000000000001",Bits("5e-324"));
            Assert.AreEqual("44b52d02c7e14af6",Bits("1E23"));

            // The packs carry the contracts, because the exporter tests a copy without fixtures/. RaceScript checked their SHA-256.
            using var all = new MemoryStream();
            using var writer = new BinaryWriter(all);
            foreach (var pack in Packs().Where(p => p.Key != "Q146").OrderBy(p => p.Key,StringComparer.Ordinal))
            {
                using var reader = new BinaryReader(new MemoryStream(Unpack(pack.Value)));
                reader.ReadBytes(4+6*4);
                string contract = null;
                for (int i = 0; i < 4; i++) contract = System.Text.Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
                string text = Regex.Replace(contract,"\"(?:[^\"\\\\]|\\\\.)*\"","\"\"");
                foreach (Match number in Regex.Matches(text,"-?[0-9]+(?:\\.[0-9]+)?(?:[eE][+-]?[0-9]+)?")) writer.Write(parse(number.Value));
            }
            Assert.AreEqual(73789*8,all.Length);
            using var sha = SHA256.Create();
            Assert.AreEqual("4534835f3d92b715b48c4162697c8915fd7ac6d33edcdd3841b4d45e0d966b1b",string.Concat(sha.ComputeHash(all.ToArray()).Select(b => b.ToString("x2"))));
        }

        // Longer than the test runner's three minutes.
        [Test, Timeout(1800000)]
        public void FullCorpusWhenAsked()
        {
            string path = Environment.GetEnvironmentVariable("ROADSTER_CORPUS_OUT");
            if (string.IsNullOrEmpty(path)) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var run = Execute(Packs(),null);
            File.WriteAllText(path,run.ToJson(true,null));
            Debug.Log($"[NET-02.3.2] {run.Done} races, {run.Failed} failed, {clock.Elapsed.TotalSeconds:0} s");
            Assert.IsTrue(run.Passed,string.Join("; ",run.Problems.Concat(run.Outcomes.Where(o => o.Status != "match").Select(o => o.Id + " " + o.Status + " " + o.Tick))));
        }
    }
}
