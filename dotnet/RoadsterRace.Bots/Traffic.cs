using System;
using System.Collections.Generic;
using RoadsterRace.Room;

namespace RoadsterRace.Bots
{
    /// <summary>The parts of a connection that NET-03.1.5 reports separately (Q219 A, Q220 A).</summary>
    internal enum Window
    {
        /// <summary>From the connection to the race state, with it: `start`, and after a return also the bootstrap checkpoint.</summary>
        Join,
        /// <summary>From `start` to tick 0.</summary>
        Countdown,
        /// <summary>From tick 0 to `finish`, with it. The 2,000 bytes per second of Q220 A count this.</summary>
        Racing,
        After,
    }

    /// <summary>Messages in one direction.</summary>
    internal sealed class Flow
    {
        public long Messages { get; set; }
        /// <summary>The JSON text.</summary>
        public long Payload { get; set; }
        /// <summary>The header that the WebSocket puts before each message.</summary>
        public long Framing { get; set; }

        public void Add(int payload, bool masked)
        {
            Messages++;
            Payload += payload;
            Framing += (payload < 126 ? 2 : payload < 65536 ? 4 : 10) + (masked ? 4 : 0);
        }
    }

    /// <summary>What one connection of a bot carried. Holds nothing that names a room or a player.</summary>
    internal sealed class Traffic
    {
        public bool Returning { get; set; }
        public Dictionary<Window, Flow> Down { get; set; } = Flows();
        public Dictionary<Window, Flow> Up { get; set; } = Flows();
        /// <summary>Received while racing, by message type.</summary>
        public Dictionary<string, Flow> RacingTypes { get; set; } = new Dictionary<string, Flow>();

        // Milliseconds of one clock; null for what did not happen.
        public double? BeganAt { get; set; }
        public double? StartAt { get; set; }
        /// <summary>The race state is verified: with `start`, or after a return with the checkpoint.</summary>
        public double? StateAt { get; set; }
        public double? FinishAt { get; set; }
        /// <summary>The tick of `finish`.</summary>
        public long? FinishTick { get; set; }

        /// <summary>
        /// Every byte the connection's TCP stream carried, counted below the WebSocket: the opening HTTP exchange, and then all
        /// of it, control frames included. Null without a socket.
        /// </summary>
        public long? SocketIn { get; set; }
        public long? SocketOut { get; set; }
        public long HandshakeIn { get; set; }
        public long HandshakeOut { get; set; }
        /// <summary>Lost by the test or cut by the server, so some bytes may have been on their way.</summary>
        public bool Broken { get; set; }

        private static Dictionary<Window, Flow> Flows()
        {
            var flows = new Dictionary<Window, Flow>();
            foreach (var window in Enum.GetValues<Window>()) flows[window] = new Flow();
            return flows;
        }

        public void Received(ServerMessage message, int payload, Window window)
        {
            Down[window].Add(payload, masked: false);
            if (window != Window.Racing) return;
            string type = message?.GetType().Name ?? "unreadable";
            if (!RacingTypes.TryGetValue(type, out var flow)) RacingTypes[type] = flow = new Flow();
            flow.Add(payload, masked: false);
        }
    }
}
