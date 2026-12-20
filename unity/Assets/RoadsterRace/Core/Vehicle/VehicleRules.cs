using RoadsterRace.Core.Track;

namespace RoadsterRace.Core.Vehicle
{
    // RULES v22 from src/core/rules.ts and the surface profiles from src/core/surfaces.ts.
    // Changing a value that alters results requires a rules version bump on both sides.
    public static class VehicleRules
    {
        public const int Version = 22;
        public const double Dt = 1.0 / 60;
        public const double Acceleration = 6, Braking = 8.5, AccelerationJerk = 14, PaceResponse = 1.6, PaceDeadband = .4;
        public const double MaxSpeed = 43, ThrustAcceleration = 25, ThrustDuration = .7, ThrustRecharge = 5;
        public const double HopRecharge = 7, HopLaunchSpeed = 34;
        public const double FlightLaunchCorrection = 20 * System.Math.PI / 180, FlightTurnRate = 30 * System.Math.PI / 180;
        public const double AsphaltGrip = 45, DirtGrip = 38.4, SandGrip = 6.5, AsphaltResponse = 7.5, SandResponse = 1.8, SandDrag = .95;
        public const double SnowGrip = 26.4, SnowLooseGrip = 7.5, SnowDrag = 1.1;
        public const double SteeringResponse = 4.8, SteeringRate = 2.8, SteeringSmoothing = 7;
        public const double LookAhead = 4, LookAheadSeconds = .25, SurfaceTransition = 1.2;
        public const double DriftStartAngle = .17, DriftEndAngle = .09;
        public const double DriftGripLoss = .2, DriftSaturationRange = 2, DriftScrub = .12;
        // FLIGHT_RULES in src/core/support.ts.
        public const double FlightGravity = 36, HopGravity = 72, RampLaunchBoost = 8, WaterHeight = -2.4;
        public const double RecoveryHold = 1, HazardApproach = 12, HazardPenaltySpeed = 20, RepeatRecoveryWindow = 15;

        public static readonly SurfaceProfile Asphalt = new SurfaceProfile("asphalt", "sand", AsphaltGrip, SandGrip, SandDrag);
        public static readonly SurfaceProfile Dirt = new SurfaceProfile("packed-dirt", "sand", DirtGrip, SandGrip, SandDrag);
        public static readonly SurfaceProfile Snow = new SurfaceProfile("packed-snow", "deep-snow", SnowGrip, SnowLooseGrip, SnowDrag);

        /// <summary>Physical surface profile of a track (trackSurface in surfaces.ts).</summary>
        public static SurfaceProfile Surface(TrackDefinition track) =>
            track.Surface == "packed-snow" ? Snow : track.Surface == "packed-dirt" ? Dirt : Asphalt;
    }

    public sealed class SurfaceProfile
    {
        public string Road { get; }
        public string Loose { get; }
        public double Grip { get; }
        public double LooseGrip { get; }
        public double Drag { get; }

        internal SurfaceProfile(string road, string loose, double grip, double looseGrip, double drag)
        {
            Road = road;
            Loose = loose;
            Grip = grip;
            LooseGrip = looseGrip;
            Drag = drag;
        }
    }
}
