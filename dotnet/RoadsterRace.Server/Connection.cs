using System;
using System.IO;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using RoadsterRace.Room;

namespace RoadsterRace.Server
{
    /// <summary>
    /// One WebSocket. One task receives and one sends, and only the sending task writes to the socket. <see cref="Send"/> and
    /// <see cref="Close"/> just queue, so neither a room nor another player ever waits for this one.
    /// </summary>
    internal sealed class Connection
    {
        private const int SmallBuffer = 4096;

        private readonly WebSocket socket;
        private readonly ServerOptions options;
        private readonly ServerStats stats;
        private readonly ServerLog log;
        private readonly Channel<(byte[] Bytes, bool Counted)> outgoing = Channel.CreateUnbounded<(byte[], bool)>(new UnboundedChannelOptions { SingleReader = true });
        /// <summary>Never disposed: a room may still be about to use it when the connection has just ended.</summary>
        private readonly CancellationTokenSource cut = new CancellationTokenSource();
        private long unsent, waiting;
        private int closing;
        private WebSocketCloseStatus closeStatus;
        private string closeReason;
        private long rateSecond;
        private int rateCount;

        public int Id { get; }
        public string Address { get; }
        /// <summary>The room that got this connection's `join`; null before, and again when the room refused it.</summary>
        public volatile RoomHost Room;
        /// <summary>The race's `start` is queued, so from here on a `ping` can be answered at once (section 5, `pong`).</summary>
        public volatile bool HasStart;

        public Connection(int id, string address, WebSocket socket, ServerParts server)
        {
            Id = id; Address = address; this.socket = socket; options = server.Options; stats = server.Stats; log = server.Log;
        }

        public bool Closing => Volatile.Read(ref closing) != 0;

        // ---- Sending.

        public void Send(ServerMessage message) => Send(ServerMessageWriter.Write(message));

        /// <param name="counted">False for `start`, which the whole room shares and each connection gets once.</param>
        public void Send(byte[] message, bool counted = true)
        {
            if (Closing) return;
            if (counted)
            {
                long now = Interlocked.Add(ref unsent, message.Length);
                stats.Unsent(now);
                if (now > options.MaxUnsentBytes) { Cut("slow-reader"); return; }
            }
            outgoing.Writer.TryWrite((message, counted));
        }

        /// <summary>Sends what is queued, then closes; the connection is cut if that takes too long.</summary>
        /// <param name="why">One of the server's own words, for the statistics and the peer.</param>
        public void Close(WebSocketCloseStatus status, string why)
        {
            if (Interlocked.CompareExchange(ref closing, 1, 0) != 0) return;
            closeStatus = status;
            closeReason = why;
            stats.Closed(why);
            outgoing.Writer.TryComplete();
            cut.CancelAfter(options.CloseTimeout);
        }

        private void Cut(string why)
        {
            if (Interlocked.CompareExchange(ref closing, 1, 0) == 0) stats.Closed(why);
            outgoing.Writer.TryComplete();
            // On another thread: the caller may be a room, and cancelling runs the socket's own code.
            _ = cut.CancelAsync();
        }

        private async Task SendQueued()
        {
            try
            {
                await foreach (var (bytes, counted) in outgoing.Reader.ReadAllAsync(cut.Token))
                {
                    await socket.SendAsync(bytes, WebSocketMessageType.Text, true, cut.Token);
                    if (counted) Interlocked.Add(ref unsent, -bytes.Length);
                    Interlocked.Increment(ref stats.MessagesOut);
                    Interlocked.Add(ref stats.BytesOut, bytes.Length);
                }
                if (socket.State == WebSocketState.Open || socket.State == WebSocketState.CloseReceived)
                    await socket.CloseOutputAsync(closeStatus, closeReason, cut.Token);
            }
            catch (Exception e)
            {
                Unexpected(e);
                Cut("lost");
            }
        }

        // ---- Receiving.

        /// <summary>Runs the connection until it has ended in both directions.</summary>
        /// <param name="receive">Called for each text message, in order. The bytes are only valid during the call.</param>
        /// <param name="lost">Called once, when nothing more can arrive.</param>
        public async Task Run(Action<Connection, ReadOnlyMemory<byte>> receive, Action<Connection> lost)
        {
            var sending = SendQueued();
            try { await Receive(receive); }
            catch (Exception e) { Unexpected(e); }
            lost(this);
            Close(WebSocketCloseStatus.NormalClosure, "lost");
            await sending;
        }

        private async Task Receive(Action<Connection, ReadOnlyMemory<byte>> receive)
        {
            byte[] buffer = new byte[SmallBuffer];
            while (true)
            {
                int length = 0;
                ValueWebSocketReceiveResult part;
                do
                {
                    if (length == buffer.Length)
                    {
                        if (length > options.MaxMessageBytes) { Close(WebSocketCloseStatus.MessageTooBig, "message-too-big"); length = 0; }
                        else Array.Resize(ref buffer, Math.Min(length * 2, options.MaxMessageBytes + 1));
                    }
                    part = await socket.ReceiveAsync(buffer.AsMemory(length), cut.Token);
                    if (part.MessageType == WebSocketMessageType.Close) return;
                    // While closing, whatever still arrives is read and dropped until the peer has answered the close.
                    length = Closing ? 0 : length + part.Count;
                } while (!part.EndOfMessage);
                if (Closing) continue;
                if (length > options.MaxMessageBytes) { Close(WebSocketCloseStatus.MessageTooBig, "message-too-big"); continue; }
                Interlocked.Increment(ref stats.MessagesIn);
                Interlocked.Add(ref stats.BytesIn, length);
                if (TooFast()) { Close(WebSocketCloseStatus.PolicyViolation, "too-many-messages"); continue; }
                if (part.MessageType == WebSocketMessageType.Binary) Refuse(new Reject(RejectReason.BadMessage, "not text"));
                else receive(this, buffer.AsMemory(0, length));
                if (buffer.Length > 16 * SmallBuffer) buffer = new byte[SmallBuffer];
            }
        }

        public void Refuse(Reject reject)
        {
            stats.Rejected(reject.Reason);
            Send(reject);
        }

        private bool TooFast()
        {
            long second = Environment.TickCount64 / 1000;
            if (second != rateSecond) { rateSecond = second; rateCount = 0; }
            return ++rateCount > options.MaxMessagesPerSecond;
        }

        /// <summary>Counts what the room has not taken yet, and ends a connection that fills the room's inbox.</summary>
        public bool Waits(int bytes)
        {
            if (Interlocked.Add(ref waiting, bytes) <= options.MaxWaitingBytes) return true;
            Close(WebSocketCloseStatus.PolicyViolation, "inbox-full");
            return false;
        }

        public void Taken(int bytes) => Interlocked.Add(ref waiting, -bytes);

        /// <summary>A lost network ends a connection in one of these ways; anything else is a fault of this server.</summary>
        private void Unexpected(Exception e)
        {
            if (!(e is WebSocketException || e is OperationCanceledException || e is IOException || e is ObjectDisposedException)) log.Fault("connection-failed", e);
        }
    }
}
