using System;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;
using R = RoadsterRace.Core.Vehicle.VehicleRules;

namespace RoadsterRace.Core.Vehicle
{
    /// <summary>The lap a lap or finish event closed, with the incidents counted during it (RaceEvent.lapSummary).</summary>
    public readonly struct LapSummary
    {
        public double Lap { get; }
        public double Duration { get; }
        public double BarrierContacts { get; }
        public double CarContacts { get; }
        public double Recoveries { get; }

        public LapSummary(double lap, double duration, LapIncidents incidents)
        {
            Lap = lap;
            Duration = duration;
            BarrierContacts = incidents.BarrierContacts;
            CarContacts = incidents.CarContacts;
            Recoveries = incidents.Recoveries;
        }
    }

    /// <summary>
    /// NET-02.2a: the rest of RaceSimulation in src/core/simulation.ts that the integrated fixed step needs: the start
    /// state (the constructor), commitMotion (progress, checkpoints, stuck-tick recovery, the grid hold, laps and the
    /// finish) and the per-car part of a contact pass (separateBody with the pass's correction, then the speed cap).
    /// </summary>
    public sealed partial class CarSimulation
    {
        /// <summary>DEFAULT_LAPS in src/core/race-options.ts.</summary>
        public const int DefaultLaps = 2;

        /// <summary>Laps in this race (1 to 6).</summary>
        public int LapCount { get; private set; } = DefaultLaps;

        public CarSimulation(CompiledRoute route, TrackDefinition track, TrackQueries queries, int lapCount)
            : this(route, track, queries)
        {
            if (lapCount < 1 || lapCount > 6) throw new ArgumentOutOfRangeException(nameof(lapCount), "Race distance is one to six laps.");
            LapCount = lapCount;
        }

        // The RaceSimulation constructor's state: the car at the start of its route, at rest.
        private void Start()
        {
            var start = RouteSampler.Sample(route, 0);
            State = new RaceState
            {
                Tick = 0, Time = 0, Distance = 0, Speed = 0, Lap = 1, LapTimes = Array.Empty<double>(), LapStartedAt = 0,
                ThrustUntil = -1, ThrustReadyAt = 0, HopReadyAt = 0, HopCount = 0, FlightOrigin = null, FlightStartedAt = -1,
                Position = new StatePoint { X = start.Point.X, Z = start.Point.Z },
                Elevation = track.Decks != null ? queries.GroundHeight(start.Point) : 0,
                SupportSurfaceId = track.Decks != null ? queries.DeckAt(start.Point)?.Id : null,
                VerticalVelocity = 0, Movement = "grounded", ActiveJump = null, Velocity = new StatePoint { X = 0, Z = 0 },
                Heading = start.Heading, SteeringRate = 0, Acceleration = 0, DesiredSpeed = start.DesiredSpeed,
                SlipAngle = 0, LineError = 0, Drifting = false, DriftCount = 0, SandAmount = 0, Surface = "asphalt", Checkpoint = 1,
                ThrustCount = 0, Finished = false, FinishTime = null, CollisionCount = 0, RecoveryCount = 0, RecoveringUntil = -1,
                RecoveryWaiting = false,
            };
        }

        /// <summary>Queues a press for the next step; false when the car has finished and no press can apply.</summary>
        public bool PressThrust()
        {
            if (State.Finished) return false;
            QueuedThrust = true;
            return true;
        }

        public bool PressHop()
        {
            if (State.Finished) return false;
            QueuedHop = true;
            return true;
        }

        /// <summary>Another car touched this one (markContact): stuck ticks count for three seconds.</summary>
        public void MarkContact(double now) => CollisionNearbyUntil = now + 3;

        /// <summary>
        /// A multi-car grid places the car at a pose behind the line and holds progress until it crosses it
        /// (LocalRace's constructor). The pose itself comes from <see cref="Simulation.StartingGrid.Pose"/>.
        /// </summary>
        public void PlaceOnGrid(double x, double z, double heading)
        {
            State.Position = new StatePoint { X = x, Z = z };
            State.Heading = heading;
            GridPending = true;
        }

        /// <summary>finishTick: the car's own clock, only for a car still racing when the tick began.</summary>
        internal void FinishTick()
        {
            State.Tick++;
            if (!State.Finished) State.Time = State.Tick * R.Dt;
        }

        /// <summary>
        /// One contact pass for this car (stepRacersUsing): add the pass's velocity correction, separate it from barriers
        /// along the position correction (a zero-length sweep still nudges a car that touches a barrier), then cap and
        /// recompute its speed. A single car's corrections are zero, but the arithmetic is kept: -0 + 0 is +0. With
        /// <paramref name="separate"/> false (contact rules v2, B33.4 P1: in a multi-car race a car the pass did not move) the
        /// barrier sweep is skipped and only the velocity correction and the cap apply.
        /// </summary>
        public void ApplyContactPass(double dx, double dz, double dvx, double dvz, bool separate = true)
        {
            var s = State;
            var entry = (s.Position, s.Velocity, s.Speed);
            s.Velocity = new StatePoint { X = s.Velocity.X + dvx, Z = s.Velocity.Z + dvz };
            double vx = s.Velocity.X, vz = s.Velocity.Z;
            if (separate)
            {
                var from = Track(s.Position);
                var to = new TrackPoint(s.Position.X + dx, s.Position.Z + dz, s.Position.Y, s.Position.SectionId, s.Position.CourseProgress);
                var permitted = AllowedHopBarriers(new TrackPoint(s.Position.X + dx, s.Position.Z + dz));
                bool protectFlight = track.Decks != null ? s.Movement == "airborne" : s.Elevation > 0;
                var result = sweep.Sweep(from, to, s.Heading, s.Heading, new TrackPoint(s.Velocity.X, s.Velocity.Z), s.Elevation, s.Elevation,
                    protectFlight, permitted);
                s.Position = StatePoint(result.Position);
                vx = result.Velocity.X; vz = result.Velocity.Z;
            }
            double speed = Hypot(vx, vz);
            if (speed > R.MaxSpeed) { vx *= R.MaxSpeed / speed; vz *= R.MaxSpeed / speed; }
            s.Velocity = new StatePoint { X = vx, Z = vz };
            s.Speed = Hypot(vx, vz);
            if (!Same(entry.Position, s.Position) || !Same(entry.Velocity, s.Velocity) || !Same(entry.Speed, s.Speed)) ContactPassChanges++;
        }

        /// <summary>Contact passes that changed this car's position, velocity or speed bits (coverage evidence only).</summary>
        public int ContactPassChanges { get; private set; }

        private static bool Same(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);
        private static bool Same(StatePoint a, StatePoint b) => Same(a.X, b.X) && Same(a.Z, b.Z) && Nullable.Equals(a.Y, b.Y) &&
            a.SectionId == b.SectionId && Nullable.Equals(a.CourseProgress, b.CourseProgress);

        /// <summary>
        /// commitMotion: after integrate and the contact passes, credit physical progress (never the distance a virtual car
        /// would have covered on the line), pass checkpoints, record the last safe distance, recover a car stuck for 120
        /// ticks near a contact, and count laps and the finish. <paramref name="motionBudget"/> is the planar distance
        /// integrate moved the car, before contact corrections.
        /// </summary>
        public void CommitMotion(StatePoint oldPosition, double dt, double now, double motionBudget)
        {
            var s = State;
            if (track.Sections != null || track.Terrain != null)
            {
                s.Position = StatePoint(RoadPoint(Track(s.Position), RouteSampler.Sample(route, s.Distance).Point.CourseProgress));
                s.SupportSectionId = s.Position.SectionId;
                if (track.Decks != null && s.Movement == "grounded") s.SupportSurfaceId = queries.DeckAt(Track(s.Position))?.Id;
            }
            var surface = queries.SampleSurface(Track(s.Position));
            s.Speed = Hypot(s.Velocity.X, s.Velocity.Z);
            s.SlipAngle = s.Speed > .05 ? Polyline.AngleDelta(Atan2(s.Velocity.X, s.Velocity.Z), s.Heading) : 0;
            bool wasDrifting = s.Drifting;
            bool tiresSaturated = Math.Abs(s.SlipAngle) * surface.Response * s.Speed > surface.Grip * .95;
            s.Drifting = s.Movement == "grounded" && s.Speed > 6 &&
                Math.Abs(s.SlipAngle) > (wasDrifting ? R.DriftEndAngle : R.DriftStartAngle) &&
                (wasDrifting || tiresSaturated || s.LineError > 1.5);
            if (s.Drifting && !wasDrifting)
            {
                s.DriftCount++;
                Events.Add(new VehicleEvent("drift", now));
            }

            // Illegal water/corridor travel cannot finish or collect checkpoints before recovery.
            if (s.Movement == "airborne" && InvalidFlight) { s.Time = now + dt; return; }

            if (GridPending)
            {
                var a = track.Start;
                var b = track.Centerline[1];
                double dx = b.X - a.X, dz = b.Z - a.Z;
                if ((s.Position.X - a.X) * dx + (s.Position.Z - a.Z) * dz < 0)
                {
                    if (now < CollisionNearbyUntil) StuckTicks += dt / R.Dt;
                    if (StuckTicks >= 120) Recover(now);
                    return;
                }
                GridPending = false;
            }
            double gateDistance = s.Checkpoint * route.Length / 8;
            var projection = ProjectNear(Track(s.Position));
            double previous = s.Distance;
            s.LineError = projection.Gap;
            s.Distance = Max(previous, Min(projection.Progress,
                previous + Min(Distance(Track(oldPosition), Track(s.Position)), motionBudget) * 1.5));
            if (s.Distance >= gateDistance)
            {
                if (Distance(Track(s.Position), RouteSampler.Sample(route, gateDistance).Point) <= track.RoadWidth * .8) s.Checkpoint++;
                else s.Distance = Max(previous, gateDistance - .001);
            }
            double movement = s.Distance - previous;
            if (s.Movement == "grounded" && !InBranch() && queries.VehicleSupported(Track(s.Position), s.Heading) && s.LineError < 1 &&
                !queries.BarrierContact(Track(s.Position), s.Heading, .4, track.Sections != null ? s.Elevation : 0).HasValue)
                LastSafeDistance = s.Distance;
            if (s.Distance - ProgressAnchor > .5) { ProgressAnchor = s.Distance; StuckTicks = 0; }
            else if (now < CollisionNearbyUntil) StuckTicks += dt / R.Dt;
            else StuckTicks = 0;
            if (StuckTicks >= 120) Recover(now);
            s.Time = now + dt;
            double boundary = s.Lap * route.Length;
            if (s.Distance >= boundary)
            {
                // A crash reset can carry the car past the line; the lap then counts when it drives on.
                double crossing = previous >= boundary ? now : now + (boundary - previous) / Max(1e-9, movement) * dt;
                var summary = new LapSummary(s.Lap, crossing - s.LapStartedAt, LapIncidents);
                LapIncidents.BarrierContacts = LapIncidents.CarContacts = LapIncidents.Recoveries = 0;
                var times = LapTimesOf(s.LapTimes.Length + 1);
                Array.Copy(s.LapTimes, times, s.LapTimes.Length);
                times[s.LapTimes.Length] = crossing - s.LapStartedAt;
                s.LapTimes = times;
                s.LapStartedAt = crossing;
                if (s.Lap == LapCount)
                {
                    s.Finished = true;
                    s.FinishTime = crossing;
                    s.Distance = boundary;
                    Events.Add(new VehicleEvent("finish", crossing, lap: summary));
                }
                else
                {
                    s.Lap++;
                    Events.Add(new VehicleEvent("lap", crossing, lap: summary));
                }
            }
        }

        // LapTimes always has one element per completed lap (stateHash v1 covers its length). The arrays exist from the start
        // of the race, so that closing a lap allocates nothing; a checkpoint copies the one in use.
        private readonly double[][] lapTimeArrays =
            { new double[1], new double[2], new double[3], new double[4], new double[5], new double[6] };

        private double[] LapTimesOf(int laps) => laps <= lapTimeArrays.Length ? lapTimeArrays[laps - 1] : new double[laps];

        // Inside a Hop lane this route takes, or inside the corridor of an authored jump it takes: no safe position there.
        private bool InBranch()
        {
            var s = State;
            var lanes = route.HopShortcuts;
            for (int i = 0; lanes != null && i < lanes.Count; i++)
                if (s.Distance % route.Length >= lanes[i].EntryDistance - track.CarLength &&
                    s.Distance % route.Length <= lanes[i].ExitDistance + track.CarLength) return true;
            if (track.Jumps == null) return false;
            var position = Track(s.Position);
            for (int i = 0; i < track.Jumps.Count; i++)
            {
                var j = track.Jumps[i];
                var c = TrackQueries.JumpCoordinates(position, j);
                if (RouteJump(j.Id) && c.Along > TrackQueries.JumpCoordinates(j.Branch[0], j).Along - track.CarLength / 2 &&
                    c.Along < j.CorridorLength && Math.Abs(c.Across) < j.Width) return true;
            }
            return false;
        }
    }
}
