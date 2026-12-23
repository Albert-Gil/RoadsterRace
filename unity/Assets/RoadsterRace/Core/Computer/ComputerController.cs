using System;
using System.Collections.Generic;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;
using P = RoadsterRace.Core.Track.TrackPoint;
using R = RoadsterRace.Core.Vehicle.VehicleRules;

namespace RoadsterRace.Core.Computer
{
    /// <summary>
    /// NET-02.5.3: the CPU controller of src/core/computer.ts (stepComputers, computerTraffic, computerPaceLimit,
    /// shouldComputerThrust, shouldComputerHop) for a race whose seat 0 is the human and every later seat a CPU driver.
    /// Decisions use only the shared fixed clock and legal ability commands: a pace limit through the ordinary pace
    /// controller, and Hop and Thrust presses. Call <see cref="Step"/> once per tick, after the human presses and before
    /// <see cref="LocalRace.Step"/>.
    /// </summary>
    public sealed class ComputerController
    {
        private readonly LocalRace race;
        private readonly TrackDefinition track;
        private readonly BarrierSweep sweep;
        private readonly PlannedGrip[] grips;
        // The flight ShouldHop predicts: the start and up to 36 samples.
        private readonly List<P> flight = new List<P>(37);

        public ComputerController(LocalRace race)
        {
            this.race = race ?? throw new ArgumentNullException(nameof(race));
            track = race.Track;
            sweep = new BarrierSweep(track, race.Queries);
            grips = new PlannedGrip[race.Cars.Count];
            // Sampled before the race, not at a driver's first Thrust decision (AUD-01.1.6). Seat 0 is a person.
            for (int i = 1; i < grips.Length; i++) grips[i] = new PlannedGrip(race.Cars[i].Route, race.Queries);
        }

        /// <summary>
        /// stepComputers: each CPU seat decides every <see cref="DriverProfiles.DecisionTicks"/> ticks, seat i offset by
        /// (i - 1) * 4 ticks. <paramref name="pressed"/>, when given, receives every press the controller issues.
        /// </summary>
        public void Step(List<(int Seat, string Ability)> pressed = null)
        {
            for (int i = 1; i < race.Cars.Count; i++)
            {
                // Small fixed reaction offsets, independent of render rate and real time.
                if ((race.Tick + (i - 1) * 4) % DriverProfiles.DecisionTicks != 0) continue;
                var s = race.Cars[i].State;
                if (s.Finished || s.RecoveryWaiting || s.Time < s.RecoveringUntil) continue;
                race.Cars[i].SetPaceLimit(PaceLimit(i));
                if (ShouldHop(i))
                {
                    pressed?.Add((i, "hop"));
                    race.PressHop(i);
                }
                if (ShouldThrust(i))
                {
                    pressed?.Add((i, "thrust"));
                    race.PressThrust(i);
                }
            }
        }

        /// <summary>computerTraffic: the nearest same-level car ahead of the actual momentum, as (gap, speed along).</summary>
        public (double Gap, double Speed)? Traffic(int player)
        {
            if (race.GhostStartRemaining > 0) return null;
            var s = race.Cars[player].State;
            double heading = s.Speed > 1 ? Atan2(s.Velocity.X, s.Velocity.Z) : s.Heading;
            double fx = Sin(heading), fz = Cos(heading);
            (double Gap, double Speed)? nearest = null;
            for (int i = 0; i < race.Cars.Count; i++)
            {
                var o = race.Cars[i].State;
                bool sameHillside = track.Terrain != null && s.Movement == "grounded" && o.Movement == "grounded";
                if (i == player || o.Finished || o.RecoveryWaiting || o.Time < o.RecoveringUntil ||
                    (!sameHillside && Math.Abs(o.Elevation - s.Elevation) > 1.2)) continue;
                double x = o.Position.X - s.Position.X, z = o.Position.Z - s.Position.Z;
                double along = x * fx + z * fz, across = x * fz - z * fx;
                if (along <= 0 || along > DriverProfiles.TrafficRange || Math.Abs(across) > track.CarWidth * 1.15) continue;
                // A car pulling clear laterally need not hold up both lanes. Keep close
                // contacts conservative; only ignore a safely separated, opening gap.
                double sideways = (o.Velocity.X - s.Velocity.X) * fz - (o.Velocity.Z - s.Velocity.Z) * fx;
                if (Math.Abs(across) > track.CarWidth + .2 && across * sideways > 0 &&
                    Math.Abs(across + sideways * .4) > track.CarWidth + .5) continue;
                double gap = Max(0, along - track.CarLength), speed = Max(0, o.Velocity.X * fx + o.Velocity.Z * fz);
                if (!nearest.HasValue || gap < nearest.Value.Gap) nearest = (gap, speed);
            }
            return nearest;
        }

        /// <summary>computerPaceLimit: lift early for traffic or a slide; ordinary acceleration and braking regain control.</summary>
        public double PaceLimit(int player)
        {
            var s = race.Cars[player].State;
            double limit = double.PositiveInfinity;
            if (s.Movement == "grounded" && (Math.Abs(s.SlipAngle) > .25 || s.LineError > 2.5 || s.SandAmount > .25))
                limit = Max(10, Min(s.Speed, 18));
            var traffic = Traffic(player);
            if (traffic.HasValue && s.Movement == "grounded")
            {
                double desiredGap = DriverProfiles.MinimumGap + s.Speed * DriverProfiles.FollowingSeconds;
                // Once a legal passing Hop begins, the airborne car no longer follows a ground car.
                limit = Min(limit, Max(0, traffic.Value.Speed + (traffic.Value.Gap - desiredGap) / DriverProfiles.FollowingSeconds));
            }
            return limit;
        }

        /// <summary>shouldComputerThrust: predict the complete burst and braking room instead of trusting every gentle bend.</summary>
        public bool ShouldThrust(int player)
        {
            var car = race.Cars[player];
            var s = car.State;
            var route = car.Route;
            if (s.Finished || s.RecoveryWaiting || s.Time < s.RecoveringUntil || s.Time < s.ThrustReadyAt || s.Speed < 5 ||
                s.SandAmount > .15 || Math.Abs(s.SlipAngle) > .18 || s.LineError > 2.5 || PaceLimit(player) < s.Speed + 1) return false;
            var traffic = Traffic(player);
            if (traffic.HasValue && traffic.Value.Gap < DriverProfiles.MinimumGap + s.Speed * 1.2) return false;
            double boosted = Min(R.MaxSpeed, s.Speed + (R.ThrustAcceleration + R.Acceleration) * R.ThrustDuration);
            double burstDistance = (s.Speed + boosted) / 2 * R.ThrustDuration;
            double responseDistance = boosted * DriverProfiles.ResponseSeconds;
            double horizon = Max(48, burstDistance + responseDistance + boosted * boosted / (2 * R.Braking * DriverProfiles.BrakingShare));
            double share = DriverProfiles.ThrustShare(track.Id);
            var grip = grips[player] ??= new PlannedGrip(route, race.Queries);
            for (double ahead = 0; ahead <= horizon; ahead += 4)
            {
                var p = RouteSampler.Sample(route, s.Distance + ahead);
                if (InFlight(route, p.Point)) continue;
                double planned = grip.At(s.Distance + ahead);
                double corner = Min(R.MaxSpeed, Math.Sqrt(planned * share / Max(.0001, Math.Abs(p.Curvature))));
                double available = Max(0, ahead - burstDistance - responseDistance);
                double predicted = ahead < burstDistance
                    ? Min(boosted, Math.Sqrt(s.Speed * s.Speed + 2 * (R.ThrustAcceleration + R.Acceleration) * ahead))
                    : boosted;
                if (predicted * predicted > corner * corner + 2 * R.Braking * DriverProfiles.BrakingShare * available) return false;
            }
            return true;
        }

        private bool InFlight(CompiledRoute route, P p)
        {
            if (track.Jumps == null || !p.CourseProgress.HasValue) return false;
            for (int i = 0; i < track.Jumps.Count; i++)
            {
                var j = track.Jumps[i];
                if (ComputerPlanner.Takes(route, j.Id) && p.CourseProgress.Value >= j.EntryProgress && p.CourseProgress.Value <= j.ExitProgress)
                    return true;
            }
            return false;
        }

        /// <summary>shouldComputerHop: a conservative straight-line prediction, using the same Hop impulse and supported surfaces.</summary>
        public bool ShouldHop(int player)
        {
            var s = race.Cars[player].State;
            var queries = race.Queries;
            if (race.GhostStartRemaining > 0 || s.Finished || s.RecoveryWaiting || s.Time < s.RecoveringUntil || s.Time < s.HopReadyAt ||
                s.Movement != "grounded" || s.Speed < 6 || s.SandAmount > 0.2 || Math.Abs(s.SlipAngle) > 0.18) return false;
            double fx = s.Velocity.X / s.Speed, fz = s.Velocity.Z / s.Speed;
            bool blocked = false;
            for (int i = 0; i < race.Cars.Count && !blocked; i++)
            {
                var o = race.Cars[i].State;
                double x = o.Position.X - s.Position.X, z = o.Position.Z - s.Position.Z;
                double along = x * fx + z * fz, across = x * fz - z * fx;
                blocked = i != player && !o.Finished && !o.RecoveryWaiting && o.Time >= o.RecoveringUntil && o.Movement == "grounded" &&
                    Math.Abs(o.Elevation - s.Elevation) < 1.2 && along > 0 && along <= 10 && Math.Abs(across) < track.CarWidth * 1.5 &&
                    s.Speed - o.Speed >= 2;
            }
            if (!blocked) return false;
            double nominalDuration = 2 * R.HopLaunchSpeed / R.HopGravity;
            var position = Point(s.Position);
            double origin = queries.GroundHeight(position);
            var samples = flight;
            samples.Clear();
            samples.Add(position);
            double duration = nominalDuration;
            bool landed = false;
            // Predict contact with the actual hillside rather than requiring sea-level
            // ground. This also refuses water, cliff-edge flights and a steep rising face.
            for (int n = 1; n <= 36; n++)
            {
                double t = nominalDuration * 1.15 * n / 36;
                var p = new P(s.Position.X + s.Velocity.X * t, s.Position.Z + s.Velocity.Z * t);
                if (!queries.VehicleSupported(p, s.Heading)) return false;
                samples.Add(p);
                double height = origin + R.HopLaunchSpeed * t - .5 * R.HopGravity * t * t;
                if (height <= queries.GroundHeight(p) + .03)
                {
                    if (n < 16) return false;
                    duration = t;
                    landed = true;
                    break;
                }
            }
            if (!landed) return false;
            var route = race.Cars[player].Route;
            double direction = Atan2(fx, fz);
            for (int n = 0; n < 9; n++)
            {
                var p = RouteSampler.Sample(route, s.Distance + s.Speed * duration * n / 8);
                if (Math.Abs(p.Curvature) > 0.012 || Math.Abs(Polyline.AngleDelta(direction, p.Heading)) > Math.PI / 18) return false;
            }
            if (sweep.Blocked(samples)) return false;
            var landing = samples[samples.Count - 1];
            for (int i = 0; i < race.Cars.Count; i++)
            {
                var o = race.Cars[i].State;
                if (i != player && !o.Finished && !o.RecoveryWaiting && o.Time >= o.RecoveringUntil &&
                    Distance(landing, new P(o.Position.X + o.Velocity.X * duration, o.Position.Z + o.Velocity.Z * duration)) <
                    track.CarLength + 0.5) return false;
            }
            return true;
        }

        private static P Point(StatePoint p) => new P(p.X, p.Z, p.Y, p.SectionId, p.CourseProgress);
    }
}
