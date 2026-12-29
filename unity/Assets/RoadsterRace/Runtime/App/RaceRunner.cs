using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime.Diagnostics;
using UnityEngine;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.App
{
    /// <summary>
    /// U3.1.3: keeps the race and the phase machine together. A race is built on the worker while the screen that asked for it
    /// stays; then Countdown, Racing and Results follow the session, and Paused stops it. The player's touches reach the race
    /// through <see cref="Pads"/> (U3.1.5).
    /// </summary>
    public sealed class RaceRunner : IDisposable
    {
        private readonly PhaseMachine _flow;
        private RaceWorker _worker;
        private Task<RaceSession> _next;
        private CancellationTokenSource _cancel;

        /// <summary>The player's Thrust and Hop. The screen that shows a race places them.</summary>
        public RacePads Pads { get; } = new RacePads();
        /// <summary>The current race, also while it is paused and behind its results; otherwise null.</summary>
        public RaceSession Session { get; private set; }
        /// <summary>A race is being built.</summary>
        public bool Preparing => _next != null;

        // Started with the first drawing or race, so that opening the app does not pay for it.
        private RaceWorker Worker => _worker ??= new RaceWorker();

        public RaceRunner(PhaseMachine flow)
        {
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
        public bool Start(RaceSetup setup) => Begin(cancel => Worker.Prepare(setup,cancel));

        /// <summary>The same race again with the same lines, from Pause or the results.</summary>
        public bool Restart()
        {
            var plan = Session?.Plan;
            return plan != null && Begin(cancel => Worker.Restart(plan,cancel));
        }

        private bool Begin(Func<CancellationToken, Task<RaceSession>> build)
        {
            if (Preparing || !_flow.CanGo(GamePhase.Countdown)) return false;
            _cancel = new CancellationTokenSource();
            _next = build(_cancel.Token);
            return true;
        }

        /// <summary>Also for an interruption of the app. False when no race is running.</summary>
        public bool Pause() => _flow.Current is GamePhase.Countdown or GamePhase.Racing or GamePhase.Coaching && _flow.Go(GamePhase.Paused);

        /// <summary>Continues the paused race after a new countdown.</summary>
        public bool Resume() => _flow.Current == GamePhase.Paused && _flow.Go(GamePhase.Countdown);

        /// <summary>A person's press, for the next tick.</summary>
        public bool Press(int seat, Ability ability) => Session != null && Session.Press(seat,ability);

        /// <summary>Every touch while a race may be on screen. A pad touched in the countdown is held, but only a new touch after it counts.</summary>
        public void Receive(int id, Phase phase, Vector2 position)
        {
            if (_flow.Current is GamePhase.Countdown or GamePhase.Racing && Pads.Receive(id,phase,position,out var ability)) Press(0,ability);
        }

        /// <summary>Call once per frame.</summary>
        public void Update(double seconds)
        {
            if (Preparing)
            {
                if (_next.IsCompleted) Ready();
                return;
            }
            if (Session == null || _flow.Current != GamePhase.Countdown && _flow.Current != GamePhase.Racing) return;
            Session.Advance(seconds);
            if (_flow.Current == GamePhase.Countdown && Session.Phase != RacePhase.Countdown) _flow.Go(GamePhase.Racing);
            if (_flow.Current == GamePhase.Racing && Session.Phase == RacePhase.Results) _flow.Go(GamePhase.Results);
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
            if (to != GamePhase.Racing) Pads.CancelAll();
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
                    break;
            }
        }
    }
}
