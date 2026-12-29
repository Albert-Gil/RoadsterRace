using RoadsterRace.Core;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Runtime.Newport;
using UnityEngine;

namespace RoadsterRace.Runtime.Vehicles
{
    /// <summary>What a car is doing, besides where it is. It only changes how the car looks.</summary>
    public struct CarMotion
    {
        /// <summary>The player asked for less motion: cars stay level and leave no marks, dust or vapour behind.</summary>
        public static bool Reduced;

        /// <summary>Seconds of the race, so that a pause also holds the effects.</summary>
        public float Time;
        /// <summary>Radians per second, metres per second squared, and the nose's angle in radians.</summary>
        public float Steering, Acceleration, Pitch;
        /// <summary>How much of the car is on sand, from 0 to 1.</summary>
        public float Sand;
        /// <summary>Seconds since the Hop that the car is flying from, or zero.</summary>
        public float HopAge;
        /// <summary>Height of the road or deck below the car, in metres. Shade, dust and tire marks belong there.</summary>
        public float Ground;
        public bool Thrust, Drifting, Airborne;
        /// <summary>Contacts and recoveries so far. An effect starts when a count goes up.</summary>
        public int Contacts, Recoveries;

        /// <param name="seconds">The race clock: a finished car's own time stands still.</param>
        public static CarMotion Of(RaceState s, float seconds) => new CarMotion
        {
            Time = seconds,
            Steering = (float)s.SteeringRate,
            Acceleration = (float)s.Acceleration,
            Pitch = Nose(s),
            Sand = (float)s.SandAmount,
            HopAge = s.FlightOrigin == "hop" ? Mathf.Max(.001f,(float)(s.Time-s.FlightStartedAt)) : 0,
            Thrust = !s.Finished && s.Time < s.ThrustUntil,
            Drifting = !s.Finished && s.Drifting,
            Airborne = s.Movement == "airborne",
            Contacts = (int)s.CollisionCount,
            Recoveries = (int)s.RecoveryCount,
        };

        // As the web: the nose follows the flight path, less for a Hop than for a jump.
        private static float Nose(RaceState s)
        {
            if (s.Movement != "airborne") return 0;
            float most = s.FlightOrigin == "hop" ? .12f : .25f;
            return Mathf.Clamp(Mathf.Atan2((float)s.VerticalVelocity,Mathf.Max(12,(float)s.Speed)),-most,most);
        }

        /// <summary>The same car on a circuit with ramps, decks or bridges: the road below it, and its nose along a slope.</summary>
        /// <param name="water">Where the shade falls when there is no road below.</param>
        public CarMotion On(TrackQueries road, TrackDefinition track, RaceState s, float water)
        {
            var motion = this;
            var at = new TrackPoint(s.Position.X,s.Position.Z,s.Position.Y,s.Position.SectionId,s.Position.CourseProgress);
            motion.Ground = (float)(road.SupportBelow(at,s.Elevation) ?? water);
            if (motion.Airborne) return motion;
            if (track.Decks == null) { motion.Pitch = Mathf.Atan((float)road.RoadGrade(s.Position.CourseProgress ?? 0)); return motion; }
            // Decks slope and carry ramps: the height one metre before and behind the car. Past an edge there is no slope.
            double x = Mathf.Sin((float)s.Heading), z = Mathf.Cos((float)s.Heading);
            var ahead = road.SupportBelow(new TrackPoint(at.X+x,at.Z+z),s.Elevation+.5);
            var behind = road.SupportBelow(new TrackPoint(at.X-x,at.Z-z),s.Elevation+.5);
            float rise = ahead.HasValue && behind.HasValue ? (float)(ahead.Value-behind.Value) : 0;
            if (Mathf.Abs(rise) < 1) motion.Pitch = Mathf.Atan(rise/2);
            return motion;
        }

        /// <summary>A recorded car on any circuit. On raised roads its nose follows its path.</summary>
        public static CarMotion Of(Course course, Replay replay, int car, double seconds)
        {
            var motion = Of(replay,car,seconds);
            if (!course.Raised) return motion;
            const float step = .05f;
            var now = replay.Sample(car,seconds);
            motion.Ground = course.Floor(car,seconds);
            motion.Airborne = now.Y > motion.Ground+.05f;
            float from = Mathf.Max(0,(float)seconds-step), to = Mathf.Min((float)replay.Duration,(float)seconds+step);
            motion.Pitch = Climb((replay.Sample(car,to).Y-replay.Sample(car,from).Y)/Mathf.Max(.01f,to-from),now.Speed);
            return motion;
        }

        /// <summary>The nose of a car that rises this many metres per second.</summary>
        public static float Climb(float rise, float speed) => Mathf.Clamp(Mathf.Atan2(rise,Mathf.Max(12,speed)),-.25f,.25f);

        /// <summary>A recorded car: only its path is known, so steering and braking are read from the poses around it.</summary>
        public static CarMotion Of(Replay replay, int car, double seconds)
        {
            const float step = .1f;
            float from = Mathf.Max(0,(float)seconds-step), to = Mathf.Min((float)replay.Duration,(float)seconds+step), span = Mathf.Max(.01f,to-from);
            var a = replay.Sample(car,from);
            var b = replay.Sample(car,to);
            return new CarMotion
            {
                Time = (float)seconds,
                Steering = Mathf.DeltaAngle(a.Heading*Mathf.Rad2Deg,b.Heading*Mathf.Rad2Deg)*Mathf.Deg2Rad/span,
                Acceleration = (b.Speed-a.Speed)/span,
                Airborne = replay.Sample(car,seconds).Y > .05f,
            };
        }
    }
}
