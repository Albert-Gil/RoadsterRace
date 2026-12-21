using System;
using System.Collections.Generic;
using System.Globalization;
using RoadsterRace.Core.State;

namespace RoadsterRace.Core.Simulation
{
    /// <summary>A recorded press: applied before the step of its tick, in recorded order.</summary>
    public readonly struct RecordedPress
    {
        public double Tick { get; }
        /// <summary>"hop" or "thrust".</summary>
        public string Ability { get; }
        /// <summary>The seat that pressed (0 in a single-car race).</summary>
        public int Seat { get; }

        public RecordedPress(double tick, string ability, int seat = 0)
        {
            if (ability != "hop" && ability != "thrust") throw new ArgumentException("Unknown ability " + ability);
            Tick = tick;
            Ability = ability;
            Seat = seat;
        }
    }

    /// <summary>The first tick whose state hash differs from the recording, with the port's own state there.</summary>
    public sealed class Divergence
    {
        /// <summary>The tick (0 is before the first step) of the first different hash, or where the race length differs.</summary>
        public double Tick { get; internal set; }
        /// <summary>The recorded hash, or "N ticks" for a race that ends at a different tick.</summary>
        public string Expected { get; internal set; }
        public string Actual { get; internal set; }
        /// <summary>The port's snapshot at <see cref="Tick"/>.</summary>
        public RaceSnapshot Snapshot { get; internal set; }
        /// <summary>The port's snapshot one tick earlier (whose hash matched), or null at tick 0.</summary>
        public RaceSnapshot Previous { get; internal set; }
    }

    /// <summary>The outcome of a replay: every tick hash, the first divergence (null when all match) and the step time.</summary>
    public sealed class ReplayResult
    {
        public Divergence Divergence { get; internal set; }
        /// <summary>
        /// Set only by <see cref="FirstDivergence.ReplayFullRace"/>: why the recording is not a complete race (its hash count
        /// is not ticks + 1, or the car is still racing where it ends), or null.
        /// </summary>
        public string Incomplete { get; internal set; }
        /// <summary>No divergence, and for a full race a complete recording.</summary>
        public bool Matches => Divergence == null && Incomplete == null;
        public double Ticks { get; internal set; }
        /// <summary>Every drained event of every seat, in drain order (contact events first in each tick).</summary>
        public List<Vehicle.VehicleEvent> Events { get; } = new List<Vehicle.VehicleEvent>();
        /// <summary>The same events with their seats.</summary>
        public List<PlayerEvent> PlayerEvents { get; } = new List<PlayerEvent>();
        /// <summary>Stopwatch ticks spent in <see cref="LocalRace.Step"/> alone (presses, hashing and snapshots excluded).</summary>
        public long StepTicks { get; internal set; }
        public double Steps { get; internal set; }
    }

    /// <summary>
    /// NET-02.2a first-divergence report: replays a recorded race from its inputs, compares the stateHash v1 of every
    /// tick with the recording (index 0 before the first step, then after each step; replayRace in
    /// tools/duel-audit/net-corpus.ts) and stops at the first difference, keeping the port's snapshots on either side of
    /// it. <see cref="SnapshotDiff"/> then names the fields that differ from a reference snapshot of that tick.
    /// </summary>
    public static class FirstDivergence
    {
        /// <summary>
        /// Replays up to <paramref name="ticks"/> and stops there even if the car is still racing, so a prefix of a race can be
        /// checked (U2.REV-1 F1). Use <see cref="ReplayFullRace"/> to require a complete recorded race.
        /// </summary>
        public static ReplayResult Replay(SingleCarRace race, string hashes, IEnumerable<RecordedPress> presses, double ticks) =>
            Replay(race.Race, hashes, presses, ticks);

        /// <summary>
        /// Replays a race of any number of cars up to <paramref name="ticks"/>; each tick's presses are applied in recorded
        /// order to their seats before the step (runRace in tools/duel-audit/net-corpus.ts).
        /// </summary>
        public static ReplayResult Replay(LocalRace race, string hashes, IEnumerable<RecordedPress> presses, double ticks) =>
            Replay(race, hashes, presses, ticks, null);

        /// <summary>
        /// <see cref="Replay(LocalRace, string, IEnumerable{RecordedPress}, double)"/> with a per-tick hook that runs after the
        /// recorded presses and before the step: a Solo Race passes its CPU controller here (NET-02.5.3, Q180 A), so only the
        /// human presses come from the recording.
        /// </summary>
        public static ReplayResult Replay(LocalRace race, string hashes, IEnumerable<RecordedPress> presses, double ticks, Action beforeStep)
        {
            if (hashes == null || hashes.Length % 16 != 0) throw new ArgumentException("hashes must be 16 hex characters per tick");
            var byTick = new Dictionary<double, List<RecordedPress>>();
            foreach (var p in presses)
            {
                if (!byTick.TryGetValue(p.Tick, out var list)) byTick[p.Tick] = list = new List<RecordedPress>();
                list.Add(p);
            }
            var result = new ReplayResult();
            var clock = new System.Diagnostics.Stopwatch();
            // The last two matched snapshots: a race that ends early reports the last one and the one before it (U2.REV-1 F2).
            RaceSnapshot previous = null, beforePrevious = null;
            bool Check()
            {
                var snapshot = race.Snapshot();
                string actual = StateHash.ComputeHex(snapshot);
                int index = (int)race.Tick;
                string expected = index * 16 + 16 <= hashes.Length ? hashes.Substring(index * 16, 16) : "(none)";
                if (actual != expected)
                {
                    result.Divergence = new Divergence { Tick = race.Tick, Expected = expected, Actual = actual, Snapshot = snapshot, Previous = previous };
                    return false;
                }
                beforePrevious = previous;
                previous = snapshot;
                return true;
            }
            if (Check())
                while (!race.Finished && race.Tick < ticks)
                {
                    if (byTick.TryGetValue(race.Tick, out var due))
                        foreach (var press in due) { if (press.Ability == "hop") race.PressHop(press.Seat); else race.PressThrust(press.Seat); }
                    beforeStep?.Invoke();
                    clock.Start();
                    race.Step();
                    clock.Stop();
                    result.Steps++;
                    foreach (var e in race.DrainEvents()) { result.PlayerEvents.Add(e); result.Events.Add(e.Event); }
                    if (!Check()) break;
                }
            result.Ticks = race.Tick;
            result.StepTicks = clock.ElapsedTicks;
            if (result.Divergence == null && race.Tick != ticks)
                result.Divergence = new Divergence
                {
                    Tick = race.Tick, Expected = ticks.ToString(CultureInfo.InvariantCulture) + " ticks",
                    Actual = race.Tick.ToString(CultureInfo.InvariantCulture) + " ticks", Snapshot = previous, Previous = beforePrevious,
                };
            return result;
        }

        /// <summary>
        /// A complete recorded race (the report tool's check, U2.REV-1 F1): the recording must hold ticks + 1 hashes (the
        /// start, then one per step) and the car must finish exactly at its last tick. Otherwise
        /// <see cref="ReplayResult.Incomplete"/> says which condition failed. A hash count mismatch is reported before any
        /// step runs.
        /// </summary>
        public static ReplayResult ReplayFullRace(SingleCarRace race, string hashes, IEnumerable<RecordedPress> presses, double ticks) =>
            ReplayFullRace(race.Race, hashes, presses, ticks);

        /// <summary><see cref="ReplayFullRace(SingleCarRace, string, IEnumerable{RecordedPress}, double)"/> for any number of cars: every car must finish.</summary>
        public static ReplayResult ReplayFullRace(LocalRace race, string hashes, IEnumerable<RecordedPress> presses, double ticks) =>
            ReplayFullRace(race, hashes, presses, ticks, null);

        /// <summary><see cref="ReplayFullRace(LocalRace, string, IEnumerable{RecordedPress}, double)"/> with the per-tick hook of
        /// <see cref="Replay(LocalRace, string, IEnumerable{RecordedPress}, double, Action)"/>.</summary>
        public static ReplayResult ReplayFullRace(LocalRace race, string hashes, IEnumerable<RecordedPress> presses, double ticks, Action beforeStep)
        {
            if (hashes == null || hashes.Length % 16 != 0) throw new ArgumentException("hashes must be 16 hex characters per tick");
            double count = hashes.Length / 16;
            if (count != ticks + 1)
                return new ReplayResult
                {
                    Incomplete = $"the recording holds {count.ToString(CultureInfo.InvariantCulture)} tick hashes for " +
                        $"{ticks.ToString(CultureInfo.InvariantCulture)} ticks (expected {(ticks + 1).ToString(CultureInfo.InvariantCulture)}: the start and one per step)",
                };
            var result = Replay(race, hashes, presses, ticks, beforeStep);
            if (result.Divergence == null && !race.Finished)
                result.Incomplete = $"{(race.Cars.Count == 1 ? "the car" : "a car")} is still racing at tick {race.Tick.ToString(CultureInfo.InvariantCulture)}, where the recording " +
                    "ends: a full race must finish at its last recorded tick";
            return result;
        }
    }

    /// <summary>One field that differs between two snapshots: its path and both values (doubles with their bits).</summary>
    public readonly struct FieldDifference
    {
        public string Path { get; }
        public string Expected { get; }
        public string Actual { get; }

        public FieldDifference(string path, string expected, string actual)
        {
            Path = path;
            Expected = expected;
            Actual = actual;
        }

        public override string ToString() => $"{Path}: expected {Expected}, actual {Actual}";
    }

    /// <summary>
    /// Field-by-field comparison of two race snapshots in stateHash v1 order. Doubles compare by bits, except that every
    /// NaN is equal (the hash canonicalizes NaN); absent and null optional values are equal (the hash writes both as null).
    /// </summary>
    public static class SnapshotDiff
    {
        public static List<FieldDifference> Compare(RaceSnapshot expected, RaceSnapshot actual)
        {
            var a = Flatten(expected);
            var b = Flatten(actual);
            var differences = new List<FieldDifference>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (path, value) in a)
            {
                seen.Add(path);
                object other = b.TryGetValue(path, out var v) ? v : null;
                if (!Same(value, other)) differences.Add(new FieldDifference(path, Format(value), Format(other)));
            }
            foreach (var (path, value) in b)
                if (!seen.Contains(path) && value != null) differences.Add(new FieldDifference(path, Format(null), Format(value)));
            return differences;
        }

        private static bool Same(object x, object y)
        {
            if (x == null || y == null) return x == null && y == null;
            if (x is double dx && y is double dy)
                return double.IsNaN(dx) ? double.IsNaN(dy) : BitConverter.DoubleToInt64Bits(dx) == BitConverter.DoubleToInt64Bits(dy);
            return x.Equals(y);
        }

        public static string Format(object value) => value switch
        {
            null => "null",
            double d => d.ToString("R", CultureInfo.InvariantCulture) + " (0x" + BitConverter.DoubleToInt64Bits(d).ToString("x16", CultureInfo.InvariantCulture) + ")",
            bool flag => flag ? "true" : "false",
            string s => "\"" + s + "\"",
            _ => value.ToString(),
        };

        /// <summary>Every hashed value by path, in stateHash v1 order.</summary>
        public static OrderedFields Flatten(RaceSnapshot snapshot)
        {
            var f = new OrderedFields();
            f.Add("tick", snapshot.Tick);
            f.Add("contacts.count", snapshot.Contacts.Count);
            foreach (var pair in Sorted(snapshot.Contacts.LastImpact)) f.Add("contacts.lastImpact." + pair.Key, pair.Value);
            foreach (var pair in Sorted(snapshot.Contacts.LastScrape)) f.Add("contacts.lastScrape." + pair.Key, pair.Value);
            f.Add("contacts.ghostPairs", snapshot.Contacts.GhostPairs == null ? null : string.Join(",", SortedSet(snapshot.Contacts.GhostPairs)));
            f.Add("cars.length", (double)snapshot.Cars.Length);
            for (int i = 0; i < snapshot.Cars.Length; i++)
            {
                var c = snapshot.Cars[i];
                var s = c.State;
                string p = $"cars[{i}].state.";
                f.Add(p + "tick", s.Tick); f.Add(p + "time", s.Time); f.Add(p + "distance", s.Distance); f.Add(p + "speed", s.Speed);
                f.Add(p + "lap", s.Lap);
                f.Add(p + "lapTimes.length", (double)s.LapTimes.Length);
                for (int k = 0; k < s.LapTimes.Length; k++) f.Add(p + $"lapTimes[{k}]", s.LapTimes[k]);
                f.Add(p + "lapStartedAt", s.LapStartedAt); f.Add(p + "thrustUntil", s.ThrustUntil); f.Add(p + "thrustReadyAt", s.ThrustReadyAt);
                f.Add(p + "hopReadyAt", s.HopReadyAt); f.Add(p + "hopCount", s.HopCount); f.Add(p + "flightOrigin", s.FlightOrigin);
                f.Add(p + "flightStartedAt", s.FlightStartedAt);
                Point(f, p + "position.", s.Position);
                f.Add(p + "elevation", s.Elevation); f.Add(p + "verticalVelocity", s.VerticalVelocity); f.Add(p + "movement", s.Movement);
                f.Add(p + "activeJump", s.ActiveJump);
                Point(f, p + "velocity.", s.Velocity);
                f.Add(p + "heading", s.Heading); f.Add(p + "steeringRate", s.SteeringRate); f.Add(p + "acceleration", s.Acceleration);
                f.Add(p + "desiredSpeed", s.DesiredSpeed); f.Add(p + "slipAngle", s.SlipAngle); f.Add(p + "lineError", s.LineError);
                f.Add(p + "drifting", s.Drifting); f.Add(p + "driftCount", s.DriftCount); f.Add(p + "sandAmount", s.SandAmount);
                f.Add(p + "surface", s.Surface); f.Add(p + "supportSectionId", s.SupportSectionId); f.Add(p + "supportSurfaceId", s.SupportSurfaceId);
                f.Add(p + "intendedLandingSurfaceId", s.IntendedLandingSurfaceId); f.Add(p + "checkpoint", s.Checkpoint);
                f.Add(p + "thrustCount", s.ThrustCount); f.Add(p + "finished", s.Finished); f.Add(p + "finishTime", s.FinishTime);
                f.Add(p + "collisionCount", s.CollisionCount); f.Add(p + "recoveryCount", s.RecoveryCount);
                f.Add(p + "recoveringUntil", s.RecoveringUntil); f.Add(p + "recoveryWaiting", s.RecoveryWaiting);
                p = $"cars[{i}].";
                f.Add(p + "queuedThrust", c.QueuedThrust); f.Add(p + "queuedHop", c.QueuedHop); f.Add(p + "lastSafeDistance", c.LastSafeDistance);
                f.Add(p + "stuckTicks", c.StuckTicks); f.Add(p + "lastCollisionTick", c.LastCollisionTick);
                f.Add(p + "collisionNearbyUntil", c.CollisionNearbyUntil); f.Add(p + "progressAnchor", c.ProgressAnchor);
                f.Add(p + "invalidFlight", c.InvalidFlight); f.Add(p + "lastRecoveryDistance", c.LastRecoveryDistance);
                f.Add(p + "gridPending", c.GridPending);
                f.Add(p + "lapIncidents.barrierContacts", c.LapIncidents.BarrierContacts);
                f.Add(p + "lapIncidents.carContacts", c.LapIncidents.CarContacts);
                f.Add(p + "lapIncidents.recoveries", c.LapIncidents.Recoveries);
            }
            return f;
        }

        // Point keys in hash order (sorted): courseProgress, sectionId, x, y, z.
        private static void Point(OrderedFields f, string prefix, StatePoint point)
        {
            f.Add(prefix + "courseProgress", point.CourseProgress);
            f.Add(prefix + "sectionId", point.SectionId);
            f.Add(prefix + "x", point.X);
            f.Add(prefix + "y", point.Y);
            f.Add(prefix + "z", point.Z);
        }

        private static List<KeyValuePair<string, double>> Sorted(Dictionary<string, double> map)
        {
            var list = new List<KeyValuePair<string, double>>(map);
            list.Sort((x, y) => string.CompareOrdinal(x.Key, y.Key));
            return list;
        }

        private static List<string> SortedSet(HashSet<string> set)
        {
            var list = new List<string>(set);
            list.Sort(string.CompareOrdinal);
            return list;
        }
    }

    /// <summary>Paths with values (double, bool, string or null), in insertion order.</summary>
    public sealed class OrderedFields : IEnumerable<(string Path, object Value)>
    {
        private readonly List<(string Path, object Value)> items = new List<(string Path, object Value)>();
        private readonly Dictionary<string, object> byPath = new Dictionary<string, object>(StringComparer.Ordinal);

        public void Add(string path, object value)
        {
            items.Add((path, value));
            byPath[path] = value;
        }

        public bool TryGetValue(string path, out object value) => byPath.TryGetValue(path, out value);
        public int Count => items.Count;
        public IEnumerator<(string Path, object Value)> GetEnumerator() => items.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
