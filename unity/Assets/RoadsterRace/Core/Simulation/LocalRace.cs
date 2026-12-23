using System;
using System.Collections.Generic;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using static RoadsterRace.Core.Determinism.SharedMath;
using R = RoadsterRace.Core.Vehicle.VehicleRules;

namespace RoadsterRace.Core.Simulation
{
    /// <summary>A race event with the seat it belongs to; car-impact and scrape events also name the other seat.</summary>
    public readonly struct PlayerEvent
    {
        public int Player { get; }
        public int? OtherPlayer { get; }
        public VehicleEvent Event { get; }

        public PlayerEvent(int player, VehicleEvent e, int? otherPlayer = null)
        {
            Player = player; Event = e; OtherPlayer = otherPlayer;
        }
    }

    /// <summary>ContactLog in src/core/stepping.ts: car-to-car bookkeeping that persists across the ticks of one race.</summary>
    public sealed class ContactLog
    {
        // Every collection has room for all pairs of eight cars from the start, so that none grows during a race.
        private const int MaxPairs = LocalRace.MaxSeats * (LocalRace.MaxSeats - 1) / 2;
        private readonly HashSet<string> ghosts = new HashSet<string>(MaxPairs, StringComparer.Ordinal);

        public List<PlayerEvent> Events { get; } = new List<PlayerEvent>(MaxPairs);
        public Dictionary<string, double> LastImpact { get; } = new Dictionary<string, double>(MaxPairs, StringComparer.Ordinal);
        public Dictionary<string, double> LastScrape { get; } = new Dictionary<string, double>(MaxPairs, StringComparer.Ordinal);
        public double Count { get; set; }
        /// <summary>Pairs ("i:j") that overlapped when the ghost start ended; ghosted until they separate. Null before then.</summary>
        public HashSet<string> GhostPairs { get; set; }

        /// <summary>Contacts apply from now on: <see cref="GhostPairs"/> becomes an empty set instead of null.</summary>
        internal void StartGhostPairs()
        {
            ghosts.Clear();
            GhostPairs = ghosts;
        }
    }

    /// <summary>
    /// Working memory of <see cref="RaceStepper.Step"/>, owned by one race so that a tick allocates nothing (AUD-01.1.6) and
    /// races can run at the same time. It holds no race state: the step writes every value before it reads it.
    /// </summary>
    public sealed class StepBuffers
    {
        internal readonly bool[] Active, Enabled;
        internal readonly ContactBody[] Before, Bodies;
        internal readonly StatePoint?[] Old;
        internal readonly double[] Budgets, DX, DZ, DVX, DVZ, LoX, LoZ, HiX, HiZ;

        public StepBuffers(int cars)
        {
            Active = new bool[cars]; Enabled = new bool[cars];
            Before = new ContactBody[cars]; Bodies = new ContactBody[cars];
            Old = new StatePoint?[cars];
            Budgets = new double[cars];
            DX = new double[cars]; DZ = new double[cars]; DVX = new double[cars]; DVZ = new double[cars];
            LoX = new double[cars]; LoZ = new double[cars]; HiX = new double[cars]; HiZ = new double[cars];
        }
    }

    /// <summary>
    /// ContactCounters in src/core/stepping.ts: opt-in counts from the solver (tests and probes; null when timing). The last
    /// four are C# coverage counts with no TypeScript twin.
    /// </summary>
    public sealed class ContactCounters
    {
        /// <summary>Recovery occupancy narrow tests.</summary>
        public long OccupancyTests;
        /// <summary>Pairs with both cars enabled, per pass.</summary>
        public long EligiblePairs;
        /// <summary>Eligible pairs skipped by the broad phase.</summary>
        public long BroadRejects;
        /// <summary>Swept tests (first pass).</summary>
        public long SweptTests;
        /// <summary>Narrow tests at the pass snapshot.</summary>
        public long NarrowTests;
        /// <summary>Pair contacts resolved.</summary>
        public long Accepted;
        /// <summary>Optional ordered record "time:pass:i:j" of resolved pairs.</summary>
        public List<string> AcceptedPairs;
        /// <summary>Contacts found only by the swept test.</summary>
        public long SweptOnly;
        /// <summary>Recovering cars held because their respawn was occupied (per substep).</summary>
        public long RecoveryWaits;
        /// <summary>Pairs seeded as ghosted when contacts first applied.</summary>
        public long GhostSeeded;
        /// <summary>Pair visits skipped because the pair is ghosted and still overlapping.</summary>
        public long GhostSkips;
    }

    /// <summary>BroadPhase in src/core/stepping.ts: every enabled pair (the reference) or pairs whose planar boxes meet.</summary>
    public enum BroadPhase { AllPairs, Boxes }

    /// <summary>
    /// NET-02.2b.2 and .3: stepRacersUsing in src/core/stepping.ts, the only fixed-step implementation. One 60 Hz tick is
    /// two shared substeps. Each substep: recovery occupancy (a recovering car waits until its respawn is clear), the
    /// starting ghost (contacts apply from <see cref="ContactRules.GhostStartSeconds"/>; pairs overlapping then stay
    /// ghosted until they separate), integration of every car, removal of cars that entered recovery, four Jacobi contact
    /// passes (swept on the first; corrections from one snapshot applied together), and only then commitMotion, so overlap
    /// correction never awards distance. Pair order is ascending (i, j) throughout, as in TypeScript.
    /// </summary>
    public static class RaceStepper
    {
        private const double BoxMargin = 1e-3;

        public static ContactBody Body(RaceState s) =>
            new ContactBody(s.Position.X, s.Position.Z, s.Velocity.X, s.Velocity.Z, s.Heading, s.Elevation, s.Movement);

        public static void Step(IReadOnlyList<CarSimulation> racers, TrackDefinition track, TrackQueries queries, double time,
            ContactLog log, StepBuffers buffers, BroadPhase mode = BroadPhase.Boxes, ContactCounters counters = null)
        {
            int n = racers.Count;
            double dt = R.Dt / 2;
            bool[] active = buffers.Active, enabled = buffers.Enabled;
            for (int i = 0; i < n; i++) active[i] = !racers[i].State.Finished;
            ContactBody[] before = buffers.Before, bodies = buffers.Bodies;
            var old = buffers.Old;
            var budgets = buffers.Budgets;
            double[] dpx = buffers.DX, dpz = buffers.DZ, dvx = buffers.DVX, dvz = buffers.DVZ;
            double[] loX = buffers.LoX, loZ = buffers.LoZ, hiX = buffers.HiX, hiZ = buffers.HiZ;
            for (int sub = 0; sub < 2; sub++)
            {
                double now = time + sub * dt;
                bool contactsEnabled = n == 1 || now >= ContactRules.GhostStartSeconds;
                for (int i = 0; i < n; i++) enabled[i] = !racers[i].State.Finished && now >= racers[i].State.RecoveringUntil;
                // A recovering car remains absent until its last safe position is unoccupied.
                for (int i = 0; i < n; i++)
                {
                    var s = racers[i].State;
                    if (contactsEnabled && s.RecoveringUntil >= 0 && now >= s.RecoveringUntil && (s.RecoveryWaiting || now < s.RecoveringUntil + dt * 1.1))
                    {
                        bool waiting = false;
                        for (int j = 0; j < n && !waiting; j++)
                            if (j != i && enabled[j])
                            {
                                if (counters != null) counters.OccupancyTests++;
                                if (VehicleContact.Contact(Body(s), Body(racers[j].State), track, queries).HasValue) waiting = true;
                            }
                        s.RecoveryWaiting = waiting;
                        if (waiting) { s.RecoveringUntil = now + dt; enabled[i] = false; if (counters != null) counters.RecoveryWaits++; }
                    }
                }
                // Contact rules v2: when contacts first apply, every pair already overlapping (positions before this substep
                // moves them) skips resolution until a pass finds it apart, so a bunched grid is not shoved apart in one step.
                if (contactsEnabled && n > 1 && log.GhostPairs == null)
                {
                    log.StartGhostPairs();
                    for (int i = 0; i < n; i++)
                        for (int j = i + 1; j < n; j++)
                            if (enabled[i] && enabled[j] && VehicleContact.Contact(Body(racers[i].State), Body(racers[j].State), track, queries).HasValue)
                            { log.GhostPairs.Add(PairKey(i, j)); if (counters != null) counters.GhostSeeded++; }
                }
                // A ghosted pair is forgotten as soon as it no longer overlaps, wherever the cars are.
                if (contactsEnabled && log.GhostPairs != null && log.GhostPairs.Count > 0)
                    for (int i = 0; i < n; i++)
                        for (int j = i + 1; j < n; j++)
                            if (log.GhostPairs.Contains(PairKey(i, j)) &&
                                !VehicleContact.Contact(Body(racers[i].State), Body(racers[j].State), track, queries).HasValue)
                                log.GhostPairs.Remove(PairKey(i, j));
                for (int i = 0; i < n; i++) before[i] = Body(racers[i].State);
                for (int i = 0; i < n; i++) old[i] = racers[i].Integrate(dt, now);
                // A water failure can enter recovery during integration: that car leaves this very contact pass.
                for (int i = 0; i < n; i++)
                    if (now < racers[i].State.RecoveringUntil || racers[i].State.RecoveryWaiting) enabled[i] = false;
                for (int i = 0; i < n; i++)
                {
                    var p = racers[i].State.Position;
                    budgets[i] = Hypot(p.X - before[i].X, p.Z - before[i].Z);
                }
                for (int pass = 0; contactsEnabled && pass < ContactRules.Passes; pass++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        bodies[i] = Body(racers[i].State);
                        dpx[i] = 0; dpz[i] = 0; dvx[i] = 0; dvz[i] = 0;
                    }
                    if (mode == BroadPhase.AllPairs)
                    {
                        for (int i = 0; i < n; i++)
                            for (int j = i + 1; j < n; j++)
                                if (enabled[i] && enabled[j]) { if (counters != null) counters.EligiblePairs++; Visit(i, j, pass, now); }
                    }
                    else
                    {
                        double reach = track.CarLength / 2 + BoxMargin;
                        for (int i = 0; i < n; i++)
                        {
                            double px = bodies[i].X, pz = bodies[i].Z;
                            double qx = pass == 0 ? before[i].X : px, qz = pass == 0 ? before[i].Z : pz;
                            loX[i] = Min(px, qx) - reach; hiX[i] = Max(px, qx) + reach;
                            loZ[i] = Min(pz, qz) - reach; hiZ[i] = Max(pz, qz) + reach;
                        }
                        for (int i = 0; i < n; i++)
                            for (int j = i + 1; j < n; j++)
                                if (enabled[i] && enabled[j])
                                {
                                    if (counters != null) counters.EligiblePairs++;
                                    if (loX[i] <= hiX[j] && loX[j] <= hiX[i] && loZ[i] <= hiZ[j] && loZ[j] <= hiZ[i]) Visit(i, j, pass, now);
                                    else if (counters != null) counters.BroadRejects++;
                                }
                    }
                    for (int i = 0; i < n; i++)
                    {
                        if (!enabled[i]) continue;
                        // B33.4 P1 (contact rules v2): in a multi-car race a car this pass did not move skips its barrier sweep.
                        // A solo car keeps it: that zero-length sweep can still nudge a car touching a barrier.
                        racers[i].ApplyContactPass(dpx[i], dpz[i], dvx[i], dvz[i], n == 1 || dpx[i] != 0 || dpz[i] != 0);
                    }
                }
                for (int i = 0; i < n; i++) if (old[i].HasValue) racers[i].CommitMotion(old[i].Value, dt, now, budgets[i]);
            }
            for (int i = 0; i < n; i++) if (active[i]) racers[i].FinishTick();

            void Visit(int i, int j, int pass, double now)
            {
                if (log.GhostPairs != null && log.GhostPairs.Count > 0)
                {
                    string ghost = PairKey(i, j);
                    if (log.GhostPairs.Contains(ghost))
                    {
                        if (VehicleContact.Contact(bodies[i], bodies[j], track, queries).HasValue) { if (counters != null) counters.GhostSkips++; return; }
                        log.GhostPairs.Remove(ghost);
                    }
                }
                var a = bodies[i];
                var b = bodies[j];
                if (counters != null) { if (pass == 0) counters.SweptTests++; counters.NarrowTests++; }
                var contact = VehicleContact.Contact(a, b, track, queries);
                if (!contact.HasValue && pass == 0)
                {
                    var sweep = VehicleContact.Swept(before[i], a, before[j], b, track, queries);
                    if (sweep.HasValue && sweep.Value.T > 0)
                    {
                        a.X = sweep.Value.AX; a.Z = sweep.Value.AZ;
                        b.X = sweep.Value.BX; b.Z = sweep.Value.BZ;
                        contact = sweep.Value.Contact;
                        if (counters != null) counters.SweptOnly++;
                    }
                }
                if (!contact.HasValue) return;
                var c = contact.Value;
                if (counters != null) { counters.Accepted++; counters.AcceptedPairs?.Add($"{Num(now)}:{pass}:{i}:{j}"); }
                racers[i].LapIncidents.CarContacts++;
                racers[j].LapIncidents.CarContacts++;
                double impact = VehicleContact.Impulse(ref a, ref b, c.NormalX, c.NormalZ);
                double depth = Min(c.Depth + 0.002, track.CarWidth) / 2;
                a.X -= c.NormalX * depth; a.Z -= c.NormalZ * depth;
                b.X += c.NormalX * depth; b.Z += c.NormalZ * depth;
                Accumulate(i, a, now);
                Accumulate(j, b, now);
                string key = PairKey(i, j);
                double lastImpact = log.LastImpact.TryGetValue(key, out double li) ? li : double.NegativeInfinity;
                double lastScrape = log.LastScrape.TryGetValue(key, out double ls) ? ls : double.NegativeInfinity;
                if (impact > 1.5 && now - lastImpact >= 0.12)
                {
                    log.LastImpact[key] = now;
                    log.Count++;
                    racers[i].State.CollisionCount++;
                    racers[j].State.CollisionCount++;
                    log.Events.Add(new PlayerEvent(i, new VehicleEvent("car-impact", now, new TrackPoint(c.PointX, c.PointZ), impact), j));
                }
                else if (Hypot(a.VX - b.VX, a.VZ - b.VZ) > 2 && now - lastScrape >= 0.25)
                {
                    log.LastScrape[key] = now;
                    log.Events.Add(new PlayerEvent(i, new VehicleEvent("scrape", now, intensity: 0.25), j));
                }
            }

            void Accumulate(int index, ContactBody body, double now)
            {
                dpx[index] += body.X - bodies[index].X; dpz[index] += body.Z - bodies[index].Z;
                dvx[index] += body.VX - bodies[index].VX; dvz[index] += body.VZ - bodies[index].VZ;
                racers[index].MarkContact(now);
            }
        }

        private static string Num(double v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        // Every pair key ("i:j") of eight seats, made once and never changed, so races on several threads may share it.
        private static readonly string[] PairKeys = MakePairKeys();

        internal static string PairKey(int i, int j) => PairKeys[i * LocalRace.MaxSeats + j];

        private static string[] MakePairKeys()
        {
            var keys = new string[LocalRace.MaxSeats * LocalRace.MaxSeats];
            for (int k = 0; k < keys.Length; k++)
                keys[k] = (k / LocalRace.MaxSeats).ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" +
                    (k % LocalRace.MaxSeats).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return keys;
        }
    }

    /// <summary>
    /// NET-02.2b: LocalRace in src/core/local-race.ts for one to eight cars. It owns one shared clock (the race time is
    /// tick * dt, never an accumulated sum, so the 3 s ghost ends exactly at tick 180, substep 0) and the contact log;
    /// each car keeps independent physics and ability state. Two or more cars start on the allocated grid
    /// (<see cref="StartingGrid.Allocate"/>) with the grid hold set.
    /// </summary>
    public sealed class LocalRace
    {
        /// <summary>ARCH_MAX_SEATS in src/core/seat-limits.ts.</summary>
        public const int MaxSeats = 8;

        private readonly CarSimulation[] racers;
        private readonly StepBuffers buffers;
        // The list DrainEvents returns. A tick rarely has more than a few events; it grows if nobody drains for a while.
        private readonly List<PlayerEvent> drained = new List<PlayerEvent>(64);
        public IReadOnlyList<CarSimulation> Cars => racers;
        public TrackDefinition Track { get; }
        public TrackQueries Queries { get; }
        public int LapCount { get; }
        public int GridRotation { get; }
        public double Tick { get; private set; }
        public ContactLog Contacts { get; } = new ContactLog();
        /// <summary>The pair selection; Boxes (BROAD_PHASE) unless a test compares it with the all-pairs reference.</summary>
        public BroadPhase BroadPhase { get; set; } = BroadPhase.Boxes;
        /// <summary>Optional solver counts (null by default, and when timing).</summary>
        public ContactCounters Counters { get; set; }

        public LocalRace(IReadOnlyList<CompiledRoute> routes, TrackDefinition track, TrackQueries queries,
            int lapCount = CarSimulation.DefaultLaps, int gridRotation = 0)
        {
            if (lapCount < 1 || lapCount > 6) throw new ArgumentOutOfRangeException(nameof(lapCount), "Race distance is one to six laps.");
            if (routes.Count < 1 || routes.Count > MaxSeats) throw new ArgumentException($"A local race needs one to {MaxSeats} players.");
            foreach (var route in routes) if (route.TrackId != track.Id) throw new ArgumentException("All players must race on the same circuit.");
            Track = track;
            Queries = queries;
            LapCount = lapCount;
            GridRotation = gridRotation;
            racers = new CarSimulation[routes.Count];
            buffers = new StepBuffers(routes.Count);
            for (int i = 0; i < racers.Length; i++) racers[i] = new CarSimulation(routes[i], track, queries, lapCount);
            if (routes.Count > 1)
            {
                var grid = StartingGrid.Allocate(track, queries, routes, gridRotation);
                for (int i = 0; i < racers.Length; i++)
                {
                    var pose = grid[i];
                    if (queries.BarrierContact(new TrackPoint(pose.X, pose.Z), pose.Heading).HasValue)
                        throw new InvalidOperationException("The starting grid is blocked.");
                    racers[i].PlaceOnGrid(pose.X, pose.Z, pose.Heading);
                }
            }
        }

        public double Time => Tick * R.Dt;
        public double GhostStartRemaining => racers.Length > 1 ? Max(0, ContactRules.GhostStartSeconds - Time) : 0;
        public bool Finished
        {
            get
            {
                foreach (var r in racers) if (!r.State.Finished) return false;
                return true;
            }
        }

        public bool PressThrust(int player) => player >= 0 && player < racers.Length && racers[player].PressThrust();
        public bool PressHop(int player) => player >= 0 && player < racers.Length && racers[player].PressHop();

        public void Step()
        {
            if (Finished) return;
            RaceStepper.Step(racers, Track, Queries, Time, Contacts, buffers, BroadPhase, Counters);
            Tick++;
        }

        /// <summary>
        /// The comparison data of stateHash v1 (raceSnapshot in tools/duel-audit/net-corpus.ts), for hashing a race and for
        /// naming the fields that differ. It is NOT everything the next step reads: it leaves out each CPU driver's pace limit
        /// (<see cref="CarSimulation.PaceLimit"/>), so two races with equal hashes may still differ a tick later. To continue a
        /// race, use <see cref="CompactCheckpoint"/>, which stores the pace (audit finding F4).
        /// </summary>
        public RaceSnapshot Snapshot()
        {
            var contacts = new ContactState { Count = Contacts.Count };
            foreach (var pair in Contacts.LastImpact) contacts.LastImpact[pair.Key] = pair.Value;
            foreach (var pair in Contacts.LastScrape) contacts.LastScrape[pair.Key] = pair.Value;
            if (Contacts.GhostPairs != null) contacts.GhostPairs = new HashSet<string>(Contacts.GhostPairs, StringComparer.Ordinal);
            var cars = new RacerCheckpoint[racers.Length];
            for (int i = 0; i < racers.Length; i++) cars[i] = racers[i].Checkpoint();
            return new RaceSnapshot { Tick = Tick, Contacts = contacts, Cars = cars };
        }

        /// <summary>stateHash v1 of <see cref="Snapshot"/>, as 16 lowercase hex characters.</summary>
        public string Hash() => StateHash.ComputeHex(Snapshot());

        /// <summary>
        /// restoreSnapshot: puts version 1 comparison data into a race built from the same routes, circuit, laps and rotation;
        /// pending events are dropped. The race keeps the CPU pace limits it had, so on its own this continues only races
        /// without CPU drivers; a Solo race goes on through <see cref="CompactCheckpoint.Restore"/>.
        /// </summary>
        public void Restore(RaceSnapshot snapshot)
        {
            if (snapshot.Cars.Length != racers.Length) throw new ArgumentException($"snapshot has {snapshot.Cars.Length} cars, race has {racers.Length}");
            Tick = snapshot.Tick;
            Contacts.Events.Clear();
            Contacts.Count = snapshot.Contacts.Count;
            Contacts.LastImpact.Clear();
            foreach (var pair in snapshot.Contacts.LastImpact) Contacts.LastImpact[pair.Key] = pair.Value;
            Contacts.LastScrape.Clear();
            foreach (var pair in snapshot.Contacts.LastScrape) Contacts.LastScrape[pair.Key] = pair.Value;
            Contacts.GhostPairs = snapshot.Contacts.GhostPairs == null ? null : new HashSet<string>(snapshot.Contacts.GhostPairs, StringComparer.Ordinal);
            for (int i = 0; i < racers.Length; i++) racers[i].Restore(snapshot.Cars[i]);
            DrainEvents();
        }

        /// <summary>
        /// drainEvents: the contact events, then each car's own events in seat order. The race reuses the returned list: it is
        /// valid until the next DrainEvents or Restore, so copy the events to keep them longer.
        /// </summary>
        public List<PlayerEvent> DrainEvents()
        {
            drained.Clear();
            foreach (var e in Contacts.Events) drained.Add(e);
            Contacts.Events.Clear();
            for (int i = 0; i < racers.Length; i++)
            {
                foreach (var e in racers[i].Events) drained.Add(new PlayerEvent(i, e));
                racers[i].Events.Clear();
            }
            return drained;
        }
    }
}
