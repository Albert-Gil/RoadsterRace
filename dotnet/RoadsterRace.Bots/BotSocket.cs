using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace RoadsterRace.Bots
{
    /// <summary>How one bot's connection behaves. The times are in milliseconds.</summary>
    internal sealed class Network
    {
        /// <summary>Added to the round trip, half in each direction, plus or minus up to the jitter.</summary>
        public double RoundTrip, Jitter;
        /// <summary>A pause after each message read, as on a phone that cannot keep up.</summary>
        public int ReadPause;
        /// <summary>What the operating system may keep of the bytes received; null leaves its own size.</summary>
        public int? ReceiveBufferBytes;
    }

    /// <summary>A TCP connection that counts what the WebSocket client reads from it and writes to it.</summary>
    internal sealed class CountingStream : Stream
    {
        private readonly NetworkStream inner;
        private long bytesIn, bytesOut;

        private CountingStream(Socket socket) { inner = new NetworkStream(socket, ownsSocket: true); }

        public static async Task<CountingStream> Connect(System.Net.DnsEndPoint to, int? receiveBuffer, CancellationToken cancel)
        {
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            if (receiveBuffer is int size) socket.ReceiveBufferSize = size;
            try { await socket.ConnectAsync(to, cancel); }
            catch { socket.Dispose(); throw; }
            return new CountingStream(socket);
        }

        public long In => Interlocked.Read(ref bytesIn);
        public long Out => Interlocked.Read(ref bytesOut);

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancel = default)
        {
            int count = await inner.ReadAsync(buffer, cancel);
            Interlocked.Add(ref bytesIn, count);
            return count;
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancel = default)
        {
            await inner.WriteAsync(buffer, cancel);
            Interlocked.Add(ref bytesOut, buffer.Length);
        }

        public override int Read(byte[] buffer, int offset, int count) { count = inner.Read(buffer, offset, count); Interlocked.Add(ref bytesIn, count); return count; }
        public override void Write(byte[] buffer, int offset, int count) { inner.Write(buffer, offset, count); Interlocked.Add(ref bytesOut, count); }
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancel) => ReadAsync(buffer.AsMemory(offset, count), cancel).AsTask();
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancel) => WriteAsync(buffer.AsMemory(offset, count), cancel).AsTask();
        public override void Flush() => inner.Flush();
        public override Task FlushAsync(CancellationToken cancel) => inner.FlushAsync(cancel);
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>
    /// A client WebSocket with added delay. One queue per direction keeps the order, as TCP does: a message is delivered at its own
    /// time or right after the one before it, whichever is later (tests/duels/latency-proxy.ts explains why not one timer each).
    /// </summary>
    internal sealed class BotSocket : IDisposable
    {
        private readonly ClientWebSocket socket = new ClientWebSocket();
        private readonly CancellationTokenSource ended = new CancellationTokenSource();
        private readonly Channel<(long Due, byte[] Bytes)> up = Channel.CreateUnbounded<(long, byte[])>(), down = Channel.CreateUnbounded<(long, byte[])>();
        private readonly Network network;
        private readonly Random random;
        private CountingStream stream;
        private Task running;
        private volatile bool blocked;

        private BotSocket(Network network, int seed) { this.network = network; random = new Random(seed); }

        public static async Task<BotSocket> Connect(Uri server, Network network, int seed, Action<byte[]> receive)
        {
            var bot = new BotSocket(network, seed);
            using var http = new HttpMessageInvoker(new SocketsHttpHandler
            {
                UseProxy = false,
                ConnectCallback = async (context, cancel) => bot.stream = await CountingStream.Connect(context.DnsEndPoint, network.ReceiveBufferBytes, cancel),
            });
            await bot.socket.ConnectAsync(server, http, bot.ended.Token);
            // The server says nothing before the `join`, so this is the HTTP exchange alone.
            (bot.HandshakeIn, bot.HandshakeOut) = (bot.stream.In, bot.stream.Out);
            bot.running = Task.WhenAll(bot.Read(), bot.Deliver(bot.up, bytes => bot.socket.SendAsync(bytes, WebSocketMessageType.Text, true, bot.ended.Token)),
                bot.Deliver(bot.down, bytes => { receive(bytes); return Task.CompletedTask; }));
            return bot;
        }

        /// <summary>The connection has ended, by <see cref="Drop"/> or from the other side.</summary>
        public bool Ended => ended.IsCancellationRequested;

        public long HandshakeIn { get; private set; }
        public long HandshakeOut { get; private set; }
        /// <summary>All bytes so far, the HTTP exchange included.</summary>
        public long In => stream.In;
        public long Out => stream.Out;

        /// <summary>From now on it reads nothing more, but goes on sending: a phone whose game has stopped taking messages.</summary>
        public void Block() => blocked = true;

        public void Send(byte[] bytes) => up.Writer.TryWrite((Due(), bytes));

        private long Due()
        {
            double jitter;
            lock (random) jitter = (random.NextDouble() * 2 - 1) * network.Jitter;
            return Stopwatch.GetTimestamp() + (long)(Math.Max(0, network.RoundTrip / 2 + jitter) * Stopwatch.Frequency / 1000);
        }

        private async Task Deliver(Channel<(long Due, byte[] Bytes)> queue, Func<byte[], Task> hand)
        {
            try
            {
                await foreach (var (due, bytes) in queue.Reader.ReadAllAsync(ended.Token))
                {
                    long wait;
                    while ((wait = due - Stopwatch.GetTimestamp()) > 0) await Task.Delay((int)Math.Max(1, wait * 1000 / Stopwatch.Frequency), ended.Token);
                    await hand(bytes);
                }
            }
            catch (Exception e) when (Lost(e)) { ended.Cancel(); }
        }

        private async Task Read()
        {
            var buffer = new byte[1 << 14];
            var message = new MemoryStream();
            try
            {
                while (true)
                {
                    while (blocked) await Task.Delay(50, ended.Token);
                    var part = await socket.ReceiveAsync(buffer, ended.Token);
                    if (part.MessageType == WebSocketMessageType.Close) break;
                    message.Write(buffer, 0, part.Count);
                    if (!part.EndOfMessage) continue;
                    down.Writer.TryWrite((Due(), message.ToArray()));
                    message.SetLength(0);
                    if (network.ReadPause > 0) await Task.Delay(network.ReadPause, ended.Token);
                }
            }
            catch (Exception e) when (Lost(e)) { }
            ended.Cancel();
        }

        private static bool Lost(Exception e) => e is WebSocketException || e is OperationCanceledException || e is IOException || e is ObjectDisposedException;

        /// <summary>Gone without a word, with everything still under way, like a phone that loses its network.</summary>
        public async Task Drop() { ended.Cancel(); socket.Abort(); await running; }

        public void Dispose() { ended.Cancel(); socket.Dispose(); }
    }
}
