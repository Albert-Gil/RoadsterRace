#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.Tournaments;
using RoadsterRace.Game.Tutorial;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.UI;
using Unity.Collections;
using Unity.Jobs;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// The gate of U3.2.7 (Q216 A) in the form of review finding B4: after one race no frame of a race allocates managed memory, on any
    /// thread. Whole frames of the app with four cars, the race page, the follow camera, sound, effects, fingers on both pads and on the
    /// course, and a garbage collection in the middle; also in the other modes (U3.3.7). Every tick has to be found in the Unity Profiler, and every frame carries an
    /// allocation of the test, so that a frame that was not read cannot pass. Editor evidence: an iPhone runs the same C# through IL2CPP.
    /// </summary>
    public sealed class RaceFrameAllocationPlayTests : UiPlay
    {
        private const int Batch = 100, Tag = 1;
        // What the apps of the tests before still have in memory. Empty in a run of its own.
        private static readonly List<WeakReference> s_before = new List<WeakReference>();
        // What no collection has found of it, for as long as a race is measured.
        private static readonly List<object> s_kept = new List<object>();
        private const string Main = "Main Thread";
        private static readonly Guid Id = new Guid("5d0f3c1e-6c0b-4b51-9f3e-0b328b600001");

        private const string Pools = "Gen2GcCallback";
        /// <summary>What may allocate during a race, each with its reason. Everything else counts, also what has no name.</summary>
        private static readonly (string Name, string Reason)[] Named =
        {
            ("Plant","the control of this test"),
            ("TestRunner","the test runs inside the player loop"),
            ("UnfocusedEvents","a helper of the tests"),
            ("DiagnosticsRecorder","the recorder of a test build (Q216 A)"),
            ("DebugUpdater","the render pipeline's debug menu, in the Editor and test builds only"),
            (Pools,"the array pools of .NET tidy up on the finalizer thread after a collection, and this test forces one"),
            ("Unity.Pipeline","the Editor package that lets the command line drive the Editor"),
        };

        /// <summary>One frame of the player loop, as the app saw it.</summary>
        private struct Seen
        {
            public GamePhase Before, After;
            public int TickBefore, Tick;
            public bool Ran => Tick != TickBefore;
        }

        /// <summary>Marks every frame for the profiler and allocates a little in it.</summary>
        [DefaultExecutionOrder(-32000)]
        private sealed class Plant : MonoBehaviour
        {
            public static byte[] Kept;
            public BootstrapInfo App;
            public readonly List<Seen> Frames = new List<Seen>(20000);
            public bool Elsewhere;
            private NativeArray<int> _mark;
            private Seen _now;
            private JobHandle _job;

            private struct Job : IJob
            {
                public void Execute() => OnAWorker();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void OnAWorker() => Kept = new byte[3000];

            /// <summary>Allocates 48 bytes when a collection takes it, on the thread and of the size of the pools' own.</summary>
            private sealed class PlantLeft
            {
                private sealed class Small { public long A, B, C, D; }
                private static Small s_kept;
                ~PlantLeft() => OnTheFinalizer();

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void OnTheFinalizer()
                {
                    s_kept = new Small();
                    System.Threading.Interlocked.Increment(ref Died);
                }
            }

            /// <summary>How many of <see cref="Leave"/> a collection has taken so far.</summary>
            public static int Died;

            // Not inlined, so that no reference stays behind on the stack.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Leave(int count)
            {
                for (int i = 0; i < count; i++) new PlantLeft();
            }

            private int Tick => App.Race.Session?.Tick ?? -1;
            private void Awake() => _mark = new NativeArray<int>(1,Allocator.Persistent);

            private void Start()
            {
                _now.Before = App.Flow.Current;
                _now.TickBefore = Tick;
            }

            private void OnDestroy()
            {
                _job.Complete();
                _mark.Dispose();
            }

            private void Update()
            {
                Kept = new byte[8];
                _job.Complete();
                if (!Elsewhere) return;
                Elsewhere = false;
                _job = new Job().Schedule();
                JobHandle.ScheduleBatchedJobs();
                // Complete would run it here if no worker had taken it.
                while (!_job.IsCompleted) System.Threading.Thread.Yield();
            }

            private void LateUpdate()
            {
                _now.After = App.Flow.Current;
                _now.Tick = Tick;
                _mark[0] = Frames.Count;
                Frames.Add(_now);
                Profiler.EmitFrameMetaData(Id,Tag,_mark);
                // The next frame begins here: a touch can already move the race before any Update (the tutorial).
                _now.Before = _now.After;
                _now.TickBefore = _now.Tick;
            }
        }

        private readonly struct Found
        {
            public readonly int Frame;
            public readonly long Bytes;
            public readonly string At;
            public Found(int frame, long bytes, string at) => (Frame,Bytes,At) = (frame,bytes,at);
        }

        private readonly List<Found> _found = new List<Found>();
        private readonly HashSet<int> _read = new HashSet<int>();
        private readonly Dictionary<ulong, string> _names = new Dictionary<ulong, string>();
        private readonly List<ulong> _stack = new List<ulong>();
        private Plant _plant;
        // The last allocation of every thread: the frame it was in, its place in _found and when its sample ended.
        private readonly Dictionary<ulong, (int View, int Found, ulong End)> _last = new Dictionary<ulong, (int View, int Found, ulong End)>();
        // Of the planted objects: how many died while the profiler was on, and how many were dead when it went on.
        private int _died, _dead;
        private int _next, _batches, _cut;
        private bool _alsoWhileOff;

        /// <summary>
        /// The Editor's command line server writes a file every 15 s. The profiler cannot name all of what the timer behind it allocates, so
        /// the timer rests meanwhile. A player has neither.
        /// </summary>
        private static void Heartbeat(bool on)
        {
            const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
            var publisher = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Unity.Pipeline.PipelineDescriptorPublisher")).FirstOrDefault(t => t != null);
            object file = publisher?.GetField("s_File",any)?.GetValue(null);
            var timer = (System.Threading.Timer)file?.GetType().GetField("m_HeartbeatTimer",any)?.GetValue(file);
            int period = on ? 15000 : System.Threading.Timeout.Infinite;
            timer?.Change(period,period);
            // The thread of the timers would still wake once for the old time. It does so now.
            if (!on) new System.Threading.Timer(_ => { },null,0,System.Threading.Timeout.Infinite);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator ARaceFrameAllocatesNothing([Values(false,true)] bool reader)
        {
            Ui.Settings.FollowCamera = true;
            if (reader) yield return ReaderOn();
            yield return OpenRace();
            yield return Drive();
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            int apart = s_before.Count;
            yield return LetGoOfTheAppsBefore();

            Begin();
            try
            {
                yield return Frames(3);
                // From here on every frame is read, so the first one of the countdown is among them.
                yield return Tap("Restart with the same lines");
                yield return Until(() => App.Flow.Current is GamePhase.Countdown or GamePhase.Racing,"the measured race");
                yield return Drive();
                yield return Collect();
            }
            finally { End(); }
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            Judge("SoloRace, reader " + reader,apart);
        }

        /// <summary>
        /// The same on a circuit with decks and ramps (U3.3.5), where every car also asks for the road below it. A recorded lap, because the
        /// one drawn here takes much longer.
        /// </summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator ARaceFrameOnARaisedCircuitAllocatesNothing()
        {
            const string circuit = "san-diego-fleet";
            Ui.Settings.FollowCamera = true;
            Ui.Settings.Race.CircuitId = circuit;
            Ui.Settings.Race.DrawingMode = DrawingMode.Whole;
            yield return OpenPreview();
            var track = Ui.Circuit.Track;
            Assert.AreEqual((circuit,circuit,true),(track.Id,App.Course.id,App.Course.Raised));
            using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Corpus/" + circuit).bytes),CompressionMode.Decompress);
            var script = RaceScript.Read(stream);
            // The Editor makes the fixed texts of a method once, when it first compiles it. The race before the measured one may have no crash,
            // so a recorded race has one first: crash, reset and all.
            var crashes = script.Races.First(r => r.Id == circuit + "-4p-1l");
            var host = new RaceHost(script,crashes,RaceHost.Plan(script,crashes));
            while (!host.Finished) host.Step();
            Assert.Greater(host.Race.Cars.Sum(c => c.State.RecoveryCount),0,"the recorded race has no crash");
            var quick = App.Race.Compile(track,script.Races.First(r => r.Id == circuit + "-1p-1l").Lines[0]);
            yield return Until(() => quick.IsCompleted,"the recorded line");
            Assert.IsTrue(App.Race.Start(new RaceSetup(track,quick.Result.Route) { Rivals = 3, Difficulty = Core.Computer.Difficulty.Easy, Seed = 1 }));
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the first race");
            yield return Frames(3);
            PlacePads();
            yield return DriveAll();
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            int apart = s_before.Count;
            yield return LetGoOfTheAppsBefore();

            Begin();
            try
            {
                yield return Frames(3);
                Assert.IsTrue(App.Race.Restart());
                yield return Until(() => App.Flow.Current is GamePhase.Countdown or GamePhase.Racing,"the measured race");
                yield return DriveAll();
                yield return Collect();
            }
            finally { End(); }
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            Judge($"SoloRace on {circuit} with {App.Race.Session.Race.Cars.Sum(c => c.State.RecoveryCount)} resets",apart);
        }

        /// <summary>
        /// The same in the modes of U3.3.7: a Time Trial with its ghost that sets a new best lap, four people whose race is the round of a
        /// tournament and whose fingers are on all eight pads, and the tutorial, which freezes and goes on.
        /// </summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator ARaceFrameOfTheOtherModesAllocatesNothing([Values(GameMode.TimeTrial,GameMode.Multiplayer,GameMode.Tutorial)] GameMode mode)
        {
            Ui.Settings.FollowCamera = true;
            yield return OpenPreview();
            var track = Ui.Circuit.Track;
            // A recorded lap takes half as long as the one drawn here, and reading what the profiler has is slow.
            var quick = App.Race.Compile(track,ModePlayTests.Newport.Races.First(r => r.Id == "coastal-launch-1p-1l").Lines[0]);
            yield return Until(() => quick.IsCompleted,"the recorded line");
            var turns = new DrawingTurns(mode,4);
            while (!turns.Complete) turns.Accept(quick.Result.Route);
            // The race before the measured one has the same laps: what Unity's UI creates once, at the first change of lap, is there then.
            // In a Time Trial it has the slow line drawn here, so that the measured race sets a new best lap, in the middle of it.
            var setup = mode == GameMode.Tutorial ? TutorialRun.Race(track,turns.Lines[0])
                : mode == GameMode.TimeTrial ? new RaceSetup(track,Ui.Drawing.Route) { Laps = 2 } : turns.Race(track,1,mode,Core.Computer.Difficulty.Normal,1);
            if (mode == GameMode.Multiplayer)
                App.Race.Tour.Start(Tournament.Start(mode,Core.Computer.Difficulty.Normal,1,4,1,new[] { track.Id,track.Id,track.Id },CircuitVersions.Of,Ui.Settings.Race));
            Assert.IsTrue(App.Race.Start(setup,mode));
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the first race");
            yield return Frames(3);
            PlacePads();
            yield return DriveAll();
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            int apart = s_before.Count;
            yield return LetGoOfTheAppsBefore();

            Begin();
            try
            {
                yield return Frames(3);
                if (mode == GameMode.Multiplayer)
                {
                    // The next round, with the lines of the first.
                    App.Race.Tour.BeginRound();
                    setup = App.Race.Tour.Active.NextRace(track,turns.Lines.ToArray());
                    Assert.IsTrue(App.Flow.Go(GamePhase.Ready));
                    Assert.IsTrue(App.Race.Start(setup,mode));
                }
                else if (mode == GameMode.TimeTrial) Assert.IsTrue(App.Race.Start(turns.Race(track,2,mode,Core.Computer.Difficulty.Normal,1),mode));
                else Assert.IsTrue(App.Race.Restart());
                yield return Until(() => App.Flow.Current is GamePhase.Countdown or GamePhase.Racing,"the measured race");
                yield return DriveAll();
                yield return Collect();
            }
            finally { End(); }
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            if (mode == GameMode.TimeTrial) Assert.IsTrue(App.Race.Trial.NewBest && _ghosts > 1000,$"laps of {string.Join(" and ",App.Race.Session.Race.Cars[0].State.LapTimes)} s with a new best one, and {_ghosts} frames with the ghost");
            if (mode == GameMode.TimeTrial) Assert.IsTrue(App.Race.Medals.CleanLap,"no medal was earned in the measured race");
            if (mode == GameMode.Multiplayer) Assert.AreEqual((2,8),(App.Race.Tour.Active.Round,_held),"rounds, and pads held at once");
            if (mode == GameMode.Tutorial) Assert.AreEqual(2,_freezes);
            Judge(mode.ToString(),apart);
        }

        private void Begin()
        {
            Heartbeat(false);
            _found.Clear();
            _read.Clear();
            _last.Clear();
            _next = _batches = _cut = _died = 0;
            _dead = Plant.Died;
            _plant = App.gameObject.AddComponent<Plant>();
            _plant.App = App;
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.ClearAllFrames();
            Profiler.enableAllocationCallstacks = true;
            ProfilerDriver.enabled = Profiler.enabled = true;
        }

        private static void End()
        {
            Profiler.enabled = ProfilerDriver.enabled = Profiler.enableAllocationCallstacks = false;
            ProfilerDriver.ClearAllFrames();
        }

        /// <summary>
        /// The control of how <see cref="Read"/> counts at a frame change, on the thread where it was seen: every allocation there is found
        /// once and by its name, also one that the profiler hands over in two pieces. What dies while the profiler is off is not expected.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator AnAllocationAcrossAFrameChangeCountsOnce()
        {
            _alsoWhileOff = true;
            Begin();
            try
            {
                yield return Frames(3);
                for (int round = 0; round < 40 && _cut < 20; round++)
                {
                    int before = Plant.Died;
                    Plant.Leave(3000);
                    GC.Collect();
                    // All of them while the profiler is on.
                    for (int still = 0, last = before; still < 5; last = Plant.Died)
                    {
                        yield return null;
                        still = Plant.Died == last && last > before ? still+1 : 0;
                    }
                    yield return Collect();
                }
            }
            finally { End(); }
            var there = _found.Where(f => f.At.StartsWith("Finalizer: ")).ToArray();
            int planted = there.Count(f => f.At.Contains("PlantLeft.OnTheFinalizer")), nameless = there.Count(f => f.At.Contains("no name"));
            Debug.Log($"[U3.3.9] {_died} planted on the finalizer thread, {planted} found, {nameless} of {there.Length} without a name, {_cut} cut by a frame change");
            Assert.AreEqual(_died,planted,"planted allocations");
            Assert.AreEqual(0,nameless,"allocations without a name");
            // Usually 20 after about 25 rounds. How many there are is chance, that there are some is not.
            Assert.GreaterOrEqual(_cut,5,"allocations cut by a frame change");
        }

        private void Judge(string what, int apart)
        {
            var frames = _plant.Frames;
            bool Racing(int i) => frames[i].Before == GamePhase.Racing && frames[i].After == GamePhase.Racing;
            bool Counting(int i) => frames[i].Before == GamePhase.Countdown && frames[i].After == GamePhase.Countdown;
            bool Frozen(int i) => frames[i].Before == GamePhase.Coaching && frames[i].After == GamePhase.Coaching;
            // The race begins in one frame and ends in another. The last one also closes the page and opens the results: only its tick counts.
            int start = frames.FindIndex(f => f.Before == GamePhase.Countdown && f.After == GamePhase.Racing);
            int end = frames.FindIndex(f => f.Before == GamePhase.Racing && f.After == GamePhase.Results);
            int first = frames.FindIndex(f => f.After == GamePhase.Countdown);
            Assert.IsTrue(first >= 0 && first < start && start < end,$"{first} {start} {end}");

            // Every tick: one after the other without a gap, each in a frame that the profiler gave us.
            int tick = 0;
            var missed = new List<string>();
            for (int i = first; i <= end; i++)
            {
                if (_read.Contains(i)) { if (frames[i].Ran && i > first) { Assert.AreEqual(tick,frames[i].TickBefore); tick = frames[i].Tick; } continue; }
                // While the test reads, the race stands still.
                if (frames[i].Ran || !(Racing(i) || Counting(i) || Frozen(i))) missed.Add($"frame {i}, tick {frames[i].Tick}");
            }
            Assert.IsEmpty(missed,missed.Count + " frames were not read");
            Assert.AreEqual(App.Race.Session.Tick,tick,"every tick was read");

            // The control is found in every frame, and on a worker once in every batch.
            var plants = _found.Where(f => f.At.Contains("Plant.Update") && f.At.StartsWith(Main)).Select(f => f.Frame).ToHashSet();
            // The profiler is switched on in the middle of a frame, but never in one with a tick.
            Assert.IsEmpty(Enumerable.Range(first,end-first+1).Where(i => frames[i].Ran && !plants.Contains(i)),"frames whose own allocation was not found");
            int elsewhere = _found.Count(f => !f.At.StartsWith(Main) && f.Bytes > 3000 && f.At.Contains("Plant.OnAWorker"));
            Assert.AreEqual(_batches,elsewhere,"allocations on a worker thread");
            // And on the finalizer thread, when the collection in the middle of the race takes what the test left for it.
            int died = _found.Count(f => f.At.StartsWith("Finalizer: ") && f.Bytes == 48 && f.At.Contains("PlantLeft.OnTheFinalizer"));
            Assert.Greater(died,0,"allocations on the finalizer thread");
            Assert.AreEqual(_died,died,"allocations on the finalizer thread");

            string Source(Found f) => Named.Select(n => n.Name).FirstOrDefault(n => f.At.Contains(n) && (n != Pools || f.At.StartsWith("Finalizer: ")));
            bool InRace(Found f) => f.Frame >= start && f.Frame < end || f.Frame == end && f.At.Contains("RaceSession.Advance");
            var race = _found.Where(InRace).ToArray();
            string List(IEnumerable<Found> of) => string.Join("\n",of.GroupBy(f => f.At).OrderByDescending(g => g.Sum(f => f.Bytes))
                .Select(g => $"  {g.Sum(f => f.Bytes)} bytes, {g.Count()} times, ticks {string.Join(" ",g.Select(f => frames[f.Frame].Tick).Distinct().Take(6))}: {g.Key}"));
            var guilty = race.Where(f => Source(f) == null).ToArray();
            var countdown = _found.Where(f => f.Frame > first && f.Frame < start && Source(f) == null).ToArray();
            Debug.Log($"[U3.2.8.b.6] {what}: {tick} ticks in {_read.Count(i => i >= start && i <= end)} racing frames and {_read.Count(i => i >= first && i < start)} of the countdown, {_batches} batches. "
                + $"Elements of apps before that had to go first: {apart}. Cut by a frame change: {_cut}. Racing: {guilty.Sum(f => f.Bytes)} bytes in {guilty.Length} pieces. Left out while racing: "
                + string.Join(", ",Named.Select(n => $"{n.Name} {race.Where(f => Source(f) == n.Name).Sum(f => f.Bytes)}"))
                + $". Countdown after its first frame, not part of the gate: {countdown.Sum(f => f.Bytes)} bytes in {countdown.Length} pieces\n{List(countdown)}\nRACING\n{List(guilty)}\nLEFT OUT\n{List(race.Where(f => Source(f) != null && !f.At.Contains("Plant")))}");
            Assert.IsEmpty(guilty,$"{guilty.Sum(f => f.Bytes)} bytes while racing\n" + List(guilty));
        }

        // One race to its end, with everything a player does; read in batches when there is something to measure.
        private IEnumerator Drive()
        {
            var frame = Ui.Frame();
            Vector2 middle = frame.Screen/2, apart = new Vector2(frame.Screen.x*.1f,0);
            var pads = App.Race.Pads;
            Time.captureDeltaTime = 1/60f;
            for (int i = 0; App.Flow.Current is GamePhase.Countdown or GamePhase.Racing && i < 20000; i++)
            {
                // No finger in the last seconds (the race ends near frame 3640). One that touches a pad then lands on Restart, which the
                // results show in the same place, and one that is still down at the end takes part in every later tap.
                int beat = i < 3480 ? i%300 : 299;
                if (beat == 40) Touch(1,Phase.Began,pads[Ability.Thrust].center);
                if (beat == 60) Touch(1,Phase.Ended,pads[Ability.Thrust].center);
                if (beat == 150) Touch(2,Phase.Began,pads[Ability.Hop].center);
                if (beat == 170) Touch(2,Phase.Ended,pads[Ability.Hop].center);
                if (beat == 200) Touch(3,Phase.Began,middle);
                if (beat == 201) Touch(4,Phase.Began,middle+apart);
                if (beat > 201 && beat < 230) Touch(4,Phase.Moved,middle+apart*(1+(beat-201)*(i%600 < 300 ? .02f : -.02f)));
                if (beat == 230) { Touch(3,Phase.Ended,middle); Touch(4,Phase.Ended,middle); }
                // What the Editor or iOS can do at any moment: whatever is left of closed pages is found now.
                if (_plant && i == 900)
                {
                    Plant.Leave(10);
                    GC.Collect();
                }
                yield return null;
                if (_plant && i%Batch == Batch-1) yield return Collect();
            }
        }

        private int _ghosts, _held, _freezes;

        /// <summary>One race of the people of any mode to its end: all their fingers at once, and what the tutorial asks for.</summary>
        private IEnumerator DriveAll()
        {
            var session = App.Race.Session;
            var ghost = App.transform.Find("Ghost").gameObject;
            int people = session.Plan.Humans;
            bool lesson = App.Race.Lesson != null;
            double most = session.Plan.Laps*session.Plan.Routes.Max(r => r.Length);
            _ghosts = _held = _freezes = 0;
            void All(Phase phase)
            {
                for (int seat = 0; seat < people; seat++)
                    for (int a = 0; a < 2; a++) Touch(1+seat*2+a,phase,App.Race.PadsOf(seat)[(Ability)a].center);
            }
            Time.captureDeltaTime = 1/60f;
            for (int i = 0; App.Flow.Current is GamePhase.Countdown or GamePhase.Racing or GamePhase.Coaching && i < 20000; i++)
            {
                // No finger near the end, as in Drive.
                bool late = session.Race.Cars.Any(c => c.State.Distance > most*.85);
                int beat = late ? 299 : i%300;
                if (!lesson && beat == 240) All(Phase.Began);
                if (!lesson && i%300 == 260) All(Phase.Ended);
                if (lesson && App.Flow.Current == GamePhase.Coaching)
                {
                    _freezes++;
                    var at = App.Race.Pads[App.Race.Lesson.Awaiting.Value].center;
                    yield return Frames(10);
                    Touch(1,Phase.Began,at);
                    yield return null;
                    Assert.AreEqual(GamePhase.Racing,App.Flow.Current);
                    Touch(1,Phase.Ended,at);
                }
                if (_plant && i == 900)
                {
                    Plant.Leave(10);
                    GC.Collect();
                }
                yield return null;
                if (ghost.activeSelf) _ghosts++;
                if (beat == 250) _held = Mathf.Max(_held,Enumerable.Range(0,people).Sum(s => (App.Race.PadsOf(s).Held(Ability.Thrust) ? 1 : 0)+(App.Race.PadsOf(s).Held(Ability.Hop) ? 1 : 0)));
                if (_plant && i%Batch == Batch-1) yield return Collect();
            }
        }

        /// <summary>Reads what the profiler has. The race stands still meanwhile, and the profiler is off, or it would measure the reading.</summary>
        private IEnumerator Collect()
        {
            _plant.Elsewhere = true;
            _batches++;
            float step = Time.captureDeltaTime;
            Time.timeScale = 0;
            // The profiler hands frames over a little later.
            yield return Frames(4);
            // A collection does not always find all of what the test planted. The rest can die at any time, also while nobody looks.
            _died += Plant.Died-_dead;
            Profiler.enabled = false;
            yield return Frames(2);
            int last = ProfilerDriver.lastFrameIndex;
            for (int f = Mathf.Max(_next,ProfilerDriver.firstFrameIndex); f <= last; f++) Read(f);
            _next = last+1;
            if (_alsoWhileOff)
            {
                Plant.Leave(10);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            _dead = Plant.Died;
            Profiler.enabled = true;
            yield return Frames(3);
            Time.timeScale = 1;
            Time.captureDeltaTime = step;
        }

        private void Read(int index)
        {
            int frame = -1;
            for (int thread = 0; ; thread++)
            {
                using var view = ProfilerDriver.GetRawFrameDataView(index,thread);
                if (!view.valid) return;
                if (thread == 0)
                {
                    if (view.GetFrameMetaDataCount(Id,Tag) == 0) return;
                    frame = view.GetFrameMetaData<int>(Id,Tag)[0];
                    Assert.IsTrue(_read.Add(frame),"frame " + frame + " was read twice");
                }
                int marker = view.GetMarkerId("GC.Alloc");
                ulong start = view.frameStartTimeNs;
                // A frame can end in the middle of an allocation of another thread. The profiler then ends the sample too and opens it again
                // in the next frame, and only one of the two gets the call stack. That is one allocation: it counts once, where it began, by
                // the name that either piece has. Without a name in both it still counts.
                bool goesOn = _last.Remove(view.threadId,out var last) && last.View == index-1 && Math.Abs((double)last.End-start) < 100;
                for (int i = 0; i < view.sampleCount; i++)
                {
                    if (view.GetSampleMarkerId(i) != marker) continue;
                    view.GetSampleCallstack(i,_stack);
                    string at = string.Join(" < ",_stack.Select(a => Name(view,a)).Where(n => n != null));
                    if (at.Length == 0) at = "no name " + string.Join(" < ",_stack.Take(16).Select(a => { var m = view.ResolveMethodInfo(a); return a.ToString("x") + " " + m.methodName; }));
                    var found = new Found(frame,view.GetSampleMetadataAsLong(i,0),view.threadName + ": " + at);
                    int place = _found.Count;
                    if (goesOn && view.GetSampleStartTimeNs(i) == start && _found[last.Found].Bytes == found.Bytes)
                    {
                        _cut++;
                        place = last.Found;
                        if (_found[place].At.Contains(": no name")) _found[place] = new Found(_found[place].Frame,found.Bytes,found.At);
                    }
                    else _found.Add(found);
                    // Only the first one of a frame can be the rest of one before.
                    goesOn = false;
                    _last[view.threadId] = (index,place,view.GetSampleStartTimeNs(i)+view.GetSampleTimeNs(i));
                }
            }
        }

        // The profiler knows the methods of one of Mono's domains. The Editor has more, with the same finalizer thread.
        private static string InAnyDomain(ulong at)
        {
            for (int id = 0; id < 64; id++)
            {
                var domain = mono_domain_get_by_id(id);
                var info = domain == IntPtr.Zero ? IntPtr.Zero : mono_jit_info_table_find(domain,new IntPtr((long)at));
                if (info != IntPtr.Zero) return $"domain {id}::{Marshal.PtrToStringAnsi(mono_method_full_name(mono_jit_info_get_method(info),false))}";
            }
            return null;
        }

        [DllImport("mono-2.0-bdwgc")] private static extern IntPtr mono_domain_get_by_id(int id);
        [DllImport("mono-2.0-bdwgc")] private static extern IntPtr mono_jit_info_table_find(IntPtr domain, IntPtr at);
        [DllImport("mono-2.0-bdwgc")] private static extern IntPtr mono_jit_info_get_method(IntPtr info);
        [DllImport("mono-2.0-bdwgc")] private static extern IntPtr mono_method_full_name(IntPtr method, bool signature);

        // The C# methods only: looking up the engine's own takes seconds.
        private string Name(FrameDataView view, ulong at)
        {
            if (at > 0x7ff000000000) return null;
            if (_names.TryGetValue(at,out string name)) return name;
            name = view.ResolveMethodInfo(at).methodName;
            if (string.IsNullOrEmpty(name)) name = InAnyDomain(at);
            return _names[at] = name != null && name.Contains("::") ? name.Replace("(wrapper","[wrapper").Split('(')[0] : null;
        }

        /// <summary>
        /// After other tests, pages of their apps are still in memory, and UI Toolkit allocates when a collection takes them back. This
        /// app cannot know of them, and a phone has one app. One collection does not always find them (OI-27), and now and then a hundred do
        /// not, whatever the app was (U3.3.4). So this waits for a while, before the measured race and never in it, and what is left then stays
        /// until that race is over. Nothing is excused: what this app leaves for a race still counts.
        /// </summary>
        private static IEnumerator LetGoOfTheAppsBefore()
        {
            int all = s_before.Count, rounds = 0;
            if (all == 0) yield break;
            for (; s_before.Any(e => e.IsAlive) && rounds < 20; rounds++)
            {
                GC.Collect();
                yield return Frames(3);
            }
            KeepTheRest();
            Debug.Log($"[U3.2.8.b.15] {all} elements of apps before: after {rounds} collections {s_before.Count} were left and stay until the race is over");
            // UI Toolkit tidies up on the finalizer thread, and in the next layout.
            GC.WaitForPendingFinalizers();
            yield return Frames(10);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void KeepTheRest()
        {
            s_before.RemoveAll(e => !e.IsAlive);
            s_kept.AddRange(s_before.Select(e => e.Target));
        }

        // Something that holds a page and lets go of it at any time.
        private static VisualElement s_held;

        /// <summary>A page of an app before that no collection finds does not stop the test, and it cannot go in the middle of the race.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator APageLeftOfAnAppBeforeStaysUntilTheRaceIsOver()
        {
            Hold();
            var page = s_before.Last();
            yield return LetGoOfTheAppsBefore();
            s_held = null;
            for (int i = 0; i < 5; i++)
            {
                GC.Collect();
                yield return Frames(3);
            }
            Assert.IsTrue(page.IsAlive,"it stays, whoever held it");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Hold() => s_before.Add(new WeakReference(s_held = new VisualElement()));

        /// <summary>The app of the test before stays until the next one opens its own.</summary>
        [OneTimeSetUp]
        public void RememberTheAppBefore()
        {
            s_before.Clear();
            s_kept.Clear();
            Remember();
        }

        // Not inlined, so that no reference stays behind on the stack.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Remember()
        {
            var app = UnityEngine.Object.FindAnyObjectByType<BootstrapInfo>();
            if (!app || app.Ui == null) return;
            var closed = typeof(UiHost).GetField("_closed",BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(closed,"the closed pages of UiHost");
            var pages = ((List<WeakReference>)closed.GetValue(app.Ui)).Select(page => page.Target as VisualElement)
                .Concat(UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Select(document => document.rootVisualElement));
            foreach (var page in pages)
                if (page != null) s_before.AddRange(page.Query().ToList().Select(element => new WeakReference(element)));
        }

        [TearDown]
        public void Restore()
        {
            // The next case tries again to have them collected.
            s_kept.Clear();
            // A collection in every pause of a race would find there what the app leaves for the race.
            _alsoWhileOff = false;
            Remember();
            // It knows the app of this case, and with it every page. The next case has to be able to let go of them.
            _plant = null;
            Time.timeScale = 1;
            Heartbeat(true);
        }
    }
}
#endif
