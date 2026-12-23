using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using RoadsterRace.Core.Determinism;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Room
{
    /// <summary>
    /// Section 5.1: a drawn line as base64 text, three little-endian float64 numbers (x, z, ms) per sample, exactly as drawn.
    /// The TypeScript twin, with the same problem texts, is tools/duel-audit/net-lines.ts.
    /// </summary>
    public static class DrawnLine
    {
        public const int MaxSamples = 16384, SampleBytes = 24, SampleChars = 32;
        // The live room's bounds on values (readStroke in server/duel-room.ts).
        private const int MinSamples = 4;
        private const double MaxCoordinate = 1500, MaxTime = 3600000, MaxCircuitLengths = 6;

        public static string Encode(IReadOnlyList<DrawSample> samples)
        {
            var bytes = new byte[samples.Count * SampleBytes];
            for (int i = 0; i < samples.Count; i++)
            {
                Write(bytes, i * SampleBytes, samples[i].Point.X);
                Write(bytes, i * SampleBytes + 8, samples[i].Point.Z);
                Write(bytes, i * SampleBytes + 16, samples[i].Time);
            }
            return Convert.ToBase64String(bytes);
        }

        /// <summary>The samples, or null with the reason why the text is not a line. The length is checked before decoding.</summary>
        public static DrawSample[] Decode(string text, out string problem)
        {
            problem = text == null ? "line: not text"
                : text.Length > MaxSamples * SampleChars ? "line: too many samples"
                : text.Length == 0 || text.Length % SampleChars != 0 ? "line: length"
                : !Base64Alphabet(text) ? "line: not base64" : null;
            if (problem != null) return null;
            byte[] bytes = Convert.FromBase64String(text);
            var samples = new DrawSample[bytes.Length / SampleBytes];
            for (int i = 0; i < samples.Length; i++)
            {
                double x = Read(bytes, i * SampleBytes), z = Read(bytes, i * SampleBytes + 8), time = Read(bytes, i * SampleBytes + 16);
                if (!double.IsFinite(x) || !double.IsFinite(z) || !double.IsFinite(time)) { problem = "line: not a finite number"; return null; }
                samples[i] = new DrawSample(new TrackPoint(x, z), time);
            }
            return samples;
        }

        /// <summary>Why the values cannot be a lap on this circuit, or null; the compiler decides the rest.</summary>
        public static string BoundsProblem(IReadOnlyList<DrawSample> samples, TrackDefinition track)
        {
            if (samples.Count < MinSamples) return "line: too few samples";
            double length = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                var p = samples[i];
                if (Math.Abs(p.Point.X) > MaxCoordinate || Math.Abs(p.Point.Z) > MaxCoordinate) return "line: position";
                if (p.Time < 0 || p.Time > MaxTime || (i > 0 && p.Time < samples[i - 1].Time)) return "line: time";
                if (i > 0) length += SharedMath.Hypot(p.Point.X - samples[i - 1].Point.X, p.Point.Z - samples[i - 1].Point.Z);
                if (length > track.Length * MaxCircuitLengths) return "line: too long";
            }
            return null;
        }

        // Convert.FromBase64String skips white space, so the alphabet is checked here. A whole sample never needs padding.
        private static bool Base64Alphabet(string text)
        {
            foreach (char c in text)
                if (!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '+' || c == '/')) return false;
            return true;
        }

        private static void Write(byte[] bytes, int at, double value) =>
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(at, 8), BitConverter.DoubleToInt64Bits(value));

        private static double Read(byte[] bytes, int at) => BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(at, 8)));
    }

    /// <summary>
    /// One uploaded line to check and compile. The host calls <see cref="Run"/> on any thread, then hands the job back to its
    /// room, which ignores it if the player has sent a newer line or left since. It shares only the read-only circuit.
    /// </summary>
    public sealed class LineJob
    {
        private readonly TrackDefinition track;
        private volatile bool cancelled;
        /// <summary>The same object for every line of one seat, so that a host can run them one after the other.</summary>
        public object Seat { get; }
        /// <summary>The player sent a newer line or left, so the result is no longer wanted. A seat has one other job at most.</summary>
        public bool Cancelled => cancelled;
        /// <summary>An unexpected error while checking; the line is then refused, and the room goes on.</summary>
        public Exception Fault { get; private set; }
        /// <summary>The line as uploaded, which `start` repeats unchanged.</summary>
        internal string Samples { get; }
        internal CompiledRoute Route { get; private set; }
        internal Reject Refusal { get; private set; }

        internal LineJob(string samples, TrackDefinition track, object seat) { Samples = samples; this.track = track; Seat = seat; }

        internal void Cancel() => cancelled = true;

        public void Run()
        {
            try { Check(); }
            catch (Exception e) { Fault = e; Refusal = new Reject(RejectReason.BadLine, "the line could not be checked"); }
        }

        private void Check()
        {
            var samples = DrawnLine.Decode(Samples, out string problem);
            if (problem != null) { Refusal = new Reject(RejectReason.BadMessage, problem); return; }
            problem = DrawnLine.BoundsProblem(samples, track);
            if (problem == null)
            {
                // A compiler keeps private caches, so it is never shared between threads.
                var compiled = new RouteCompiler(track).Compile(samples);
                if (compiled.Ok) { Route = compiled.Route; return; }
                problem = compiled.Message;
            }
            Refusal = new Reject(RejectReason.BadLine, problem);
        }
    }
}
