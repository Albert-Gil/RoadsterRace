using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Progression;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.TimeTrial;
using RoadsterRace.Game.Tournaments;
using RoadsterRace.Game.Tutorial;
using RoadsterRace.Runtime.Diagnostics;
using UnityEngine;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.App
{
    /// <summary>
    /// U3.1.3: keeps the race and the phase machine together. A race is built on the worker while the screen that asked for it
    /// stays; then Countdown, Racing and Results follow the session, and Paused stops it. The touches reach the race through the pads
    /// of each seat (U3.1.5). It also does what belongs to the mode of the race (U3.3.7): the tutorial's freeze, the best lap with its
    /// ghost, and the round of a tournament. Nothing is written while anybody races.
    /// </summary>
    public sealed class RaceRunner : IDisposable
    {
        private readonly PhaseMachine _flow;
        private RaceWorker _worker;
        private Task<RaceSession> _next;
        private Task _bestLap;
        private CancellationTokenSource _cancel;
        private readonly RacePads[] _pads = new RacePads[Seats.Most];
        private readonly Func<bool> _ghost;
        private readonly MedalStore _medals;
        private Difficulty? _difficulty;

        /// <summary>The first player's Thrust and Hop. The screen that shows a race places them.</summary>
        public RacePads Pads => _pads[0];
        /// <summary>The pads of any seat. Only those of the people in the race take touches.</summary>
        public RacePads PadsOf(int seat) => _pads[seat];
        /// <summary>The best laps of Time Trial.</summary>
        public LapStore Laps { get; }
        /// <summary>The tournament that is stored or played. While one is active, every race that ends is its round.</summary>
        public TournamentDesk Tour { get; }
        /// <summary>The mode of the current race, or of the one that is being built.</summary>
        public GameMode Mode { get; private set; }
        /// <summary>The recorder and the ghost of a Time Trial; null in other races.</summary>
        public TimeTrialRun Trial { get; private set; }
        /// <summary>The medals that the people in this race earn.</summary>
        public RaceMedals Medals { get; private set; }
        /// <summary>The prompts of a tutorial race; null in other races.</summary>
        public TutorialRun Lesson { get; private set; }
        /// <summary>The current race, also while it is paused and behind its results; otherwise null.</summary>
        public RaceSession Session { get; private set; }
        /// <summary>A race is being built.</summary>
        public bool Preparing => _next != null;

        // Started with the first drawing or race, so that opening the app does not pay for it.
        private RaceWorker Worker => _worker ??= new RaceWorker();

        /// <param name="ghost">Whether the player wants to see the ghost; asked when a Time Trial begins.</param>
        public RaceRunner(PhaseMachine flow, LapStore laps, TournamentDesk tour, MedalStore medals, Func<bool> ghost)
        {
            for (int i = 0; i < _pads.Length; i++) _pads[i] = new RacePads();
            Laps = laps;
            Tour = tour;
            _medals = medals;
            _ghost = ghost;
            _flow = flow;
            _flow.Changed += Follow;
        }

        public void Dispose()
        {
            _flow.Changed -= Follow;
            Cancel();
            _worker?.Dispose();
        }

        /// <summary>Checks a drawn line off the main thread. Do not change the list before the task ends.</summary>
        public Task<RouteResult> Compile(TrackDefinition track, IReadOnlyList<DrawSample> line) => Worker.Compile(track,line);

        /// <summary>Builds a race that nobody plays: the warm-up (UiHost.Rehearse). The phases do not follow it.</summary>
        public Task<RaceSession> Rehearse(RaceSetup setup) => Worker.Prepare(setup);

        /// <summary>The player left racing: lets go of the last circuit.</summary>
        public void Forget() => _worker?.Forget();

        /// <summary>Builds a race; its countdown begins when it is ready. Leaving the current screen cancels it.</summary>
        /// <param name="setup">For a tournament, the race of its round.</param>
        public bool Start(RaceSetup setup, GameMode mode = GameMode.SoloRace)
        {
            if (!Begin(cancel => Worker.Prepare(setup,cancel))) return false;
            Mode = mode;
            _difficulty = setup.Rivals > 0 ? setup.Difficulty : (Difficulty?)null;
            // The ghost of the first lap must be there when the race begins.
            if (mode == GameMode.TimeTrial) _bestLap = Laps.Load(LapRecord.KeyOf(setup.Track));
            return true;
        }

        /// <summary>The same race again with the same lines, from Pause or the results. A round that is counted has none.</summary>
        public bool Restart()
        {
            var plan = Session?.Plan;
            return plan != null && (Tour.Active == null || Tour.Active.Round == Tour.Round) && Begin(cancel => Worker.Restart(plan,cancel));
        }

        private bool Begin(Func<CancellationToken, Task<RaceSession>> build)
        {
            if (Preparing || !_flow.CanGo(GamePhase.Countdown)) return false;
            _bestLap = null;
            _cancel = new CancellationTokenSource();
            _next = build(_cancel.Token);
            return true;
        }

        /// <summary>Also for an interruption of the app. False when no race is running.</summary>
        public bool Pause() => _flow.Current is GamePhase.Countdown or GamePhase.Racing or GamePhase.Coaching && _flow.Go(GamePhase.Paused);

        /// <summary>Continues the paused race after a new countdown.</summary>
        public bool Resume() => _flow.Current == GamePhase.Paused && _flow.Go(GamePhase.Countdown);

        /// <summary>A person's press, for the next tick. While the tutorial has frozen the race, only the ability it asks for counts.</summary>
        public bool Press(int seat, Ability ability)
        {
            if (Session == null) return false;
            if (Lesson == null) return Session.Press(seat,ability);
            if (seat != 0 || !Lesson.Press(ability)) return false;
            if (_flow.Current == GamePhase.Coaching) _flow.Go(GamePhase.Racing);
            return true;
        }

        /// <summary>
        /// Every touch while a race may be on screen. A pad touched in the countdown is held, but only a new touch after it counts. A
        /// touch belongs to one pad of one seat until it is lifted.
        /// </summary>
        public void Receive(int id, Phase phase, Vector2 position)
        {
            if (Session == null || !(_flow.Current is GamePhase.Countdown or GamePhase.Racing or GamePhase.Coaching)) return;
            int people = Session.Plan.Humans;
            if (phase == Phase.Began)
                for (int seat = 0; seat < people; seat++) if (_pads[seat].Owns(id)) return;
            for (int seat = 0; seat < people; seat++)
            {
                if (!_pads[seat].Receive(id,phase,position,out var ability)) continue;
                Press(seat,ability);
                return;
            }
        }

        /// <summary>Call once per frame.</summary>
        public void Update(double seconds)
        {
            if (Preparing)
            {
                if (_next.IsCompleted && (_bestLap == null || _bestLap.IsCompleted)) Ready();
                return;
            }
            if (Session == null || _flow.Current != GamePhase.Countdown && _flow.Current != GamePhase.Racing) return;
            Session.Advance(seconds);
            if (_flow.Current == GamePhase.Countdown && Session.Phase != RacePhase.Countdown) _flow.Go(GamePhase.Racing);
            if (_flow.Current == GamePhase.Racing && Session.Held) _flow.Go(GamePhase.Coaching);
            if (_flow.Current != GamePhase.Racing || Session.Phase != RacePhase.Results) return;
            // In the frame of the finish, before anything else can happen to the app: a round that is not stored is raced again.
            if (Tour.Active != null) Tour.Commit(Session);
            _flow.Go(GamePhase.Results);
        }

        private void Ready()
        {
            var next = _next;
            Cancel();
            if (next.IsFaulted)
            {
                Debug.LogException(next.Exception.InnerException);
                _flow.Go(GamePhase.Error);
                return;
            }
            DiagnosticsRecorder.Note("takes over the built race");
            Session = next.Result;
            Trial = Mode == GameMode.TimeTrial ? new TimeTrialRun(Session,Laps,_ghost()) : null;
            Medals = new RaceMedals(Session,_medals,Mode,_difficulty);
            Lesson = Mode == GameMode.Tutorial ? new TutorialRun(Session) : null;
            _flow.Go(GamePhase.Countdown);
        }

        private void Cancel()
        {
            _cancel?.Cancel();
            _cancel = null;
            _next = null;
        }

        private void Follow(GamePhase from, GamePhase to)
        {
            Cancel();
            if (to != GamePhase.Racing) foreach (var pads in _pads) pads.CancelAll();
            // A pause, also one because the app was left, or the finish. Without a new best lap or medal they do nothing.
            if (from == GamePhase.Racing)
            {
                Trial?.Save();
                Medals?.Save();
            }
            switch (to)
            {
                case GamePhase.Paused:
                    Session?.Pause();
                    break;
                case GamePhase.Countdown:
                    // Does nothing for a race that has just been built.
                    Session?.Resume();
                    break;
                case GamePhase.Welcome:
                case GamePhase.Setup:
                case GamePhase.Drawing:
                case GamePhase.Ready:
                case GamePhase.TourIntro:
                case GamePhase.TutorialIntro:
                case GamePhase.Error:
                    Session = null;
                    Trial = null;
                    Medals = null;
                    Lesson = null;
                    break;
            }
        }
    }
}
