using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Xml.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Diagnostics;
using RoadsterRace.Runtime;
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

            public FakePresents Presents;
            public FakeWork Work;
            public IPresentSource StartPresentSource() => Presents;
            public IFrameWorkSource StartFrameWorkSource() => Work;
        }

        /// <summary>A display on its own clock, 1,000 s ahead of the recorder's.</summary>
        private sealed class FakePresents : IPresentSource
        {
            private const double Ahead = 1_000_000;
            private readonly System.Collections.Generic.Queue<PresentSample> _waiting = new System.Collections.Generic.Queue<PresentSample>();
            public Func<double> Clock;
            public double NowMs => Clock() + Ahead;

            public void Show(double submitted, double presented) =>
                _waiting.Enqueue(new PresentSample { SubmittedMs = submitted + Ahead, PresentedMs = presented + Ahead });

            public int Drain(PresentSample[] buffer, out int lost)
            {
                int count = 0;
                while (count < buffer.Length && _waiting.Count > 0) buffer[count++] = _waiting.Dequeue();
                lost = 0;
                return count;
            }

            public int ReadyMarks;
            public void MarkReady() => ReadyMarks++;

            public LaunchTrace ReadLaunch() => new LaunchTrace
            {
                ReadyFrame = 0, Capacity = 4, DrawableIds = new double[] { 5 }, SubmittedMs = new double[] { 1 }, PresentedMs = new double?[] { 2 },
            };
        }

        private sealed class FakeWork : IFrameWorkSource
        {
            private bool _backlogRead;

            public int Drain(FrameWork[] buffer)
            {
                if (!_backlogRead)
                {
                    // What Unity's history holds at the first Update: frames from before any run.
                    _backlogRead = true;
                    for (int i = 0; i < buffer.Length; i++) buffer[i] = new FrameWork { CpuFrameMs = 4_570, CpuMainThreadMs = 400, GpuMs = 99 };
                    return buffer.Length;
                }
                buffer[0] = new FrameWork { CpuFrameMs = 16, CpuMainThreadMs = 5, CpuRenderThreadMs = 4, GpuMs = 7 };
                return 1;
            }
        }

        private FakePlatform _platform;
        private double _now;
        private DiagnosticsRecorder _recorder;
        private readonly System.Collections.Generic.List<string> _files = new System.Collections.Generic.List<string>();

        [SetUp]
        public void SetUp()
        {
            // The app of the test before would report its own frames to this test's recorder.
            var app = UnityEngine.Object.FindAnyObjectByType<BootstrapInfo>();
            if (app) UnityEngine.Object.DestroyImmediate(app.gameObject);
            // Replace the recorder that started with the player so this test owns the only one.
            if (DiagnosticsRecorder.Instance != null)
            {
                UnityEngine.Object.DestroyImmediate(DiagnosticsRecorder.Instance.gameObject);
            }
            _platform = new FakePlatform();
            _now = 5_000;
            CreateRecorder();
        }

        private void CreateRecorder()
        {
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

        /// <summary>Starts over with a platform that reports display and CPU/GPU times.</summary>
        private FakePresents WithDisplay()
        {
            UnityEngine.Object.DestroyImmediate(_recorder.gameObject);
            _platform.Presents = new FakePresents { Clock = () => _now };
            _platform.Work = new FakeWork();
            CreateRecorder();
            return _platform.Presents;
        }

        /// <summary>Frames each submitted 1 ms after its Update, shown 30 ms later and reported in the next frame.</summary>
        private IEnumerator ShownFrames(FakePresents display, int frames, double stepMs)
        {
            for (int i = 0; i < frames; i++)
            {
                yield return Frames(1, stepMs);
                display.Show(_now + 1, _now + 31);
            }
        }

        private RunRecord EndedRun()
        {
            _files.Add(_recorder.Export(false).Path);
            return _recorder.Session.Record.Runs[0];
        }

        /// <summary>U3.1.5: every measured screen has a run of its own, and afterwards the replay's name is back.</summary>
        [UnityTest]
        public IEnumerator ANamedScreenHasItsOwnRun()
        {
            FakePresents display = WithDisplay();
            _recorder.SetReplay("coastal-launch","Newport Island",4,"High",1);
            yield return ShownFrames(display,3,100);
            _recorder.SetScreen("played-race-ugui-4",4,2);
            _recorder.SetScreen("played-race-ugui-4",4,2);
            yield return ShownFrames(display,3,100);
            _recorder.SetScreen(null);
            yield return ShownFrames(display,3,100);
            EndedRun();
            var runs = _recorder.Session.Record.Runs;
            string[] modes = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(runs,r => r.Context.Mode + " " + r.Context.Cars + " " + r.Context.Laps));
            CollectionAssert.AreEqual(new[] { "rendering-only-replay-4  ","played-race-ugui-4 4 2","rendering-only-replay-4  " },
                System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Skip(modes,modes.Length-3)));
        }

        [UnityTest]
        public IEnumerator DisplayTimesAreMeasuredApartFromUpdateAndPausesAreExcluded()
        {
            FakePresents display = WithDisplay();
            yield return ShownFrames(display, 11, 100);
            _now += 10;
            _recorder.SendMessage("OnApplicationPause", true);
            _recorder.SendMessage("OnApplicationPause", false);
            yield return ShownFrames(display, 1, 3_600_000);
            yield return ShownFrames(display, 10, 50);
            RunRecord run = EndedRun();

            Assert.AreEqual(20, run.Presentation.Intervals.TotalFrames, "ten either side of the pause");
            Assert.AreEqual(1_500, run.Presentation.Intervals.ActiveMs, 1e-3);
            Assert.AreEqual(1, run.Presentation.Intervals.HiddenIntervals);
            Assert.AreEqual(1, run.Frames.HiddenIntervals);
            Assert.AreEqual(5, run.Work.CpuMainThread.P50);
            Assert.AreEqual(7, run.Work.Gpu.P95);
            Assert.AreEqual(16, run.Work.CpuFrame.Max, "the engine's history from before the run is not in it");
        }

        [UnityTest]
        public IEnumerator TheLaunchIsReadyOnceAtTheFirstSceneFrameAfterTheSplash()
        {
            FakePresents display = WithDisplay();
            yield return ShownFrames(display, 1, 100);
            _recorder.SceneRendered(false);
            Assert.AreEqual(0, display.ReadyMarks, "the splash is still showing");
            _recorder.SceneRendered(true);
            _recorder.SceneRendered(true);
            Assert.AreEqual(1, display.ReadyMarks);
        }

        [UnityTest]
        public IEnumerator TheLaunchTraceKeepsTheFirstTouchAndTheFirstInterruption()
        {
            FakePresents display = WithDisplay();
            yield return ShownFrames(display, 1, 100);
            EndedRun();
            Assert.AreEqual(5, _recorder.Session.Record.LaunchTrace.DrawableIds[0]);
            Assert.IsNull(_recorder.Session.Record.LaunchTrace.TouchedMs);
            Assert.IsNull(_recorder.Session.Record.LaunchTrace.InterruptedMs);

            double touched = display.NowMs;
            _recorder.Touched();
            yield return ShownFrames(display, 1, 100);
            _recorder.Touched();
            double interrupted = display.NowMs;
            _recorder.SendMessage("OnApplicationFocus", false);
            yield return ShownFrames(display, 1, 100);
            _recorder.SendMessage("OnApplicationPause", true);
            EndedRun();
            Assert.AreEqual(touched, _recorder.Session.Record.LaunchTrace.TouchedMs);
            Assert.AreEqual(interrupted, _recorder.Session.Record.LaunchTrace.InterruptedMs);
        }

        [UnityTest]
        public IEnumerator MenusAreExcludedFromUpdateAndDisplayIntervals()
        {
            FakePresents display = WithDisplay();
            yield return ShownFrames(display, 11, 100);
            _now += 10;
            _recorder.SetGameplay(false);
            yield return ShownFrames(display, 20, 100);
            _now += 10;
            _recorder.SetGameplay(true);
            yield return ShownFrames(display, 11, 100);
            RunRecord run = EndedRun();

            Assert.AreEqual(20, run.Frames.TotalFrames);
            Assert.AreEqual(21, run.Frames.ExcludedIntervals, "twenty that open or stay in the menu and the one that leaves it");
            Assert.AreEqual(2_000, run.Frames.ActiveMs, 1e-3);
            Assert.AreEqual(20, run.Presentation.Intervals.TotalFrames);
            Assert.AreEqual(21, run.Presentation.Intervals.ExcludedIntervals);
        }

        [UnityTest]
        public IEnumerator StallsCarryTheWallClockAndMemoryWarningsAreRecorded()
        {
            FakePresents display = WithDisplay();
            yield return ShownFrames(display, 3, 16);
            yield return ShownFrames(display, 1, 285);
            double stalled = _now;
            yield return ShownFrames(display, 2, 16);
            _recorder.SendMessage("OnLowMemory");
            RunRecord run = EndedRun();

            Assert.AreEqual(1, run.Frames.Stalls.Length);
            Assert.AreEqual(285, run.Frames.Stalls[0].Ms, 1e-6);
            Assert.AreEqual(2_000_000 + stalled, run.Frames.Stalls[0].EpochMs.Value, 1);
            Assert.AreEqual(2_000_000 + stalled + 31, run.Presentation.Intervals.Stalls[0].EpochMs.Value, 1);
            Assert.AreEqual(1, run.Memory.Warnings);
            Assert.AreEqual(250_000_000, _recorder.Session.Record.MemoryWarnings[0].PhysFootprintBytes);
        }

        [UnityTest]
        public IEnumerator WithoutDisplayTimesNoneAreExportedRatherThanUpdateTimes()
        {
            yield return Frames(21, 100);
            StringAssert.Contains(" fps · shown n/a", _recorder.Status);
            RunRecord run = EndedRun();
            Assert.AreEqual(20, run.Frames.TotalFrames);
            Assert.IsNull(run.Presentation);
            _recorder.SceneRendered(true);
            Assert.IsNull(_recorder.Session.Record.LaunchTrace);
        }

        internal static XElement Read(string json)
        {
            // A strict reader: a comma or bracket too many fails here.
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(System.Text.Encoding.UTF8.GetBytes(json), System.Xml.XmlDictionaryReaderQuotas.Max))
                return XElement.Load(reader);
        }

        /// <summary>U3.3.17: a long frame is named with what was noted since the frame before it, and with nothing of its neighbours.</summary>
        [UnityTest]
        public IEnumerator ALongFrameIsExportedWithWhatTheAppDid()
        {
            WithDisplay();
            _recorder.SetReplay("coastal-launch", "Newport Island", 4, "Medium", .5f);
            yield return Frames(3, 16);
            DiagnosticsRecorder.Note("an ordinary frame");
            yield return Frames(1, 16);
            DiagnosticsRecorder.Note("loads a \"thing\"", 90);
            DiagnosticsRecorder.Note("loads a \"thing\"", 30.5);
            DiagnosticsRecorder.Note("goes on");
            yield return Frames(1, 150);
            DiagnosticsRecorder.Note("the frame after it");
            yield return Frames(2, 100);
            // Nobody noted anything, and the screen changes in it: the runs of the record do not hold such a frame.
            _recorder.SetScreen("home");
            yield return Frames(1, 120);
            _recorder.SendMessage("OnApplicationPause", true);
            _recorder.SendMessage("OnApplicationPause", false);
            yield return Frames(1, 60_000);
            yield return Frames(3, 16);
            ExportResult result = _recorder.Export(false);
            _files.Add(result.Path);

            XElement root = Read(result.Json);
            Assert.AreEqual("1", root.Element("schema").Value, "the record itself is as before");
            XElement[] frames = root.Element("longFrames").Element("frames").Elements().ToArray();
            Assert.AreEqual(2, frames.Length, "100 ms is not over 100, and the background does not count");
            Assert.AreEqual("150", frames[0].Element("ms").Value);
            Assert.AreEqual("rendering-only-replay-4", frames[0].Element("screen").Value);
            CollectionAssert.AreEqual(new[] { "loads a \"thing\" 120.5", "goes on " }, frames[0].Element("did").Elements().Select(d => d.Element("what").Value + " " + d.Element("ms").Value));
            Assert.AreEqual("16", frames[0].Element("engine").Element("frameMs").Value);
            Assert.AreEqual("home", frames[1].Element("screen").Value);
            CollectionAssert.AreEqual(new[] { "shows home" }, frames[1].Element("did").Elements().Select(d => d.Element("what").Value));

            XElement[] runs = root.Element("memoryParts").Element("runs").Elements().ToArray();
            Assert.AreEqual(root.Element("races").Elements().Count(), runs.Length, "one for every run");
            Assert.AreEqual("home Medium 250000000", string.Join(" ", new[] { "screen", "tier", "physFootprintBytes" }.Select(name => runs.Last().Element(name).Value)));
            Assert.Greater(long.Parse(runs.Last().Element("unityUsedBytes").Value), 0);
            Assert.Greater(long.Parse(runs.Last().Element("managedUsedBytes").Value), 0);
        }

        /// <summary>The list ends where the stalls of the record end, and the export says how many frames came after.</summary>
        [Test]
        public void ALongFrameThatFindsNoRoomIsCounted()
        {
            using var details = new RecordDetails();
            for (int i = 1; i <= FrameSampler.MaxStalls + 3; i++) details.Frame(100 + i, true, i);
            XElement list = Read(details.AddTo("{\n  \"schema\": 1\n}\n")).Element("longFrames");
            Assert.AreEqual("3", list.Element("dropped").Value);
            CollectionAssert.AreEqual(Enumerable.Range(1, FrameSampler.MaxStalls).Select(i => i.ToString()), list.Element("frames").Elements().Select(f => f.Element("epochMs").Value));
        }

        [UnityTest]
        public IEnumerator AnOrdinaryFrameWithNotesAllocatesNothing()
        {
            using var details = new RecordDetails();
            string[] notes = { "updates the app", "prepares the picture", "goes to Racing" };
            void Frame(double ms)
            {
                foreach (string note in notes) details.Note(note, 1);
                details.Note(notes[0], .5);
                details.Work(new FrameWork { CpuFrameMs = ms });
                details.Frame(ms, true, 1);
            }
            Frame(16);
            var meter = new AllocationMeter();
            yield return meter.Open();
            meter.Run(() => { for (int i = 0; i < 600; i++) Frame(16.7); });
            int planted = meter.Run(() => Frame(101));
            yield return meter.Read();
            meter.Close();
            Assert.AreEqual(0, meter.Count(0), string.Join("\n", meter.All));
            Assert.Greater(meter.Count(planted), 0, "a long frame is kept, and the meter sees it");
            Assert.AreEqual(1, details.Frames.Count);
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
