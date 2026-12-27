using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using RoadsterRace.Game.Saves;

namespace RoadsterRace.Game.TimeTrial
{
    /// <summary>Where a recorded car was at one moment of its lap.</summary>
    public struct ReplayFrame
    {
        public double T, X, Z, Y, Heading;
        public bool Thrust;
    }

    /// <summary>
    /// U3.3.1: one recorded lap, as src/core/lap-replay.ts keeps it. It is a picture of a lap and never enters the simulation.
    /// Its buffer is large enough for a lap of more than four minutes, so that recording allocates nothing while racing.
    /// </summary>
    public sealed class LapRecord
    {
        private const int Capacity = 8192;
        private ReplayFrame[] _frames;

        /// <summary>Circuit, circuit version, rules and compiler: a lap of another version is another lap.</summary>
        public string Key { get; internal set; }
        public double Duration { get; set; }
        public int Count { get; private set; }
        public ReplayFrame this[int index] => _frames[index];

        public LapRecord(string key, int capacity = Capacity)
        {
            Key = key;
            _frames = new ReplayFrame[capacity];
        }

        public static string KeyOf(TrackDefinition track) =>
            FormattableString.Invariant($"{track.Id}:{track.Version}:{VehicleRules.Version}:{RouteCompiler.CompilerVersion}");

        public void Add(in ReplayFrame frame)
        {
            if (Count == _frames.Length) Array.Resize(ref _frames, Math.Max(16, Count * 2));
            _frames[Count++] = frame;
        }

        internal void Clear()
        {
            Count = 0;
            Duration = 0;
        }

        /// <summary>A copy that nothing records into.</summary>
        internal LapRecord Copy()
        {
            var copy = new LapRecord(Key, Count) { Duration = Duration, Count = Count };
            Array.Copy(_frames, copy._frames, Count);
            return copy;
        }

        /// <summary>The recorded car at a time of the lap; false before the start and after the end.</summary>
        public bool Pose(double time, out ReplayFrame pose)
        {
            pose = default;
            if (time < 0 || time > Duration || Count == 0) return false;
            int lo = 0, hi = Count - 1;
            while (lo + 1 < hi)
            {
                int middle = (lo + hi) >> 1;
                if (_frames[middle].T <= time) lo = middle;
                else hi = middle;
            }
            pose = Between(_frames[lo], _frames[hi], time);
            pose.T = time;
            return true;
        }

        /// <summary>The thrust flame does not fade: it is that of the earlier frame.</summary>
        internal static ReplayFrame Between(in ReplayFrame from, in ReplayFrame to, double time)
        {
            double u = Math.Max(0, Math.Min(1, (time - from.T) / Math.Max(1e-9, to.T - from.T)));
            return new ReplayFrame
            {
                X = Lerp(from.X, to.X, u), Z = Lerp(from.Z, to.Z, u), Y = Lerp(from.Y, to.Y, u),
                Heading = from.Heading + AngleDelta(from.Heading, to.Heading) * u, Thrust = from.Thrust,
            };
        }

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        private static double AngleDelta(double from, double to)
        {
            double angle = to - from + Math.PI, turn = Math.PI * 2;
            return (angle % turn + turn) % turn - Math.PI;
        }

        /// <summary>The record in a stored text, or null when it is damaged or belongs to another key.</summary>
        public static LapRecord Parse(string text, string key)
        {
            if (!JsonText.TryParse(text, out object data) || !(JsonText.Member(data, "version") is double version) || version != 1 ||
                !(JsonText.Member(data, "key") is string stored) || stored != key || !Finite(JsonText.Member(data, "duration"), out double duration) || duration <= 0 ||
                !(JsonText.Member(data, "frames") is List<object> frames) || frames.Count < 2) return null;
            var record = new LapRecord(key, frames.Count) { Duration = duration };
            foreach (object item in frames)
            {
                var frame = new ReplayFrame();
                if (!Finite(JsonText.Member(item, "t"), out frame.T) || !Finite(JsonText.Member(item, "x"), out frame.X) || !Finite(JsonText.Member(item, "z"), out frame.Z) ||
                    !Finite(JsonText.Member(item, "y"), out frame.Y) || !Finite(JsonText.Member(item, "heading"), out frame.Heading) ||
                    !(JsonText.Member(item, "thrust") is bool thrust) || record.Count > 0 && frame.T < record[record.Count - 1].T) return null;
                frame.Thrust = thrust;
                record.Add(frame);
            }
            return record[0].T == 0 && Math.Abs(record[record.Count - 1].T - duration) < 1e-6 ? record : null;
        }

        private static bool Finite(object value, out double number)
        {
            number = value is double d ? d : double.NaN;
            return !double.IsNaN(number) && !double.IsInfinity(number);
        }

        /// <summary>The text that the web would store for the same lap.</summary>
        public string ToJson()
        {
            var text = new StringBuilder(Count * 110 + 100).Append("{\"version\":1,\"key\":").AppendQuoted(Key).Append(",\"duration\":").Append(Number(Duration)).Append(",\"frames\":[");
            for (int i = 0; i < Count; i++)
            {
                var f = _frames[i];
                text.Append(i > 0 ? ",{\"t\":" : "{\"t\":").Append(Number(f.T)).Append(",\"x\":").Append(Number(f.X)).Append(",\"z\":").Append(Number(f.Z))
                    .Append(",\"y\":").Append(Number(f.Y)).Append(",\"heading\":").Append(Number(f.Heading)).Append(f.Thrust ? ",\"thrust\":true}" : ",\"thrust\":false}");
            }
            return text.Append("]}").ToString();
        }

        private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    }
}
