using System;
using System.Globalization;
using System.Threading.Tasks;

namespace RoadsterRace.Server
{
    // NET-03.1.3, from the repository root:
    //   dotnet run --project dotnet/RoadsterRace.Server -c Release -- [--port N]
    // Players connect to ws://127.0.0.1:2568/race; http://127.0.0.1:2568/stats shows the numbers. Ctrl+C stops it.
    public static class Program
    {
        public static async Task<int> Main(string[] args)
        {
            var options = new ServerOptions();
            if (args.Length == 2 && args[0] == "--port" && int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out int port) && port <= 65535) options.Port = port;
            else if (args.Length != 0) { Console.Error.WriteLine("usage: [--port N]"); return 2; }
            var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.TrySetResult(); };
            await using var server = await RaceServer.StartAsync(options, RaceServer.LoadTrack(), Console.Out);
            await stop.Task;
            return 0;
        }
    }
}
