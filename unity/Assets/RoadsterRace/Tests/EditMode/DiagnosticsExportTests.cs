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
                         "races[].frames.cssWidth", "races[].frames.devicePixelRatio", "races[].start.physFootprintBytes",
                     })
            {
                Assert.IsTrue(reasons.ContainsKey(path), path);
            }
            StringAssert.Contains("ten minutes", reasons["tenMinute"]);
            StringAssert.Contains("Not reported on this platform", reasons["probes[].physFootprintBytes"]);
            Assert.IsFalse(reasons.ContainsKey("probes[].managedHeapBytes"), "the managed heap is reported everywhere");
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
