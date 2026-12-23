using RoadsterRace.Core.Track;

namespace RoadsterRace.Room
{
    /// <summary>What a room races, fixed when it is created.</summary>
    public sealed class RoomSetup
    {
        /// <summary>The prototype's one circuit, Newport Island (NET-03.1 plan, "Goal and limits").</summary>
        public const string LiveCircuit = "coastal-launch";
        public const int MinLiveSeats = 2, MaxLiveSeats = 6, MaxLaps = 6;
        public const int TicksPerSecond = 60;

        public string Code { get; }
        public TrackDefinition Track { get; }
        /// <summary>The seats the room starts with waiting for players; fewer race when somebody leaves before the start.</summary>
        public int Seats { get; }
        public int Laps { get; }
        public int GridRotation { get; }
        public Timing Timing { get; }
        public int CountdownTicks { get; }
        /// <summary>A race that is still running at this tick ends there; its unfinished cars have no finish time.</summary>
        public long TickLimit { get; }
        /// <summary>How long a dropped player keeps the seat before the start: 30 s, as RECONNECT_SECONDS in the live room.</summary>
        public int HoldTicks { get; }

        /// <summary>For tests and measurements inside the process: any circuit, seat count and rotation. No message reaches it.</summary>
        internal RoomSetup(string code, TrackDefinition track, int seats, int laps, int gridRotation = 0, Timing timing = null,
            int countdownTicks = 3 * TicksPerSecond, long? tickLimit = null, int holdTicks = 30 * TicksPerSecond)
        {
            Code = code; Track = track; Seats = seats; Laps = laps; GridRotation = gridRotation; Timing = timing ?? new Timing();
            CountdownTicks = countdownTicks; TickLimit = tickLimit ?? 120L * TicksPerSecond * laps; HoldTicks = holdTicks;
        }

        /// <summary>The room a `join` without a code asks for, or null with the reason to refuse it (`bad-message`).</summary>
        public static RoomSetup FromJoin(Join join, string code, TrackDefinition liveTrack, out string problem)
        {
            problem = join.Circuit != LiveCircuit || liveTrack.Id != LiveCircuit ? "circuit"
                : !(join.Seats >= MinLiveSeats && join.Seats <= MaxLiveSeats) ? "seats"
                : !(join.Laps >= 1 && join.Laps <= MaxLaps) ? "laps" : null;
            return problem == null ? new RoomSetup(code, liveTrack, join.Seats.Value, join.Laps.Value) : null;
        }
    }
}
