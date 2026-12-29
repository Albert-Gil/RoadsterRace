using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>U3.1.3: a played race through the app's own phases, with no screens yet.</summary>
    public sealed class RaceFlowPlayTests
    {
        private static RaceScript s_script;
        private BootstrapInfo _app;
        private ScriptedRace _race;

        [UnitySetUp]
        public IEnumerator Open()
        {
            if (s_script == null)
            {
                using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Race/Tahoe").bytes),CompressionMode.Decompress);
                s_script = RaceScript.Read(stream);
            }
            _race = s_script.Races.First(r => r.Id == "solo-normal-snowy-tahoe-1l");
            SceneManager.LoadScene(0);
            yield return null;
            yield return null;
            _app = Object.FindAnyObjectByType<BootstrapInfo>();
            _app.SendMessage("OnApplicationFocus",true);
            // One tick per frame, so that a press can be made for its recorded tick.
            Time.captureDeltaTime = 1/60f;
            foreach (var phase in new[] { GamePhase.Setup,GamePhase.Drawing }) Assert.IsTrue(_app.Flow.Go(phase));
        }

        [TearDown]
        public void Close()
        {
            Time.captureDeltaTime = 0;
            Application.targetFrameRate = 60;
        }

        private IEnumerator Until(GamePhase phase,int frames = 3000)
        {
            for (int i = 0; i < frames && _app.Flow.Current != phase; i++) yield return null;
            Assert.AreEqual(phase,_app.Flow.Current,"not reached in " + frames + " frames");
        }

        // Real time: the worker does not know about captureDeltaTime.
        private IEnumerator Built(GamePhase from)
        {
            Assert.IsTrue(_app.Race.Preparing);
            for (float end = Time.realtimeSinceStartup+60; _app.Race.Preparing && Time.realtimeSinceStartup < end;)
            {
                Assert.AreEqual(from,_app.Flow.Current,"the screen stays until the race is ready");
                yield return null;
            }
            Assert.AreEqual(GamePhase.Countdown,_app.Flow.Current);
        }

        private IEnumerator Start(CompiledRoute[] line)
        {
            Assert.IsFalse(_app.Race.Start(new RaceSetup(s_script.Track,line)),"no race starts from Drawing");
            var compiled = _app.Race.Compile(s_script.Track,_race.Lines[0]);
            while (!compiled.IsCompleted) yield return null;
            line[0] = compiled.Result.Route;
            Assert.IsTrue(_app.Flow.Go(GamePhase.Preview));
            var setup = new RaceSetup(s_script.Track,line) { Rivals = 3,Difficulty = _race.Difficulty.Value,Seed = _race.Seed };
            Assert.IsTrue(_app.Race.Start(setup));
            Assert.IsFalse(_app.Race.Start(setup),"one race at a time");
            yield return Built(GamePhase.Preview);
        }

        private IEnumerator Play(int until = int.MaxValue)
        {
            var session = _app.Race.Session;
            int next = _race.Presses.TakeWhile(p => p.Tick < session.Tick).Count();
            while (_app.Flow.Current != GamePhase.Results && session.Tick < until)
            {
                for (; _app.Flow.Current == GamePhase.Racing && next < _race.Presses.Count && _race.Presses[next].Tick == session.Tick; next++)
                    _app.Race.Press(0,_race.Presses[next].Ability == "hop" ? Ability.Hop : Ability.Thrust);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AFullRaceWithAnInterruptionAndARestartRepeatsTheRecording()
        {
            var phases = new List<GamePhase>();
            yield return Start(new CompiledRoute[1]);
            _app.Flow.Changed += (_,to) => phases.Add(to);
            var session = _app.Race.Session;
            var events = new List<PlayerEvent>();
            session.Happened += events.Add;
            yield return Play(600);
            Assert.AreEqual(GamePhase.Racing,_app.Flow.Current);

            // The app goes to the background, comes back and waits for the player.
            _app.SendMessage("OnApplicationPause",true);
            _app.SendMessage("OnApplicationPause",false);
            Assert.AreEqual(GamePhase.Paused,_app.Flow.Current);
            for (int i = 0; i < 20; i++) yield return null;
            Assert.AreEqual(600,session.Tick);
            Assert.IsFalse(_app.Race.Press(0,Ability.Thrust));
            Assert.IsTrue(_app.Race.Resume());
            yield return Play();
            Assert.AreEqual(_race.Ticks,session.Tick);
            Assert.AreEqual(_race.Hashes.Last(),StateHash.Compute(session.Race.Snapshot()));
            Assert.AreEqual(4,events.Count(e => e.Event.Type == "finish"));
            CollectionAssert.AreEqual(new[] { GamePhase.Racing,GamePhase.Paused,GamePhase.Countdown,GamePhase.Racing,GamePhase.Results },phases);

            Assert.IsTrue(_app.Race.Restart());
            yield return Built(GamePhase.Results);
            Assert.AreNotSame(session,_app.Race.Session);
            yield return Play();
            Assert.AreEqual(_race.Hashes.Last(),StateHash.Compute(_app.Race.Session.Race.Snapshot()));
        }

        [UnityTest]
        public IEnumerator LeavingCancelsTheRaceAndAFailureShowsTheErrorPhase()
        {
            yield return Start(new CompiledRoute[1]);
            yield return Until(GamePhase.Racing);
            Assert.IsTrue(_app.Race.Pause());
            Assert.IsTrue(_app.Race.Restart());
            Assert.IsTrue(_app.Flow.Go(GamePhase.Welcome));
            Assert.IsFalse(_app.Race.Preparing);
            Assert.IsNull(_app.Race.Session);
            Assert.IsFalse(_app.Race.Restart());
            for (int i = 0; i < 60; i++) yield return null;
            Assert.AreEqual(GamePhase.Welcome,_app.Flow.Current);

            foreach (var phase in new[] { GamePhase.Setup,GamePhase.Drawing,GamePhase.Preview }) Assert.IsTrue(_app.Flow.Go(phase));
            LogAssert.Expect(LogType.Exception,new Regex(".+"));
            Assert.IsTrue(_app.Race.Start(new RaceSetup(s_script.Track,new CompiledRoute[1])));
            yield return Until(GamePhase.Error);
        }

        /// <summary>
        /// From the lifted line to the race and again for Restart, on every circuit, the main thread is never held for a 60 Hz
        /// frame. It measures the time between frames, not only inside them, because a garbage collection caused by the worker
        /// stops the main thread anywhere. The first collection of a new worker thread is the longest (over 20 ms while the worker
        /// had an 8 MB stack); the last stage only makes sure that at least two happen while it is measured. It runs in the app
        /// itself: Unity spreads a collection over real frames, which an EditMode test does not have.
        /// Loading and warm-up before it are behind a menu, where nobody draws or drives, and have a limit of their own (U3.2.8.b.10).
        /// Time in which the graphics driver of the PC held the main thread is kept apart, by name (<c>GraphicsLock</c>, U3.3.16).
        /// </summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator StartAndRestartNeverHoldTheMainThreadOnAnyCircuit()
        {
            // As for a player: the stage screen does not let him draw before the circuit is loaded and the warm-up has run.
            using var watch = new Watch(_app);
            yield return OpenSetup(watch,0);
            Assert.IsEmpty(watch.Over(SetupLimit),"race setup");
            _app.Ui.Settings.Race.DrawingMode = RoadsterRace.Game.Drawings.DrawingMode.Whole;
            Assert.IsTrue(_app.Flow.Go(GamePhase.Drawing));
            // No waiting for the next 60 Hz frame, so that a frame takes only as long as its work.
            Application.targetFrameRate = -1;
            var lines = new List<string>();
            var slow = new List<string>();
            string circuit = "";
            var report = new List<string>();
            // Runs frames until done and reports the longest time between two of them.
            IEnumerator Stage(string name,System.Action call,System.Func<bool> done)
            {
                int collections = System.GC.CollectionCount(0);
                double longest = 0, start = Time.realtimeSinceStartupAsDouble, last = start;
                watch.Begin(circuit + " " + name);
                call();
                do
                {
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble;
                    longest = System.Math.Max(longest,now-last-watch.Frame()/1000);
                    last = now;
                    Assert.Less(now-start,120,circuit + " " + name);
                } while (!done());
                report.Add($"{name} {(last-start)*1000:0} ms, longest frame {longest*1000:0.0}, {System.GC.CollectionCount(0)-collections} GC, heap {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong()>>20} MB");
                if (longest > 1/60.0) slow.Add($"{circuit} {name} {longest*1000:0.0} ms");
            }
            IEnumerator Race()
            {
                yield return Stage("countdown",() => { },() => _app.Flow.Current == GamePhase.Racing);
                yield return Stage("300 ticks",() => { },() => _app.Race.Session.Tick >= 300);
            }

            foreach (string name in Resources.LoadAll<TextAsset>("Corpus").Select(a => a.name).Where(n => n != "Q146").ToArray())
            {
                circuit = name;
                report.Clear();
                using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Corpus/" + name).bytes),CompressionMode.Decompress);
                var script = RaceScript.Read(stream);
                var race = script.Races.First(r => r.Set == "solo-u2");
                // Loading the pack is the test's own work.
                yield return null;
                yield return null;
                System.Threading.Tasks.Task<RouteResult> line = null;
                yield return Stage("line",() => line = _app.Race.Compile(script.Track,race.Lines[0]),() => line.IsCompleted);
                Assert.IsTrue(line.Result.Ok,name);
                // The screens belong to Newport and want a line of their own; the race behind them is this circuit's.
                var end = Drawn();
                yield return null;
                yield return Stage("preview",end,() => _app.Flow.Current == GamePhase.Preview);
                var setup = new RaceSetup(script.Track,line.Result.Route) { Rivals = race.Cars-1,Difficulty = race.Difficulty.Value,Seed = race.Seed,Laps = race.Laps };
                yield return Stage("race",() => Assert.IsTrue(_app.Race.Start(setup)),() => _app.Flow.Current == GamePhase.Countdown);
                yield return Race();
                Assert.IsTrue(_app.Race.Pause());
                yield return Stage("restart",() => Assert.IsTrue(_app.Race.Restart()),() => _app.Flow.Current == GamePhase.Countdown);
                Assert.AreEqual(0,_app.Race.Session.Tick);
                yield return Race();
                Assert.IsTrue(_app.Race.Pause());
                Assert.IsTrue(_app.Flow.Go(GamePhase.Drawing));
                if (lines.Count == 9)
                {
                    int until = System.GC.CollectionCount(0)+2;
                    yield return Stage("lines until 2 GC",() => line = _app.Race.Compile(script.Track,race.Lines[0]),() =>
                    {
                        if (line.IsCompleted) line = _app.Race.Compile(script.Track,race.Lines[0]);
                        return System.GC.CollectionCount(0) >= until;
                    });
                }
                lines.Add(name + ": " + string.Join("; ",report));
            }
            Debug.Log("[U3.1.3] incremental GC " + UnityEngine.Scripting.GarbageCollector.isIncremental + "\n" + string.Join("\n",lines) + "\nslow frames: " + slow.Count + " " + string.Join("; ",slow)
                + "\nframes over 100 ms, anywhere: " + watch.Over(100).Count + "\nheld by the Windows graphics kernel, kept apart: " + watch.Held.Count + "\n" + string.Join("\n",watch.Held)
                + "\nreports:\n" + string.Join("\n",watch.Over(2000/60.0)));
            Assert.AreEqual(10,lines.Count);
            Assert.IsEmpty(slow,string.Join("; ",slow) + "\n" + string.Join("\n",watch.Over(1000/60.0)));
        }

        /// <summary>In milliseconds. A limit of the test and not of the product: 1.75 times the longest frame seen in setup so far.</summary>
        private const double SetupLimit = 100;

        /// <summary>From Home to race setup, until the circuit is loaded and the warm-up has run; with a delay of the test's own if wanted.</summary>
        private IEnumerator OpenSetup(Watch watch, int delayMs)
        {
            Assert.IsTrue(_app.Flow.Go(GamePhase.Welcome));
            yield return null;
            watch.Begin("race setup");
            double from = Time.realtimeSinceStartupAsDouble;
            Assert.IsTrue(_app.Flow.Go(GamePhase.Setup));
            while (_app.Ui.Circuit == null && Time.realtimeSinceStartupAsDouble-from < 60)
            {
                if (delayMs > 0 && _app.Ui.Rehearsing != null) { Thread.Sleep(delayMs); delayMs = 0; }
                yield return null;
                watch.Frame();
            }
            // The markers of a frame are known one frame later.
            yield return null;
            watch.Frame();
            Assert.IsNotNull(_app.Ui.Circuit);
            Debug.Log($"[U3.2.7] loading and warm-up in race setup {(Time.realtimeSinceStartupAsDouble-from)*1000:0} ms, longest frame {watch.Longest:0.0}\n" + string.Join("\n",watch.Over(2000/60.0)));
        }

        /// <summary>U3.2.8.b.10: a delay in the warm-up is not only logged, and the report says where it was and that nothing worked.</summary>
        [UnityTest]
        public IEnumerator ADelayInRaceSetupIsFoundAndExplained()
        {
            using var watch = new Watch(_app);
            yield return OpenSetup(watch,250);
            string report = watch.Over(SetupLimit).Single();
            StringAssert.Contains("race setup, phase Setup, warm-up: rehearsed race",report);
            StringAssert.Contains(" collections",report);
#if UNITY_EDITOR_WIN
            var waited = Regex.Match(report,@"did not run for (\d+)");
            Assert.IsTrue(waited.Success && int.Parse(waited.Groups[1].Value) >= 200,report);
#endif
        }

        public enum Stop { Sleep, Work, Lock, Collection, Graphics }

        /// <summary>U3.3.16: a stop of 150 ms counts in full, whatever the main thread does or waits for in it. Only the driver's lock is kept apart.</summary>
        [UnityTest]
        public IEnumerator AStopOfTheAppIsNeverKeptApart([Values] Stop stop)
        {
            using var watch = new Watch(_app);
#if UNITY_EDITOR_WIN
            Assert.IsTrue(watch.SeesTheLock,"Windows says what the main thread waits for");
#endif
            Application.targetFrameRate = -1;
            for (int i = 0; i < 5; i++) yield return null;
            watch.Begin("planted stop");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            switch (stop)
            {
                case Stop.Sleep:
                    Thread.Sleep(150);
                    break;
                case Stop.Work:
                    while (clock.ElapsedMilliseconds < 150) { }
                    break;
                case Stop.Lock:
                    var gate = new object();
                    using (var taken = new ManualResetEventSlim())
                    {
                        new Thread(() => { lock (gate) { taken.Set(); Thread.Sleep(170); } }).Start();
                        taken.Wait();
                        lock (gate) { }
                    }
                    break;
                case Stop.Collection:
                    while (clock.ElapsedMilliseconds < 150) System.GC.Collect();
                    break;
                case Stop.Graphics:
                    // The app's own heavy graphics work: new pictures, drawn into and read back. Without a graphics card, as in the
                    // export's own test run, nothing can be read back, and this stop is work of the main thread only.
                    while (clock.ElapsedMilliseconds < 150)
                    {
                        var picture = new RenderTexture(2048,2048,24);
                        picture.Create();
                        Graphics.Blit(Texture2D.whiteTexture,picture);
                        if (SystemInfo.supportsAsyncGPUReadback) UnityEngine.Rendering.AsyncGPUReadback.Request(picture).WaitForCompletion();
                        picture.Release();
                        Object.Destroy(picture);
                    }
                    break;
            }
            yield return null;
            watch.Frame();
            Debug.Log($"[U3.3.16] {stop}: longest {watch.Longest:0.0} ms after what is kept apart\n" + string.Join("\n",watch.Over(100).Concat(watch.Held)));
            Assert.GreaterOrEqual(watch.Longest,145,stop.ToString());
            StringAssert.Contains("planted stop",watch.Over(100).Single());
        }

        /// <summary>
        /// The time from one frame to the next, and for a long one what is known about it: the phase, the step of the warm-up, garbage
        /// collections, how much of it this thread ran, and what Unity says it waited for. Without the time that the graphics driver of
        /// the PC held this thread, which is listed on its own.
        /// </summary>
        private sealed class Watch : System.IDisposable
        {
            // Shorter ones are never reported.
            private const double Interesting = 1000/60.0;
            private readonly BootstrapInfo _app;
            private readonly List<(double Ms, string Text)> _reports = new List<(double, string)>();
            private readonly List<(string Name, ProfilerRecorder Recorder)> _waits = new List<(string, ProfilerRecorder)>();
            private readonly double _cyclesPerMs, _started = Time.realtimeSinceStartupAsDouble;
            private string _where = "", _step = "", _open;
            private double _at, _ms;
            private ulong _cycles;
            private int _collections;
#if UNITY_EDITOR_WIN
            private readonly GraphicsLock _lock = new GraphicsLock();
            private double _heldBefore;
            public bool SeesTheLock => _lock.Works;
#endif

            public double Longest { get; private set; }
            /// <summary>The frames in which the graphics driver held this thread, with the whole length of each.</summary>
            public List<string> Held { get; } = new List<string>();

            public Watch(BootstrapInfo app)
            {
                _app = app;
                var all = new List<ProfilerRecorderHandle>();
                ProfilerRecorderHandle.GetAvailable(all);
                foreach (var handle in all)
                {
                    var about = ProfilerRecorderHandle.GetDescription(handle);
                    if (about.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds || !Regex.IsMatch(about.Name,@"Wait|^GC\.Collect|^Semaphore\.")) continue;
                    _waits.Add((about.Name,ProfilerRecorder.StartNew(about.Category,about.Name,4,ProfilerRecorderOptions.Default | ProfilerRecorderOptions.CollectOnlyOnCurrentThread)));
                }
                // How fast this thread's counter runs: the best of a few short stretches of pure work.
                for (int i = 0; i < 5; i++)
                {
                    double from = Time.realtimeSinceStartupAsDouble;
                    ulong before = Cycles();
                    while (Time.realtimeSinceStartupAsDouble-from < .004) { }
                    _cyclesPerMs = System.Math.Max(_cyclesPerMs,(Cycles()-before)/((Time.realtimeSinceStartupAsDouble-from)*1000));
                }
            }

            public void Dispose()
            {
                foreach (var (_,recorder) in _waits) recorder.Dispose();
#if UNITY_EDITOR_WIN
                _lock.Dispose();
#endif
            }

            // In milliseconds, since the last call.
            private double HeldNow()
            {
#if UNITY_EDITOR_WIN
                double all = _lock.Milliseconds, now = all-_heldBefore;
                _heldBefore = all;
                return now;
#else
                return 0;
#endif
            }

            /// <summary>The next frames belong to this part of the test.</summary>
            public void Begin(string where)
            {
                Close();
                _where = where;
                _step = Step();
                HeldNow();
                (_at,_cycles,_collections) = (Time.realtimeSinceStartupAsDouble,Cycles(),System.GC.CollectionCount(0));
            }

            /// <summary>Call after every yield. Returns how many milliseconds of the frame the graphics driver held this thread.</summary>
            public double Frame()
            {
                double now = Time.realtimeSinceStartupAsDouble, held = HeldNow(), ms = (now-_at)*1000-held;
#if UNITY_EDITOR_WIN
                if (held > 0) Held.Add($"{ms+held:0.0} ms in {_where}, of them {held:0.0} ms in {_lock.Call}, waiting for a kernel resource");
#endif
                ulong cycles = Cycles();
                int collections = System.GC.CollectionCount(0);
                Close();
                Longest = System.Math.Max(Longest,ms);
                if (ms > Interesting)
                {
                    double ran = _cyclesPerMs > 0 ? (cycles-_cycles)/_cyclesPerMs : 0;
                    _ms = ms;
                    _open = $"{ms:0.0} ms in {_where}, phase {_app.Flow.Current}, warm-up: {_step} to {Step()}, {collections-_collections} collections, "
                        + (_cyclesPerMs > 0 ? $"this thread ran {ran:0.0} ms ({cycles-_cycles} cycles) and did not run for {System.Math.Max(0,ms-ran):0} ms" : "thread cycles unknown");
                }
                _step = Step();
                (_at,_cycles,_collections) = (Time.realtimeSinceStartupAsDouble,Cycles(),collections);
                return held;
            }

            /// <summary>The reports of the frames over this many milliseconds.</summary>
            public List<string> Over(double ms)
            {
                Close();
                return _reports.Where(r => r.Ms > ms).Select(r => r.Text).ToList();
            }

            // Unity's markers of the long frame are complete now.
            private void Close()
            {
                if (_open == null) return;
                var named = new List<(double Ms, string Name)>();
                double possible = (Time.realtimeSinceStartupAsDouble-_started)*1000;
                foreach (var (name,recorder) in _waits)
                {
                    double most = 0;
                    for (int i = 0; recorder.Valid && i < recorder.Count; i++) most = System.Math.Max(most,recorder.GetSample(i).Value/1e6);
                    // One of Unity's markers (WaitForCompleted) says that it is a time, but counts something else in huge steps.
                    if (most > 1 && most <= possible) named.Add((most,name));
                }
                _reports.Add((_ms,_open + "; waits in it or a neighbour: " + (named.Count == 0 ? "none over 1 ms" : string.Join(", ",named.OrderByDescending(n => n.Ms).Take(5).Select(n => $"{n.Name} {n.Ms:0.0} ms")))));
                _open = null;
            }

            // What the rehearsal behind the menu shows. It is not part of the app's interface, so it is read from the screen.
            private string Step()
            {
                var ui = _app.Ui;
                if (ui.Circuit != null) return "over";
                if (ui.Rehearsing != null) return "rehearsed race";
                var document = _app.GetComponentInChildren<UIDocument>();
                var panel = document && document.rootVisualElement != null ? document.rootVisualElement.panel : null;
                var behind = panel?.visualTree.childCount > 1 ? panel.visualTree[0].Q<Label>() : null;
                return behind != null ? $"text \"{behind.text}\"" : "circuit, line or race on the worker";
            }
        }

        // A finger along the example line; the lift is returned, because the check of the line begins with it.
        private System.Action Drawn()
        {
            var ui = _app.Ui;
            var line = ui.Circuit.Example;
            void Send(int i,UnityEngine.InputSystem.TouchPhase phase)
            {
                var (x,y) = ui.Circuit.Camera.Project(line[i].Point);
                var points = new Vector2((float)x,(float)y);
                ui.Drawing.Receive(1,phase,line[i].Time/1000,points*ui.Frame().Scale,points);
            }
            Send(0,UnityEngine.InputSystem.TouchPhase.Began);
            for (int i = 1; i < line.Count; i++) Send(i,UnityEngine.InputSystem.TouchPhase.Moved);
            return () => Send(line.Count-1,UnityEngine.InputSystem.TouchPhase.Ended);
        }

        /// <summary>What this thread has run so far, in cycles of the processor; 0 where the test cannot know.</summary>
        private static ulong Cycles()
        {
#if UNITY_EDITOR_WIN
            QueryThreadCycleTime(GetCurrentThread(),out ulong cycles);
            return cycles;
#else
            return 0;
#endif
        }

#if UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("kernel32")] private static extern System.IntPtr GetCurrentThread();
        [System.Runtime.InteropServices.DllImport("kernel32")] private static extern bool QueryThreadCycleTime(System.IntPtr thread, out ulong cycles);
#endif
    }
}
