using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Core.Host
{
    /// <summary>
    /// U3.1.3: the slow work before a race, on one background thread in the order asked: compiling a drawn line, planning the
    /// CPU drivers, and building the race (also for Restart). Poll the returned task once per frame. One thread, because a
    /// <see cref="RouteCompiler"/> keeps working data and must not be used by two.
    /// </summary>
    public sealed class RaceWorker : IDisposable
    {
        // Not larger without measuring: the first garbage collection after starting a thread with 8 MB stops every thread for
        // about 20 ms (Windows player and Editor), with 1 MB for up to 5.5 ms in the player and 9.9 ms in the Editor. All
        // recorded lines compile on 128 KB.
        private const int StackBytes = 1024 * 1024;

        private readonly BlockingCollection<Action> _jobs = new BlockingCollection<Action>();
        private readonly CancellationTokenSource _closed = new CancellationTokenSource();
        private RouteCompiler _compiler;
        private TrackQueries _queries;

        public RaceWorker()
        {
            new Thread(Work, StackBytes) { IsBackground = true, Name = "Race worker" }.Start();
        }

        /// <summary>Checks and compiles a line. Do not change the list before the task ends.</summary>
        public Task<RouteResult> Compile(TrackDefinition track, IReadOnlyList<DrawSample> line, CancellationToken cancel = default) =>
            Run(() =>
            {
                Load(track);
                return _compiler.Compile(line);
            }, cancel);

        /// <summary>Plans the CPU drivers and builds the race, ready for its countdown.</summary>
        public Task<RaceSession> Prepare(RaceSetup setup, CancellationToken cancel = default) =>
            Run(() =>
            {
                Load(setup.Track);
                var routes = new List<CompiledRoute>(setup.Lines);
                for (int i = 0; i < setup.Rivals; i++)
                {
                    cancel.ThrowIfCancellationRequested();
                    routes.Add(ComputerPlanner.Plan(_compiler, setup.Difficulty, i, setup.Seed));
                }
                return new RaceSession(new RacePlan(setup.Track, _queries, routes, setup.Lines.Count, setup.Laps, setup.GridRotation));
            }, cancel);

        /// <summary>Builds the same race again, from the same lines.</summary>
        public Task<RaceSession> Restart(RacePlan plan, CancellationToken cancel = default) => Run(() => new RaceSession(plan), cancel);

        /// <summary>Lets go of the last circuit and its working data; the next job loads what it needs.</summary>
        public Task Forget() => Run(() =>
        {
            _compiler = null;
            _queries = null;
            return true;
        }, default);

        /// <summary>Ends the thread after its current job. Waiting jobs are canceled.</summary>
        public void Dispose()
        {
            _closed.Cancel();
            _jobs.CompleteAdding();
        }

        private void Load(TrackDefinition track)
        {
            if (_compiler != null && ReferenceEquals(_compiler.Track, track)) return;
            _compiler = new RouteCompiler(track);
            _queries = new TrackQueries(track);
        }

        private void Work()
        {
            foreach (var job in _jobs.GetConsumingEnumerable()) job();
        }

        private Task<T> Run<T>(Func<T> work, CancellationToken cancel)
        {
            var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _jobs.Add(() =>
            {
                try
                {
                    _closed.Token.ThrowIfCancellationRequested();
                    cancel.ThrowIfCancellationRequested();
                    result.SetResult(work());
                }
                catch (OperationCanceledException)
                {
                    result.SetCanceled();
                }
                catch (Exception e)
                {
                    result.SetException(e);
                }
            });
            return result.Task;
        }
    }
}
