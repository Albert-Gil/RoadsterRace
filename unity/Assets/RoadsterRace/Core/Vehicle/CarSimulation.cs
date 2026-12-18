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
    public sealed class VehicleEvent
    {
        public string Type { get; }
        public double Time { get; }
        public TrackPoint? Point { get; }
        public double? Intensity { get; }

        public VehicleEvent(string type, double time, TrackPoint? point = null, double? intensity = null)
        {
            Type = type;
            Time = time;
            Point = point;
            Intensity = intensity;
        }
    }

    /// <summary>
    /// One car of RaceSimulation in src/core/simulation.ts. NET-02.2a.6 ports the ground path of integrate (surface, pace,
    /// steering, tire saturation, speed caps, barrier sweep, grounded slopes). Hop, Thrust and flight (NET-02.2a.7) and
    /// recovery (NET-02.2a.8) are not ported yet: a call that needs them throws <see cref="NotSupportedException"/>.
    /// </summary>
    public sealed class CarSimulation
    {
        private readonly CompiledRoute route;
        private readonly TrackDefinition track;
        private readonly TrackQueries queries;
        private readonly BarrierSweep sweep;
        private readonly SurfaceProfile profile;

        public RaceState State { get; private set; } = new RaceState();
        public List<VehicleEvent> Events { get; } = new List<VehicleEvent>();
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

        public CarSimulation(CompiledRoute route, TrackDefinition track, TrackQueries queries)
        {
            this.route = route ?? throw new ArgumentNullException(nameof(route));
            this.track = track ?? throw new ArgumentNullException(nameof(track));
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
            if (route.TrackId != track.Id || route.TrackVersion != track.Version || route.Version != 21)
                throw new ArgumentException("This route belongs to an older circuit or ruleset. Draw a new line.");
            sweep = new BarrierSweep(track, queries);
            profile = R.Surface(track);
        }

        public void SetPaceLimit(double speed = double.PositiveInfinity) => PaceLimit = Max(0, speed);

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
            if (now < s.RecoveringUntil || s.RecoveryWaiting)
                throw new NotSupportedException("Recovery is NET-02.2a.8.");
            if (QueuedThrust || QueuedHop || now < s.ThrustUntil || s.Movement == "airborne")
                throw new NotSupportedException("Hop, Thrust and flight are NET-02.2a.7.");
            if (track.Sections != null || track.Terrain != null)
            {
                s.Position = StatePoint(RoadPoint(Track(s.Position), RouteSampler.Sample(route, s.Distance).Point.CourseProgress));
                s.SupportSectionId = s.Position.SectionId;
            }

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
                if (Takeoff(Track(oldPosition), Track(s.Position)) || Ski(Track(oldPosition), Track(s.Position)) ||
                    !queries.Supported(Track(s.Position)))
                    throw new NotSupportedException("Takeoff, ski launch and falls are NET-02.2a.7.");
                s.Elevation = nextHeight;
            }
            return oldPosition;
        }

        private static double Clamp(double v, double lo, double hi) => Max(lo, Min(hi, v));

        /// <summary>Excess steering demand, normalized from peak grip to a fully saturated slide.</summary>
        private static double TireSaturation(double grip, double response, double speed, double slip)
        {
            double demand = Math.Abs(slip) * response * speed;
            return Clamp((demand / Max(1e-9, grip) - 1) / R.DriftSaturationRange, 0, 1);
        }

        // takeoffCrossing in src/core/support.ts: a forward ramp or crest crossing inside the corridor.
        private bool Takeoff(TrackPoint a, TrackPoint b)
        {
            if (track.Jumps == null) return false;
            foreach (var jump in track.Jumps)
            {
                if (jump.Activation == "hop") continue;
                if (jump.Kind == "crest" && Math.Abs((a.CourseProgress ?? 0) - jump.EntryProgress) > track.RoadWidth + 70) continue;
                var aa = TrackQueries.JumpCoordinates(a, jump);
                var bb = TrackQueries.JumpCoordinates(b, jump);
                if (aa.Along <= jump.RampLength && bb.Along > jump.RampLength && bb.Along > aa.Along)
                {
                    double t = (jump.RampLength - aa.Along) / (bb.Along - aa.Along), across = Lerp(aa.Across, bb.Across, t);
                    if (Math.Abs(across) <= (jump.Width - track.CarWidth) / 2) return true;
                }
            }
            return false;
        }

        // terrainTakeoffCrossing in src/core/support.ts, with the launch speed check from integrate.
        private bool Ski(TrackPoint a, TrackPoint b)
        {
            if (track.TerrainTakeoffs == null) return false;
            foreach (var launch in track.TerrainTakeoffs)
            {
                if (Math.Abs((a.CourseProgress ?? launch.Progress) - launch.Progress) > 30) continue;
                double ax = a.X - launch.Center.X, az = a.Z - launch.Center.Z, bx = b.X - launch.Center.X, bz = b.Z - launch.Center.Z;
                double aAlong = ax * launch.Forward.X + az * launch.Forward.Z, aAcross = ax * launch.Forward.Z - az * launch.Forward.X;
                double bAlong = bx * launch.Forward.X + bz * launch.Forward.Z, bAcross = bx * launch.Forward.Z - bz * launch.Forward.X;
                if (aAlong <= 0 && bAlong > 0)
                {
                    double t = -aAlong / (bAlong - aAlong), across = Lerp(aAcross, bAcross, t);
                    if (Math.Abs(across) <= (launch.Width - track.CarWidth) / 2)
                        return State.Velocity.X * launch.Forward.X + State.Velocity.Z * launch.Forward.Z >= launch.MinimumSpeed;
                }
            }
            return false;
        }
    }
}
