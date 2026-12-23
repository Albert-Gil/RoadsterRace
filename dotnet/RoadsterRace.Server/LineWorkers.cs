using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using RoadsterRace.Room;

namespace RoadsterRace.Server
{
    /// <summary>
    /// Checks and compiles drawn lines away from the rooms' threads (50 to 200 ms each on the owner's PC). A seat has at most one
    /// line being checked and one waiting: the room cancels the line that a newer one replaces, or whose player left.
    /// </summary>
    internal sealed class LineWorkers : IDisposable
    {
        private readonly object gate = new object();
        private readonly List<(LineJob Job, Action<LineJob> Done)> waiting = new List<(LineJob, Action<LineJob>)>();
        private readonly HashSet<object> busySeats = new HashSet<object>();
        private readonly ServerStats stats;
        private readonly ServerLog log;
        private bool stopped;

        public LineWorkers(int count, ServerStats stats, ServerLog log)
        {
            this.stats = stats;
            this.log = log;
            // Below normal: on a small host a race goes before a line.
            for (int i = 0; i < count; i++) new Thread(Work) { IsBackground = true, Name = "lines", Priority = ThreadPriority.BelowNormal }.Start();
        }

        public int Waiting { get { lock (gate) return waiting.Count; } }

        /// <param name="done">Called on the worker, only for a line that is still wanted.</param>
        public void Add(LineJob job, Action<LineJob> done)
        {
            lock (gate)
            {
                waiting.RemoveAll(w => w.Job.Cancelled);
                waiting.Add((job, done));
                stats.Backlog(waiting.Count);
                Monitor.PulseAll(gate);
            }
        }

        private void Work()
        {
            while (true)
            {
                (LineJob Job, Action<LineJob> Done) next;
                lock (gate)
                {
                    int at = -1;
                    while (!stopped && (at = waiting.FindIndex(w => !busySeats.Contains(w.Job.Seat))) < 0) Monitor.Wait(gate);
                    if (stopped) return;
                    next = waiting[at];
                    waiting.RemoveAt(at);
                    busySeats.Add(next.Job.Seat);
                }
                if (!next.Job.Cancelled)
                {
                    long began = Stopwatch.GetTimestamp();
                    next.Job.Run();
                    stats.LineCheck.Add(Stopwatch.GetElapsedTime(began));
                    if (next.Job.Fault != null) log.Fault("line-check-failed", next.Job.Fault);
                }
                lock (gate) { busySeats.Remove(next.Job.Seat); Monitor.PulseAll(gate); }
                if (!next.Job.Cancelled) next.Done(next.Job);
            }
        }

        public void Dispose() { lock (gate) { stopped = true; waiting.Clear(); Monitor.PulseAll(gate); } }
    }
}
