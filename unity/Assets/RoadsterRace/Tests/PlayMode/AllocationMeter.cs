#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Unity.Profiling;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// What measured blocks of code allocate on the main thread, with the callers, as the Unity Profiler recorded it. For every test that
    /// demands no garbage, in EditMode too. Unity's own counter (Recorder "GC.Alloc", Is.Not.AllocatingGCMemory) gives no verdict here:
    /// now and then it counts one that the block did not make, even for an empty block and more so while other threads allocate, and it
    /// does not say what it counted (OI-24). Every block ends with a control allocation that has to be found, so a block that was not
    /// read cannot pass. Open, Run as often as needed, Read at least every 100 frames, Close.
    /// </summary>
    public sealed class AllocationMeter
    {
        public readonly struct Found
        {
            public readonly int Block;
            public readonly long Bytes;
            public readonly string At;
            public Found(int block, long bytes, string at) => (Block,Bytes,At) = (block,bytes,at);
            public override string ToString() => $"block {Block}: {Bytes} bytes: {At}";
        }

        private const string Name = "RR measured block";
        private static readonly ProfilerMarker Marker = new ProfilerMarker(Name);
        private static AllocationMeter s_open;
        private static byte[] s_control;

        private readonly List<Found> _found = new List<Found>();
        private readonly List<ulong> _stack = new List<ulong>();
        private readonly Dictionary<ulong,string> _names = new Dictionary<ulong,string>();
        private bool _editor, _driver, _on, _stacks;
        private int _run, _read;

        /// <summary>Everything the blocks allocated, without the controls.</summary>
        public IReadOnlyList<Found> All => _found;
        public int Count(int block) => _found.Count(f => f.Block == block);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Control() => s_control = new byte[77];

        public IEnumerator Open()
        {
            s_open?.Close(); // Of a test that failed half way.
            s_open = this;
            (_editor,_driver,_on,_stacks) = (ProfilerDriver.profileEditor,ProfilerDriver.enabled,Profiler.enabled,Profiler.enableAllocationCallstacks);
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.profileEditor = !Application.isPlaying;
            Profiler.enableAllocationCallstacks = ProfilerDriver.enabled = Profiler.enabled = true;
            for (int i = 0; i < 3; i++) yield return null;
        }

        /// <summary>Runs and measures one block. Returns its number.</summary>
        public int Run(Action block)
        {
            Marker.Begin();
            block();
            Control();
            Marker.End();
            return _run++;
        }

        /// <summary>Reads the blocks since the last time. A race stands still meanwhile.</summary>
        public IEnumerator Read()
        {
            float scale = Time.timeScale;
            if (Application.isPlaying) Time.timeScale = 0;
            for (int i = 0; i < 6; i++) yield return null;
            Profiler.enabled = false;
            // The profiler hands its frames over later, after it has stopped.
            for (double end = EditorApplication.timeSinceStartup+20; Recorded() < _run-_read && EditorApplication.timeSinceStartup < end;) yield return null;
            for (int f = Mathf.Max(0,ProfilerDriver.firstFrameIndex); f <= ProfilerDriver.lastFrameIndex; f++) ReadFrame(f,true);
            ProfilerDriver.ClearAllFrames();
            Assert.AreEqual(_run,_read,"blocks that the profiler recorded");
            Profiler.enabled = true;
            for (int i = 0; i < 3; i++) yield return null;
            if (Application.isPlaying) Time.timeScale = scale;
        }

        public void Close()
        {
            if (s_open != this) return;
            s_open = null;
            Profiler.enabled = _on;
            ProfilerDriver.enabled = _driver;
            ProfilerDriver.profileEditor = _editor;
            Profiler.enableAllocationCallstacks = _stacks;
            ProfilerDriver.ClearAllFrames();
        }

        /// <summary>No block allocated but the planted one, which has to be named by its method, and those that may.</summary>
        public void AssertNothingBut(int planted, string method, string what, IEnumerable<int> allowed = null)
        {
            var known = new HashSet<int>(allowed ?? Enumerable.Empty<int>()) { planted };
            var guilty = _found.Where(f => !known.Contains(f.Block)).ToArray();
            Assert.IsEmpty(guilty,what + "\n" + string.Join("\n",guilty.Take(20)));
            Assert.AreEqual(1,Count(planted),"the planted allocation is found");
            StringAssert.Contains(method,_found.Single(f => f.Block == planted).At,"the planted allocation is named");
        }

        private int Recorded()
        {
            int blocks = 0;
            for (int f = Mathf.Max(0,ProfilerDriver.firstFrameIndex); f <= ProfilerDriver.lastFrameIndex; f++) blocks += ReadFrame(f,false);
            return blocks;
        }

        private int ReadFrame(int frame, bool keep)
        {
            using var view = ProfilerDriver.GetRawFrameDataView(frame,0);
            if (view == null || !view.valid) return 0;
            int marker = view.GetMarkerId(Name), alloc = view.GetMarkerId("GC.Alloc"), blocks = 0;
            for (int i = 0; i < view.sampleCount; i++)
            {
                if (view.GetSampleMarkerId(i) != marker) continue;
                blocks++;
                int last = i+view.GetSampleChildrenCountRecursive(i), controls = 0;
                if (!keep) { i = last; continue; }
                while (++i <= last)
                {
                    if (view.GetSampleMarkerId(i) != alloc) continue;
                    view.GetSampleCallstack(i,_stack);
                    string at = string.Join(" < ",_stack.Select(a => Method(view,a)).Where(n => n != null).Take(8));
                    if (at.Contains(nameof(AllocationMeter) + "." + nameof(Control))) controls++;
                    else _found.Add(new Found(_read,view.GetSampleMetadataAsLong(i,0),at.Length > 0 ? at : "no name"));
                }
                i = last;
                Assert.AreEqual(1,controls,$"the control of block {_read} is found once");
                _read++;
            }
            return blocks;
        }

        // C# methods only, as "Class.Method". The profiler writes "assembly.dll!Namespace::Class.Method() [file:line]" or "Namespace.Class::Method".
        private string Method(UnityEditor.Profiling.FrameDataView view, ulong at)
        {
            if (_names.TryGetValue(at,out string name)) return name;
            name = view.ResolveMethodInfo(at).methodName;
            if (string.IsNullOrEmpty(name) || !name.Contains("::") || name.Contains("(wrapper")) return _names[at] = null;
            name = name.Split('(')[0];
            int split = name.LastIndexOf("::",StringComparison.Ordinal);
            string left = name.Substring(0,split), right = name.Substring(split+2);
            return _names[at] = right.Contains('.') ? right : left.Substring(left.LastIndexOfAny(new[] { '.','!','/' })+1) + "." + right;
        }
    }
}
#endif
