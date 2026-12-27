using System;
using static RoadsterRace.Game.Flow.GamePhase;

namespace RoadsterRace.Game.Flow
{
    /// <summary>
    /// U3.1.2: the phase the app is in and the only ways to change it. The web lets main.ts set any phase; the transitions
    /// here are the ones its offline screens can make. Online play (U4) is not included.
    /// </summary>
    public sealed class PhaseMachine
    {
        // From the setPhase calls in src/main.ts and the buttons of each panel. Not included: Diagnostics from a race (Settings,
        // which holds its button, opens only on Home and setup) and the changes a private duel makes.
        private static readonly GamePhase[][] Forward = Table(
            (Welcome, new[] { Setup, TutorialIntro, TourIntro, TourResume, Results, Collection, Challenges, Diagnostics }),
            (Setup, new[] { Welcome, Drawing, TourIntro, TourReplace, TourExit, Collection, Diagnostics }),
            (TutorialIntro, new[] { Welcome, Drawing }),
            (Drawing, new[] { Preview, Setup, Welcome, TourExit }),
            (Preview, new[] { Drawing, Handoff, Ready, Countdown, Setup, Welcome, TourExit }),
            (Handoff, new[] { Drawing, Welcome, TourExit }),
            (Ready, new[] { Countdown, Drawing, Setup, Welcome, TourExit }),
            (Countdown, new[] { Racing, Paused }),
            (Racing, new[] { Paused, Coaching, Results }),
            (Coaching, new[] { Racing, Paused }),
            (Paused, new[] { Countdown, Ready, Drawing, Welcome, TourExit }),
            (Results, new[] { Countdown, Ready, Drawing, Setup, Welcome, TutorialIntro, TourIntro, TourExit, Collection, Challenges }),
            (TourIntro, new[] { Drawing, TourExit }),
            (TourResume, new[] { Welcome }),
            (TourExit, new[] { Welcome }),
            (TourReplace, new[] { TourIntro, Results }),
            (Collection, new[] { Setup, Welcome, Challenges, TourExit }),
            (Challenges, new[] { Drawing, Welcome, TourIntro, TourReplace, TourExit }),
            // Not on the web, which has to be loaded again: "Try again" (PAR-038).
            (Error, new[] { Welcome }));

        // Phases with a Back action, and the phases that Back can return to.
        private static readonly GamePhase[][] Origins = Table(
            (TourExit, new[] { Setup, Drawing, Preview, Handoff, Ready, Paused, Results, TourIntro, Collection, Challenges }),
            (TourReplace, new[] { Setup, Challenges }),
            (Collection, new[] { Welcome, Setup, Results }),
            (Challenges, new[] { Welcome, Collection, Results }),
            (Diagnostics, new[] { Welcome, Setup }));

        private readonly GamePhase?[] _origin = new GamePhase?[Forward.Length];

        public GamePhase Current { get; private set; } = Welcome;
        /// <summary>Where <see cref="Back"/> goes from here; null in a phase without a Back action.</summary>
        public GamePhase? Origin => _origin[(int)Current];

        /// <summary>Raised after every change, with the phase that was left and the new one.</summary>
        public event Action<GamePhase, GamePhase> Changed;

        /// <summary>
        /// Error is always reachable, because a failure can happen anywhere, and leads only to Home, where nothing of what failed
        /// is left. A phase with a Back action returns only to the phase that opened it. Going to the current phase is not a
        /// transition.
        /// </summary>
        public bool CanGo(GamePhase next)
        {
            if (next == Current) return false;
            return next == Error || next == Origin || Array.IndexOf(Forward[(int)Current], next) >= 0;
        }

        /// <summary>Changes the phase, or returns false and changes nothing when the transition is not allowed.</summary>
        public bool Go(GamePhase next)
        {
            if (!CanGo(next)) return false;
            var from = Current;
            // Coming back from a phase opened on top keeps the older origin: results, collection, challenges, back, back.
            if (Array.IndexOf(Origins[(int)next], from) >= 0) _origin[(int)next] = from;
            Current = next;
            Changed?.Invoke(from, next);
            return true;
        }

        /// <summary>Closes the current phase and returns to the one that opened it.</summary>
        public bool Back() => Origin.HasValue && Go(Origin.Value);

        private static GamePhase[][] Table(params (GamePhase From, GamePhase[] To)[] rows)
        {
            var table = new GamePhase[Enum.GetValues(typeof(GamePhase)).Length][];
            for (int i = 0; i < table.Length; i++) table[i] = Array.Empty<GamePhase>();
            foreach (var (from, to) in rows) table[(int)from] = to;
            return table;
        }
    }
}
