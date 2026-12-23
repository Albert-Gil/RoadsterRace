using System.Collections.Generic;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Runtime.Effects;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Vehicles;

namespace RoadsterRace.Runtime.App
{
    /// <summary>U3.1.5: draws a played race on a loaded circuit: every car at the session's pose for this frame, the player's line, and the sounds.</summary>
    public sealed class RaceView
    {
        private readonly IReadOnlyList<VehicleView> _cars;
        private readonly RouteLine _route;
        private readonly GroundMarks _marks;
        private readonly ReplayAudio _audio;
        private RaceSession _session;

        public RaceView(IReadOnlyList<VehicleView> cars, RouteLine route, GroundMarks marks, ReplayAudio audio)
        {
            _cars = cars;
            _route = route;
            _marks = marks;
            _audio = audio;
        }

        /// <summary>Call once per frame, after the session has advanced; null while there is no race. It allocates nothing.</summary>
        public void Present(RaceSession session, Course course)
        {
            if (session != _session)
            {
                if (_session != null) _session.Happened -= Sound;
                _session = session;
                if (session != null) session.Happened += Sound;
                for (int i = 0; i < _cars.Count; i++)
                {
                    _cars[i].Rest();
                    _cars[i].Show(session != null && i < session.Race.Cars.Count);
                }
                _route.Show(session?.Plan.Routes[0]);
                _marks.Flush();
                _audio.Motor(0);
            }
            if (session == null) return;
            for (int i = 0; i < session.Race.Cars.Count; i++)
            {
                var pose = session.Pose(i);
                var motion = CarMotion.Of(session.Race.Cars[i].State);
                // Newport is flat: its cars are placed as in the replay. Only terrain needs the tyre fit.
                if (course.Tahoe) _cars[i].Present(pose,course,session.Plan.Queries,motion);
                else _cars[i].Present(pose,course,i,0,motion);
                if (i == 0) _audio.Motor(session.Phase == RacePhase.Racing ? pose.Speed : 0);
            }
            _marks.Flush();
        }

        // The player's own Thrust and Hop, when the car really fires them and not when the pad is touched.
        private void Sound(PlayerEvent happened)
        {
            if (happened.Player != 0) return;
            if (happened.Event.Type == "thrust") _audio.Press(Control.Thrust);
            else if (happened.Event.Type == "hop") _audio.Press(Control.Hop);
        }
    }
}
