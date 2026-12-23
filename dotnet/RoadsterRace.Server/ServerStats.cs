using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;
using System.Threading;

namespace RoadsterRace.Server
{
    /// <summary>Times in 8 steps per doubling, so a percentile is at most 12.5% above the true value.</summary>
    internal sealed class Durations
    {
        private const int Steps = 8;
        private readonly long[] buckets = new long[Steps * 40];
        private long count, sumUs, maxUs;

        public void Add(TimeSpan time)
        {
            long us = Math.Max(0, (long)time.TotalMicroseconds);
            Interlocked.Increment(ref buckets[Bucket(us)]);
            Interlocked.Increment(ref count);
            Interlocked.Add(ref sumUs, us);
            ServerStats.Raise(ref maxUs, us);
        }

        // Below 8 each value has its own bucket; above, the three bits after the highest one choose it.
        internal static int Bucket(long us)
        {
            if (us < Steps) return (int)us;
            int power = BitOperations.Log2((ulong)us);
            return Math.Min((power - 2) * Steps + (int)(us >> (power - 3)) - Steps, Steps * 40 - 1);
        }

        /// <summary>The largest value a bucket holds.</summary>
        internal static long Top(int bucket) => bucket < Steps ? bucket : ((long)(bucket % Steps + Steps + 1) << (bucket / Steps - 1)) - 1;

        public JsonNode Snapshot()
        {
            var copy = buckets.Select((_, i) => Interlocked.Read(ref buckets[i])).ToArray();
            long total = copy.Sum(), max = Interlocked.Read(ref maxUs);
            long Percentile(double p)
            {
                long wanted = (long)Math.Ceiling(total * p), seen = 0;
                for (int i = 0; i < copy.Length; i++) if ((seen += copy[i]) >= wanted && seen > 0) return Math.Min(Top(i), max);
                return 0;
            }
            return new JsonObject
            {
                ["count"] = total, ["meanUs"] = count == 0 ? 0 : Math.Round((double)Interlocked.Read(ref sumUs) / Interlocked.Read(ref count), 1),
                ["p50Us"] = Percentile(0.5), ["p95Us"] = Percentile(0.95), ["p99Us"] = Percentile(0.99), ["maxUs"] = max,
            };
        }
    }

    /// <summary>What `/stats` shows: numbers about the server, nothing about a player or a room.</summary>
    internal sealed class ServerStats
    {
        private readonly long started = Stopwatch.GetTimestamp();
        /// <summary>One boundary in a room's rules, and then writing and queueing its messages. Sockets are not in either.</summary>
        public readonly Durations Boundary = new Durations(), Sending = new Durations();
        public readonly Durations LineCheck = new Durations();
        /// <summary>From a boundary's due time until it ran.</summary>
        public readonly Durations Late = new Durations();
        public long RoomsOpened, RoomsFailed, RacesStarted, RacesFinished, Joins, Rejoins;
        public long Connections, ConnectionsOpened, MessagesIn, BytesIn, MessagesOut, BytesOut;
        private long discardedUs, maxBehindUs, maxBacklog, maxUnsent;
        private readonly ConcurrentDictionary<string, long> closed = new ConcurrentDictionary<string, long>(), rejected = new ConcurrentDictionary<string, long>();

        internal static void Raise(ref long highest, long value)
        {
            long seen;
            while (value > (seen = Interlocked.Read(ref highest)) && Interlocked.CompareExchange(ref highest, value, seen) != seen) { }
        }

        public void Behind(TimeSpan behind, TimeSpan discarded)
        {
            Raise(ref maxBehindUs, (long)behind.TotalMicroseconds);
            Interlocked.Add(ref discardedUs, (long)discarded.TotalMicroseconds);
        }

        public void Backlog(int lines) => Raise(ref maxBacklog, lines);
        public void Unsent(long bytes) => Raise(ref maxUnsent, bytes);
        /// <param name="why">One of the server's own words.</param>
        public void Closed(string why) => closed.AddOrUpdate(why, 1, (_, n) => n + 1);
        public void Rejected(string reason) => rejected.AddOrUpdate(reason, 1, (_, n) => n + 1);
        public long ClosedFor(string why) => closed.TryGetValue(why, out long n) ? n : 0;

        public JsonObject Snapshot(int rooms, int linesWaiting)
        {
            static JsonObject Counts(ConcurrentDictionary<string, long> of) =>
                new JsonObject(of.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => new System.Collections.Generic.KeyValuePair<string, JsonNode>(e.Key, e.Value)));
            long Now(ref long value) => Interlocked.Read(ref value);
            return new JsonObject
            {
                ["uptimeSeconds"] = Math.Round(Stopwatch.GetElapsedTime(started).TotalSeconds, 1),
                ["rooms"] = new JsonObject { ["open"] = rooms, ["opened"] = Now(ref RoomsOpened), ["failed"] = Now(ref RoomsFailed),
                    ["racesStarted"] = Now(ref RacesStarted), ["racesFinished"] = Now(ref RacesFinished) },
                ["connections"] = new JsonObject { ["open"] = Now(ref Connections), ["opened"] = Now(ref ConnectionsOpened), ["joins"] = Now(ref Joins),
                    ["rejoins"] = Now(ref Rejoins), ["closed"] = Counts(closed), ["rejected"] = Counts(rejected) },
                ["messages"] = new JsonObject { ["in"] = Now(ref MessagesIn), ["bytesIn"] = Now(ref BytesIn), ["out"] = Now(ref MessagesOut), ["bytesOut"] = Now(ref BytesOut),
                    ["largestUnsentBytes"] = Now(ref maxUnsent) },
                ["boundaries"] = new JsonObject { ["run"] = Boundary.Snapshot(), ["send"] = Sending.Snapshot(), ["late"] = Late.Snapshot(),
                    ["largestBehindMs"] = Now(ref maxBehindUs) / 1000.0, ["discardedMs"] = Now(ref discardedUs) / 1000.0 },
                ["lines"] = new JsonObject { ["waiting"] = linesWaiting, ["largestBacklog"] = Now(ref maxBacklog), ["check"] = LineCheck.Snapshot() },
                ["memory"] = new JsonObject { ["heapBytes"] = GC.GetTotalMemory(false), ["workingSetBytes"] = Environment.WorkingSet,
                    ["pauseMs"] = Math.Round(GC.GetTotalPauseDuration().TotalMilliseconds, 1),
                    ["collections"] = new JsonArray(GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)) },
            };
        }
    }
}
