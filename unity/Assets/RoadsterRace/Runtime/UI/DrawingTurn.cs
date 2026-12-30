using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Cameras;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Runtime.App;
using UnityEngine;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.UI
{
    /// <summary>
    /// One driver's turn at the line (src/drawing/input.ts and session.ts on the web): one finger draws, every other touch is
    /// ignored; the lap is compiled on the worker and becomes the preview. The rules are in <see cref="DrawingSession"/>.
    /// </summary>
    public sealed class DrawingTurn
    {
        public const string ChooseFirst = "Choose Sectors or Whole lap first.", MissedBox = "Start inside the outlined box by the finish line.", MissedEnd = "Touch the glowing end of your line to continue.",
            Restored = "Your saved drawing is back. Touch the glowing end to continue.", Interrupted = "That drawing was interrupted. Start a fresh lap at the start line.";

        private readonly RaceCircuit _circuit;
        private readonly RaceRunner _race;
        private readonly Func<bool> _calm;
        private readonly List<(int Sample, double X, double Y)> _near = new List<(int, double, double)>();
        private CompileRequest _request;
        private Task<RouteResult> _reply;
        private IReadOnlyList<DrawSample> _example;
        private double _progress;
        private static int _turns;

        public DrawingSession Session { get; private set; }
        /// <summary>The line to show on the course: what the finger drew, or the example.</summary>
        public IReadOnlyList<DrawSample> Line => _example ?? Session.Shown;
        /// <summary>The accepted line, or null.</summary>
        public CompiledRoute Route { get; private set; }
        /// <summary>What the player has to know: why a line failed, or what will happen on it. Null for nothing.</summary>
        public string Message { get; private set; }
        /// <summary>Where a line failed.</summary>
        public TrackPoint? Fault { get; private set; }
        public IReadOnlyList<RampWarning> Ramps { get; private set; } = Array.Empty<RampWarning>();
        /// <summary>A finished lap is being checked.</summary>
        public bool Checking => _reply != null;
        /// <summary>The message or the sectors changed.</summary>
        public event Action Changed;
        public event Action Accepted;
        /// <summary>The compiler itself failed; that is an error of the app and not of the line.</summary>
        public event Action<Exception> Failed;

        public DrawingTurn(RaceCircuit circuit, RaceRunner race, int sectors, Func<bool> calm)
        {
            _circuit = circuit;
            _race = race;
            _calm = calm;
            Session = new DrawingSession(circuit.Drawing,sectors,_turns++);
            Whole();
        }

        private void Whole() => _circuit.Camera.Show(null,true,_calm());
        private void Tell(string message)
        {
            Message = message;
            if (message != null) ScreenReader.Say(message);
            Changed?.Invoke();
        }

        /// <summary>The picture was fitted to another screen: show the same part of the course again.</summary>
        public void Reframed()
        {
            if (Route != null || !Session.SectorMode || Session.Overview) Whole();
            else if (Session.Samples.Count == 0) First(false);
            else Next(Session.Measure(),false);
        }

        private void First(bool glide) =>
            _circuit.Camera.Show(DrawingFocus.Start(Session,_circuit.Drawing,_circuit.Camera.View.Frame,_circuit.Camera.Surface),glide,_calm());

        private void Next(double covered, bool glide = true)
        {
            if (!Session.SectorMode || Session.Samples.Count == 0) return;
            Session.SectorFor(covered);
            _circuit.Camera.Show(DrawingFocus.Continue(Session,_circuit.Drawing,_circuit.Camera.View.Frame,_circuit.Camera.Surface,covered),glide,_calm());
        }

        /// <summary>A touch beside the controls. <paramref name="points"/> is its place in points from the bottom left.</summary>
        public void Receive(int id, Phase phase, double seconds, Vector2 position, Vector2 points)
        {
            double time = seconds*1000;
            var samples = Session.Samples;
            if (phase == Phase.Began)
            {
                if (Session.Pointer.HasValue || Route != null || Checking && _request == null) return;
                if (Session.Overview) { Tell(ChooseFirst); return; }
                var point = _circuit.Camera.Ground(position);
                bool begun;
                if (Session.CanContinue)
                {
                    _near.Clear();
                    foreach (int i in Session.ContinueCandidates())
                    {
                        var (x,y) = _circuit.Camera.Project(samples[i].Point);
                        _near.Add((i,x,y));
                    }
                    int? sample = DrawingSectors.Grab(_near,points.x,points.y,DrawingSettings.ContinueRadius);
                    begun = sample.HasValue;
                    if (begun) Session.ContinueFrom(sample.Value,id,time,point);
                    else Tell(MissedEnd);
                }
                else
                {
                    begun = point.HasValue && Session.Begin(id,point.Value,time);
                    if (!begun) Tell(MissedBox);
                }
                if (!begun) return;
                Fault = null;
                Tell(null);
                return;
            }
            if (Session.Pointer != id) return;
            if (phase == Phase.Canceled) { Cancel(); return; }
            if (phase != Phase.Moved && phase != Phase.Ended) return;
            var at = _circuit.Camera.Ground(position,samples.Count > 0 ? samples[samples.Count-1].Point : (TrackPoint?)null);
            if (phase == Phase.Moved)
            {
                if (at.HasValue) Session.Add(at.Value,time);
                return;
            }
            var end = Session.End(id,at,time);
            _progress = end.Progress;
            if (end.Request != null)
            {
                _request = end.Request;
                _reply = _race.Compile(_circuit.Track,end.Request.Samples);
            }
            else Next(end.Progress);
            Tell(end.Message);
        }

        /// <summary>The stroke was interrupted: another page, a call or a rotated phone.</summary>
        public void Cancel()
        {
            var result = Session.Cancel();
            if (result != CancelResult.None) Tell(result == CancelResult.Restored ? Restored : Interrupted);
        }

        /// <summary>The app draws the lap, as in the web's tutorial. The player races it like a line of his own.</summary>
        public void Example()
        {
            if (Route != null || Checking) return;
            Session.Cancel();
            _request = null;
            _example = _circuit.Example;
            _reply = _race.Compile(_circuit.Track,_example);
            Tell(null);
        }

        private void Show(CompiledRoute route)
        {
            Route = route;
            Ramps = RampWarnings.Find(Route,_circuit.Track);
            Whole();
            Tell(Notes(Route,Ramps));
            Accepted?.Invoke();
        }

        /// <summary>Call once per frame.</summary>
        public void Update()
        {
            if (_reply == null || !_reply.IsCompleted) return;
            var reply = _reply;
            _reply = null;
            if (reply.IsFaulted) { Failed?.Invoke(reply.Exception.InnerException); return; }
            if (_request == null) { Show(reply.Result.Route); return; }
            var outcome = Session.Accept(_request,reply.Result,_progress);
            switch (outcome.Kind)
            {
                case CompileOutcomeKind.Preview:
                    Show(outcome.Route);
                    break;
                case CompileOutcomeKind.Sector:
                    Next(outcome.Progress);
                    Tell(outcome.Message);
                    break;
                case CompileOutcomeKind.Error:
                    Fault = outcome.Point;
                    if (outcome.KeepsLine) Next(Session.Measure());
                    Tell(outcome.Message);
                    break;
            }
        }

        /// <summary>showPreview in src/main.ts. Nothing in it blocks the race.</summary>
        public static string Notes(CompiledRoute route, IReadOnlyList<RampWarning> ramps)
        {
            var notes = new List<string>();
            int walls = route.Hazards?.Count ?? 0, jumps = 0, hops = 0;
            foreach (var ramp in ramps) if (ramp.Hop) hops++; else jumps++;
            if (walls > 0) notes.Add("Your line hits a wall or leaves the road in " + (walls == 1 ? "one place" : walls + " places") + ". The car will crash there and restart just past it.");
            if (jumps > 0) notes.Add((jumps == 1 ? "One ramp" : jumps + " ramps") + " may need more speed: draw faster before the ringed " + (jumps == 1 ? "ramp" : "ramps") + " or the car can fall short into the water.");
            if (hops > 0) notes.Add("The support-ship shortcut needs a faster line: draw faster up to the ringed Hop, then press Hop just before the edge.");
            return notes.Count > 0 ? string.Join(" ",notes) : null;
        }

        // ---- Sectors

        public SectorView? Sectors => Session.View(true);

        public void StartSectors() => Redraw(0);
        public void ChooseWhole()
        {
            if (Session.ChooseWhole()) Whole();
            Tell(null);
        }

        /// <summary>From the start of a sector again; also from the preview.</summary>
        public bool Redraw(int sector)
        {
            if (!Session.RestartSector(sector)) return false;
            Route = null;
            Fault = null;
            if (sector == 0) First(true); else Next(Session.Measure());
            Tell(null);
            return true;
        }

        public bool Undo()
        {
            var undone = Session.Undo();
            if (undone == UndoResult.None) return false;
            if (undone == UndoResult.Restart) return Redraw(0);
            Route = null;
            Fault = null;
            Next(Session.Measure());
            Tell(null);
            return true;
        }
    }
}
