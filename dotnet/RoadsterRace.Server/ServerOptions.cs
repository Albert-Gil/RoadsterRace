using System;

namespace RoadsterRace.Server
{
    /// <summary>The server's limits, each with its reason. None of them can choose another circuit or a test race.</summary>
    public sealed class ServerOptions
    {
        /// <summary>0 takes any free port. The server listens on this PC only, whatever the port.</summary>
        public int Port { get; set; } = 2568;

        // As in the live server (server/index.ts, server/join-limiter.ts).
        /// <summary>One message. The longest legal line is 524,288 characters.</summary>
        public int MaxMessageBytes { get; set; } = 768 * 1024;
        /// <summary>Joins from one address with a wrong room code or seat key, per <see cref="GuessWindow"/>.</summary>
        public int MaxWrongGuesses { get; set; } = 10;
        public TimeSpan GuessWindow { get; set; } = TimeSpan.FromMinutes(1);
        public TimeSpan KeepAliveInterval { get; set; } = TimeSpan.FromSeconds(10);
        public TimeSpan KeepAliveTimeout { get; set; } = TimeSpan.FromSeconds(60);
        /// <summary>A room that has not started its race by then closes.</summary>
        public TimeSpan MaxWaitForStart { get; set; } = TimeSpan.FromMinutes(15);
        /// <summary>A room keeps running this long with nobody connected, so that all players can lose the network together.</summary>
        public TimeSpan EmptyRoomHold { get; set; } = TimeSpan.FromSeconds(30);

        // Chosen for the prototype.
        /// <summary>One per tick: about four times what a client needs with a ping every 6 ticks and fast tapping.</summary>
        public int MaxMessagesPerSecond { get; set; } = 60;
        /// <summary>Received from one connection and not yet taken by its room: two of the largest messages.</summary>
        public int MaxWaitingBytes { get; set; } = 2 * 768 * 1024;
        /// <summary>
        /// Queued for one connection and not yet sent, without its one `start`: about 30 s of racing at the 2,000 B/s of Q220 A,
        /// as long as an empty room is kept. `start` can be 3.1 MB in a legal race, but its bytes are shared by the whole room.
        /// </summary>
        public int MaxUnsentBytes { get; set; } = 64 * 1024;
        public int MaxRooms { get; set; } = 20;
        public int MaxConnections { get; set; } = 200;
        /// <summary>How often a connection must have a room, or be waiting for the answer of one; otherwise it closes.</summary>
        public TimeSpan MaxWaitForJoin { get; set; } = TimeSpan.FromSeconds(30);
        /// <summary>How long the players can still read or rejoin a finished race.</summary>
        public TimeSpan FinishedRoomHold { get; set; } = TimeSpan.FromSeconds(60);
        /// <summary>For the last messages and the closing handshake; then the connection is cut.</summary>
        public TimeSpan CloseTimeout { get; set; } = TimeSpan.FromSeconds(2);
        /// <summary>Lines checked at the same time. One seat never uses more than one.</summary>
        public int LineWorkers { get; set; } = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

        /// <summary>For tests: rooms get no thread of their own, and the test runs their boundaries.</summary>
        internal bool ManualClock { get; set; }
        /// <summary>For tests: the clock of <see cref="GuessWindow"/>.</summary>
        internal TimeProvider Time { get; set; } = TimeProvider.System;
        /// <summary>For tests: what the operating system keeps of the bytes sent to one player. Null leaves its own size, which on Linux grows to megabytes.</summary>
        internal int? SendBufferBytes { get; set; }
    }
}
