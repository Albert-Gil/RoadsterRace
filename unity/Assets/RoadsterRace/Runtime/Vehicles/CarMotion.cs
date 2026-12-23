using RoadsterRace.Core;
using RoadsterRace.Core.State;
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
        /// <summary>Seconds since the Hop that the car is flying from, or less than zero.</summary>
        public float HopAge;
        /// <summary>Metres per second, up.</summary>
        public float Climb;
        public bool Thrust, Drifting, Airborne, Water;
        /// <summary>Contacts and recoveries so far. An effect starts when a count goes up.</summary>
        public int Contacts, Recoveries;

        public static CarMotion Of(RaceState s) => new CarMotion
        {
            Time = (float)s.Time,
            Steering = (float)s.SteeringRate,
            Acceleration = (float)s.Acceleration,
            Pitch = Nose(s),
            Sand = (float)s.SandAmount,
            HopAge = s.FlightOrigin == "hop" ? (float)(s.Time-s.FlightStartedAt) : -1,
            Climb = (float)s.VerticalVelocity,
            Thrust = !s.Finished && s.Time < s.ThrustUntil,
            Drifting = s.Drifting,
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
                HopAge = -1,
            };
        }
    }
}
