using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Diagnostics;
using UnityEngine;
using static RoadsterRace.Tests.EditMode.DiagnosticsTestData;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>
    /// The structured export: every U0.10 field is present or marked unavailable, the file parses with an independent
    /// reader, and nothing depends on the current culture.
    /// </summary>
    public sealed class DiagnosticsExportTests
    {
        private static readonly string[] AlwaysUnavailable =
        {
            "launches[].pageToHomeMs", "races[].laps", "races[].cars", "races[].frames.stepDownPending",
            "races[].frames.countdownFrames", "races[].frames.otherFrames", "races[].frames.coveredFrames",
            "races[].frames.coveredMs", "races[].frames.lateStart", "races[].frames.lateVisible",
            "races[].frames.peakDrawCalls", // Synthetic fixture has no GPU counter.
            "races[].simulation", // The fixture is a replay run.
        };

        private static string[] RequiredPaths()
        {
            string path = Path.Combine(Application.dataPath, "RoadsterRace/Tests/EditMode/Fixtures/u010-fields.txt");
            Assert.IsTrue(File.Exists(path), path);
            return File.ReadAllLines(path).Where(l => l.Length > 0 && l[0] != '#').ToArray();
        }

        private static Dictionary<string, object> Parse(string json)
        {
            var root = MiniJson.Parse(json) as Dictionary<string, object>;
            Assert.IsNotNull(root, "the export is one JSON object");
            return root;
        }

        private static void CollectNulls(object node, string path, HashSet<string> nulls)
        {
            var obj = node as Dictionary<string, object>;
            if (obj != null)
            {
                foreach (KeyValuePair<string, object> item in obj)
                {
                    string child = path.Length == 0 ? item.Key : path + "." + item.Key;
                    if (item.Value == null) nulls.Add(child);
                    else CollectNulls(item.Value, child, nulls);
                }
                return;
            }
            var list = node as List<object>;
            if (list != null)
            {
                foreach (object value in list)
                {
                    if (value == null) nulls.Add(path + "[]");
                    else CollectNulls(value, path + "[]", nulls);
                }
            }
        }

        /// <summary>The path exists in the export, or stops at a null (checked against `unavailable`), or is under an empty array.</summary>
        private static bool Satisfied(object node, string[] parts, int index)
        {
            if (index == parts.Length) return true;
            var obj = node as Dictionary<string, object>;
            if (obj == null) return false;
            bool isArray = parts[index].EndsWith("[]", StringComparison.Ordinal);
            string key = isArray ? parts[index].Substring(0, parts[index].Length - 2) : parts[index];
            object value;
            if (!obj.TryGetValue(key, out value)) return false;
            if (value == null) return true;
            if (!isArray) return Satisfied(value, parts, index + 1);
            var list = value as List<object>;
            return list != null && list.All(element => Satisfied(element, parts, index + 1));
        }

        private static void AssertEveryFieldFilledOrMarked(string json)
        {
            Dictionary<string, object> root = Parse(json);
            var unavailable = (List<object>)root["unavailable"];
            var listed = new List<string>();
            foreach (object entry in unavailable)
            {
                var item = (Dictionary<string, object>)entry;
                listed.Add((string)item["path"]);
                Assert.IsInstanceOf<string>(item["reason"]);
                Assert.IsNotEmpty((string)item["reason"], (string)item["path"]);
            }
            Assert.AreEqual(listed.Count, listed.Distinct().Count(), "each path is listed once");

            var nulls = new HashSet<string>();
            CollectNulls(root, string.Empty, nulls);
            CollectionAssert.AreEquivalent(nulls, listed, "every null is marked unavailable, and only nulls are");

            foreach (string path in RequiredPaths())
            {
                Assert.IsTrue(Satisfied(root, path.Split('.'), 0), "U0.10 field missing: " + path);
            }
        }

        private static string JsonType(object value)
        {
            return value == null ? "null" : value is string ? "string" : value is bool ? "boolean" : value is double ? "number"
                : value is List<object> ? "array" : "object";
        }

        private static void CollectTypes(object node, string path, Dictionary<string, HashSet<string>> types)
        {
            if (path.Length > 0)
            {
                HashSet<string> found;
                if (!types.TryGetValue(path, out found)) types[path] = found = new HashSet<string>();
                found.Add(JsonType(node));
            }
            if (node is Dictionary<string, object> obj)
            {
                foreach (KeyValuePair<string, object> item in obj) CollectTypes(item.Value, path.Length == 0 ? item.Key : path + "." + item.Key, types);
            }
            else if (node is List<object> list)
            {
                foreach (object value in list) CollectTypes(value, path + "[]", types);
            }
        }

        [Test]
        public void EveryU17FieldKeepsItsNameAndType()
        {
            DiagnosticsRecord record = TwelveMinuteRecord();
            record.Runs[0].EndEnvironment.PeakDrawCalls = 120;
            record.InkLatency.Begin(1);
            record.InkLatency.InkUpdated(1.01);
            record.InkLatency.Submitted(1.02);
            var now = new Dictionary<string, HashSet<string>>();
            CollectTypes(Parse(DiagnosticsExport.ToJson(record)), string.Empty, now);

            int compared = 0;
            foreach (string line in File.ReadAllLines(Path.Combine(Application.dataPath, "RoadsterRace/Tests/EditMode/Fixtures/u17-fields.txt")))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] parts = line.Split(' ');
                Assert.IsTrue(now.ContainsKey(parts[0]), "U1.7 field missing: " + parts[0]);
                if (parts[1] == "null") continue;
                var before = new HashSet<string>(parts[1].Split('|')) { "null" };
                CollectionAssert.IsSubsetOf(now[parts[0]], before, parts[0]);
                compared++;
            }
            Assert.Greater(compared, 80);
        }

        [Test]
        public void ARealU17ExportStillParsesAndItsDefinitionsStand()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "RoadsterRace/Tests/EditMode/Fixtures/u17-ink-proxy-capped-60.json"));
            Dictionary<string, object> before = Parse(json);
            Dictionary<string, object> now = Parse(DiagnosticsExport.ToJson(TwelveMinuteRecord()));
            Assert.AreEqual(before["schema"], now["schema"]);
            Assert.AreEqual(before["source"], now["source"]);
            Assert.IsFalse(before.ContainsKey("instrumentation"), "how a reader tells a U2.0 file from a U1.7 one");
            Assert.AreEqual("u2.0", At(now, "instrumentation", "version"));
            foreach (string scope in ((Dictionary<string, object>)before["scope"]).Keys)
            {
                Assert.AreEqual(At(before, "scope", scope), At(now, "scope", scope), "a U1.7 definition changed: " + scope);
            }
            Assert.Greater((double)At(before, "races", 0, "frames", "frameP95Ms"), 0);
        }

        [Test]
        public void ASimulatedRunExportsItsStepTimesAndRacesAndAReplayRunSaysItHasNone()
        {
            var session = new DiagnosticsSession("test",EpochBase);
            session.SetDevice(Device());
            session.BeginRun(Context(),Reading(),Environment(),EpochBase);
            for (int i = 1; i <= 100; i++) session.Simulation.Step(i);
            session.Simulation.Hash(7);
            session.Simulation.Dropped(12.5);
            session.Simulation.Race(new SimulatedRace { Id = "race", Difficulty = "easy", Ticks = 100, RecordedTicks = 90, Hash = "0b", ExpectedHash = "0a", HashesCompared = 2, FirstMismatchTick = 60, FinishTimes = new double?[] { 1.25,null } });
            session.Simulation.Race(new SimulatedRace { Id = "alone", Ticks = 5, RecordedTicks = 5, Hash = "0c", ExpectedHash = "0c", HashesCompared = 2, Match = true, FinishTimes = new double?[] { 1 } });
            session.EndRun(Reading(),Environment(),EpochBase+1);
            session.BeginRun(Context(),Reading(),Environment(),EpochBase+2);
            session.EndRun(Reading(),Environment(),EpochBase+3);
            Assert.IsNull(session.Simulation);
            string json = DiagnosticsExport.ToJson(session.Record);
            AssertEveryFieldFilledOrMarked(json);
            Dictionary<string, object> root = Parse(json);
            Assert.AreEqual(100.0,At(root,"races",0,"simulation","ticks"));
            Assert.AreEqual(50.0,At(root,"races",0,"simulation","stepUs","p50"));
            Assert.AreEqual(95.0,At(root,"races",0,"simulation","stepUs","p95"));
            Assert.AreEqual(99.0,At(root,"races",0,"simulation","stepUs","p99"));
            Assert.AreEqual(100.0,At(root,"races",0,"simulation","stepUs","max"));
            Assert.AreEqual(7.0,At(root,"races",0,"simulation","hashUs","max"));
            Assert.AreEqual(12.5,At(root,"races",0,"simulation","droppedMs"));
            Assert.AreEqual("easy",At(root,"races",0,"simulation","results",0,"difficulty"));
            Assert.AreEqual(90.0,At(root,"races",0,"simulation","results",0,"recordedTicks"));
            Assert.AreEqual(1.25,At(root,"races",0,"simulation","results",0,"finishTimes",0));
            Assert.AreEqual(false,At(root,"races",0,"simulation","results",0,"match"));
            Assert.AreEqual("0b",At(root,"races",0,"simulation","results",0,"hash"));
            Assert.AreEqual("0a",At(root,"races",0,"simulation","results",0,"expectedHash"));
            Assert.AreEqual(60.0,At(root,"races",0,"simulation","results",0,"firstMismatchTick"));
            Assert.AreEqual(true,At(root,"races",0,"simulation","results",1,"match"));
            Assert.IsNull(At(root,"races",0,"simulation","results",1,"firstMismatchTick"));
            Assert.IsNull(At(root,"races",1,"simulation"));
        }

        [Test]
        public void TheGateFiguresAreExportedPerRun()
        {
            Dictionary<string, object> root = Parse(DiagnosticsExport.ToJson(TwelveMinuteRecord()));
            object run = At(root, "races", 0);
            Assert.AreEqual("update-cadence", At(run, "frames", "intervalSource"));
            Assert.AreEqual(0.0, At(run, "frames", "missedFrames"));
            Assert.AreEqual(25.0, At(run, "frames", "missedThresholdMs"));

            Assert.AreEqual("present-to-present", At(run, "presentation", "intervalSource"));
            Assert.AreEqual(60.0, (double)At(run, "presentation", "effectiveFps"), 1e-3);
            Assert.AreEqual(16.667, (double)At(run, "presentation", "frameP95Ms"), 1e-9);
            Assert.AreEqual(16.667, (double)At(run, "presentation", "frameP99Ms"), 1e-9);
            Assert.AreEqual(0.0, At(run, "presentation", "missedFrames"));
            Assert.AreEqual(0, ((List<object>)At(run, "presentation", "stalls")).Count);

            Assert.AreEqual(4.0, At(run, "cpuGpu", "cpuMainThread", "p50Ms"));
            Assert.AreEqual(3.0, At(run, "cpuGpu", "cpuRenderThread", "p95Ms"));
            Assert.AreEqual(6.0, At(run, "cpuGpu", "gpu", "p95Ms"));
            Assert.AreEqual(0.0, At(run, "cpuGpu", "gpuMissing"));

            Assert.AreEqual(300_000_000.0, At(run, "memory", "sustainedBytes"));
            Assert.AreEqual(0.0, At(run, "memory", "growthBytes"));
            Assert.AreEqual(false, At(run, "memory", "growthFlagged"));
            Assert.AreEqual(0.0, At(run, "memory", "memoryWarnings"));
            Assert.AreEqual(At(root, "tenMinute", "racingMs"), At(run, "tenMinute", "racingMs"));
        }

        [Test]
        public void StallsAreExportedWithTheirTimes()
        {
            DiagnosticsSession session = Started(display: true);
            double t = Drive(session, 0, 1_000, display: true) + 285;
            session.Frame(t);
            session.EndRun(Reading(), Environment(), EpochBase + (long)t);
            object run = At(Parse(DiagnosticsExport.ToJson(session.Record)), "races", 0);
            Assert.AreEqual(285.0, (double)At(run, "frames", "stalls", 0, "ms"), 1e-9);
            Assert.AreEqual(t, (double)At(run, "frames", "stalls", 0, "runMs"), 1e-2);
            Assert.AreEqual(EpochBase + t, (double)At(run, "frames", "stalls", 0, "epochMs"), 1);
            Assert.AreEqual(1.0, At(run, "frames", "missedFrames"));
        }

        [Test]
        public void WithoutDisplayTimesPresentationIsNullAndSaysWhy()
        {
            DiagnosticsSession session = Started();
            Drive(session, 0, 1_000);
            session.NoteMemoryWarning(null, EpochBase + 500);
            session.EndRun(Reading(warnings: 1), Environment(), EpochBase + 1_000);
            string json = DiagnosticsExport.ToJson(session.Record);
            AssertEveryFieldFilledOrMarked(json);
            Dictionary<string, object> root = Parse(json);
            Assert.IsNull(At(root, "races", 0, "presentation"));
            Assert.IsNull(At(root, "races", 0, "cpuGpu"));
            Assert.AreEqual(1.0, At(root, "races", 0, "memory", "memoryWarnings"));
            Assert.AreEqual((double)(EpochBase + 500), At(root, "memoryWarnings", 0, "epochMs"));
            string reason = ((List<object>)root["unavailable"]).Cast<Dictionary<string, object>>()
                .Where(u => (string)u["path"] == "races[].presentation").Select(u => (string)u["reason"]).Single();
            StringAssert.Contains("not a substitute", reason);
        }

        private static object At(object node, params object[] path)
        {
            foreach (object step in path)
            {
                node = step is int ? ((List<object>)node)[(int)step] : ((Dictionary<string, object>)node)[(string)step];
            }
            return node;
        }

        [Test]
        public void ADeviceRecordHasEveryU010FieldFilledExceptTheOnesWithNoUnityEquivalent()
        {
            string json = DiagnosticsExport.ToJson(TwelveMinuteRecord());
            AssertEveryFieldFilledOrMarked(json);

            var unavailable = ((List<object>)Parse(json)["unavailable"]).Select(e => (string)((Dictionary<string, object>)e)["path"]).ToList();
            CollectionAssert.AreEquivalent(AlwaysUnavailable, unavailable);
        }

        [Test]
        public void ARecordFromAPlatformWithoutTheIosPluginMarksWhatItCannotReport()
        {
            var session = new DiagnosticsSession("unity-editor", EpochBase);
            session.SetDevice(new DeviceInfo { Machine = "Windows Editor", SystemName = "WindowsEditor", UnityVersion = "6000.3.30f1", GraphicsApi = "direct3d11", ScriptingBackend = "mono" });
            session.AddLaunch(new LaunchRecord { AtEpochMs = EpochBase, PageToSceneReadyMs = 400 });
            session.AddCircuitLoad(new LoadRecord { CircuitId = "bootstrap", Choice = "Mobile", Ms = 400, Boot = true });
            session.BeginRun(Context("landscape"), new PlatformReading { ManagedHeapBytes = 1 }, new RunEnvironment(), EpochBase);
            session.Frame(0);
            Drive(session, 0, 60_000);
            session.EndRun(new PlatformReading { ManagedHeapBytes = 2 }, new RunEnvironment(), EpochBase + 60_000);

            string json = DiagnosticsExport.ToJson(session.Record);
            AssertEveryFieldFilledOrMarked(json);

            var reasons = ((List<object>)Parse(json)["unavailable"]).Cast<Dictionary<string, object>>().ToDictionary(e => (string)e["path"], e => (string)e["reason"]);
            foreach (string path in new[]
                     {
                         "tenMinute", "probes[].physFootprintBytes", "probes[].availableBytes", "probes[].thermalState",
                         "probes[].lowPowerMode", "device.appBuild", "device.nativeWidth", "launches[].processToSceneReadyMs",
                         "races[].frames.cssWidth", "races[].frames.devicePixelRatio", "races[].start.physFootprintBytes", "launchTrace",
                     })
            {
                Assert.IsTrue(reasons.ContainsKey(path), path);
            }
            StringAssert.Contains("ten minutes", reasons["tenMinute"]);
            StringAssert.Contains("Not reported on this platform", reasons["probes[].physFootprintBytes"]);
            Assert.IsFalse(reasons.ContainsKey("probes[].managedHeapBytes"), "the managed heap is reported everywhere");
        }

        [Test]
        public void TheLaunchTraceIsExportedRawInSubmissionOrder()
        {
            DiagnosticsRecord record = TwelveMinuteRecord();
            record.LaunchTrace.PresentedMs[2] = 0;
            record.LaunchTrace.PresentedMs[69] = null;
            string json = DiagnosticsExport.ToJson(record);
            AssertEveryFieldFilledOrMarked(json);
            Dictionary<string, object> root = Parse(json);

            Assert.AreEqual(EpochBase + 0.123, (double)At(root, "launchTrace", "processStartEpochMs"), 5e-4);
            Assert.AreEqual(false, At(root, "launchTrace", "prewarmed"));
            Assert.AreEqual(1_300.0, At(root, "launchTrace", "clocks", "loaded", "hostMs"));
            Assert.AreEqual(EpochBase + 2_500.0, At(root, "launchTrace", "clocks", "ready", "epochMs"));
            Assert.AreEqual(0.0, At(root, "launchTrace", "readyFrame"));
            Assert.AreEqual(9_000.0, At(root, "launchTrace", "touchedMs"));
            var presented = (List<object>)At(root, "launchTrace", "presentedMs");
            Assert.AreEqual(70, presented.Count);
            Assert.AreEqual(70, ((List<object>)At(root, "launchTrace", "drawableIds")).Count);
            Assert.AreEqual(70, ((List<object>)At(root, "launchTrace", "submittedMs")).Count);
            Assert.AreEqual(3_546.667, presented[1]);
            Assert.AreEqual(0.0, presented[2], "never shown");
            Assert.IsNull(presented[69], "not reported yet");
        }

        [Test]
        public void ARecordWithNoRunsIsStillValidAndMarksTheDevice()
        {
            var session = new DiagnosticsSession("unity-test", EpochBase);
            string json = DiagnosticsExport.ToJson(session.Record);
            AssertEveryFieldFilledOrMarked(json);
            Dictionary<string, object> root = Parse(json);
            Assert.AreEqual(0, ((List<object>)root["races"]).Count);
            Assert.AreEqual(0.0, root["racingMs"]);
            Assert.IsNull(root["tenMinute"]);
            Assert.IsNull(At(root, "device", "machine"));
        }

        [Test]
        public void TheRecordUnderTenMinutesMarksTheTenMinuteReadingUnavailable()
        {
            DiagnosticsSession session = Started();
            double t = Drive(session, 0, 9 * 60_000);
            session.EndRun(Reading(), Environment(), EpochBase + (long)t);
            string json = DiagnosticsExport.ToJson(session.Record);
            AssertEveryFieldFilledOrMarked(json);
            Assert.IsNull(Parse(json)["tenMinute"]);
            StringAssert.Contains("\"path\": \"tenMinute\"", json);
        }

        [Test]
        public void TheHeaderIsFixedAndTheTextEndsInANewline()
        {
            string json = DiagnosticsExport.ToJson(TwelveMinuteRecord());
            StringAssert.StartsWith("{\n  \"schema\": 1,\n  \"source\": \"unity-u1.3\",\n  \"scope\": {\n    \"memory\": ", json);
            Assert.IsTrue(json.EndsWith("\n  ]\n}\n", StringComparison.Ordinal));
            Assert.IsFalse(json.Contains("\r"));
            Dictionary<string, object> root = Parse(json);
            Assert.AreEqual(1.0, root["schema"]);
            CollectionAssert.AreEqual(new[] { "memory", "thermal", "frames", "coldLaunch", "circuitLoad" }, ((Dictionary<string, object>)root["scope"]).Keys);
            foreach (object text in ((Dictionary<string, object>)root["scope"]).Values)
            {
                Assert.IsNotEmpty((string)text);
            }
            Assert.AreEqual("unity-test", root["buildId"]);
            Assert.AreEqual(DiagnosticsExport.Iso(EpochBase), root["startedAt"]);
        }

        [Test]
        public void FigureValuesAreCarriedThrough()
        {
            Dictionary<string, object> root = Parse(DiagnosticsExport.ToJson(TwelveMinuteRecord()));
            Assert.AreEqual("iPhone17,2", At(root, "device", "machine"));
            Assert.AreEqual(1320.0, At(root, "device", "nativeWidth"));
            Assert.AreEqual(120.0, At(root, "device", "maxFramesPerSecond"));
            Assert.AreEqual("il2cpp", At(root, "device", "scriptingBackend"));

            Assert.AreEqual(1130.0, At(root, "launches", 0, "processToSceneReadyMs"));
            Assert.AreEqual(true, At(root, "circuitLoads", 0, "boot"));

            var run = (Dictionary<string, object>)At(root, "races", 0);
            Assert.AreEqual("bootstrap", run["circuitId"]);
            Assert.AreEqual("portrait", run["orientation"]);
            Assert.AreEqual("metal", run["renderer"]);
            Assert.AreEqual(false, run["inProgress"]);
            Assert.AreEqual(0.0, run["racingMsBefore"]);
            Assert.AreEqual(60.0, (double)run["effectiveFps"], 0.1);
            Assert.AreEqual((double)At(run, "frames", "racingMs"), (double)At(root, "racingMs"));
            Assert.AreEqual(12 * 60 * 60, (double)At(run, "frames", "totalFrames"), 2);
            Assert.AreEqual(16.667, (double)At(run, "frames", "frameP50Ms"), 1e-9);
            Assert.AreEqual(16.667, (double)At(run, "frames", "frameMaxMs"), 1e-9);
            Assert.AreEqual(0.0, At(run, "frames", "over20Frames"));
            Assert.AreEqual(0.0, At(run, "frames", "hiddenIntervals"));
            Assert.AreEqual(false, At(run, "frames", "truncated"));
            Assert.AreEqual(false, At(run, "frames", "resized"));
            Assert.AreEqual("Mobile", At(run, "frames", "levelAtStart"));
            Assert.AreEqual(60.0, At(run, "frames", "targetFrameRate"));
            Assert.AreEqual(3.0, At(run, "frames", "devicePixelRatio"));

            Assert.AreEqual("nominal", At(run, "start", "thermalState"));
            Assert.AreEqual("fair", At(run, "end", "thermalState"));
            Assert.AreEqual(300_000_000.0, At(root, "tenMinute", "physFootprintBytes"));
            Assert.GreaterOrEqual((double)At(root, "tenMinute", "racingMs"), 600_000);

            Assert.AreEqual("nominal", At(root, "thermalChanges", 0, "state"));
            Assert.AreEqual("fair", At(root, "thermalChanges", 1, "state"));
        }

        [Test]
        public void EveryRunNamesItsRefreshModeAndTarget()
        {
            var session = DiagnosticsTestData.Started();
            DiagnosticsTestData.Drive(session, 0, 2000);
            session.EndRun(DiagnosticsTestData.Reading(), DiagnosticsTestData.Environment(), DiagnosticsTestData.EpochBase + 2000);
            var context = DiagnosticsTestData.Context();
            context.RefreshMode = RefreshModes.NativeMax;
            var env = DiagnosticsTestData.Environment();
            env.TargetFrameRate = 120;
            session.BeginRun(context, DiagnosticsTestData.Reading(), env, DiagnosticsTestData.EpochBase + 2000);
            session.Frame(2000);
            DiagnosticsTestData.Drive(session, 2000, 2000, 1000.0 / 120);
            session.EndRun(DiagnosticsTestData.Reading(), env, DiagnosticsTestData.EpochBase + 4000);
            Dictionary<string, object> root = Parse(DiagnosticsExport.ToJson(session.Record));
            Assert.AreEqual("capped-60", At(root, "races", 0, "refresh", "mode"));
            Assert.AreEqual(60.0, At(root, "races", 0, "refresh", "targetFrameRate"));
            Assert.AreEqual("native-max", At(root, "races", 1, "refresh", "mode"));
            Assert.AreEqual(120.0, At(root, "races", 1, "refresh", "targetFrameRate"));
            Assert.AreEqual(120.0, At(root, "races", 1, "frames", "targetFrameRate"));
        }

        [Test]
        public void TheInkProxyIsExportedAndLabelledNotDisplayLatency()
        {
            var session = DiagnosticsTestData.Started();
            var empty = Parse(DiagnosticsExport.ToJson(session.Record));
            Assert.AreEqual("input-to-ink-cpu-submission-proxy", At(empty, "inkLatencyProxy", "kind"));
            Assert.AreEqual(false, At(empty, "inkLatencyProxy", "displayLatency"));
            Assert.AreEqual(0.0, At(empty, "inkLatencyProxy", "strokes"));
            Assert.IsFalse(((List<object>)empty["unavailable"]).Cast<Dictionary<string, object>>()
                .Any(u => ((string)u["path"]).StartsWith("inkLatencyProxy")), "an empty proxy adds no unavailable paths");

            session.Record.InkLatency.Begin(10.000);
            session.Record.InkLatency.InkUpdated(10.004);
            session.Record.InkLatency.Submitted(10.009);
            session.Record.InkLatency.Begin(11.000);
            session.Record.InkLatency.InkUpdated(11.008);
            Dictionary<string, object> root = Parse(DiagnosticsExport.ToJson(session.Record));
            Assert.AreEqual(2.0, At(root, "inkLatencyProxy", "strokes"));
            Assert.AreEqual(4.0, (double)At(root, "inkLatencyProxy", "samples", 0, "updateMs"), 1e-6);
            Assert.AreEqual(9.0, (double)At(root, "inkLatencyProxy", "samples", 0, "submitMs"), 1e-6);
            Assert.AreEqual(4.0, (double)At(root, "inkLatencyProxy", "updateMs", "median"), 1e-6);
            Assert.AreEqual(8.0, (double)At(root, "inkLatencyProxy", "updateMs", "max"), 1e-6);
            Assert.AreEqual(1.0, At(root, "inkLatencyProxy", "submitMs", "count"));
            Assert.IsTrue(((List<object>)root["unavailable"]).Cast<Dictionary<string, object>>()
                .Any(u => (string)u["path"] == "inkLatencyProxy.samples[].submitMs"));
            StringAssert.Contains("not display latency", (string)At(root, "inkLatencyProxy", "definition"));
        }

        [Test]
        public void ASnapshotMarksTheOpenRunInProgress()
        {
            DiagnosticsSession session = Started();
            double t = Drive(session, 0, 20_000);
            DiagnosticsRecord snapshot = session.Snapshot(Reading(), Environment(), EpochBase + (long)t);
            Dictionary<string, object> root = Parse(DiagnosticsExport.ToJson(snapshot));
            Assert.AreEqual(true, At(root, "races", 0, "inProgress"));
            Assert.AreEqual(20_000.0, (double)At(root, "racingMs"), 2 * Step60Hz);
        }

        [Test]
        public void TheOutputIsTheSameWheneverItIsWrittenAndInEveryCulture()
        {
            DiagnosticsRecord record = TwelveMinuteRecord();
            string baseline = DiagnosticsExport.ToJson(record);
            Assert.AreEqual(baseline, DiagnosticsExport.ToJson(record));
            Assert.AreEqual(baseline, DiagnosticsExport.ToJson(TwelveMinuteRecord()));

            CultureInfo saved = CultureInfo.CurrentCulture;
            try
            {
                foreach (string name in new[] { "de-DE", "fr-FR", "ar-SA", "tr-TR" })
                {
                    CultureInfo.CurrentCulture = new CultureInfo(name);
                    string json = DiagnosticsExport.ToJson(record);
                    Assert.AreEqual(baseline, json, name);
                }
            }
            finally
            {
                CultureInfo.CurrentCulture = saved;
            }
            StringAssert.Contains("\"frameP50Ms\": 16.667,", baseline);
        }

        [Test]
        public void StringsAreEscapedAndSurviveARoundTrip()
        {
            const string nasty = "iPhone \"17\",2\\ \n\t\r \u0001 é 日本";
            DiagnosticsSession session = Started();
            session.SetDevice(new DeviceInfo { Machine = nasty });
            string json = DiagnosticsExport.ToJson(session.Record);
            Assert.AreEqual(nasty, At(Parse(json), "device", "machine"));
            StringAssert.Contains("\\u0001", json);
            Assert.IsFalse(json.Contains("\u0001"));
        }

        [Test]
        public void NonFiniteNumbersBecomeNullNotInvalidJson()
        {
            DiagnosticsSession session = Started();
            Drive(session, 0, 1_000);
            DiagnosticsRecord record = session.Snapshot(Reading(), new RunEnvironment { DevicePixelRatio = double.NaN, Scale = double.PositiveInfinity }, EpochBase);
            string json = DiagnosticsExport.ToJson(record);
            Assert.IsNotNull(Parse(json));
            Assert.IsNull(At(Parse(json), "races", 0, "frames", "devicePixelRatio"));
            Assert.IsNull(At(Parse(json), "races", 0, "frames", "scale"));
        }

        [Test]
        public void FileNamesFollowTheU010PatternAndStaySafe()
        {
            long at = new DateTimeOffset(2026, 12, 15, 10, 11, 12, 123, TimeSpan.Zero).ToUnixTimeMilliseconds();
            var record = new DiagnosticsRecord { Device = new DeviceInfo { Machine = "iPhone17,2" } };
            Assert.AreEqual("roadster-u13-iPhone17,2-2026-12-15T10-11-12-123Z.json", DiagnosticsExport.FileName(record, at));

            record.Device.Machine = "../a b/c:d";
            string name = DiagnosticsExport.FileName(record, at);
            Assert.AreEqual("roadster-u13-___a_b_c_d-2026-12-15T10-11-12-123Z.json", name);
            Assert.IsFalse(name.Contains("/") || name.Contains("\\") || name.Contains(":"));

            Assert.AreEqual("roadster-u13-device-1970-01-01T00-00-00-000Z.json", DiagnosticsExport.FileName(new DiagnosticsRecord(), 0));
            Assert.AreEqual("1970-01-01T00:00:00.000Z", DiagnosticsExport.Iso(0));
        }

        [Test]
        public void ThermalNamesMapBothWays()
        {
            Assert.AreEqual("nominal", ThermalStates.Name(ThermalState.Nominal));
            Assert.AreEqual("fair", ThermalStates.Name(ThermalState.Fair));
            Assert.AreEqual("serious", ThermalStates.Name(ThermalState.Serious));
            Assert.AreEqual("critical", ThermalStates.Name(ThermalState.Critical));
            Assert.AreEqual(ThermalState.Serious, ThermalStates.FromNative(2));
            Assert.IsNull(ThermalStates.FromNative(-1));
            Assert.IsNull(ThermalStates.FromNative(4));
        }
    }
}
