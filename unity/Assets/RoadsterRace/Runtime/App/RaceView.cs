using System.Collections.Generic;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Runtime.Effects;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Vehicles;
using UnityEngine;

namespace RoadsterRace.Runtime.App
{
    /// <summary>U3.1.5: draws a played race on a loaded circuit: every car at the session's pose for this frame, the player's line and the effects.</summary>
    public sealed class RaceView
    {
        private readonly IReadOnlyList<VehicleView> _cars;
        private readonly RouteLine _route;
        private readonly RaceEffects _effects;
        private RaceSession _session;
        private float _seconds;

        public RaceView(IReadOnlyList<VehicleView> cars, RouteLine route, RaceEffects effects)
        {
            _cars = cars;
            _route = route;
            _effects = effects;
        }

        /// <summary>Call once per frame, after the session has advanced; null while there is no race. It allocates nothing.</summary>
        public void Present(RaceSession session, Course course)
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
                _route.Show(session?.Plan.Routes[0]);
                _effects.Clear();
                _effects.Flush();
                _seconds = 0;
            }
            if (session == null) return;
            // A pause holds the effects. After the finish the race clock stops, but the last vapour still has to clear.
            _seconds = session.Phase == RacePhase.Results ? _seconds+Time.deltaTime : session.Tick/60f;
            _effects.Begin(_seconds);
            for (int i = 0; i < session.Race.Cars.Count; i++)
            {
                var pose = session.Pose(i);
                var state = session.Race.Cars[i].State;
                var motion = CarMotion.Of(state,_seconds);
                // A car that waits to be put back on the road is not there, for the other cars and for the eye.
                bool there = !state.RecoveryWaiting && state.Time >= state.RecoveringUntil;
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
