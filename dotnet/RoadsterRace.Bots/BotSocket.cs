using System;
using System.Diagnostics;
using System.IO;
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
        private Task running;

        private BotSocket(Network network, int seed) { this.network = network; random = new Random(seed); }

        public static async Task<BotSocket> Connect(Uri server, Network network, int seed, Action<byte[]> receive)
        {
            var bot = new BotSocket(network, seed);
            await bot.socket.ConnectAsync(server, bot.ended.Token);
            bot.running = Task.WhenAll(bot.Read(), bot.Deliver(bot.up, bytes => bot.socket.SendAsync(bytes, WebSocketMessageType.Text, true, bot.ended.Token)),
                bot.Deliver(bot.down, bytes => { receive(bytes); return Task.CompletedTask; }));
            return bot;
        }

        /// <summary>The connection has ended, by <see cref="Drop"/> or from the other side.</summary>
        public bool Ended => ended.IsCancellationRequested;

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
