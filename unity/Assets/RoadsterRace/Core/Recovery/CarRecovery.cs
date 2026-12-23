using RoadsterRace.Core.Route;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using R = RoadsterRace.Core.Vehicle.VehicleRules;

namespace RoadsterRace.Core.Vehicle
{
    /// <summary>Which of the four outcomes of <see cref="CarSimulation.Recover"/> ran.</summary>
    public enum RecoveryBranch
    {
        /// <summary>The last safe position (no drawn hazard ahead, no recent recovery nearby).</summary>
        Back,
        /// <summary>A second recovery within 15 m of the previous one searched for a clear point and found none, so the car went back.</summary>
        BackAfterBlockedRepeat,
        /// <summary>A second recovery within 15 m of the previous one: reset to the next clear, supported point.</summary>
        Repeat,
        /// <summary>A drawn hazard at or just ahead of the car: reset just past it, held for the circuit distance it skipped.</summary>
        Hazard,
    }

    /// <summary>
    /// NET-02.2a.8: recovery in RaceSimulation (src/core/simulation.ts): the crash reset, the hazard penalty hold, the
    /// second-recovery rule and the ability refill. <see cref="Recover"/> is the call integrate makes after a flight crash,
    /// an unapproved landing or a splash; commitMotion (NET-02.2a) makes it for a stuck car.
    /// </summary>
    public sealed partial class CarSimulation
    {
        /// <summary>The branch of the most recent <see cref="Recover"/> call.</summary>
        public RecoveryBranch LastRecoveryBranch { get; private set; }

        /// <summary>Recovery and respawn drop queued presses: they could not fire.</summary>
        private void DropCommands()
        {
            if (QueuedThrust) outcomes["thrust"] = "unavailable";
            if (QueuedHop) outcomes["hop"] = "unavailable";
            QueuedThrust = false;
            QueuedHop = false;
        }

        /// <summary>A drawn hazard at or just ahead of this route distance, with its reset distance on the same lap.</summary>
        private (double Reset, double Penalty)? HazardAhead(double distanceOnRoute)
        {
            double length = route.Length, lap = System.Math.Floor(distanceOnRoute / length) * length;
            if (route.Hazards == null) return null;
            for (int i = 0; i < route.Hazards.Count; i++)
            {
                var hazard = route.Hazards[i];
                for (int k = 0; k < 3; k++)
                {
                    double shift = k == 0 ? lap - length : k == 1 ? lap : lap + length;
                    if (distanceOnRoute >= hazard.From + shift - R.HazardApproach && distanceOnRoute <= hazard.To + shift)
                        return (hazard.To + shift, hazard.Course / R.HazardPenaltySpeed);
                }
            }
            return null;
        }

        /// <summary>First route distance past <paramref name="from"/> where the car fits on support, clear of barriers.</summary>
        private double? ClearAhead(double from)
        {
            double window = track.CarLength + 3;
            for (double d = from; d < from + route.Length; d += 1)
            {
                bool clear = true;
                for (double k = 0; k <= window && clear; k += 1)
                {
                    var p = RouteSampler.Sample(route, d + k);
                    var flat = new TrackPoint(p.Point.X, p.Point.Z);
                    var at = track.Sections != null ? RoadPoint(flat, p.Point.CourseProgress) : flat;
                    clear = queries.VehicleSupported(at, p.Heading) &&
                        !queries.BarrierContact(at, p.Heading, .3, track.Sections != null ? at.Y ?? 0 : 0).HasValue;
                }
                if (clear) return d + window / 2;
            }
            return null;
        }

        private StatePoint RecoveredPosition(RouteSample safe)
        {
            var flat = new TrackPoint(safe.Point.X, safe.Point.Z);
            return track.Sections != null ? StatePoint(RoadPoint(flat, safe.Point.CourseProgress)) :
                new StatePoint { X = flat.X, Z = flat.Z };
        }

        /// <summary>
        /// Crash and reset. A line drawn through a wall or off the road is accepted, so the car crashes there; it is reset
        /// just past that stretch, held for a penalty matching the circuit it skipped. A second failure at the same place
        /// also resets forward, so no line can trap a car. Anywhere else the car returns to its last safe position.
        /// </summary>
        public RecoveryBranch Recover(double now)
        {
            LapIncidents.Recoveries++;
            var s = State;
            var hazard = HazardAhead(s.Distance);
            double? repeated = null;
            bool searched = false;
            if (hazard == null && System.Math.Abs(s.Distance - LastRecoveryDistance) < R.RepeatRecoveryWindow)
            {
                searched = true;
                repeated = ClearAhead(s.Distance + 2);
            }
            LastRecoveryDistance = s.Distance;
            if (hazard != null || repeated != null)
            {
                double target = hazard != null ? hazard.Value.Reset : repeated.Value;
                double penalty = hazard != null ? hazard.Value.Penalty : Max(0, target - s.Distance) / R.HazardPenaltySpeed;
                var safe = RouteSampler.Sample(route, target);
                s.Position = RecoveredPosition(safe);
                s.Heading = safe.Heading;
                s.Distance = Max(s.Distance, target);
                SettleAfterRecovery(now, R.RecoveryHold + penalty);
                s.Checkpoint = System.Math.Floor(s.Distance / (route.Length / 8)) + 1;
                LastSafeDistance = ProgressAnchor = s.Distance;
                Events.Add(new VehicleEvent("recovery", now, penalty: penalty));
                return LastRecoveryBranch = hazard != null ? RecoveryBranch.Hazard : RecoveryBranch.Repeat;
            }
            double back = Min(s.Distance, LastSafeDistance);
            var returned = RouteSampler.Sample(route, back);
            s.Position = RecoveredPosition(returned);
            s.Heading = returned.Heading;
            s.Distance = back;
            SettleAfterRecovery(now, R.RecoveryHold);
            s.Checkpoint = Min(s.Checkpoint, System.Math.Floor(back / (route.Length / 8)) + 1);
            ProgressAnchor = back;
            Events.Add(new VehicleEvent("recovery", now));
            return LastRecoveryBranch = searched ? RecoveryBranch.BackAfterBlockedRepeat : RecoveryBranch.Back;
        }

        /// <summary>
        /// Stops the car and starts the hold. A failed crossing must not strand a respawned car without the abilities needed
        /// to retry it: Thrust and Hop become available exactly when the hold ends (occupied respawns, which only a
        /// multi-car race has, stay blocked independently).
        /// </summary>
        private void SettleAfterRecovery(double now, double hold)
        {
            var s = State;
            s.Velocity = new StatePoint { X = 0, Z = 0 };
            s.Speed = 0;
            s.Acceleration = 0;
            s.SteeringRate = 0;
            s.Elevation = queries.GroundHeight(Track(s.Position));
            if (track.Sections != null) s.SupportSectionId = s.Position.SectionId;
            if (track.Decks != null) s.SupportSurfaceId = queries.DeckAt(Track(s.Position))?.Id;
            s.VerticalVelocity = 0;
            s.Movement = "grounded";
            s.ActiveJump = null;
            s.IntendedLandingSurfaceId = null;
            s.FlightOrigin = null;
            s.FlightStartedAt = -1;
            InvalidFlight = false;
            DropCommands();
            s.ThrustUntil = now;
            s.RecoveringUntil = now + hold;
            s.RecoveryCount++;
            s.Drifting = false;
            s.ThrustReadyAt = s.RecoveringUntil;
            s.HopReadyAt = s.RecoveringUntil;
            s.RecoveryWaiting = false;
            StuckTicks = 0;
            GridPending = false;
        }
    }
}
