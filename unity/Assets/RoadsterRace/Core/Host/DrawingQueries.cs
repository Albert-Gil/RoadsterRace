using System.Collections.Generic;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Core.Host
{
    /// <summary>How far a drawn line got around the gate, by the compiler's own rule.</summary>
    public enum LapClosure
    {
        /// <summary>Not a lap yet.</summary>
        Open,
        /// <summary>Lifted so close before the line that the compiler closes the lap.</summary>
        Closes,
        /// <summary>Crossed the finish.</summary>
        Crossed,
    }

    /// <summary>
    /// U3.2.1: what a drawing turn asks about a circuit, answered by the rules the route compiler uses, so Game needs no
    /// second copy of them. Keep one per circuit: it indexes the track.
    /// </summary>
    public sealed class DrawingQueries
    {
        private readonly StartFinish _gate;
        private readonly CourseProjection _course;

        public TrackDefinition Track { get; }

        public DrawingQueries(TrackDefinition track, TrackQueries queries = null)
        {
            Track = track;
            _gate = new StartFinish(track);
            _course = new CourseProjection(track, queries ?? new TrackQueries(track));
        }

        /// <summary>canStartDrawing: inside the touchdown rectangle at the gate.</summary>
        public bool CanStart(TrackPoint point) => _gate.CanStart(point);

        /// <summary>trimDrawing and crossedFinish in src/core/start-finish.ts.</summary>
        public LapClosure Closure(IReadOnlyList<DrawSample> line)
        {
            var lap = _gate.Trim(line);
            if (lap.Error != null) return LapClosure.Open;
            // The tail begins at the finish crossing, so a lap closed by an early lift has none.
            return lap.Tail.Count > 0 ? LapClosure.Crossed : LapClosure.Closes;
        }

        /// <summary>drawingStartBounds: the corners of the touchdown rectangle, left side first, back before front.</summary>
        public TrackPoint[] StartBox()
        {
            double half = _gate.Width / 2 + StartFinish.LateralTolerance;
            double back = -(Track.StartFinish?.LeadIn ?? StartFinish.LeadIn);
            return new[]
            {
                _gate.GatePoint(-half, back), _gate.GatePoint(-half, StartFinish.StartBeyond),
                _gate.GatePoint(half, back), _gate.GatePoint(half, StartFinish.StartBeyond),
            };
        }

        /// <summary>projectCourse: distance from the course and course distance, following on from a previous point.</summary>
        public (double Distance, double Progress) Project(TrackPoint point, (TrackPoint Point, double Progress)? previous = null) =>
            _course.Project(point, previous);

        /// <summary>The centerline at a course distance, wrapped to one lap.</summary>
        public TrackPoint Centerline(double progress) =>
            Polyline.Sample(Track.Centerline, Track.Distances, Polyline.Modulo(progress, Track.Length));

        /// <summary>createPracticeSamples without a branch: the Example line, the centerline at one steady pace.</summary>
        public DrawSample[] ExampleLine(double seconds = 7)
        {
            var line = new DrawSample[Track.Centerline.Count];
            for (int i = 0; i < line.Length; i++)
                line[i] = new DrawSample(Track.Centerline[i], Track.Distances[i] / Track.Length * seconds * 1000);
            return line;
        }
    }
}
