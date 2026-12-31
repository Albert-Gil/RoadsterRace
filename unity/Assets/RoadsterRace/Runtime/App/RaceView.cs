using System.Collections.Generic;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Game.TimeTrial;
using RoadsterRace.Runtime.Effects;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Vehicles;
using UnityEngine;

namespace RoadsterRace.Runtime.App
{
    /// <summary>
    /// U3.1.5: draws a played race on a loaded circuit: every car at the session's pose for this frame, the line of a player who races alone on the phone, the effects and,
    /// in a Time Trial, the ghost (U3.3.7).
    /// </summary>
    public sealed class RaceView
    {
        private readonly IReadOnlyList<VehicleView> _cars;
        private readonly RouteLine _route;
        private readonly RaceEffects _effects;
        private readonly GhostCar _ghost;
        private RaceSession _session;
        private float _seconds;

        public RaceView(IReadOnlyList<VehicleView> cars, RouteLine route, RaceEffects effects, GhostCar ghost)
        {
            _cars = cars;
            _route = route;
            _effects = effects;
            _ghost = ghost;
        }

        /// <summary>Call once per frame, after the session has advanced; null while there is no race. It allocates nothing.</summary>
        /// <param name="trial">The Time Trial of this session, if it is one.</param>
        /// <param name="rehearsal">Shows a ghost beside the first car, so that its shader is ready before a race.</param>
        public void Present(RaceSession session, Course course, TimeTrialRun trial = null, bool rehearsal = false)
        {
            if (session != _session)
            {
                if (_session != null) _session.Happened -= Splash;
                _session = session;
                if (session != null) session.Happened += Splash;
                for (int i = 0; i < _cars.Count; i++)
                {
                    _cars[i].Rest();
                    _cars[i].Show(session != null && i < session.Race.Cars.Count);
                }
                // As on the web, several people see no line, also not that of player 1 (U3.3.22).
                _route.Show(session != null && session.Plan.Humans == 1 ? session.Plan.Routes[0] : null);
                _effects.Clear();
                _effects.Flush();
                _seconds = 0;
            }
            // As on the web: from the first tick to the finish, also while the race is paused.
            ReplayFrame best = default;
            bool ghost = trial != null && session != null && session.Tick > 0 && session.Phase != RacePhase.Results && trial.Ghost(out best);
            if (rehearsal && session != null)
            {
                var beside = session.Pose(0);
                best = new ReplayFrame { X = beside.X+4,Y = beside.Y,Z = beside.Z,Heading = beside.Heading };
                ghost = true;
            }
            _ghost.Present(ghost,best,course.Tahoe ? session?.Plan.Queries : null);
            if (session == null) return;
            // A pause holds the effects. After the finish the race clock stops, but the last vapour still has to clear.
            _seconds = session.Phase == RacePhase.Results ? _seconds+Time.deltaTime : session.Tick/60f;
            _effects.Begin(_seconds);
            for (int i = 0; i < session.Race.Cars.Count; i++)
            {
                var pose = session.Pose(i);
                var state = session.Race.Cars[i].State;
                var motion = CarMotion.Of(state,_seconds);
                // A car that waits to be put back on the road is not there, for the other cars and for the eye. Nor is one that has crossed
                // the line for the last time, the player's own too (OI-31, Q285).
                bool there = !state.Finished && !state.RecoveryWaiting && state.Time >= state.RecoveringUntil;
                if (there != _cars[i].Shown) _cars[i].Show(there);
                if (course.Raised) motion = motion.On(session.Plan.Queries,session.Plan.Track,state,course.water);
                // A flat, ramped or stacked road gives the car its height. Only terrain needs the tyre fit.
                if (course.Tahoe) _cars[i].Present(pose,course,session.Plan.Queries,motion);
                else _cars[i].Present(pose,course,i,0,motion);
            }
            _effects.Flush();
        }

        private void Splash(PlayerEvent happened)
        {
            if (happened.Event.Type != "splash" || !happened.Event.Point.HasValue) return;
            var p = happened.Event.Point.Value;
            _effects.Splash(happened.Player,new Vector3((float)p.X,0,(float)p.Z));
        }
    }
}
