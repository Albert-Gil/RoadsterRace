using System;
using System.Collections.Generic;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;
using R = RoadsterRace.Core.Vehicle.VehicleRules;

namespace RoadsterRace.Core.Vehicle
{
    public readonly struct VehicleEvent
    {
        public string Type { get; }
        public double Time { get; }
        public TrackPoint? Point { get; }
        public double? Intensity { get; }
        /// <summary>Landing provenance (telemetry only): the crossing the car landed from and how its flight began.</summary>
        public string CrossingId { get; }
        public string FlightOrigin { get; }
        /// <summary>Seconds of extra hold a drawn hazard adds to a recovery (only a hazard or repeat recovery carries it).</summary>
        public double? Penalty { get; }
        /// <summary>The lap a "lap" or "finish" event closed (commitMotion, Simulation/CarCommit.cs).</summary>
        public LapSummary? Lap { get; }

        public VehicleEvent(string type, double time, TrackPoint? point = null, double? intensity = null,
            string crossingId = null, string flightOrigin = null, double? penalty = null, LapSummary? lap = null)
        {
            Lap = lap;
            Type = type;
            Time = time;
            Point = point;
            Intensity = intensity;
            CrossingId = crossingId;
            FlightOrigin = flightOrigin;
            Penalty = penalty;
        }
    }

    /// <summary>
    /// One car of RaceSimulation in src/core/simulation.ts. NET-02.2a.6 ported the ground path of integrate (surface,
    /// pace, steering, tire saturation, speed caps, barrier sweep, grounded slopes); NET-02.2a.7 adds Thrust and Hop
    /// presses, ramp, crest and ski launches, falls, and flight (guidance, gravity, approved jumps and Hop lanes,
    /// landing); NET-02.2a.8 adds recovery (see Recovery/CarRecovery.cs). NET-02.2a adds the start state, commitMotion
    /// (which credits progress and calls <see cref="Recover"/> when the car is stuck) and the contact pass
    /// (Simulation/CarCommit.cs); Simulation/SingleCarRace.cs runs the fixed step.
    /// </summary>
    public sealed partial class CarSimulation
    {
        private readonly CompiledRoute route;
        private readonly TrackDefinition track;
        private readonly TrackQueries queries;
        private readonly BarrierSweep sweep;
        private readonly SurfaceProfile profile;

        /// <summary>The compiled line this car follows (race.routes[player] in TypeScript); read by the CPU controller.</summary>
        public CompiledRoute Route => route;
        public RaceState State { get; private set; } = new RaceState();
        public List<VehicleEvent> Events { get; } = new List<VehicleEvent>(16);
        public bool QueuedThrust { get; set; }
        public bool QueuedHop { get; set; }
        public double LastSafeDistance { get; set; }
        public double StuckTicks { get; set; }
        public double LastCollisionTick { get; set; } = -1000;
        public double CollisionNearbyUntil { get; set; } = -1;
        public double ProgressAnchor { get; set; }
        public bool InvalidFlight { get; set; }
        public double LastRecoveryDistance { get; set; } = double.NegativeInfinity;
        public bool GridPending { get; set; }
        public LapIncidents LapIncidents { get; private set; } = new LapIncidents();
        /// <summary>A computer may lift or brake with the same pace controller; never above the drawn target.</summary>
        public double PaceLimit { get; private set; } = double.PositiveInfinity;
        // Outcome of the last evaluated press per ability ("thrust", "hop"), until taken (Private Race acknowledgments).
        private readonly Dictionary<string, string> outcomes = new Dictionary<string, string>(2, StringComparer.Ordinal);
        private readonly Dictionary<HopShortcut, double[]> branchDistances = new Dictionary<HopShortcut, double[]>();
        // What AllowedHopBarriers returns, reused by the next call.
        private readonly List<string> allowedBarriers;

        public CarSimulation(CompiledRoute route, TrackDefinition track, TrackQueries queries)
        {
            this.route = route ?? throw new ArgumentNullException(nameof(route));
            this.track = track ?? throw new ArgumentNullException(nameof(track));
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
            if (route.TrackId != track.Id || route.TrackVersion != track.Version || route.Version != 21)
                throw new ArgumentException("This route belongs to an older circuit or ruleset. Draw a new line.");
            sweep = new BarrierSweep(track, queries);
            profile = R.Surface(track);
            // Sized and measured here so that the race itself allocates nothing (AUD-01.1.6).
            int cliffs = 0;
            for (int i = 0; i < track.Barriers.Count; i++) if (track.Barriers[i].Kind == "cliff-face") cliffs++;
            allowedBarriers = new List<string>(cliffs + (route.HopShortcuts?.Count ?? 0));
            for (int i = 0; route.HopShortcuts != null && i < route.HopShortcuts.Count; i++)
            {
                var shortcut = FindShortcut(route.HopShortcuts[i].Id);
                if (shortcut != null) BranchDistances(shortcut);
            }
            Start();
        }

        public void SetPaceLimit(double speed = double.PositiveInfinity) => PaceLimit = Max(0, speed);

        /// <summary>The outcome ("fired", "recharging", "unavailable") of the last evaluated press of an ability, once.</summary>
        public string TakeOutcome(string ability)
        {
            if (!outcomes.TryGetValue(ability, out var outcome)) return null;
            outcomes.Remove(ability);
            return outcome;
        }

        /// <summary>Restores a SYNC-01.2 checkpoint of a car on the same route, circuit and laps.</summary>
        public void Restore(RacerCheckpoint c)
        {
            if (c.V != RacerCheckpoint.Version) throw new ArgumentException("Unsupported car checkpoint.");
            State = Copy(c.State);
            QueuedThrust = c.QueuedThrust;
            QueuedHop = c.QueuedHop;
            LastSafeDistance = c.LastSafeDistance;
            StuckTicks = c.StuckTicks;
            LastCollisionTick = c.LastCollisionTick;
            CollisionNearbyUntil = c.CollisionNearbyUntil;
            ProgressAnchor = c.ProgressAnchor;
            InvalidFlight = c.InvalidFlight;
            LastRecoveryDistance = c.LastRecoveryDistance ?? double.NegativeInfinity;
            GridPending = c.GridPending;
            LapIncidents = new LapIncidents
            {
                BarrierContacts = c.LapIncidents.BarrierContacts,
                CarContacts = c.LapIncidents.CarContacts,
                Recoveries = c.LapIncidents.Recoveries,
            };
            outcomes.Clear();
            Events.Clear();
        }

        public RacerCheckpoint Checkpoint() => new RacerCheckpoint
        {
            State = Copy(State),
            QueuedThrust = QueuedThrust,
            QueuedHop = QueuedHop,
            LastSafeDistance = LastSafeDistance,
            StuckTicks = StuckTicks,
            LastCollisionTick = LastCollisionTick,
            CollisionNearbyUntil = CollisionNearbyUntil,
            ProgressAnchor = ProgressAnchor,
            InvalidFlight = InvalidFlight,
            LastRecoveryDistance = double.IsInfinity(LastRecoveryDistance) || double.IsNaN(LastRecoveryDistance) ? (double?)null : LastRecoveryDistance,
            GridPending = GridPending,
            LapIncidents = new LapIncidents
            {
                BarrierContacts = LapIncidents.BarrierContacts,
                CarContacts = LapIncidents.CarContacts,
                Recoveries = LapIncidents.Recoveries,
            },
        };

        private static RaceState Copy(RaceState s) => new RaceState
        {
            Tick = s.Tick,
            Time = s.Time,
            Distance = s.Distance,
            Speed = s.Speed,
            Lap = s.Lap,
            LapTimes = (double[])s.LapTimes.Clone(),
            LapStartedAt = s.LapStartedAt,
            ThrustUntil = s.ThrustUntil,
            ThrustReadyAt = s.ThrustReadyAt,
            HopReadyAt = s.HopReadyAt,
            HopCount = s.HopCount,
            FlightOrigin = s.FlightOrigin,
            FlightStartedAt = s.FlightStartedAt,
            Position = s.Position,
            Elevation = s.Elevation,
            VerticalVelocity = s.VerticalVelocity,
            Movement = s.Movement,
            ActiveJump = s.ActiveJump,
            Velocity = s.Velocity,
            Heading = s.Heading,
            SteeringRate = s.SteeringRate,
            Acceleration = s.Acceleration,
            DesiredSpeed = s.DesiredSpeed,
            SlipAngle = s.SlipAngle,
            LineError = s.LineError,
            Drifting = s.Drifting,
            DriftCount = s.DriftCount,
            SandAmount = s.SandAmount,
            Surface = s.Surface,
            SupportSectionId = s.SupportSectionId,
            SupportSurfaceId = s.SupportSurfaceId,
            IntendedLandingSurfaceId = s.IntendedLandingSurfaceId,
            Checkpoint = s.Checkpoint,
            ThrustCount = s.ThrustCount,
            Finished = s.Finished,
            FinishTime = s.FinishTime,
            CollisionCount = s.CollisionCount,
            RecoveryCount = s.RecoveryCount,
            RecoveringUntil = s.RecoveringUntil,
            RecoveryWaiting = s.RecoveryWaiting,
        };

        private static TrackPoint Track(StatePoint p) => new TrackPoint(p.X, p.Z, p.Y, p.SectionId, p.CourseProgress);
        private static StatePoint StatePoint(TrackPoint p) =>
            new StatePoint { X = p.X, Z = p.Z, Y = p.Y, SectionId = p.SectionId, CourseProgress = p.CourseProgress };

        // roadPoint in src/core/elevation.ts: snaps height, section and course progress on section and terrain tracks.
        private TrackPoint RoadPoint(TrackPoint p, double? previous)
        {
            if (track.Sections == null && track.Terrain == null) return p;
            var location = queries.LocateRoad(p, previous);
            double y = track.Terrain != null ? queries.TerrainSurface(p).Height : location.Height;
            string section = track.Decks != null ? queries.DeckAt(p)?.Id ?? location.Section?.Id : location.Section?.Id;
            return new TrackPoint(p.X, p.Z, y, section, location.Progress);
        }

        /// <summary>
        /// Predicts forces and barrier-constrained movement for one substep (integrate in simulation.ts). Returns the
        /// position before the move, or null when the car has finished. Shared car contacts run before commitMotion.
        /// </summary>
        public StatePoint? Integrate(double dt, double now)
        {
            var s = State;
            if (s.Finished) return null;
            if (now < s.RecoveringUntil || s.RecoveryWaiting) { DropCommands(); return null; }
            if (QueuedThrust && now + 1e-8 >= s.ThrustReadyAt)
            {
                s.ThrustUntil = now + R.ThrustDuration;
                s.ThrustReadyAt = now + R.ThrustRecharge;
                s.ThrustCount++;
                Events.Add(new VehicleEvent("thrust", now));
                outcomes["thrust"] = "fired";
            }
            else if (QueuedThrust) outcomes["thrust"] = "recharging";
            QueuedThrust = false;
            if (track.Sections != null || track.Terrain != null)
            {
                s.Position = StatePoint(RoadPoint(Track(s.Position), RouteSampler.Sample(route, s.Distance).Point.CourseProgress));
                s.SupportSectionId = s.Position.SectionId;
            }
            var position = Track(s.Position);
            var hopRamp = QueuedHop ? RampAt(position) : null;
            bool groundedSupport = QueuedHop && (queries.VehicleSupported(position, s.Heading) || hopRamp != null &&
                queries.Supported(position) &&
                Math.Abs(TrackQueries.JumpCoordinates(position, hopRamp).Across) <= (hopRamp.Width - track.CarWidth) / 2);
            if (QueuedHop && now + 1e-8 >= s.HopReadyAt && s.Movement == "grounded" && groundedSupport)
            {
                s.HopReadyAt = now + R.HopRecharge;
                s.HopCount++;
                s.Movement = "airborne";
                s.FlightOrigin = "hop";
                s.FlightStartedAt = now;
                s.ActiveJump = hopRamp != null && RouteJump(hopRamp.Id) ? hopRamp.Id : null;
                InvalidFlight = false;
                s.Elevation = queries.GroundHeight(position);
                s.VerticalVelocity = R.HopLaunchSpeed;
                s.Acceleration = 0;
                s.Drifting = false;
                AssistFlight(R.FlightLaunchCorrection);
                Events.Add(new VehicleEvent("hop", now, Track(s.Position)));
                outcomes["hop"] = "fired";
            }
            else if (QueuedHop) outcomes["hop"] = now + 1e-8 < s.HopReadyAt ? "recharging" : "unavailable";
            QueuedHop = false;
            if (s.Movement == "airborne") return IntegrateFlight(dt, now);

            var surface = queries.SampleSurface(Track(s.Position));
            s.SandAmount = surface.SandAmount;
            s.Surface = surface.Surface;
            var guide = RouteSampler.Sample(route, s.Distance);
            s.DesiredSpeed += (Min(guide.DesiredSpeed, PaceLimit) - s.DesiredSpeed) * (1 - Exp(-3 * dt));
            double error = s.DesiredSpeed - s.Speed;
            double requested = Clamp(Math.Abs(error) < R.PaceDeadband ? 0 : error * R.PaceResponse, -R.Braking, R.Acceleration);
            s.Acceleration += Clamp(requested - s.Acceleration, -R.AccelerationJerk * dt, R.AccelerationJerk * dt);

            double gateDistance = s.Checkpoint * route.Length / 8;
            bool blockedAtGate = s.Distance >= gateDistance - .02 &&
                Distance(Track(s.Position), RouteSampler.Sample(route, gateDistance).Point) > track.RoadWidth * .8;
            // Aim forward of the stripe from the grid; chasing the exact first point
            // makes an offset car turn sideways or circle as it reaches the gate.
            var target = RouteSampler.Sample(route, blockedAtGate && !GridPending ? gateDistance :
                s.Distance + R.LookAhead + s.Speed * R.LookAheadSeconds).Point;
            if (now < CollisionNearbyUntil && sweep.Blocked(Track(s.Position), target))
            {
                // Seek the nearest reachable route point, never a target across an island.
                for (double ahead = 0; ahead <= 10; ahead += 2)
                {
                    var candidate = RouteSampler.Sample(route, s.Distance + ahead).Point;
                    if (!sweep.Blocked(Track(s.Position), candidate)) { target = candidate; break; }
                }
            }
            double wantedHeading = Atan2(target.X - s.Position.X, target.Z - s.Position.Z);
            double wantedRate = Clamp(Polyline.AngleDelta(s.Heading, wantedHeading) * R.SteeringResponse, -R.SteeringRate, R.SteeringRate);
            s.SteeringRate += (wantedRate - s.SteeringRate) * (1 - Exp(-R.SteeringSmoothing * dt));
            double oldHeading = s.Heading;
            s.Heading += s.SteeringRate * dt;

            double travelHeading = s.Speed > .05 ? Atan2(s.Velocity.X, s.Velocity.Z) : s.Heading;
            double slip = Polyline.AngleDelta(travelHeading, s.Heading);
            // Tire force bends momentum toward the steered heading. At high speed it cannot turn fast enough.
            double saturation = TireSaturation(surface.Grip, surface.Response, s.Speed, slip);
            double grip = surface.Grip * (1 - R.DriftGripLoss * saturation);
            double turnRate = Clamp(slip * surface.Response, -grip / Max(2, s.Speed), grip / Max(2, s.Speed));
            travelHeading += turnRate * dt;
            double scrub = R.DriftScrub * saturation * saturation;
            double speed = Max(0, s.Speed + s.Acceleration * dt) * Exp(-(surface.Drag * surface.SandAmount + scrub) * dt);
            double vx = Sin(travelHeading) * speed, vz = Cos(travelHeading) * speed;
            if (now < s.ThrustUntil)
            {
                vx += Sin(s.Heading) * R.ThrustAcceleration * dt;
                vz += Cos(s.Heading) * R.ThrustAcceleration * dt;
            }
            speed = Hypot(vx, vz);
            if (speed > R.MaxSpeed) { vx *= R.MaxSpeed / speed; vz *= R.MaxSpeed / speed; speed = R.MaxSpeed; }

            var oldPosition = s.Position;
            var proposed = RoadPoint(new TrackPoint(oldPosition.X + (s.Velocity.X + vx) / 2 * dt, oldPosition.Z + (s.Velocity.Z + vz) / 2 * dt),
                oldPosition.CourseProgress);
            double nextHeight = track.Supports != null || track.Sections != null ? queries.GroundHeight(proposed) : 0;
            var collision = sweep.Sweep(Track(oldPosition), proposed, oldHeading, s.Heading, new TrackPoint(vx, vz), s.Elevation, nextHeight);
            s.Position = StatePoint(RoadPoint(collision.Position, proposed.CourseProgress));
            s.Velocity = new StatePoint { X = collision.Velocity.X, Z = collision.Velocity.Z };
            s.Speed = Hypot(s.Velocity.X, s.Velocity.Z);
            if (collision.Collided)
            {
                LapIncidents.BarrierContacts++;
                CollisionNearbyUntil = now + 3;
                if (collision.Impact > 1.5 && s.Tick - LastCollisionTick > 24)
                {
                    s.CollisionCount++;
                    LastCollisionTick = s.Tick;
                    Events.Add(new VehicleEvent("collision", now, collision.Point, collision.Impact));
                }
            }
            if (track.Supports != null || track.Sections != null)
            {
                var from = Track(oldPosition);
                var to = Track(s.Position);
                var takeoff = Takeoff(from, to);
                var ski = Ski(from, to);
                if (takeoff.HasValue)
                {
                    var jump = takeoff.Value.Jump;
                    double t = takeoff.Value.T;
                    s.ActiveJump = jump.Id;
                    s.IntendedLandingSurfaceId = jump.LandingSurfaceId;
                    InvalidFlight = !RouteJump(jump.Id);
                    s.FlightOrigin = jump.Kind == "crest" ? "crest" : "ramp";
                    s.FlightStartedAt = now + dt * t;
                    AssistFlight(R.FlightLaunchCorrection);
                    s.Movement = "airborne";
                    s.VerticalVelocity = (jump.LaunchBoost ?? R.RampLaunchBoost) +
                        Max(0, s.Velocity.X * jump.Forward.X + s.Velocity.Z * jump.Forward.Z) *
                        (jump.LaunchSlope ?? jump.LipHeight / jump.RampLength);
                    double remaining = dt * (1 - t);
                    s.Elevation = (track.Decks != null ? (jump.TakeoffElevation ?? 0) + jump.LipHeight :
                        jump.TakeoffElevation ?? jump.LipHeight) + s.VerticalVelocity * remaining -
                        R.FlightGravity * remaining * remaining / 2;
                    s.VerticalVelocity -= R.FlightGravity * remaining;
                    s.Acceleration = 0;
                    s.Drifting = false;
                    Events.Add(new VehicleEvent("takeoff", now + dt * t, Track(s.Position)));
                }
                else if (ski.HasValue && s.Velocity.X * ski.Value.Launch.Forward.X + s.Velocity.Z * ski.Value.Launch.Forward.Z >=
                    ski.Value.Launch.MinimumSpeed)
                {
                    var launch = ski.Value.Launch;
                    s.ActiveJump = null;
                    InvalidFlight = false;
                    s.FlightOrigin = "ski";
                    s.FlightStartedAt = now + dt * ski.Value.T;
                    AssistFlight(R.FlightLaunchCorrection);
                    s.Movement = "airborne";
                    s.VerticalVelocity = launch.LaunchBoost +
                        Max(0, s.Velocity.X * launch.Forward.X + s.Velocity.Z * launch.Forward.Z) * launch.LaunchSlope;
                    double remaining = dt * (1 - ski.Value.T);
                    s.Elevation = queries.GroundHeight(ski.Value.Point) + s.VerticalVelocity * remaining -
                        R.FlightGravity * remaining * remaining / 2;
                    s.VerticalVelocity -= R.FlightGravity * remaining;
                    s.Acceleration = 0;
                    s.Drifting = false;
                    Events.Add(new VehicleEvent("takeoff", s.FlightStartedAt, ski.Value.Point));
                }
                else if (!queries.Supported(to))
                {
                    s.Movement = "airborne";
                    s.FlightOrigin = "fall";
                    s.FlightStartedAt = now;
                    s.ActiveJump = null;
                    InvalidFlight = true;
                    s.VerticalVelocity = 0;
                    s.Acceleration = 0;
                }
                else s.Elevation = nextHeight;
            }
            return oldPosition;
        }

        private bool RouteJump(string id)
        {
            for (int i = 0; route.Jumps != null && i < route.Jumps.Count; i++) if (route.Jumps[i] == id) return true;
            return false;
        }

        private TrackJump FindJump(string id)
        {
            for (int i = 0; track.Jumps != null && i < track.Jumps.Count; i++) if (track.Jumps[i].Id == id) return track.Jumps[i];
            return null;
        }

        private HopShortcut FindShortcut(string id)
        {
            var lanes = track.HopShortcuts;
            for (int i = 0; lanes != null && i < lanes.Count; i++) if (lanes[i].Id == id) return lanes[i];
            return null;
        }

        // rampAt in src/core/support.ts: the ramp (not a crest) whose takeoff surface is under the point.
        private TrackJump RampAt(TrackPoint p)
        {
            for (int i = 0; track.Jumps != null && i < track.Jumps.Count; i++)
            {
                var j = track.Jumps[i];
                var c = TrackQueries.JumpCoordinates(p, j);
                if (j.Kind != "crest" && c.Along >= 0 && c.Along <= j.RampLength && Math.Abs(c.Across) <= j.Width / 2) return j;
            }
            return null;
        }

        /// <summary>Search only the next portion of the route, so a nearby hairpin cannot teleport progress.</summary>
        private (double Gap, double Progress) ProjectNear(TrackPoint position)
        {
            var s = State;
            var points = route.Points;
            int count = points.Count - 1;
            double spacing = route.Length / count, center = Math.Floor(s.Distance / spacing);
            double bestGap = double.PositiveInfinity, bestProgress = s.Distance;
            for (double offset = -Math.Ceiling(8 / spacing); offset <= Math.Ceiling(Max(18, s.Speed) / spacing); offset++)
            {
                double index = center + offset;
                var a = points[(int)Polyline.Modulo(index, count)].Point;
                var b = points[(int)Polyline.Modulo(index + 1, count)].Point;
                double dx = b.X - a.X, dz = b.Z - a.Z;
                double t = Clamp(((position.X - a.X) * dx + (position.Z - a.Z) * dz) / Nonzero(dx * dx + dz * dz), 0, 1);
                double gap = Hypot(position.X - Lerp(a.X, b.X, t), position.Z - Lerp(a.Z, b.Z, t));
                if (gap < bestGap) { bestGap = gap; bestProgress = (index + t) * spacing; }
            }
            return (bestGap, bestProgress);
        }

        /// <summary>Arcade flight guidance rotates momentum, never adding speed or rescuing reverse travel.</summary>
        private double FlightHeading()
        {
            var s = State;
            var jump = FindJump(s.ActiveJump);
            if (jump != null) return Atan2(jump.Forward.X, jump.Forward.Z);
            double progress = ProjectNear(Track(s.Position)).Progress;
            var target = RouteSampler.Sample(route, progress + Max(8, s.Speed * .45)).Point;
            return Atan2(target.X - s.Position.X, target.Z - s.Position.Z);
        }

        private void AssistFlight(double maxTurn)
        {
            var s = State;
            if (s.FlightOrigin == "fall" || InvalidFlight || s.Speed < .05) return;
            double desired = FlightHeading();
            double travel = Atan2(s.Velocity.X, s.Velocity.Z), delta = Polyline.AngleDelta(travel, desired);
            if (Cos(delta) <= 0) return;
            double heading = travel + Clamp(delta, -maxTurn, maxTurn), speed = Hypot(s.Velocity.X, s.Velocity.Z);
            s.Velocity = new StatePoint { X = Sin(heading) * speed, Z = Cos(heading) * speed };
        }

        private StatePoint? IntegrateFlight(double dt, double now)
        {
            var s = State;
            var old = s.Position;
            var oldPoint = Track(old);
            double oldHeight = s.Elevation;
            AssistFlight(R.FlightTurnRate * dt);
            double oldHeading = s.Heading;
            double travelHeading = s.Speed > .05 ? Atan2(s.Velocity.X, s.Velocity.Z) :
                s.FlightOrigin == "hop" ? FlightHeading() : s.Heading;
            s.Heading += Clamp(Polyline.AngleDelta(s.Heading, travelHeading), -R.SteeringRate * dt, R.SteeringRate * dt);
            double vx = s.Velocity.X, vz = s.Velocity.Z;
            if (now < s.ThrustUntil)
            {
                vx += Sin(travelHeading) * R.ThrustAcceleration * dt;
                vz += Cos(travelHeading) * R.ThrustAcceleration * dt;
            }
            double speed = Hypot(vx, vz);
            if (speed > R.MaxSpeed) { vx *= R.MaxSpeed / speed; vz *= R.MaxSpeed / speed; }
            var proposed = RoadPoint(new TrackPoint(old.X + (s.Velocity.X + vx) * dt / 2, old.Z + (s.Velocity.Z + vz) * dt / 2),
                old.CourseProgress);
            // A manual hop may enter the existing authored ramp in flight, but never create a new water shortcut.
            if (string.IsNullOrEmpty(s.ActiveJump) && s.FlightOrigin == "hop" && track.Jumps != null)
                for (int i = 0; i < track.Jumps.Count; i++)
                {
                    var j = track.Jumps[i];
                    if (!RouteJump(j.Id) || (j.Kind == "crest" && !(Math.Abs((old.CourseProgress ?? 0) - j.EntryProgress) < 90))) continue;
                    // Claim the natural-crest corridor before the airborne car's nose leaves
                    // support. Waiting for its centre to cross the lip falsely invalidates
                    // a manual hop made just before the crest. Ordinary ramps keep their gate.
                    var a = TrackQueries.JumpCoordinates(oldPoint, j);
                    var b = TrackQueries.JumpCoordinates(proposed, j);
                    if (a.Along <= 0 && b.Along > (j.Kind == "crest" || j.Activation == "hop" ? -track.CarLength : 0) &&
                        Math.Abs(b.Across) <= (j.Width - track.CarWidth) / 2)
                    {
                        s.ActiveJump = j.Id;
                        s.IntendedLandingSurfaceId = j.LandingSurfaceId;
                        break;
                    }
                }
            var jump = FindJump(s.ActiveJump);
            bool normalApproved = false;
            if (jump != null && RouteJump(jump.Id))
            {
                var corridor = TrackQueries.JumpCoordinates(proposed, jump);
                normalApproved = corridor.Along >= (s.FlightOrigin == "hop" ? -track.CarLength : jump.RampLength - .1) &&
                    corridor.Along <= jump.CorridorLength && Math.Abs(corridor.Across) <= (jump.Width - track.CarWidth) / 2;
            }
            bool approved = normalApproved || track.Decks != null && jump != null && RouteJump(jump.Id) &&
                queries.VehicleSupported(proposed, s.Heading, jump.LandingSurfaceId);
            if (s.FlightOrigin == "fall" || jump != null && !approved || !queries.VehicleSupported(proposed, s.Heading) && !approved)
                InvalidFlight = true;
            double gravity = s.FlightOrigin == "hop" ? R.HopGravity : R.FlightGravity;
            double height = oldHeight + s.VerticalVelocity * dt - gravity * dt * dt / 2;
            // A heightfield crest lands on its actual local terrain. The canyon overpass
            // retains its explicit receiving level so it cannot land on the lower road.
            // An absent landing level compares false, as undefined does in TypeScript.
            bool fixedLanding = jump != null && (track.Decks != null || jump.Kind == "crest" && track.Terrain == null);
            double landingHeight = fixedLanding ? jump.LandingElevation ?? double.NaN : queries.GroundHeight(proposed);
            // Check the support at the actual crossing, not merely at the end of the step.
            double oldGround = fixedLanding ? jump.LandingElevation ?? double.NaN : queries.GroundHeight(oldPoint);
            bool crossing = oldHeight >= oldGround && height <= landingHeight &&
                (s.VerticalVelocity - gravity * dt < 0 || landingHeight > oldGround);
            double fraction = crossing ?
                Clamp((oldHeight - oldGround) / Max(1e-9, oldHeight - oldGround - height + landingHeight), 0, 1) : 1;
            var plain = new TrackPoint(Lerp(old.X, proposed.X, fraction), Lerp(old.Z, proposed.Z, fraction));
            var at = track.Sections != null ? RoadPoint(plain, proposed.CourseProgress) : plain;
            bool lands = !InvalidFlight && crossing && queries.VehicleSupported(at, s.Heading) &&
                (track.Decks == null || string.IsNullOrEmpty(jump?.LandingSurfaceId) ||
                 queries.VehicleSupported(at, s.Heading, jump.LandingSurfaceId));
            if (lands) height = landingHeight;
            // Only a compiled manual-hop corridor can grant actual-height clearance of its authored obstacle.
            var collision = sweep.Sweep(oldPoint, proposed, oldHeading, s.Heading, new TrackPoint(vx, vz), oldHeight, height,
                true, AllowedHopBarriers(proposed));
            s.Position = StatePoint(RoadPoint(collision.Position, proposed.CourseProgress));
            s.Velocity = new StatePoint { X = collision.Velocity.X, Z = collision.Velocity.Z };
            s.Elevation = height;
            s.VerticalVelocity -= gravity * dt;
            s.Speed = Hypot(s.Velocity.X, s.Velocity.Z);
            s.Drifting = false;
            s.SandAmount = 0;
            s.Acceleration = 0;
            s.SteeringRate = 0;
            if (collision.Collided) LapIncidents.BarrierContacts++;
            if (collision.Collided && collision.Impact > 1.5 && s.Tick - LastCollisionTick > 24)
            {
                LastCollisionTick = s.Tick;
                s.CollisionCount++;
                CollisionNearbyUntil = now + 3;
                Events.Add(new VehicleEvent("collision", now, collision.Point, collision.Impact));
            }
            if (lands && queries.VehicleSupported(Track(s.Position), s.Heading))
            {
                Events.Add(new VehicleEvent("landing", now + fraction * dt, at, Math.Abs(s.VerticalVelocity), s.ActiveJump,
                    s.FlightOrigin));
                s.Movement = "grounded";
                s.ActiveJump = null;
                s.IntendedLandingSurfaceId = null;
                s.FlightOrigin = null;
                s.VerticalVelocity = 0;
                s.Elevation = queries.GroundHeight(Track(s.Position));
                if (track.Decks != null) s.SupportSurfaceId = queries.DeckAt(Track(s.Position))?.Id;
                InvalidFlight = false;
            }
            // A crash, an unapproved landing or a splash recovers the car.
            if (track.Sections != null && track.Decks == null && !lands && (InvalidFlight && now - s.FlightStartedAt > .15 ||
                jump?.Kind == "crest" && height < landingHeight && s.VerticalVelocity < 0))
            {
                Events.Add(new VehicleEvent("collision", now + dt, Track(s.Position), 8));
                Recover(now + dt);
                return null;
            }
            if (InvalidFlight && height <= 0 && queries.VehicleSupported(Track(s.Position), s.Heading))
            {
                Events.Add(new VehicleEvent("collision", now + dt, Track(s.Position), Math.Abs(s.VerticalVelocity)));
                Recover(now + dt);
                return null;
            }
            if (s.Elevation <= R.WaterHeight + .4)
            {
                Events.Add(new VehicleEvent("splash", now + dt, Track(s.Position)));
                Recover(now + dt);
                return null;
            }
            return old;
        }

        // allowedHopBarriers in simulation.ts with permittedHopBarriers in src/core/hop-shortcuts.ts: permission is local to
        // a recorded traversal, actual corridor, forward momentum and manual flight; an approved natural crest crossing also
        // clears the cliff faces. The list is valid until the next call.
        private List<string> AllowedHopBarriers(TrackPoint to)
        {
            var s = State;
            var allowed = allowedBarriers;
            allowed.Clear();
            if (s.Movement == "airborne" && s.FlightOrigin == "hop" && route.HopShortcuts != null)
            {
                double progress = Polyline.Modulo(s.Distance, route.Length);
                for (int i = 0; i < route.HopShortcuts.Count; i++)
                {
                    var traversal = route.HopShortcuts[i];
                    var shortcut = FindShortcut(traversal.Id);
                    if (shortcut == null || string.IsNullOrEmpty(shortcut.ObstacleId) ||
                        progress < traversal.EntryDistance - track.CarLength || progress > traversal.ExitDistance + track.CarLength)
                        continue;
                    double heading = s.Speed > .05 ? Atan2(s.Velocity.X, s.Velocity.Z) : s.Heading;
                    var q = ShortcutProjection(Track(s.Position), shortcut);
                    if (Cos(Polyline.AngleDelta(heading, q.Heading)) > 0 && InsideCorridor(heading, shortcut, q) &&
                        InsideCorridor(heading, shortcut, ShortcutProjection(to, shortcut)))
                        allowed.Add(shortcut.ObstacleId);
                }
            }
            if (track.Sections != null && track.Jumps != null)
                for (int i = 0; i < track.Jumps.Count; i++)
                {
                    var j = track.Jumps[i];
                    if (!(j.Kind == "crest" && j.Id == s.ActiveJump && RouteJump(j.Id))) continue;
                    var c = TrackQueries.JumpCoordinates(to, j);
                    if (c.Along >= -track.CarLength && c.Along <= j.CorridorLength && Math.Abs(c.Across) <= (j.Width - track.CarWidth) / 2)
                        for (int k = 0; k < track.Barriers.Count; k++)
                            if (track.Barriers[k].Kind == "cliff-face") allowed.Add(track.Barriers[k].Id);
                    break;
                }
            return allowed;
        }

        // shortcutProjection in hop-shortcuts.ts: nearest lane point, its distance along the lane and the lane heading there.
        private (double Distance, double Progress, double Heading) ShortcutProjection(TrackPoint p, HopShortcut shortcut)
        {
            var ds = BranchDistances(shortcut);
            var projection = Polyline.Project(p, shortcut.Branch, ds);
            int i = 0;
            while (i < ds.Length - 2 && ds[i + 1] < projection.Progress) i++;
            return (projection.Distance, projection.Progress, Polyline.Heading(shortcut.Branch[i], shortcut.Branch[i + 1]));
        }

        // The distances along a lane's branch, measured once per car.
        private double[] BranchDistances(HopShortcut shortcut)
        {
            if (!branchDistances.TryGetValue(shortcut, out var ds))
                branchDistances[shortcut] = ds = Polyline.Cumulative(shortcut.Branch);
            return ds;
        }

        // insideCorridor in hop-shortcuts.ts (SHORTCUT_RULES.clearance 0.15 m).
        private bool InsideCorridor(double heading, HopShortcut shortcut, (double Distance, double Progress, double Heading) q)
        {
            double radius = track.CarWidth / 2 + (track.CarLength - track.CarWidth) / 2 *
                Math.Abs(Sin(Polyline.AngleDelta(heading, q.Heading))) + .15;
            return q.Distance + radius <= (shortcut.ClearanceWidth ?? shortcut.Width) / 2 + 1e-6;
        }

        private static double Clamp(double v, double lo, double hi) => Max(lo, Min(hi, v));

        /// <summary>Excess steering demand, normalized from peak grip to a fully saturated slide.</summary>
        private static double TireSaturation(double grip, double response, double speed, double slip)
        {
            double demand = Math.Abs(slip) * response * speed;
            return Clamp((demand / Max(1e-9, grip) - 1) / R.DriftSaturationRange, 0, 1);
        }

        // takeoffCrossing in src/core/support.ts: a forward ramp or crest crossing inside the corridor.
        private (TrackJump Jump, double T)? Takeoff(TrackPoint a, TrackPoint b)
        {
            if (track.Jumps == null) return null;
            for (int i = 0; i < track.Jumps.Count; i++)
            {
                var jump = track.Jumps[i];
                if (jump.Activation == "hop") continue;
                if (jump.Kind == "crest" && Math.Abs((a.CourseProgress ?? 0) - jump.EntryProgress) > track.RoadWidth + 70) continue;
                var aa = TrackQueries.JumpCoordinates(a, jump);
                var bb = TrackQueries.JumpCoordinates(b, jump);
                if (aa.Along <= jump.RampLength && bb.Along > jump.RampLength && bb.Along > aa.Along)
                {
                    double t = (jump.RampLength - aa.Along) / (bb.Along - aa.Along), across = Lerp(aa.Across, bb.Across, t);
                    if (Math.Abs(across) <= (jump.Width - track.CarWidth) / 2) return (jump, t);
                }
            }
            return null;
        }

        // terrainTakeoffCrossing in src/core/support.ts: the first authored ski crest crossed forward inside its width.
        // Integrate checks the launch speed.
        private (TerrainTakeoff Launch, double T, TrackPoint Point)? Ski(TrackPoint a, TrackPoint b)
        {
            if (track.TerrainTakeoffs == null) return null;
            for (int i = 0; i < track.TerrainTakeoffs.Count; i++)
            {
                var launch = track.TerrainTakeoffs[i];
                if (Math.Abs((a.CourseProgress ?? launch.Progress) - launch.Progress) > 30) continue;
                double ax = a.X - launch.Center.X, az = a.Z - launch.Center.Z, bx = b.X - launch.Center.X, bz = b.Z - launch.Center.Z;
                double aAlong = ax * launch.Forward.X + az * launch.Forward.Z, aAcross = ax * launch.Forward.Z - az * launch.Forward.X;
                double bAlong = bx * launch.Forward.X + bz * launch.Forward.Z, bAcross = bx * launch.Forward.Z - bz * launch.Forward.X;
                if (aAlong <= 0 && bAlong > 0)
                {
                    double t = -aAlong / (bAlong - aAlong), across = Lerp(aAcross, bAcross, t);
                    if (Math.Abs(across) <= (launch.Width - track.CarWidth) / 2) return (launch, t, DrawSample.Interpolate(a, b, t));
                }
            }
            return null;
        }
    }
}
