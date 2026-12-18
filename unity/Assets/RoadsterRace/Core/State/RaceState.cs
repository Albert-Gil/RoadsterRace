using System;
using System.Collections.Generic;

namespace RoadsterRace.Core.State
{
    public struct StatePoint
    {
        public double X { get; set; }
        public double Z { get; set; }
        public double? Y { get; set; }
        public string SectionId { get; set; }
        public double? CourseProgress { get; set; }
    }

    public sealed class RaceState
    {
        public double Tick { get; set; }
        public double Time { get; set; }
        public double Distance { get; set; }
        public double Speed { get; set; }
        public double Lap { get; set; }
        public double[] LapTimes { get; set; } = Array.Empty<double>();
        public double LapStartedAt { get; set; }
        public double ThrustUntil { get; set; }
        public double ThrustReadyAt { get; set; }
        public double HopReadyAt { get; set; }
        public double HopCount { get; set; }
        public string FlightOrigin { get; set; }
        public double FlightStartedAt { get; set; }
        public StatePoint Position { get; set; }
        public double Elevation { get; set; }
        public double VerticalVelocity { get; set; }
        public string Movement { get; set; } = "grounded";
        public string ActiveJump { get; set; }
        public StatePoint Velocity { get; set; }
        public double Heading { get; set; }
        public double SteeringRate { get; set; }
        public double Acceleration { get; set; }
        public double DesiredSpeed { get; set; }
        public double SlipAngle { get; set; }
        public double LineError { get; set; }
        public bool Drifting { get; set; }
        public double DriftCount { get; set; }
        public double SandAmount { get; set; }
        public string Surface { get; set; } = "asphalt";
        public string SupportSectionId { get; set; }
        public string SupportSurfaceId { get; set; }
        public string IntendedLandingSurfaceId { get; set; }
        public double Checkpoint { get; set; }
        public double ThrustCount { get; set; }
        public bool Finished { get; set; }
        public double? FinishTime { get; set; }
        public double CollisionCount { get; set; }
        public double RecoveryCount { get; set; }
        public double RecoveringUntil { get; set; }
        public bool RecoveryWaiting { get; set; }
    }

    public sealed class LapIncidents
    {
        public double BarrierContacts { get; set; }
        public double CarContacts { get; set; }
        public double Recoveries { get; set; }
    }

    public sealed class RacerCheckpoint
    {
        public const int Version = 1;
        public int V { get; set; } = Version;
        public RaceState State { get; set; } = new RaceState();
        public bool QueuedThrust { get; set; }
        public bool QueuedHop { get; set; }
        public double LastSafeDistance { get; set; }
        public double StuckTicks { get; set; }
        public double LastCollisionTick { get; set; }
        public double CollisionNearbyUntil { get; set; }
        public double ProgressAnchor { get; set; }
        public bool InvalidFlight { get; set; }
        public double? LastRecoveryDistance { get; set; }
        public bool GridPending { get; set; }
        public LapIncidents LapIncidents { get; set; } = new LapIncidents();
    }

    public sealed class ContactState
    {
        public double Count { get; set; }
        public Dictionary<string, double> LastImpact { get; } = new Dictionary<string, double>(StringComparer.Ordinal);
        public Dictionary<string, double> LastScrape { get; } = new Dictionary<string, double>(StringComparer.Ordinal);
        public HashSet<string> GhostPairs { get; set; }
    }

    public sealed class RaceSnapshot
    {
        public double Tick { get; set; }
        public ContactState Contacts { get; set; } = new ContactState();
        public RacerCheckpoint[] Cars { get; set; } = Array.Empty<RacerCheckpoint>();
    }
}
