using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Game.Flow;
using Xunit;
using static RoadsterRace.Game.Flow.GamePhase;

namespace RoadsterRace.Game.Tests
{
    // U3.1.2: the phase machine against the transitions the web's offline screens can make (setPhase in src/main.ts, called
    // from the buttons in src/ui/panels and the race loop).
    public sealed class PhaseMachineTests
    {
        // "from: to ...", with "< a b" for the phases that Back can return to. Every phase also goes to Error. The way from Error to
        // Welcome is not the web's, which has to be loaded again: PAR-038 asks for "Try again" (U3.2.8.b.12).
        private const string Web = @"
            Welcome: Setup TutorialIntro TourIntro TourResume Results Collection Challenges Diagnostics
            Setup: Welcome Drawing TourIntro TourReplace TourExit Collection Diagnostics
            TutorialIntro: Welcome Drawing
            Drawing: Preview Setup Welcome TourExit
            Preview: Drawing Handoff Ready Countdown Setup Welcome TourExit
            Handoff: Drawing Welcome TourExit
            Ready: Countdown Drawing Setup Welcome TourExit
            Countdown: Racing Paused
            Racing: Paused Coaching Results
            Coaching: Racing Paused
            Paused: Countdown Ready Drawing Welcome TourExit
            Results: Countdown Ready Drawing Setup Welcome TutorialIntro TourIntro TourExit Collection Challenges
            TourIntro: Drawing TourExit
            TourResume: Welcome
            TourExit: Welcome < Setup Drawing Preview Handoff Ready Paused Results TourIntro Collection Challenges
            TourReplace: TourIntro Results < Setup Challenges
            Collection: Setup Welcome Challenges TourExit < Welcome Setup Results
            Challenges: Drawing Welcome TourIntro TourReplace TourExit < Welcome Collection Results
            Diagnostics: < Welcome Setup
            Error: Welcome";

        private static readonly GamePhase[] All = Enum.GetValues<GamePhase>();
        private static readonly Dictionary<GamePhase, GamePhase[]> To = Read(0), BackTo = Read(1);

        private static Dictionary<GamePhase, GamePhase[]> Read(int part) =>
            Web.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToDictionary(
                line => Enum.Parse<GamePhase>(line.Split(':')[0]),
                line => (line.Split(':')[1] + "<").Split('<')[part].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(name => Enum.Parse<GamePhase>(name)).ToArray());

        private static PhaseMachine Walk(params GamePhase[] path)
        {
            var machine = new PhaseMachine();
            foreach (var phase in path) Assert.True(machine.Go(phase), $"{machine.Current} to {phase}");
            return machine;
        }

        [Fact]
        public void ThereAre18GamePhasesPlusDiagnosticsAndError()
        {
            Assert.Equal(20, All.Length);
            Assert.Equal(All, To.Keys.OrderBy(p => p));
            Assert.Equal(Welcome, new PhaseMachine().Current);
        }

        // Every state the app can reach (the phase, and who opened each phase with a Back action), and all 20 targets from each.
        [Fact]
        public void EveryReachableStateAllowsExactlyTheWebsTransitions()
        {
            var seen = new HashSet<string>();
            var left = new Queue<(GamePhase[] Path, Dictionary<GamePhase, GamePhase> Openers)>();
            left.Enqueue((Array.Empty<GamePhase>(), new Dictionary<GamePhase, GamePhase>()));
            var accepted = new HashSet<(GamePhase, GamePhase)>();
            int rejected = 0;
            while (left.Count > 0)
            {
                var (path, openers) = left.Dequeue();
                var from = path.Length == 0 ? Welcome : path[^1];
                if (!seen.Add(from + " " + string.Join(" ", openers.OrderBy(o => o.Key)))) continue;
                GamePhase? back = openers.TryGetValue(from, out var opener) && BackTo[from].Length > 0 ? opener : null;
                foreach (var next in All)
                {
                    var machine = Walk(path);
                    var changes = new List<(GamePhase, GamePhase)>();
                    machine.Changed += (a, b) => changes.Add((a, b));
                    Assert.Equal(back, machine.Origin);
                    bool expected = next != from && (next == Error || next == back || To[from].Contains(next));
                    string step = $"{string.Join(", ", path)} then {next}";
                    Assert.True(expected == machine.CanGo(next), step);
                    Assert.True(expected == machine.Go(next), step);
                    Assert.Equal(expected ? next : from, machine.Current);
                    Assert.Equal(expected ? new[] { (from, next) } : Array.Empty<(GamePhase, GamePhase)>(), changes);
                    if (!expected) { rejected++; continue; }
                    accepted.Add((from, next));
                    var opened = new Dictionary<GamePhase, GamePhase>(openers);
                    if (BackTo[next].Contains(from)) opened[next] = from;
                    left.Enqueue((path.Append(next).ToArray(), opened));
                }
            }
            // Nothing in the table is unreachable, so every row was tested in both directions.
            var listed = All.SelectMany(from => To[from].Concat(BackTo[from]).Select(to => (from, to)))
                .Concat(All.Where(p => p != Error).Select(p => (p, Error))).ToHashSet();
            Assert.Equal(listed.OrderBy(p => p), accepted.OrderBy(p => p));
            Assert.True(rejected > 300);
        }

        [Fact]
        public void BackReturnsToThePhaseThatOpenedThisOne()
        {
            // Mid-tournament results, Collection, Challenges, the exit question, and all the way back.
            var machine = Walk(TourIntro, Drawing, Preview, Countdown, Racing, Results, Collection, Challenges, TourExit);
            foreach (var phase in new[] { Challenges, Collection, Results })
            {
                Assert.True(machine.Back());
                Assert.Equal(phase, machine.Current);
            }
            Assert.False(machine.Back());
            Assert.Equal(Results, machine.Current);

            // The same phase opened from another place returns there, not to the earlier one.
            Assert.True(machine.Go(Welcome) && machine.Go(Collection));
            Assert.False(machine.Go(Results));
            Assert.True(machine.Back());
            Assert.Equal(Welcome, machine.Current);
        }

        [Fact]
        public void ATournamentQuestionCannotSkipTheRestOfARace()
        {
            var machine = Walk(TourIntro, Drawing, Preview, Countdown, Paused, TourExit);
            Assert.False(machine.Go(Results));
            Assert.False(machine.Go(Ready));
            Assert.True(machine.Back());
            Assert.Equal(Paused, machine.Current);
        }
    }
}
