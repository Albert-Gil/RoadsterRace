using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Determinism;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;
using RoadsterRace.Room;

namespace RoadsterRace.Bots
{
    /// <summary>Everything one connection received while racing, in order. After a reconnect it begins at the bootstrap checkpoint.</summary>
    internal sealed class Segment
    {
        public Start Start;
        /// <summary>Null for a connection that got the race from its beginning.</summary>
        public Checkpoint Bootstrap;
        public readonly List<ServerMessage> Events = new List<ServerMessage>();
    }

    /// <summary>What a replay compared.</summary>
    internal sealed class Counts
    {
        public int Checksums, Checkpoints, Outcomes, Finishes;
    }

    /// <summary>A state the server gave to a returning bot. It holds nothing that names a room or a player.</summary>
    internal sealed class ResumedState
    {
        public int Bot { get; set; }
        public long Tick { get; set; }
        public string Hash { get; set; }
        /// <summary>Whether the bots could establish it themselves (<see cref="Replay.Resumed"/>).</summary>
        public bool Confirmed { get; set; }
    }

    /// <summary>The race as a client computes it: the lines of `start`, compiled here, and the presses the server relayed.</summary>
    internal static class Replay
    {
        // A compiled route is never changed after it was made, and the recorded lines repeat from race to race.
        private static readonly ConcurrentDictionary<string, Lazy<CompiledRoute>> Routes = new ConcurrentDictionary<string, Lazy<CompiledRoute>>();

        public static LocalRace Race(Start start, TrackDefinition track)
        {
            var routes = start.Lines.Select(line => Route(line, track)).ToArray();
            return new LocalRace(routes, track, new TrackQueries(track), start.Laps, start.GridRotation);
        }

        private static CompiledRoute Route(string line, TrackDefinition track) => Routes.GetOrAdd(track.Id + line, _ => new Lazy<CompiledRoute>(() =>
        {
            var compiled = new RouteCompiler(track).Compile(DrawnLine.Decode(line, out string _));
            return compiled.Ok ? compiled.Route : throw new FormatException("start: a line does not compile");
        })).Value;

        /// <summary>Compiles a race's lines ahead of time.</summary>
        public static void Prepare(Recording recording, TrackDefinition track) { foreach (string line in recording.Lines) Route(line, track); }

        /// <summary>Section 7.1, step 4: why a checkpoint may not be used, or null. Leaves the race at its tick.</summary>
        public static string RestoreProblem(Checkpoint checkpoint, LocalRace scratch)
        {
            try { CompactCheckpoint.Restore(scratch, Convert.FromBase64String(checkpoint.State)); }
            catch (FormatException) { return "restore"; }
            if (scratch.Hash() != checkpoint.Hash) return "hash";
            if (scratch.Tick != checkpoint.Tick) return "state tick";
            return scratch.Snapshot().Cars.Any(car => car.QueuedHop || car.QueuedThrust) ? "queued press in state" : null;
        }

        /// <summary>When the server ends a race that is still running: 120 s per lap (NET-03.1 plan, decision 6). It sends the limit in no message.</summary>
        internal static long LiveTickLimit(int laps) => 120L * RoomSetup.TicksPerSecond * laps;

        /// <summary>One step with the presses due at its tick, which leave the waiting list (section 6.2).</summary>
        private static List<PendingPress> Step(LocalRace race, List<PendingPress> waiting)
        {
            var due = waiting.Where(p => p.Tick == race.Tick).OrderBy(p => p.Seat).ThenBy(p => p.Ability == Ability.Hop ? 0 : 1).ToList();
            waiting.RemoveAll(p => p.Tick == race.Tick);
            foreach (var p in due) { if (p.Ability == Ability.Hop) race.PressHop(p.Seat); else race.PressThrust(p.Seat); }
            race.Step();
            race.DrainEvents();
            return due;
        }

        /// <summary>
        /// The hash of every tick of the whole race, from its start, with every press that any of these connections was told of.
        /// </summary>
        public static Dictionary<long, string> Whole(IReadOnlyCollection<Segment> segments, TrackDefinition track, long ticks)
        {
            var told = segments.SelectMany(s => s.Events.OfType<Relay>().Select(r => new PendingPress(r.Seat, r.Ability, r.Sequence, r.Tick))
                .Concat(s.Bootstrap?.Pending ?? Array.Empty<PendingPress>()));
            var waiting = told.GroupBy(p => (p.Seat, p.Sequence)).Select(g => g.First()).ToList();
            var race = Race(segments.First().Start, track);
            var hashes = new Dictionary<long, string> { [0] = race.Hash() };
            while (race.Tick < ticks && !race.Finished) { Step(race, waiting); hashes[(long)race.Tick] = race.Hash(); }
            return hashes;
        }

        /// <summary>
        /// The state of every return, and whether another bot, the recording or the whole race reached it too, with the same hash.
        /// When all return together nobody has, but nobody could press meanwhile either: then the race from its start, with the
        /// presses the bots know, leads to the same state. Unless one was accepted just before and its relay lost with everybody.
        /// </summary>
        public static List<ResumedState> Resumed(IReadOnlyCollection<(int Bot, Segment Segment, Dictionary<long, string> Hashes)> segments, TrackDefinition track, long ticks, bool likeTheRecording)
        {
            Dictionary<long, string> whole = null;
            return segments.Where(s => s.Segment.Bootstrap != null).Select(returned =>
            {
                var state = returned.Segment.Bootstrap;
                bool reached = likeTheRecording || segments.Any(s => (s.Segment.Bootstrap?.Tick ?? 0) < state.Tick && s.Hashes.ContainsKey(state.Tick));
                if (!reached) whole ??= Whole(segments.Select(s => s.Segment).ToArray(), track, ticks);
                return new ResumedState
                {
                    Bot = returned.Bot, Tick = state.Tick, Hash = state.Hash,
                    Confirmed = reached || whole.TryGetValue(state.Tick, out string hash) && hash == state.Hash,
                };
            }).ToList();
        }

        /// <summary>
        /// Plays one connection's race again and compares every checksum, checkpoint, press result and the standings, and that
        /// none of them is missing. Adds what does not match to <paramref name="problems"/>. Returns the hash of each tick,
        /// from the first one it knows.
        /// </summary>
        /// <param name="tickLimit">Where this server ends a race with unfinished cars; null for the live limit.</param>
        public static Dictionary<long, string> Check(Segment segment, int seat, TrackDefinition track, List<string> problems, Counts counts, long? tickLimit = null)
        {
            var hashes = new Dictionary<long, string>();
            var race = Race(segment.Start, track);
            var scratch = Race(segment.Start, track);
            var acks = new long[segment.Start.Lines.Count];
            var waiting = new List<PendingPress>();
            var outcomes = new Dictionary<(Ability, long Sequence), string>();
            if (segment.Bootstrap != null)
            {
                if (RestoreProblem(segment.Bootstrap, race) is string bad) { problems.Add("bootstrap: " + bad); return hashes; }
                acks = segment.Bootstrap.Acks.ToArray();
                waiting.AddRange(segment.Bootstrap.Pending);
            }
            hashes[(long)race.Tick] = race.Hash();

            // What the server must still send for ticks that were played: a connection keeps its order (section 2), so each
            // message shows that everything the server sends before it has arrived. Only what follows the last message of a
            // connection that broke is unknown. A joining connection gets nothing for ticks up to its bootstrap.
            int checksumEvery = segment.Start.Timing.ChecksumEvery, checkpointEvery = segment.Start.Timing.CheckpointEvery;
            long nextChecksum = ((long)race.Tick / checksumEvery + 1) * checksumEvery, nextCheckpoint = ((long)race.Tick / checkpointEvery + 1) * checkpointEvery;
            var owed = new List<PendingPress>();
            void Periodic(string what, ref long next, int every, long upTo)
            {
                if (next > upTo) return;
                long last = upTo / every * every;
                problems.Add(next == last ? $"no {what} for tick {next}" : $"no {what} for ticks {next} to {last}");
                next = last + every;
            }
            // In a tick: the results of its presses, then its checksum, then its checkpoint, then `finish` (section 6).
            void Arrived(long resultsBefore, long checksumsTo, long checkpointsTo)
            {
                foreach (var p in owed.Where(p => p.Tick < resultsBefore)) problems.Add($"no result of press {p.Sequence} at tick {p.Tick}");
                owed.RemoveAll(p => p.Tick < resultsBefore);
                Periodic("checksum", ref nextChecksum, checksumEvery, checksumsTo);
                Periodic("checkpoint", ref nextCheckpoint, checkpointEvery, checkpointsTo);
            }

            // False, with a problem, when the race ends before the tick.
            bool PlayTo(long tick, string what)
            {
                while (race.Tick < tick)
                {
                    long now = (long)race.Tick;
                    var due = Step(race, waiting);
                    foreach (var p in due.Where(p => p.Seat == seat)) outcomes[(p.Ability, p.Sequence)] = race.Cars[seat].TakeOutcome(p.Ability == Ability.Hop ? "hop" : "thrust") ?? "unavailable";
                    owed.AddRange(due.Where(p => p.Seat == seat));
                    if (race.Tick == now) { problems.Add($"{what} for tick {tick}, but the race ended at {now}"); return false; }
                    hashes[(long)race.Tick] = race.Hash();
                }
                if (race.Tick == tick) return true;
                problems.Add($"{what} for tick {tick} after tick {race.Tick}");
                return false;
            }

            foreach (var message in segment.Events)
            {
                switch (message)
                {
                    case Relay r:
                        if (r.Tick < race.Tick) { problems.Add($"relay for tick {r.Tick} after tick {race.Tick}"); return hashes; }
                        if (r.Sequence <= acks[r.Seat]) problems.Add($"relay of sequence {r.Sequence} after {acks[r.Seat]}");
                        acks[r.Seat] = r.Sequence;
                        waiting.Add(new PendingPress(r.Seat, r.Ability, r.Sequence, r.Tick));
                        break;
                    case PressResult r when r.Outcome == "fired" || r.Outcome == "recharging" || r.Outcome == "unavailable":
                        if (!PlayTo(r.Tick + 1, "press result")) return hashes;
                        Arrived(r.Tick, r.Tick, r.Tick);
                        outcomes.TryGetValue((r.Ability, r.Sequence), out string own);
                        if (own != r.Outcome) problems.Add($"press result {r.Outcome} instead of {own ?? "none"} at tick {r.Tick}");
                        if (owed.RemoveAll(p => p.Ability == r.Ability && p.Sequence == r.Sequence && p.Tick == r.Tick) == 0 && own != null)
                            problems.Add($"press result for press {r.Sequence} at tick {r.Tick}, where none was due");
                        counts.Outcomes++;
                        break;
                    case Checksum c:
                        if (!PlayTo(c.Tick, "checksum")) return hashes;
                        Arrived(c.Tick, c.Tick - 1, c.Tick - 1);
                        if (c.Tick != nextChecksum) problems.Add($"checksum at tick {c.Tick}, where none was due");
                        else nextChecksum += checksumEvery;
                        if (hashes[c.Tick] != c.Hash) problems.Add($"another checksum at tick {c.Tick}");
                        counts.Checksums++;
                        break;
                    case Checkpoint c:
                        if (!PlayTo(c.Tick, "checkpoint")) return hashes;
                        bool scheduled = c.Reason == CheckpointReason.Scheduled;
                        Arrived(c.Tick, c.Tick, scheduled ? c.Tick - 1 : c.Tick);
                        if (scheduled && c.Tick != nextCheckpoint) problems.Add($"checkpoint at tick {c.Tick}, where none was due");
                        else if (scheduled) nextCheckpoint += checkpointEvery;
                        if (hashes[c.Tick] != c.Hash) problems.Add($"another checkpoint at tick {c.Tick}");
                        if (RestoreProblem(c, scratch) is string wrong) problems.Add($"checkpoint at tick {c.Tick}: {wrong}");
                        // Section 7.1, step 5: the presses it lists are exactly the relayed ones that have not acted yet.
                        waiting.Sort((a, b) => BotMessages.Before(a, b) ? -1 : BotMessages.Before(b, a) ? 1 : 0);
                        if (!waiting.Select(Text).SequenceEqual(c.Pending.Select(Text))) problems.Add($"checkpoint at tick {c.Tick}: other pending presses");
                        for (int i = 0; i < acks.Length; i++) if (c.Acks[i] < acks[i]) problems.Add($"checkpoint at tick {c.Tick}: an older sequence");
                        acks = c.Acks.ToArray();
                        counts.Checkpoints++;
                        break;
                    case Finish f:
                        if (!PlayTo(f.Tick, "finish")) return hashes;
                        Arrived(f.Tick, f.Tick, f.Tick);
                        var places = new RaceStandings(race).Standings().Select(s => new FinishPlace(s.Player, s.Rank,
                            s.Finished ? (long)SharedMath.Round(s.FinishTime.Value * 1000) : (long?)null, (long)SharedMath.Round(s.Progress * 100)));
                        long limit = tickLimit ?? LiveTickLimit(segment.Start.Laps);
                        if (!race.Finished && f.Tick < limit) problems.Add("finish before every car had finished");
                        if (f.Tick > limit) problems.Add("finish after the time limit");
                        if (!places.Select(Text).SequenceEqual(f.Standings.Select(Text))) problems.Add("other standings");
                        counts.Finishes++;
                        break;
                }
            }
            return hashes;
        }

        private static string Text(PendingPress p) => $"{p.Seat} {p.Ability} {p.Sequence} {p.Tick}";
        internal static string Text(FinishPlace p) => $"{p.Seat} {p.Rank} {p.FinishMs} {p.ProgressCm}";
    }
}
