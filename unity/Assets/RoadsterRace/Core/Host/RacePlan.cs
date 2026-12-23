using System;
using System.Collections.Generic;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Core.Host
{
    /// <summary>What the players chose and drew. <see cref="RaceWorker.Prepare"/> turns it into a race.</summary>
    public sealed class RaceSetup
    {
        public TrackDefinition Track { get; }
        /// <summary>One accepted line per person, in seat order.</summary>
        public IReadOnlyList<CompiledRoute> Lines { get; }
        /// <summary>CPU cars in the seats after the person's; 0 to 3.</summary>
        public int Rivals { get; set; }
        public Difficulty Difficulty { get; set; } = Difficulty.Normal;
        /// <summary>Varies the CPU lines.</summary>
        public int Seed { get; set; }
        public int Laps { get; set; } = 1;
        /// <summary>The tournament's turn in the starting row.</summary>
        public int GridRotation { get; set; }

        public RaceSetup(TrackDefinition track, params CompiledRoute[] lines)
        {
            Track = track;
            Lines = lines;
        }
    }

    /// <summary>A race with every route compiled. A race never changes its plan, so Restart uses the same one again.</summary>
    public sealed class RacePlan
    {
        public TrackDefinition Track { get; }
        public TrackQueries Queries { get; }
        /// <summary>One route per car: the people, then the CPU drivers.</summary>
        public IReadOnlyList<CompiledRoute> Routes { get; }
        public int Humans { get; }
        public int Laps { get; }
        public int GridRotation { get; }

        public RacePlan(TrackDefinition track, TrackQueries queries, IReadOnlyList<CompiledRoute> routes, int humans, int laps, int gridRotation)
        {
            if (humans < 1 || humans > routes.Count) throw new ArgumentOutOfRangeException(nameof(humans));
            // ComputerController drives every seat after the first.
            if (humans > 1 && humans < routes.Count) throw new ArgumentException("CPU drivers race against one person.");
            Track = track;
            Queries = queries;
            Routes = routes;
            Humans = humans;
            Laps = laps;
            GridRotation = gridRotation;
        }
    }
}
