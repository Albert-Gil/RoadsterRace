using System;
using System.Collections.Generic;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;

namespace RoadsterRace.Core.Simulation
{
    /// <summary>
    /// NET-02.2a: a one-car <see cref="LocalRace"/>. Since NET-02.2b.2 it runs the shared fixed step
    /// (<see cref="RaceStepper"/>, stepRacersUsing in src/core/stepping.ts), as TypeScript does: a single car has no grid
    /// allocation, contacts are always enabled, no other car can occupy its respawn, and each of the four contact passes
    /// applies a zero correction followed by a barrier separation and the speed cap.
    /// </summary>
    public sealed class SingleCarRace
    {
        /// <summary>CONTACT_RULES.passes in src/core/vehicle-contact.ts.</summary>
        public const int ContactPasses = ContactRules.Passes;

        public LocalRace Race { get; }
        public CarSimulation Car => Race.Cars[0];
        /// <summary>The race's own tick (LocalRace.tick): steps taken, including those after the car finished.</summary>
        public double Tick => Race.Tick;
        public bool Finished => Race.Finished;

        public SingleCarRace(CompiledRoute route, TrackDefinition track, TrackQueries queries, int laps = CarSimulation.DefaultLaps)
        {
            Race = new LocalRace(new[] { route }, track, queries, laps);
        }

        public bool PressThrust() => Car.PressThrust();
        public bool PressHop() => Car.PressHop();

        /// <summary>One 60 Hz tick as two shared substeps; progress is credited only after the contact passes.</summary>
        public void Step() => Race.Step();

        /// <summary>The comparison data of stateHash v1, as in <see cref="LocalRace.Snapshot"/>: no car contacts, one car.</summary>
        public RaceSnapshot Snapshot() => Race.Snapshot();

        /// <summary>stateHash v1 of <see cref="Snapshot"/>, as 16 lowercase hex characters.</summary>
        public string Hash() => Race.Hash();

        /// <summary>Restores a snapshot of a race built from the same route, circuit and laps; pending events are dropped.</summary>
        public void Restore(RaceSnapshot snapshot)
        {
            if (snapshot.Cars.Length != 1) throw new ArgumentException($"snapshot has {snapshot.Cars.Length} cars, race has 1");
            if (snapshot.Contacts.Count != 0 || snapshot.Contacts.LastImpact.Count != 0 || snapshot.Contacts.LastScrape.Count != 0 ||
                snapshot.Contacts.GhostPairs != null) throw new ArgumentException("a single-car race has no car contacts");
            Race.Restore(snapshot);
        }

        private readonly List<VehicleEvent> drained = new List<VehicleEvent>(16);

        /// <summary>The events since the last call; the list is valid until the next call, as in <see cref="LocalRace.DrainEvents"/>.</summary>
        public List<VehicleEvent> DrainEvents()
        {
            drained.Clear();
            foreach (var e in Race.DrainEvents()) drained.Add(e.Event);
            return drained;
        }
    }
}
