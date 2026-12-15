using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using RoadsterRace.Core.Diagnostics;
using RoadsterRace.Runtime.Diagnostics;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>The recorder on a fake clock and a fake platform: frames, readings, thermal polling, pause and export wiring.</summary>
    public sealed class DiagnosticsRecorderTests
    {
        [Serializable]
        private sealed class Header
        {
            public int schema;
            public string source;
            public string buildId;
            public long racingMs;
        }

        private sealed class FakePlatform : IDiagnosticsPlatform
        {
            public ThermalState Thermal = ThermalState.Nominal;
            public int Reads;
            public readonly System.Collections.Generic.List<string> Shared = new System.Collections.Generic.List<string>();

            public DeviceInfo ReadDevice()
            {
                return new DeviceInfo { Machine = "iPhone17,2", SystemName = "iOS", SystemVersion = "26.2", AppVersion = "0.1.0", AppBuild = "1" };
            }

            public PlatformReading Read()
            {
                Reads++;
                return new PlatformReading
                {
                    Thermal = Thermal,
                    PhysFootprintBytes = 250_000_000,
                    AvailableBytes = 3_000_000_000,
                    LowPowerMode = false,
                    ManagedHeapBytes = 10_000_000,
                };
            }

            public DisplayMetrics ReadDisplay()
            {
                return new DisplayMetrics { PointsWidth = 440, PointsHeight = 956, Scale = 3 };
            }

            public long? ProcessStartEpochMs()
            {
                return 1_000_000;
            }

            public bool Share(string path)
            {
                Shared.Add(path);
                return true;
            }
        }

        private FakePlatform _platform;
        private double _now;
        private DiagnosticsRecorder _recorder;
        private readonly System.Collections.Generic.List<string> _files = new System.Collections.Generic.List<string>();

        [SetUp]
        public void SetUp()
        {
            // Replace the recorder that started with the player so this test owns the only one.
            if (DiagnosticsRecorder.Instance != null)
            {
                UnityEngine.Object.DestroyImmediate(DiagnosticsRecorder.Instance.gameObject);
            }
            _platform = new FakePlatform();
            _now = 5_000;
            // Inactive until the test starts it, so no Update runs between SetUp and the test body.
            var host = new GameObject("DiagnosticsTest");
            host.SetActive(false);
            _recorder = host.AddComponent<DiagnosticsRecorder>();
            _recorder.Initialize(_platform, () => _now, () => 2_000_000 + (long)_now, 4_000, 1_900_000);
        }

        [TearDown]
        public void TearDown()
        {
            if (_recorder != null)
            {
                UnityEngine.Object.DestroyImmediate(_recorder.gameObject);
            }
            foreach (string path in _files)
            {
                if (File.Exists(path)) File.Delete(path);
            }
            string autosave = Path.Combine(Application.persistentDataPath, DiagnosticsRecorder.AutosaveFileName);
            if (File.Exists(autosave)) File.Delete(autosave);
        }

        /// <summary>Lets Unity run <paramref name="frames"/> frames, moving the fake clock <paramref name="stepMs"/> before each.</summary>
        private IEnumerator Frames(int frames, double stepMs)
        {
            _recorder.gameObject.SetActive(true);
            for (int i = 0; i < frames; i++)
            {
                _now += stepMs;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TheFirstFrameRecordsTheColdLaunchAndStartsARun()
        {
            Assert.AreEqual(0, _recorder.Session.Record.Launches.Count, "no launch before the first frame");
            yield return Frames(1, 100);

            DiagnosticsRecord record = _recorder.Session.Record;
            Assert.AreEqual(1, record.Launches.Count);
            // Process start 1,000,000; first managed code 1,900,000; first frame at fake 5,100 (epoch 2,005,100).
            Assert.AreEqual(900_000, record.Launches[0].ProcessToPageMs);
            Assert.AreEqual(1_005_100, record.Launches[0].ProcessToSceneReadyMs);
            Assert.AreEqual(1_100, record.Launches[0].PageToSceneReadyMs);
            Assert.AreEqual(1, record.CircuitLoads.Count);
            Assert.IsTrue(record.CircuitLoads[0].Boot);
            Assert.AreEqual("iPhone17,2", record.Device.Machine);
            Assert.IsTrue(_recorder.Session.Running);
            Assert.AreEqual(1, record.Probes.Count, "the start reading");
            Assert.AreEqual(1, record.ThermalChanges.Count);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator FramesAccumulateAndAReadingIsTakenEveryFifteenActiveSeconds()
        {
            yield return Frames(1, 10);                 // first frame: opens the interval
            yield return Frames(200, 100);              // 20 s of 100 ms frames
            DiagnosticsSession session = _recorder.Session;
            Assert.AreEqual(20_000, session.ActiveMs, 1);
            Assert.AreEqual(200, session.ActiveFrames);
            Assert.AreEqual(2, session.Record.Probes.Count, "the start reading and the one at 15 s");
            Assert.AreEqual(15_000, session.Record.Probes[1].ActiveMs);
        }

        [UnityTest]
        public IEnumerator ThermalStateIsPolledOnceASecondAndOnlyChangesAreKept()
        {
            yield return Frames(1, 10);
            yield return Frames(3, 1_000);
            _platform.Thermal = ThermalState.Fair;
            yield return Frames(3, 1_000);
            var changes = _recorder.Session.Record.ThermalChanges;
            Assert.AreEqual(2, changes.Count);
            Assert.AreEqual(ThermalState.Nominal, changes[0].State);
            Assert.AreEqual(ThermalState.Fair, changes[1].State);
        }

        [UnityTest]
        public IEnumerator PausingHidesTheIntervalAndAutosavesTheRecord()
        {
            yield return Frames(1, 10);
            yield return Frames(10, 100);
            _recorder.SendMessage("OnApplicationPause", true);
            string autosave = Path.Combine(Application.persistentDataPath, DiagnosticsRecorder.AutosaveFileName);
            Assert.IsTrue(File.Exists(autosave), "written when the app goes to the background");
            var header = JsonUtility.FromJson<Header>(File.ReadAllText(autosave));
            Assert.AreEqual(DiagnosticsRecord.Schema, header.schema);
            Assert.AreEqual(1_000, header.racingMs, 1);

            _recorder.SendMessage("OnApplicationPause", false);
            yield return Frames(1, 3_600_000);          // an hour away
            yield return Frames(5, 100);
            DiagnosticsSession session = _recorder.Session;
            Assert.AreEqual(1_500, session.ActiveMs, 1, "the hour is not active time");
            session.EndRun(new PlatformReading(), new RunEnvironment(), 0);
            Assert.AreEqual(1, session.Record.Runs[0].Frames.HiddenIntervals);
        }

        [UnityTest]
        public IEnumerator ExportWritesTheRecordSharesItAndKeepsMeasuring()
        {
            yield return Frames(1, 10);
            yield return Frames(30, 100);

            ExportResult result = _recorder.Export(true);
            _files.Add(result.Path);

            Assert.IsTrue(File.Exists(result.Path));
            StringAssert.StartsWith(Application.persistentDataPath.Replace('\\', '/'), result.Path.Replace('\\', '/'));
            StringAssert.Contains("roadster-u13-iPhone17,2-", Path.GetFileName(result.Path));
            Assert.AreEqual(result.Json, File.ReadAllText(result.Path));
            var header = JsonUtility.FromJson<Header>(result.Json);
            Assert.AreEqual(1, header.schema);
            Assert.AreEqual("unity-u1.3", header.source);
            Assert.AreEqual(DiagnosticsRecorder.BuildId(), header.buildId);
            Assert.AreEqual(3_000, header.racingMs, 1);
            Assert.IsTrue(result.Shared);
            CollectionAssert.AreEqual(new[] { result.Path }, _platform.Shared);
            Assert.IsFalse(File.ReadAllBytes(result.Path).Length > 3 && File.ReadAllBytes(result.Path)[0] == 0xEF, "no byte-order mark");

            DiagnosticsSession session = _recorder.Session;
            Assert.IsTrue(session.Running, "a new run continues the record");
            Assert.AreEqual(1, session.Record.Runs.Count);
            yield return Frames(10, 100);
            // The new run opens on its first frame, so the interval spanning the export is in neither run.
            Assert.AreEqual(3_900, session.ActiveMs, 1);
            Assert.AreEqual(3_000, session.Record.ActiveMs, 1, "the first run is carried");
        }

        [UnityTest]
        public IEnumerator CopyStyleExportDoesNotOpenTheShareSheet()
        {
            yield return Frames(2, 100);
            ExportResult result = _recorder.Export(false);
            _files.Add(result.Path);
            Assert.IsFalse(result.Shared);
            Assert.IsEmpty(_platform.Shared);
        }

        [Test]
        public void NothingCanBeExportedBeforeTheFirstFrame()
        {
            Assert.Throws<InvalidOperationException>(() => _recorder.Export(false));
        }

        [Test]
        public void TheBuildIdNamesTheVersionAndTheBuild()
        {
            StringAssert.StartsWith("unity-" + Application.version + "-", DiagnosticsRecorder.BuildId());
        }
    }
}
