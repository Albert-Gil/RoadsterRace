using System;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;

namespace RoadsterRace.Game.Tutorial
{
    /// <summary>What the player has tried so far.</summary>
    public struct TutorialProgress
    {
        /// <summary>The race time at which the prompted ability was used; null until then.</summary>
        public double? ThrustAt, HopAt;
        /// <summary>The ability that the frozen race waits for.</summary>
        public Ability? Awaiting;

        /// <summary>Records the ability that was prompted. False, and no change, for another one.</summary>
        public bool Answer(Ability ability, double time)
        {
            if (Awaiting != ability) return false;
            if (ability == Ability.Thrust) ThrustAt = time;
            else HopAt = time;
            Awaiting = null;
            return true;
        }
    }

    /// <summary>
    /// U3.3.3: the guided lap of src/app/tutorial.ts. The race freezes twice, so that the player can try Thrust and then Hop. It
    /// has one car and one lap of Newport and stores nothing: no record, medal or tournament. The player's own circuit and laps
    /// stay as they are, because the race is set up from <see cref="Race"/> and not from the preferences.
    /// </summary>
    public sealed class TutorialRun
    {
        public const string Circuit = "coastal-launch";
        public const int Laps = 1;

        /// <summary>
        /// Seconds: the earliest Thrust prompt, the wait between using Thrust and the Hop prompt, and the wait after which gentler
        /// bends will do. A prompt also needs 12 m/s, or 90% of a slower drawn pace.
        /// </summary>
        public const double ThrustAfter = 1.5, HopGap = 3, RelaxAfter = 3, MinSpeed = 12, MinPaceShare = .9;
        /// <summary>The look ahead is the larger of 20 m and 1.25 s. The line there may ask for this share of the turning rate in flight.</summary>
        public const double MinLookAhead = 20, LookAheadSeconds = 1.25, TurnShare = .5, RelaxedTurnShare = 1.5;

        private readonly RaceSession _session;
        private TutorialProgress _progress;

        public TutorialProgress Progress => _progress;
        /// <summary>The ability to press now; null while the race runs.</summary>
        public Ability? Awaiting => _progress.Awaiting;

        /// <summary>Create it before the race starts; every race, also a restarted one, has its own.</summary>
        public TutorialRun(RaceSession session)
        {
            _session = session;
            session.Stepped += Check;
        }

        public static RaceSetup Race(TrackDefinition track, CompiledRoute line) => new RaceSetup(track, line) { Laps = Laps };

        /// <summary>
        /// The player's pads. While the race is frozen only the prompted ability works: it releases the race and acts at once.
        /// </summary>
        public bool Press(Ability ability)
        {
            if (!_session.Held) return _session.Press(0, ability);
            if (_session.Phase != RacePhase.Racing || !_progress.Answer(ability, _session.Race.Cars[0].State.Time)) return false;
            return _session.Release(0, ability);
        }

        // After every tick, not every frame: the race freezes in the same place at any frame rate.
        private void Check(RaceSession session)
        {
            var car = session.Race.Cars[0];
            if (Due(_progress, car.State, car.Route) is Ability ability && session.Hold()) _progress.Awaiting = ability;
        }

        /// <summary>The ability to prompt now, if any: the car must be moving on the ground, with the ability ready and an easy stretch ahead.</summary>
        public static Ability? Due(in TutorialProgress progress, RaceState s, CompiledRoute route)
        {
            if (progress.Awaiting.HasValue || progress.HopAt.HasValue && progress.ThrustAt.HasValue) return null;
            if (s.Finished || s.Movement != "grounded" || s.Time < s.RecoveringUntil || s.RecoveryWaiting) return null;
            // A slow corner of a fast line is no place for a prompt; a slowly drawn line still gets one.
            if (s.Speed < Math.Min(MinSpeed, MinPaceShare * RouteSampler.Sample(route, s.Distance).DesiredSpeed)) return null;
            bool thrust = !progress.ThrustAt.HasValue;
            double earliest = thrust ? ThrustAfter : progress.ThrustAt.Value + HopGap;
            if (s.Time < earliest || s.Time < (thrust ? s.ThrustReadyAt : s.HopReadyAt)) return null;
            return StraightAhead(route, s.Distance, s.Speed, s.Time >= earliest + RelaxAfter ? RelaxedTurnShare : TurnShare) ? thrust ? Ability.Thrust : Ability.Hop : (Ability?)null;
        }

        /// <summary>True when the line ahead turns so little that an ability there does not carry the car wide.</summary>
        public static bool StraightAhead(CompiledRoute route, double distance, double speed, double share = TurnShare)
        {
            double span = Math.Max(MinLookAhead, speed * LookAheadSeconds), limit = share * VehicleRules.FlightTurnRate / Math.Max(speed, 1);
            for (double d = 0; d <= span; d += 2)
                if (RouteSampler.Sample(route, distance + d).Curvature > limit) return false;
            return true;
        }
    }
}
