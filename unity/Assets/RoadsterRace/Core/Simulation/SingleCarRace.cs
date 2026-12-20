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
    /// <summary>
    /// NET-02.2a: a one-car LocalRace (src/core/local-race.ts) stepped by the single-car path of stepRacersUsing
    /// (src/core/stepping.ts). A single car has no grid allocation (startingGrid runs for two or more cars), contacts
    /// are always enabled, no other car can occupy its respawn, and each of the four contact passes applies a zero
    /// correction followed by a barrier separation and the speed cap. Multi-car stepping, the grid allocation and the
    /// starting ghost period are NET-02.2b.
    /// </summary>
    public sealed class SingleCarRace
    {
        /// <summary>CONTACT_RULES.passes in src/core/vehicle-contact.ts.</summary>
        public const int ContactPasses = 4;

        public CarSimulation Car { get; }
        /// <summary>The race's own tick (LocalRace.tick): steps taken, including those after the car finished.</summary>
        public double Tick { get; private set; }
        public bool Finished => Car.State.Finished;

        public SingleCarRace(CompiledRoute route, TrackDefinition track, TrackQueries queries, int laps = CarSimulation.DefaultLaps)
        {
            if (route.TrackId != track.Id) throw new ArgumentException("All players must race on the same circuit.");
            Car = new CarSimulation(route, track, queries, laps);
        }

        public bool PressThrust() => Car.PressThrust();
        public bool PressHop() => Car.PressHop();

        /// <summary>One 60 Hz tick as two shared substeps; progress is credited only after the contact passes.</summary>
        public void Step()
        {
            if (Finished) return;
            double time = Tick * R.Dt, dt = R.Dt / 2;
            bool active = !Car.State.Finished;
            for (int sub = 0; sub < 2; sub++)
            {
                double now = time + sub * dt;
                var s = Car.State;
                bool enabled = !s.Finished && now >= s.RecoveringUntil;
                // A recovering car stays absent until its respawn is unoccupied; with one car it never is.
                if (s.RecoveringUntil >= 0 && now >= s.RecoveringUntil && (s.RecoveryWaiting || now < s.RecoveringUntil + dt * 1.1))
                    s.RecoveryWaiting = false;
                var before = s.Position;
                var old = Car.Integrate(dt, now);
                s = Car.State;
                // A water failure can enter recovery during integration: the car leaves this very contact pass.
                if (now < s.RecoveringUntil || s.RecoveryWaiting) enabled = false;
                double budget = Hypot(s.Position.X - before.X, s.Position.Z - before.Z);
                for (int pass = 0; pass < ContactPasses; pass++)
                    if (enabled) Car.ApplyContactPass(0, 0, 0, 0);
                if (old.HasValue) Car.CommitMotion(old.Value, dt, now, budget);
            }
            if (active) Car.FinishTick();
            Tick++;
        }

        /// <summary>The full deterministic state (tools/duel-audit/net-corpus.ts raceSnapshot): no car contacts, one car.</summary>
        public RaceSnapshot Snapshot() => new RaceSnapshot
        {
            Tick = Tick,
            Contacts = new ContactState { Count = 0 },
            Cars = new[] { Car.Checkpoint() },
        };

        /// <summary>stateHash v1 of <see cref="Snapshot"/>, as 16 lowercase hex characters.</summary>
        public string Hash() => StateHash.ComputeHex(Snapshot());

        /// <summary>Restores a snapshot of a race built from the same route, circuit and laps; pending events are dropped.</summary>
        public void Restore(RaceSnapshot snapshot)
        {
            if (snapshot.Cars.Length != 1) throw new ArgumentException($"snapshot has {snapshot.Cars.Length} cars, race has 1");
            if (snapshot.Contacts.Count != 0 || snapshot.Contacts.LastImpact.Count != 0 || snapshot.Contacts.LastScrape.Count != 0 ||
                snapshot.Contacts.GhostPairs != null) throw new ArgumentException("a single-car race has no car contacts");
            Tick = snapshot.Tick;
            Car.Restore(snapshot.Cars[0]);
        }

        public List<VehicleEvent> DrainEvents()
        {
            var events = new List<VehicleEvent>(Car.Events);
            Car.Events.Clear();
            return events;
        }
    }

    /// <summary>gridPose in src/core/local-race.ts: a slot behind the start gate. The multi-car allocation is NET-02.2b.2.</summary>
    public static class StartingGrid
    {
        public static (double X, double Z, double Heading) Pose(TrackDefinition track, int slot, double? across = null, int? row = null)
        {
            double cx, cz, fx, fz;
            var gate = track.StartFinish;
            if (gate != null) { cx = gate.Center.X; cz = gate.Center.Z; fx = gate.Forward.X; fz = gate.Forward.Z; }
            else
            {
                // createStartFinish in src/core/start-finish.ts.
                var a = track.Start;
                var next = track.Centerline[1];
                double length = Planar.Distance(a, next);
                if (length == 0 || double.IsNaN(length)) length = 1;
                cx = a.X; cz = a.Z; fx = (next.X - a.X) / length; fz = (next.Z - a.Z) / length;
            }
            double heading = Atan2(fx, fz);
            double back = Max(3.2, track.CarLength / 2 + .4) + (row ?? slot / 2) * (track.CarLength + .5);
            double side = across ?? (slot % 2 != 0 ? 1 : -1) * Max(1.6, track.CarWidth / 2 + .2);
            return (cx - Sin(heading) * back + Cos(heading) * side, cz - Cos(heading) * back - Sin(heading) * side, heading);
        }
    }
}
