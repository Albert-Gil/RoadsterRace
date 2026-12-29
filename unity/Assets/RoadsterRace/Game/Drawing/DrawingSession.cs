using System;
using System.Collections.Generic;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Game.Drawings
{
    /// <summary>A line to compile. Its reply counts only while the turn, the line and the circuit are still the same.</summary>
    public sealed class CompileRequest
    {
        public DrawingSession Session { get; }
        public int Turn { get; }
        public int Revision { get; }
        /// <summary>Circuit and version.</summary>
        public string Venue { get; }
        /// <summary>A copy: the compiler reads it on another thread while the session may already change its line.</summary>
        public IReadOnlyList<DrawSample> Samples { get; }

        public CompileRequest(DrawingSession session, int turn, int revision, string venue, IReadOnlyList<DrawSample> samples)
        {
            Session = session;
            Turn = turn;
            Revision = revision;
            Venue = venue;
            Samples = samples;
        }
    }

    /// <summary>What a lifted finger leads to: more drawing by sector, or a line to compile.</summary>
    public sealed class StrokeEnd
    {
        /// <summary>The line to compile, or null when drawing continues by sector.</summary>
        public CompileRequest Request { get; internal set; }
        /// <summary>Course distance drawn; infinite when the whole lap is one stroke, which is always compiled.</summary>
        public double Progress { get; internal set; }
        /// <summary>A reason to show instead of the usual hint to continue, or null.</summary>
        public string Message { get; internal set; }
    }

    public enum CompileOutcomeKind
    {
        /// <summary>A reply for an older line: ignore it.</summary>
        Stale,
        Preview,
        /// <summary>Not at the finish yet: continue in the next sector.</summary>
        Sector,
        Error,
    }

    public sealed class CompileOutcome
    {
        public CompileOutcomeKind Kind { get; internal set; }
        public CompiledRoute Route { get; internal set; }
        public DrawingTrim Trim { get; internal set; }
        /// <summary>The reason of an error, or a reason to show instead of the usual hint to continue; otherwise null.</summary>
        public string Message { get; internal set; }
        public TrackPoint? Point { get; internal set; }
        public double Progress { get; internal set; }
        /// <summary>An error that keeps the line, so that the player can continue or redraw a sector.</summary>
        public bool KeepsLine { get; internal set; }
    }

    public enum UndoResult { None, Restart, Continue }
    public enum CancelResult { None, Restored, Cleared }

    /// <summary>What the planning panel shows about the sectors.</summary>
    public readonly struct SectorView
    {
        public int Index { get; }
        public int Total { get; }
        public bool Overview { get; }
        public bool Continuing { get; }
        public bool CanUndo { get; }

        public SectorView(int index, int total, bool overview, bool continuing, bool canUndo)
        {
            Index = index;
            Total = total;
            Overview = overview;
            Continuing = continuing;
            CanUndo = canUndo;
        }
    }

    /// <summary>
    /// U3.2.1: one driver's drawing turn, src/drawing/session.ts without screen or camera. The caller turns touches into
    /// points on the course and passes every one with its own time in milliseconds; it draws the line from this state and
    /// runs the compiler. One difference from the web: a line drawn backwards is told so (PAR-071, Q234 A).
    /// </summary>
    public sealed class DrawingSession
    {
        /// <summary>SECTOR_LAP_SHARE: below this share of the lap a lifted sector stroke continues instead of compiling.</summary>
        public const double SectorLapShare = .9;
        /// <summary>The compiler's own limit for driving backwards. It cannot say so itself: it first removes backward stretches.</summary>
        public const double BackwardShare = .25;
        public const string BackwardMessage = "Draw the way the big arrows in the start box point. Try the other direction.";

        private readonly DrawingQueries _course;
        private readonly List<DrawSample> _samples = new List<DrawSample>();
        private readonly List<int> _strokeStarts = new List<int>(), _sectorStarts = new List<int> { 0 };
        private readonly string _venue;
        private DrawingSector[] _sectors;
        private double _previousInputTime, _metresFromJoin;
        private double? _incomingPace;
        private bool _restoredWhole;
        private int _preserved;
        private (int First, DrawSample[] Tail, int[] Starts)? _beforeTouch;
        private DrawSample[] _shown;

        public DrawingSession(DrawingQueries course, int sectorCount, int turn)
        {
            _course = course;
            _sectors = sectorCount > 1 ? DrawingSectors.Split(course, sectorCount) : Array.Empty<DrawingSector>();
            _venue = course.Track.Id + ":" + course.Track.Version;
            Turn = turn;
            Overview = SectorMode;
        }

        public int Turn { get; }
        public IReadOnlyList<DrawSample> Samples => _samples;
        public IReadOnlyList<DrawingSector> Sectors => _sectors;
        /// <summary>The first sample of every sector reached so far.</summary>
        public IReadOnlyList<int> SectorStarts => _sectorStarts;
        /// <summary>Where each touch of the current sector began.</summary>
        public IReadOnlyList<int> StrokeStarts => _strokeStarts;
        public int SectorIndex { get; private set; }
        /// <summary>The touch that is drawing, or null.</summary>
        public int? Pointer { get; private set; }
        /// <summary>By sector: the whole circuit is shown before the first sector starts.</summary>
        public bool Overview { get; private set; }
        /// <summary>Set by every change to the line; the caller clears it after drawing the line.</summary>
        public bool Dirty { get; set; }
        /// <summary>Counts the changes to the line, so that the reply for an older line is recognised.</summary>
        public int Revision { get; private set; }
        /// <summary>The accepted line, or null.</summary>
        public CompileOutcome Preview { get; private set; }
        /// <summary>The last step of an accepted lap that ended short of the line, which the app adds; null while there is none.</summary>
        public DrawSample? Closing { get; private set; }
        /// <summary>The line to draw: every sample, and the closing step.</summary>
        public IReadOnlyList<DrawSample> Shown => _shown ?? (IReadOnlyList<DrawSample>)_samples;

        public bool SectorMode => _sectors.Length > 1;
        public double Zoom => DrawingSettings.Zoom(_sectors.Length);
        public bool CanContinue => _samples.Count > 0 && (SectorMode || _restoredWhole);

        private void Changed()
        {
            Revision++;
            Dirty = true;
            Closing = null;
            _shown = null;
        }

        private void Truncate(int count)
        {
            if (count < _samples.Count) _samples.RemoveRange(count, _samples.Count - count);
        }

        /// <summary>Puts a saved line back, so that the next touch can continue from its end.</summary>
        public void Restore(IReadOnlyList<DrawSample> samples)
        {
            Pointer = null;
            _beforeTouch = null;
            Preview = null;
            Overview = false;
            var saved = new DrawSample[samples.Count];
            for (int i = 0; i < saved.Length; i++)
                saved[i] = new DrawSample(new TrackPoint(samples[i].Point.X, samples[i].Point.Z), samples[i].Time);
            _samples.Clear();
            _samples.AddRange(saved);
            _restoredWhole = !SectorMode && _samples.Count > 0;
            _strokeStarts.Clear();
            if (_samples.Count > 0) _strokeStarts.Add(0);
            _preserved = 0;
            ResetSectorStarts();
            if (SectorMode && _samples.Count > 0) SectorFor(Measure());
            Changed();
        }

        private void ResetSectorStarts()
        {
            _sectorStarts.Clear();
            _sectorStarts.Add(0);
        }

        /// <summary>From the overview: draw the whole lap in one stroke instead of by sector.</summary>
        public bool ChooseWhole()
        {
            if (!Overview) return false;
            _sectors = Array.Empty<DrawingSector>();
            Overview = false;
            return true;
        }

        /// <summary>
        /// One point of the touch that draws, with the time of its own event. Pauses and the smallest movements are kept;
        /// the compiler filters them. Points that go back in time are dropped.
        /// </summary>
        public void Add(TrackPoint point, double inputTime)
        {
            bool joined = SectorMode || _restoredWhole, first = _samples.Count == 0;
            var last = first ? default : _samples[_samples.Count - 1];
            if (joined && inputTime < _previousInputTime) return;
            double time = inputTime;
            if (SectorMode && !first)
            {
                double metres = DrawingSectors.Distance(point, last.Point);
                time = last.Time + DrawingSectors.SampleDuration(inputTime - _previousInputTime, Zoom, metres, _metresFromJoin, _incomingPace);
                _metresFromJoin += metres;
            }
            else if (_restoredWhole && !first) time = last.Time + (inputTime - _previousInputTime);
            _previousInputTime = inputTime;
            if (!first && time < last.Time) return;
            if (!first && !(time > last.Time) && !(DrawingSectors.Distance(point, last.Point) > .001)) return;
            // By sector, Time is the joined clock and InputTime the event's own.
            _samples.Add(new DrawSample(point, time, SectorMode ? inputTime : (double?)null));
            Changed();
        }

        /// <summary>Starts a new lap in the start box. Outside it nothing changes and the answer is false.</summary>
        public bool Begin(int pointer, TrackPoint point, double inputTime)
        {
            if (!_course.CanStart(point)) return false;
            Pointer = pointer;
            _samples.Clear();
            _strokeStarts.Clear();
            _strokeStarts.Add(0);
            _previousInputTime = inputTime;
            _incomingPace = null;
            Preview = null;
            _restoredWhole = false;
            Changed();
            Add(point, inputTime);
            return true;
        }

        /// <summary>The samples a continuing touch may grab: from the end back to the retake distance, within this sector.</summary>
        public List<int> ContinueCandidates()
        {
            var candidates = new List<int>();
            int from = SectorIndex < _sectorStarts.Count ? _sectorStarts[SectorIndex] : 0;
            double travelled = 0;
            for (int i = _samples.Count - 1; i >= from && travelled <= DrawingSettings.RetakeMetres; i--)
            {
                if (i < _samples.Count - 1) travelled += DrawingSectors.Distance(_samples[i].Point, _samples[i + 1].Point);
                candidates.Add(i);
            }
            return candidates;
        }

        /// <summary>Continues from a sample near the glowing end and drops what came after it.</summary>
        /// <param name="point">Where the touch landed on the course, or null when that is not known.</param>
        public void ContinueFrom(int sample, int pointer, double inputTime, TrackPoint? point)
        {
            int backup = sample;
            double metres = 0;
            while (backup > 0 && metres < 5) { metres += DrawingSectors.Distance(_samples[backup].Point, _samples[backup - 1].Point); backup--; }
            _beforeTouch = (backup, _samples.GetRange(backup, _samples.Count - backup).ToArray(), _strokeStarts.ToArray());
            Truncate(sample + 1);
            if (SectorMode) _incomingPace = DrawingSectors.JoinTail(_samples, _preserved);
            _previousInputTime = inputTime;
            _metresFromJoin = 0;
            _strokeStarts.RemoveAll(i => i > sample);
            _strokeStarts.Add(_samples.Count);
            Pointer = pointer;
            Preview = null;
            Changed();
            if (point.HasValue) Add(point.Value, inputTime);
        }

        /// <summary>The course distance drawn; it also finds where each sector was reached.</summary>
        public double Measure()
        {
            ResetSectorStarts();
            return DrawingSectors.Progress(_samples, _course, (index, progress) =>
            {
                while (_sectorStarts.Count < _sectors.Length && progress >= _sectors[_sectorStarts.Count].From) _sectorStarts.Add(index);
            });
        }

        /// <summary>
        /// The finger lifts. A sector stroke short of the lap continues; everything else is compiled, also a line that crossed
        /// the finish while its course distance is short because of a long shortcut. Null for a touch that was not drawing.
        /// </summary>
        public StrokeEnd End(int pointer, TrackPoint? point, double inputTime)
        {
            if (Pointer != pointer) return null;
            if (point.HasValue) Add(point.Value, inputTime);
            Pointer = null;
            _beforeTouch = null;
            double progress = SectorMode ? Measure() : double.PositiveInfinity;
            if (progress < _course.Track.Length * SectorLapShare && _course.Closure(_samples) == LapClosure.Open)
                return new StrokeEnd { Progress = progress, Message = Backwards(progress) ? BackwardMessage : null };
            return new StrokeEnd { Progress = progress, Request = Request() };
        }

        public CompileRequest Request() => new CompileRequest(this, Turn, Revision, _venue, _samples.ToArray());

        /// <summary>The compiler's reply. One for another line, turn, circuit or session is stale and changes nothing.</summary>
        /// <param name="progress">The <see cref="StrokeEnd.Progress"/> that came with the request.</param>
        public CompileOutcome Accept(CompileRequest request, RouteResult result, double progress)
        {
            if (request.Session != this || request.Turn != Turn || request.Revision != Revision || request.Venue != _venue || Pointer.HasValue)
                return new CompileOutcome { Kind = CompileOutcomeKind.Stale };
            if (result.Ok)
            {
                if (SectorMode) SectorIndex = _sectorStarts.Count - 1;
                Close(result.Drawing);
                return Preview = new CompileOutcome { Kind = CompileOutcomeKind.Preview, Route = result.Route, Trim = result.Drawing };
            }
            bool backwards = Backwards(SectorMode ? progress : DrawingSectors.Progress(request.Samples, _course));
            // By sector, a line that has not reached the finish simply continues; one that crossed it gets the reason.
            if (SectorMode && progress < _course.Track.Length && _course.Closure(request.Samples) != LapClosure.Crossed)
                return new CompileOutcome { Kind = CompileOutcomeKind.Sector, Progress = progress, Message = backwards ? BackwardMessage : null };
            return new CompileOutcome
            {
                Kind = CompileOutcomeKind.Error, Message = backwards ? BackwardMessage : result.Message, Point = result.Point,
                Progress = progress, KeepsLine = SectorMode && _samples.Count > 0,
            };
        }

        /// <summary>
        /// The player sees the lap that will be raced and not first in the race (OI-32): from the last sample to where the line crossed
        /// the gate at the start, at the pace of the last 10 m. Only a picture: the compiler closes the lap itself.
        /// </summary>
        private void Close(DrawingTrim trim)
        {
            if (trim.Tail.Count > 0) return;
            var last = _samples[_samples.Count - 1];
            var gate = trim.LeadIn[trim.LeadIn.Count - 1].Point;
            int from = _samples.Count - 1;
            while (from > 0 && DrawingSectors.Distance(_samples[from].Point, last.Point) < 10) from--;
            double pace = DrawingSectors.Distance(_samples[from].Point, last.Point) / Math.Max(1, last.Time - _samples[from].Time);
            Closing = new DrawSample(gate, last.Time + DrawingSectors.Distance(last.Point, gate) / Math.Max(.004, pace));
            _shown = new DrawSample[_samples.Count + 1];
            _samples.CopyTo(_shown);
            _shown[_samples.Count] = Closing.Value;
            Dirty = true;
        }

        private bool Backwards(double progress) => progress <= -BackwardShare * _course.Track.Length;

        /// <summary>Selects the sector in which a line of this course distance ends. Call after <see cref="Measure"/>.</summary>
        public int SectorFor(double progress) =>
            SectorIndex = Math.Min(DrawingSectors.At(_sectors, progress).Index, _sectorStarts.Count - 1);

        /// <summary>Redraws from the start of a sector that was reached. False, and no change, when that is not possible now.</summary>
        public bool RestartSector(int index)
        {
            if (!SectorMode || Pointer.HasValue || index < 0 || index >= _sectorStarts.Count) return false;
            Overview = false;
            SectorIndex = index;
            Truncate(index == 0 ? 0 : _sectorStarts[index] + 1);
            _preserved = _samples.Count;
            _strokeStarts.Clear();
            _sectorStarts.RemoveRange(index + 1, _sectorStarts.Count - index - 1);
            Preview = null;
            Changed();
            return true;
        }

        /// <summary>Takes back the last touch of this sector. Restart means it was the first: call RestartSector.</summary>
        public UndoResult Undo()
        {
            if (!SectorMode || Pointer.HasValue || _strokeStarts.Count == 0) return UndoResult.None;
            int start = _strokeStarts[_strokeStarts.Count - 1];
            _strokeStarts.RemoveAt(_strokeStarts.Count - 1);
            if (start == 0) return UndoResult.Restart;
            Truncate(Math.Max(start, _preserved));
            Changed();
            return UndoResult.Continue;
        }

        /// <summary>
        /// The stroke was interrupted: a cancelled touch, a call or a rotated screen. A continuing touch gets the line back that
        /// it had cut; a new lap is cleared.
        /// </summary>
        public CancelResult Cancel()
        {
            if (!Pointer.HasValue) return CancelResult.None;
            Pointer = null;
            Revision++;
            if (_beforeTouch.HasValue)
            {
                var (first, tail, starts) = _beforeTouch.Value;
                Truncate(first);
                _samples.AddRange(tail);
                _strokeStarts.Clear();
                _strokeStarts.AddRange(starts);
                _beforeTouch = null;
                Dirty = true;
                return CancelResult.Restored;
            }
            _samples.Clear();
            Dirty = false;
            return CancelResult.Cleared;
        }

        /// <summary>The planning panel's view of the sectors, or null when there is nothing to show.</summary>
        public SectorView? View(bool drawing)
        {
            if (!SectorMode || !(drawing || _samples.Count > 0)) return null;
            bool resting = _samples.Count > 0 && !Pointer.HasValue;
            return new SectorView(SectorIndex, _sectors.Length, Overview, resting, resting && _strokeStarts.Count > 0);
        }
    }
}
