using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using RoadsterRace.Core.Diagnostics;
using Unity.Profiling;

namespace RoadsterRace.Runtime.Diagnostics
{
    /// <summary>
    /// U3.3.17: two lists that the record of Core has no place for. What the app did in every frame over 100 ms: iPhone session B had
    /// ten of them, and the record told only their length and time. And what the engine itself says about its memory at the end of
    /// every run: the footprint of the process is one figure. The parts of the app note what they do in fixed texts; a frame that is
    /// not long allocates nothing.
    /// </summary>
    public sealed class RecordDetails : IDisposable
    {
        /// <summary>As many as the record of Core keeps for one run. Later ones are only counted.</summary>
        public const int MostFrames = FrameSampler.MaxStalls;
        public const int MostRuns = 256;
        // The engine reports the work of a frame a few frames later.
        private const int WorkFrames = 8;

        /// <summary>Something the app did, and how long it took when that was measured.</summary>
        public struct Part
        {
            public string What;
            public double? Ms;
        }

        /// <summary>One frame over the limit.</summary>
        public sealed class LongFrame
        {
            public long EpochMs;
            public double Ms;
            /// <summary>The mode of the run that is open at its end.</summary>
            public string Screen;
            /// <summary>In the order they were noted. A part can be inside another one.</summary>
            public Part[] Did;
            public int Collections;
            /// <summary>The engine's report with the longest frame time among the next few: it does not say which frame it is about.</summary>
            public FrameWork? Work;
        }

        private sealed class RunMemory
        {
            public string Screen, Tier;
            public long? Footprint;
            public long?[] Counters;
        }

        private static readonly (string Key, ProfilerCategory Category, string Name)[] Counters =
        {
            ("systemUsedBytes", ProfilerCategory.Memory, "System Used Memory"),
            ("unityUsedBytes", ProfilerCategory.Memory, "Total Used Memory"),
            ("unityReservedBytes", ProfilerCategory.Memory, "Total Reserved Memory"),
            ("managedUsedBytes", ProfilerCategory.Memory, "GC Used Memory"),
            ("managedReservedBytes", ProfilerCategory.Memory, "GC Reserved Memory"),
            ("graphicsUsedBytes", ProfilerCategory.Memory, "Gfx Used Memory"),
            ("graphicsReservedBytes", ProfilerCategory.Memory, "Gfx Reserved Memory"),
            ("audioUsedBytes", ProfilerCategory.Memory, "Audio Used Memory"),
            ("texturesBytes", ProfilerCategory.Memory, "Texture Memory"),
            ("meshesBytes", ProfilerCategory.Memory, "Mesh Memory"),
            ("renderTexturesBytes", ProfilerCategory.Render, "Render Textures Bytes"),
        };

        private readonly ProfilerRecorder[] _recorders = new ProfilerRecorder[Counters.Length];
        private readonly List<LongFrame> _frames = new List<LongFrame>();
        private readonly List<RunMemory> _runs = new List<RunMemory>();
        private readonly Part[] _parts = new Part[32];
        private int _count, _collections = GC.CollectionCount(0), _open, _framesDropped, _runsDropped;

        public IReadOnlyList<LongFrame> Frames => _frames;

        public RecordDetails()
        {
            for (int i = 0; i < Counters.Length; i++) _recorders[i] = ProfilerRecorder.StartNew(Counters[i].Category, Counters[i].Name);
        }

        public void Dispose()
        {
            foreach (var recorder in _recorders) recorder.Dispose();
        }

        /// <summary>The app does this in the current frame. A fixed text, because this is also called in races.</summary>
        /// <param name="ms">How long it took, if that was measured. The times of one text in one frame are added up.</param>
        public void Note(string what, double? ms = null)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_parts[i].What != what) continue;
                if (ms.HasValue) _parts[i].Ms = (_parts[i].Ms ?? 0) + ms;
                return;
            }
            if (_count < _parts.Length) _parts[_count++] = new Part { What = what, Ms = ms };
        }

        /// <summary>
        /// Call once per frame with the time since the last call. What was noted between the two belongs to it. Returns the new entry
        /// of a long frame, otherwise null.
        /// </summary>
        /// <param name="counted">False when the app was in the background, and for the first frame, which has no start.</param>
        public LongFrame Frame(double ms, bool counted, long epochMs)
        {
            int collections = GC.CollectionCount(0);
            LongFrame entry = null;
            if (_open > 0) _open--;
            if (counted && ms > FrameSampler.StallMs)
            {
                if (_frames.Count < MostFrames)
                {
                    var did = new Part[_count];
                    Array.Copy(_parts, did, _count);
                    _frames.Add(entry = new LongFrame { EpochMs = epochMs, Ms = ms, Did = did, Collections = collections - _collections });
                    _open = WorkFrames;
                }
                else _framesDropped++;
            }
            _collections = collections;
            _count = 0;
            return entry;
        }

        /// <summary>The engine's report of a finished frame.</summary>
        public void Work(FrameWork work)
        {
            if (_open == 0) return;
            LongFrame entry = _frames[_frames.Count - 1];
            if (!(work.CpuFrameMs <= entry.Work?.CpuFrameMs)) entry.Work = work;
        }

        /// <summary>A run ends: what the engine says about its memory now.</summary>
        public void Memory(string screen, string tier, long? footprint)
        {
            if (_runs.Count >= MostRuns)
            {
                _runsDropped++;
                return;
            }
            var run = new RunMemory { Screen = screen, Tier = tier, Footprint = footprint, Counters = new long?[Counters.Length] };
            // Not every counter exists in every kind of build.
            for (int i = 0; i < Counters.Length; i++) if (_recorders[i].Valid && _recorders[i].LastValue > 0) run.Counters[i] = _recorders[i].LastValue;
            _runs.Add(run);
        }

        /// <summary>
        /// Puts both lists at the end of an exported record, because its writer belongs to Core. Nothing that reads a record depends
        /// on them.
        /// </summary>
        public string AddTo(string json)
        {
            var text = new StringBuilder(json, 0, json.LastIndexOf('}'), json.Length + 4096);
            while (char.IsWhiteSpace(text[text.Length - 1])) text.Length--;
            text.Append(",\n  \"longFrames\": {\n    \"definition\": \"Every frame over 100 ms while the app was in front, also between two runs. did: what the app noted from the start of the frame to the start of the next one, with the time where it was measured; a part can be inside another. engine: Unity's own report, the one with the longest frame time among the next few frames.\",\n    \"dropped\": ")
                .Append(_framesDropped).Append(",\n    \"frames\": [");
            for (int i = 0; i < _frames.Count; i++)
            {
                LongFrame f = _frames[i];
                text.Append(i == 0 ? "\n" : ",\n").Append("      { \"epochMs\": ").Append(f.EpochMs).Append(", \"ms\": ").Append(Number(f.Ms))
                    .Append(", \"screen\": ").Append(Quoted(f.Screen)).Append(", \"collections\": ").Append(f.Collections).Append(", \"did\": [");
                for (int j = 0; j < f.Did.Length; j++)
                    text.Append(j == 0 ? "" : ", ").Append("{ \"what\": ").Append(Quoted(f.Did[j].What)).Append(", \"ms\": ").Append(Number(f.Did[j].Ms)).Append(" }");
                text.Append("], \"engine\": ");
                if (f.Work is FrameWork w)
                    text.Append("{ \"frameMs\": ").Append(Number(w.CpuFrameMs)).Append(", \"mainThreadMs\": ").Append(Number(w.CpuMainThreadMs))
                        .Append(", \"renderThreadMs\": ").Append(Number(w.CpuRenderThreadMs)).Append(", \"presentWaitMs\": ").Append(Number(w.CpuPresentWaitMs))
                        .Append(", \"gpuMs\": ").Append(Number(w.GpuMs)).Append(" }");
                else text.Append("null");
                text.Append(" }");
            }
            text.Append(_frames.Count == 0 ? "]" : "\n    ]").Append("\n  },\n  \"memoryParts\": {\n    \"definition\": \"The engine's own memory counters at the end of every run, beside the footprint of the whole process. null: this kind of build does not have the counter. The parts overlap, so they do not add up to the footprint.\",\n    \"dropped\": ")
                .Append(_runsDropped).Append(",\n    \"runs\": [");
            for (int i = 0; i < _runs.Count; i++)
            {
                RunMemory r = _runs[i];
                text.Append(i == 0 ? "\n" : ",\n").Append("      { \"screen\": ").Append(Quoted(r.Screen)).Append(", \"tier\": ").Append(Quoted(r.Tier))
                    .Append(", \"physFootprintBytes\": ").Append(Number(r.Footprint));
                for (int j = 0; j < Counters.Length; j++) text.Append(", \"").Append(Counters[j].Key).Append("\": ").Append(Number(r.Counters[j]));
                text.Append(" }");
            }
            return text.Append(_runs.Count == 0 ? "]" : "\n    ]").Append("\n  }\n}\n").ToString();
        }

        private static string Number(double? value)
        {
            return value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value) ? Math.Round(value.Value, 3).ToString(CultureInfo.InvariantCulture) : "null";
        }

        private static string Quoted(string text)
        {
            return text == null ? "null" : "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }
}
