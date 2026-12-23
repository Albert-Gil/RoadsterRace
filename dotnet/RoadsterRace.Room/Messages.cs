using System.Collections.Generic;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;

namespace RoadsterRace.Room
{
    /// <summary>The native room protocol (docs/NET_PROTOCOL_V1.md, which describes version 2).</summary>
    public static class Protocol
    {
        public const string Namespace = "rr-native";
        public const int Version = 2;
    }

    /// <summary>In application order: presses due at one tick apply by seat, then Hop before Thrust (section 6.2).</summary>
    public enum Ability { Hop, Thrust }

    public static class Abilities
    {
        /// <summary>The name in messages and in <see cref="CarSimulation.TakeOutcome"/>.</summary>
        public static string Name(Ability ability) => ability == Ability.Hop ? "hop" : "thrust";
    }

    /// <summary>The `outcome` values of a press-result (section 5).</summary>
    public static class Outcome
    {
        public const string TooLate = "too-late", TooEarly = "too-early", Duplicate = "duplicate", NotRacing = "not-racing";
        public const string Fired = "fired", Recharging = "recharging", Unavailable = "unavailable";
    }

    /// <summary>The `reason` values of a reject (section 5) in use; the prototype has no invitations that expire.</summary>
    public static class RejectReason
    {
        public const string VersionMismatch = "version-mismatch", RoomFull = "room-full", BadMessage = "bad-message", BadLine = "bad-line", NotYourSeat = "not-your-seat";
        /// <summary>Given by the host, before a room sees the message.</summary>
        public const string Namespace = "namespace", RoomNotFound = "room-not-found";
    }

    public static class CheckpointReason
    {
        public const string Scheduled = "scheduled", Resync = "resync", Bootstrap = "bootstrap";
    }

    /// <summary>Section 3: compared field by field when a player joins.</summary>
    public sealed class VersionSet
    {
        public int Protocol { get; }
        public int Rules { get; }
        public int Compiler { get; }
        public int Contact { get; }
        public string TrackId { get; }
        public int TrackVersion { get; }
        public int StateHash { get; }

        public VersionSet(int protocol, int rules, int compiler, int contact, string trackId, int trackVersion, int stateHash)
        {
            Protocol = protocol; Rules = rules; Compiler = compiler; Contact = contact;
            TrackId = trackId; TrackVersion = trackVersion; StateHash = stateHash;
        }

        /// <summary>What this build runs on a circuit.</summary>
        public static VersionSet Of(TrackDefinition track) => new VersionSet(Room.Protocol.Version, VehicleRules.Version, RouteCompiler.CompilerVersion,
            ContactRules.Version, track.Id, track.Version, Core.State.StateHash.Version);

        public bool Matches(VersionSet other) => other != null && Protocol == other.Protocol && Rules == other.Rules && Compiler == other.Compiler &&
            Contact == other.Contact && TrackId == other.TrackId && TrackVersion == other.TrackVersion && StateHash == other.StateHash;
    }

    /// <summary>`start.timing` (section 6). The defaults are the draft values, unqualified until NET-03.4.</summary>
    public sealed class Timing
    {
        public int LateTicks { get; }
        public int EarlyTicks { get; }
        public int ChecksumEvery { get; }
        public int CheckpointEvery { get; }
        public int MarginTicks { get; }

        public Timing(int lateTicks = 60, int earlyTicks = 6, int checksumEvery = 30, int checkpointEvery = 300, int marginTicks = 2)
        {
            LateTicks = lateTicks; EarlyTicks = earlyTicks; ChecksumEvery = checksumEvery; CheckpointEvery = checkpointEvery; MarginTicks = marginTicks;
        }

        public bool Valid => LateTicks >= 1 && EarlyTicks >= 1 && ChecksumEvery >= 1 && CheckpointEvery >= 1 && MarginTicks >= 0 && MarginTicks < EarlyTicks;
    }

    // ---- Client to server (section 4). The reader checks fields and types; the room checks what they mean.

    public abstract class ClientMessage { }

    public sealed class Join : ClientMessage
    {
        public VersionSet Versions { get; }
        /// <summary>The room code, or null to create a room.</summary>
        public string Room { get; }
        public string Name { get; }
        public string Paint { get; }
        /// <summary>Create only.</summary>
        public string Circuit { get; }
        public int? Laps { get; }
        public int? Seats { get; }
        /// <summary>Reconnect only. The key is a secret: never log it.</summary>
        public string SeatId { get; }
        public string SeatKey { get; }

        public Join(VersionSet versions, string room, string name, string paint, string circuit = null, int? laps = null, int? seats = null,
            string seatId = null, string seatKey = null)
        {
            Versions = versions; Room = room; Name = name; Paint = paint; Circuit = circuit; Laps = laps; Seats = seats; SeatId = seatId; SeatKey = seatKey;
        }
    }

    public sealed class Line : ClientMessage
    {
        public long Round { get; }
        public long Seat { get; }
        public string Samples { get; }
        public Line(long round, long seat, string samples) { Round = round; Seat = seat; Samples = samples; }
    }

    public sealed class Press : ClientMessage
    {
        public long Round { get; }
        public long Seat { get; }
        public long Tick { get; }
        public Ability Ability { get; }
        public long Sequence { get; }
        public Press(long round, long seat, long tick, Ability ability, long sequence) { Round = round; Seat = seat; Tick = tick; Ability = ability; Sequence = sequence; }
    }

    public sealed class Ping : ClientMessage
    {
        public string Id { get; }
        public double ClientMs { get; }
        public Ping(string id, double clientMs) { Id = id; ClientMs = clientMs; }
    }

    public sealed class Resync : ClientMessage
    {
        public long Round { get; }
        public long Tick { get; }
        public Resync(long round, long tick) { Round = round; Tick = tick; }
    }

    public sealed class Leave : ClientMessage { }

    // ---- Server to client (section 5).

    public abstract class ServerMessage { }

    public sealed class Welcome : ServerMessage
    {
        public int Seat { get; }
        public string SeatId { get; }
        /// <summary>The reconnect secret of this seat: never log it.</summary>
        public string SeatKey { get; }
        public string Room { get; }
        public int Host { get; }
        public int Round { get; }
        public long LastSequence { get; }
        public VersionSet Versions { get; }

        public Welcome(int seat, string seatId, string seatKey, string room, int host, int round, long lastSequence, VersionSet versions)
        {
            Seat = seat; SeatId = seatId; SeatKey = seatKey; Room = room; Host = host; Round = round; LastSequence = lastSequence; Versions = versions;
        }
    }

    public sealed class Reject : ServerMessage
    {
        public string Reason { get; }
        public string Detail { get; }
        /// <summary>The server's versions, with <see cref="RejectReason.VersionMismatch"/> only.</summary>
        public VersionSet Server { get; }
        public Reject(string reason, string detail = null, VersionSet server = null) { Reason = reason; Detail = detail; Server = server; }
    }

    public sealed class Start : ServerMessage
    {
        public int Round { get; }
        public string Circuit { get; }
        public int Laps { get; }
        public int CountdownTicks { get; }
        public int GridRotation { get; }
        public Timing Timing { get; }
        /// <summary>Each seat's line as uploaded; the index is the seat.</summary>
        public IReadOnlyList<string> Lines { get; }

        public Start(int round, string circuit, int laps, int countdownTicks, int gridRotation, Timing timing, IReadOnlyList<string> lines)
        {
            Round = round; Circuit = circuit; Laps = laps; CountdownTicks = countdownTicks; GridRotation = gridRotation; Timing = timing; Lines = lines;
        }
    }

    public sealed class Pong : ServerMessage
    {
        public string Id { get; }
        public double ClientMs { get; }
        public long Tick { get; }
        /// <summary>The elapsed part of the tick: 0 at a tick boundary, which is the only time a room knows.</summary>
        public double Fraction { get; }
        public Pong(string id, double clientMs, long tick, double fraction = 0) { Id = id; ClientMs = clientMs; Tick = tick; Fraction = fraction; }
    }

    public sealed class Relay : ServerMessage
    {
        public int Round { get; }
        public int Seat { get; }
        public Ability Ability { get; }
        public long Sequence { get; }
        public long Tick { get; }
        public Relay(int round, int seat, Ability ability, long sequence, long tick) { Round = round; Seat = seat; Ability = ability; Sequence = sequence; Tick = tick; }
    }

    public sealed class PressResult : ServerMessage
    {
        /// <summary>The round of the press it answers.</summary>
        public long Round { get; }
        public long Sequence { get; }
        public Ability Ability { get; }
        public string Outcome { get; }
        public long Tick { get; }
        public PressResult(long round, long sequence, Ability ability, string outcome, long tick) { Round = round; Sequence = sequence; Ability = ability; Outcome = outcome; Tick = tick; }
    }

    public sealed class Checksum : ServerMessage
    {
        public int Round { get; }
        public long Tick { get; }
        public string Hash { get; }
        public Checksum(int round, long tick, string hash) { Round = round; Tick = tick; Hash = hash; }
    }

    /// <summary>An accepted press that no step has applied yet; <see cref="Tick"/> is its effective tick.</summary>
    public readonly struct PendingPress
    {
        public int Seat { get; }
        public Ability Ability { get; }
        public long Sequence { get; }
        public long Tick { get; }
        public PendingPress(int seat, Ability ability, long sequence, long tick) { Seat = seat; Ability = ability; Sequence = sequence; Tick = tick; }
    }

    public sealed class Checkpoint : ServerMessage
    {
        public int Round { get; }
        public string Reason { get; }
        public long Tick { get; }
        public string Hash { get; }
        /// <summary>Base64 of the compact checkpoint (section 8).</summary>
        public string State { get; }
        /// <summary>Each seat's last judged sequence; the index is the seat.</summary>
        public IReadOnlyList<long> Acks { get; }
        public IReadOnlyList<PendingPress> Pending { get; }

        public Checkpoint(int round, string reason, long tick, string hash, string state, IReadOnlyList<long> acks, IReadOnlyList<PendingPress> pending)
        {
            Round = round; Reason = reason; Tick = tick; Hash = hash; State = state; Acks = acks; Pending = pending;
        }
    }

    public readonly struct FinishPlace
    {
        public int Seat { get; }
        public int Rank { get; }
        /// <summary>Null for a car that did not finish.</summary>
        public long? FinishMs { get; }
        public long ProgressCm { get; }
        public FinishPlace(int seat, int rank, long? finishMs, long progressCm) { Seat = seat; Rank = rank; FinishMs = finishMs; ProgressCm = progressCm; }
    }

    public sealed class Finish : ServerMessage
    {
        public int Round { get; }
        public long Tick { get; }
        public IReadOnlyList<FinishPlace> Standings { get; }
        public Finish(int round, long tick, IReadOnlyList<FinishPlace> standings) { Round = round; Tick = tick; Standings = standings; }
    }
}
