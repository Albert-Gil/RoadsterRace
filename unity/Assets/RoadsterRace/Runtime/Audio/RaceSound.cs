using System;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;

namespace RoadsterRace.Runtime.Sounds
{
    /// <summary>
    /// U3.2.3: what a race sounds like. Each event of the session gives its cue once, however many ticks a frame runs; the
    /// countdown, the start and a recharged Thrust have cues of their own, and the cars set the driving sounds.
    /// </summary>
    public sealed class RaceSound
    {
        private readonly GameSound _sound;
        private readonly bool[] _recharging = new bool[LocalRace.MaxSeats];
        private RaceSession _session;
        private RacePhase _phase;
        private int _beat;

        public RaceSound(GameSound sound) => _sound = sound;

        /// <summary>Call once per frame, after the session has advanced; null while there is no race. It allocates nothing.</summary>
        public void Present(RaceSession session)
        {
            if (session != _session)
            {
                if (_session != null) _session.Happened -= Hear;
                _session = session;
                if (session != null) session.Happened += Hear;
                Array.Clear(_recharging, 0, _recharging.Length);
                _phase = RacePhase.Countdown;
                _beat = 0;
            }
            if (session == null) return;
            var before = _phase;
            _phase = session.Phase;
            int beat = session.CountdownSeconds;
            if (beat != _beat && beat > 0) _sound.Cue(SoundCue.Countdown);
            _beat = beat;
            if (before == RacePhase.Countdown && _phase == RacePhase.Racing) _sound.Cue(SoundCue.Start);
            if (_phase == RacePhase.Racing) Drive(session);
            else _sound.Drive(false, 0, 0, 0, false, false);
        }

        private void Drive(RaceSession session)
        {
            double speed = 0, slip = 0, sand = 0;
            var cars = session.Race.Cars;
            for (int i = 0; i < cars.Count; i++)
            {
                var car = cars[i].State;
                if (car.Finished) continue;
                speed = Math.Max(speed, car.Speed);
                if (car.Drifting) slip = Math.Max(slip, Math.Min(1, Math.Max(.1, Math.Abs(car.SlipAngle) * 2)));
                sand = Math.Max(sand, car.SandAmount);
                if (!_recharging[i] || car.Time < car.ThrustReadyAt) continue;
                _recharging[i] = false;
                _sound.Cue(SoundCue.Ready);
            }
            string surface = session.Plan.Track.Surface;
            _sound.Drive(true, (float)speed, (float)slip, (float)sand, surface != null, surface == "packed-snow");
        }

        private void Hear(PlayerEvent happened)
        {
            if (happened.Event.Type == "thrust") _recharging[happened.Player] = true;
            _sound.Cue(SoundCues.For(happened.Event.Type), happened.Event.Intensity);
        }
    }
}
