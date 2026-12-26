#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Game.Flow;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// The gate of U3.2.7 (Q216 A), read from the Unity Profiler: after one race no frame of a race allocates managed memory. Whole
    /// frames of the app, from the countdown to the finish: four cars, the race page, the follow camera, sound, effects, and fingers on
    /// both pads and on the course. Every allocation of every thread is read with its call stack. Editor evidence: an iPhone runs the
    /// same C# through IL2CPP.
    /// </summary>
    public sealed class RaceFrameAllocationPlayTests : UiPlay
    {
        // The test runs inside the player loop. The recorder is the diagnostics of a test build (Q216 A does not count them).
        private static readonly string[] NotTheRace = { "TestRunner","DiagnosticsRecorder.Update" };
        private const int Batch = 100;
        private const string Main = "Main Thread";

        private sealed class Leak : MonoBehaviour
        {
            public static byte[] Kept;
            public int Bytes;
            private void Update()
            {
                if (Bytes > 0) Kept = new byte[Bytes];
                Bytes = 0;
            }
        }

        private readonly Dictionary<string, (long Bytes, int Times)> _found = new Dictionary<string, (long, int)>();
        private readonly Dictionary<ulong, string> _names = new Dictionary<ulong, string>();
        private readonly List<ulong> _stack = new List<ulong>();
        private int _frames;

        [UnityTest, Timeout(900000)]
        public IEnumerator ARaceFrameAllocatesNothing()
        {
            Ui.Settings.FollowCamera = true;
            yield return OpenRace();
            yield return Drive(null);
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            yield return Tap("Restart with the same lines");
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the measured race");
            yield return Frames(3);

            var leak = App.gameObject.AddComponent<Leak>();
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.ClearAllFrames();
            Profiler.enableAllocationCallstacks = true;
            ProfilerDriver.enabled = Profiler.enabled = true;
            try
            {
                yield return Drive(leak);
            }
            finally
            {
                Profiler.enabled = ProfilerDriver.enabled = Profiler.enableAllocationCallstacks = false;
                ProfilerDriver.ClearAllFrames();
            }
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);

            string control = _found.Keys.SingleOrDefault(k => k.StartsWith(Main) && k.Contains("Leak.Update"));
            Assert.IsNotNull(control,"a deliberate allocation is found");
            Assert.AreEqual(1,_found[control].Times);
            Assert.GreaterOrEqual(_found[control].Bytes,1000);
            _found.Remove(control);
            // Other threads: the Editor's own work, as long as nothing of the app is in it.
            bool Counts(string at) => at.StartsWith(Main) ? !NotTheRace.Any(at.Contains) : at.Contains("RoadsterRace");
            long Bytes(System.Func<string, bool> of) => _found.Where(f => of(f.Key)).Sum(f => f.Value.Bytes);
            Debug.Log($"[U3.2.7] {_frames} frames of a race: {Bytes(Counts)} bytes. Not counted: {string.Join(", ",NotTheRace.Select(n => $"{n} {Bytes(k => k.StartsWith(Main) && k.Contains(n))}"))}, "
                + $"other threads of the Editor {Bytes(k => !k.StartsWith(Main))}");
            Assert.Greater(_frames,1200);
            Assert.IsEmpty(_found.Where(f => Counts(f.Key)).Select(f => $"{f.Value.Bytes} bytes, {f.Value.Times} times: {f.Key}"));
        }

        // One race to its end, with everything a player does; measured when there is a leak to find.
        private IEnumerator Drive(Leak leak)
        {
            var frame = Ui.Frame();
            Vector2 middle = frame.Screen/2, apart = new Vector2(frame.Screen.x*.1f,0);
            var pads = App.Race.Pads;
            int next = 0;
            for (int i = 0; App.Flow.Current is GamePhase.Countdown or GamePhase.Racing && i < 20000; i++)
            {
                int beat = i%300;
                if (beat == 40) Touch(1,Phase.Began,pads[Ability.Thrust].center);
                if (beat == 60) Touch(1,Phase.Ended,pads[Ability.Thrust].center);
                if (beat == 150) Touch(2,Phase.Began,pads[Ability.Hop].center);
                if (beat == 170) Touch(2,Phase.Ended,pads[Ability.Hop].center);
                if (beat == 200) Touch(3,Phase.Began,middle);
                if (beat == 201) Touch(4,Phase.Began,middle+apart);
                if (beat > 201 && beat < 230) Touch(4,Phase.Moved,middle+apart*(1+(beat-201)*(i%600 < 300 ? .02f : -.02f)));
                if (beat == 230) { Touch(3,Phase.Ended,middle); Touch(4,Phase.Ended,middle); }
                if (leak && i == 250) leak.Bytes = 1000;
                yield return null;
                if (!leak || i%Batch != Batch-1) continue;
                // Off while the test reads, or it would measure itself. The profiler hands frames over a little later, and the race
                // stands still meanwhile, so that no frame of it is missed.
                float step = Time.captureDeltaTime;
                Profiler.enabled = false;
                Time.timeScale = 0;
                yield return Frames(3);
                int last = ProfilerDriver.lastFrameIndex;
                for (int f = Mathf.Max(next,ProfilerDriver.firstFrameIndex); f <= last; f++) Read(f);
                next = last+1;
                Time.timeScale = 1;
                Time.captureDeltaTime = step;
                Profiler.enabled = true;
            }
            yield return Frames(3);
        }

        private void Read(int index)
        {
            for (int thread = 0; ; thread++)
            {
                using var view = ProfilerDriver.GetRawFrameDataView(index,thread);
                if (!view.valid) return;
                if (thread == 0) _frames++;
                int marker = view.GetMarkerId("GC.Alloc");
                for (int i = 0; i < view.sampleCount; i++)
                {
                    if (view.GetSampleMarkerId(i) != marker) continue;
                    view.GetSampleCallstack(i,_stack);
                    string at = view.threadName + ": " + string.Join(" < ",_stack.Select(a => Name(view,a)).Where(n => n != null));
                    _found.TryGetValue(at,out var before);
                    _found[at] = (before.Bytes+view.GetSampleMetadataAsLong(i,0),before.Times+1);
                }
            }
        }

        // The C# methods only: looking up the engine's own takes seconds.
        private string Name(FrameDataView view, ulong at)
        {
            if (at > 0x7ff000000000) return null;
            if (_names.TryGetValue(at,out string name)) return name;
            name = view.ResolveMethodInfo(at).methodName;
            return _names[at] = !string.IsNullOrEmpty(name) && name.Contains("::") ? name.Split('(')[0] : null;
        }

        [TearDown]
        public void Restore() => Time.timeScale = 1;
    }
}
#endif
