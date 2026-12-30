using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Rules;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.Tournaments;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// U3.3.4: the menus of every mode, reached and used as a player does. What the modes do in a race is in <see cref="ModePlayTests"/>.
    /// </summary>
    public sealed class ModeScreenPlayTests : UiPlay
    {
        private const string Solo = "Solo Race, vs 3 CPU", Friends = "Multiplayer, 2–4 players", Clock = "Time Trial, Best lap", Lesson = "Tutorial, 1 guided lap";
        private const string LongName = "WWWWWWWWWWWWWWWWWW";
        private TournamentDesk Tour => App.Race.Tour;
        private bool Has(string label) => Ui.Page.Items.Any(i => i.Label == label);
        private string[] Labels => Ui.Page.Items.Select(i => i.Label).ToArray();

        // Every test has a save folder of its own.
        private string _folder;

        [OneTimeSetUp]
        public void Prepare()
        {
            _folder = Path.Combine(Application.temporaryCachePath,"roadster-screens-" + Guid.NewGuid().ToString("N"));
            Forget();
        }

        [TearDown]
        public void Forget() => BootstrapInfo.Saves = new SaveFolder(Path.Combine(_folder,Guid.NewGuid().ToString("N")));

        [OneTimeTearDown]
        public void Finish()
        {
            BootstrapInfo.Saves = NoSaves.None;
            if (Directory.Exists(_folder)) Directory.Delete(_folder,true);
        }

        /// <summary>A tournament of this many races, of which some are raced: player 1 wins the first, player 2 the second, and so on.</summary>
        private void Save(GameMode mode, int people, int races, int raced)
        {
            var track = ModePlayTests.Newport.Track;
            Tour.Start(Tournament.Start(mode,Difficulty.Normal,1,people,2,Enumerable.Repeat(track.Id,races).ToArray(),CircuitVersions.Of,Ui.Settings.Race));
            int cars = Tour.Active.Drivers.Count;
            for (int race = 0; race < raced; race++)
            {
                Tour.BeginRound();
                Tour.Commit(track,Enumerable.Range(0,cars).Select(place => new Standing((race+place)%cars,1,true,60+place,place+1)).ToArray());
            }
            Tour.Leave();
        }

        // ---- Home, race setup, the garage

        [UnityTest]
        public IEnumerator EveryModeHasItsOwnSetup()
        {
            Assert.IsTrue(Has(Solo) && Has(Friends) && Has(Clock) && Has(Lesson),string.Join(" | ",Labels));
            yield return Tap(Friends);
            Assert.AreEqual((GamePhase.Setup,GameMode.Multiplayer),(App.Flow.Current,Ui.Mode));
            Assert.IsNotNull(Item("Multiplayer, Race setup"));
            Assert.IsTrue(Item("2 players").IsSelected && Item("Single race").IsSelected);
            Assert.IsFalse(Has("Normal computer rivals"),"no CPU drivers among friends");
            yield return Tap("4 players");
            Assert.AreEqual(4,Labels.Count(l => l.StartsWith("Player ") && l.EndsWith("Change driver")));

            yield return Tap("Player 3: Player 3, Solar yellow. Change driver");
            Assert.IsNotNull(Item("Garage, Player 3 · top right"));
            Assert.IsTrue(Item("Player 3, Player 3").IsSelected);
            yield return Tap("Ultraviolet paint");
            yield return Tap("Player 4, Player 4");
            Assert.IsTrue(Item("Player 4, Player 4").IsSelected && Item("Verdant green paint").IsSelected);
            yield return Tap("Crimson paint");
            CollectionAssert.AreEqual(new[] { "glacier","cobalt","ultraviolet","crimson" },Ui.Settings.Race.Drivers.Select(d => d.Paint));
            yield return Tap("Done");
            Assert.IsNotNull(Item("Player 4: Player 4, Crimson. Change driver"));

            yield return Tap("Home");
            yield return Tap(Clock);
            Assert.IsNotNull(Item("Time trial, Race setup"));
            Assert.IsFalse(Has("Single race") || Has("Normal computer rivals") || Has("2 players"));
            Assert.IsTrue(Item("Best-lap ghost").IsSelected);
            yield return Tap("Best-lap ghost");
            Assert.IsFalse(Ui.Settings.Race.Ghost || Item("Best-lap ghost").IsSelected);
            yield return Tap("Home");
            yield return Tap(Friends);
            Assert.IsTrue(Item("4 players").IsSelected,"the choice lasts until the app closes");
        }

        [UnityTest]
        public IEnumerator ATournamentHasTwoToTwelveRaces([Values] bool friends)
        {
            yield return Tap(friends ? Friends : Solo);
            yield return Tap("Tournament");
            yield return Tap("Races: Custom Tour, 3 races, first Newport Island. Change races");
            Assert.AreEqual("races",Ui.Page.Name);
            for (int i = 3; i < 12; i++)
            {
                yield return Tap("One race more");
                Assert.AreEqual((i+1).ToString(),Item("Number of races").Value());
            }
            Assert.IsFalse(Item("One race more").IsEnabled);
            Assert.AreEqual(12,Labels.Count(l => l.StartsWith("Race ") && l.EndsWith("Newport Island")));
            for (int i = 12; i > 2; i--) yield return Tap("One race fewer");
            Assert.IsFalse(Item("One race fewer").IsEnabled);
            yield return Tap("Done");
            Assert.IsTrue(Has("Races: Custom Tour, 2 races, first Newport Island. Change races"));
            yield return Tap("Start tournament");
            Assert.AreEqual(GamePhase.TourIntro,App.Flow.Current);
            Assert.AreEqual((2,friends ? 2 : 4,friends ? GameMode.Multiplayer : GameMode.SoloRace),(Tour.Active.Series.Rounds.Count,Tour.Active.Drivers.Count,Tour.Active.Mode));
        }

        /// <summary>A saved tournament is never lost by a slip: Home and race setup both ask, and the red answer keeps it.</summary>
        [UnityTest]
        public IEnumerator ASavedTournamentIsKeptUntilThePlayerDiscardsIt()
        {
            Save(GameMode.SoloRace,1,3,1);
            Ui.Repaint();
            Assert.IsTrue(Has("Saved tournament, 1 of 3 races, Player 1 leads on 10 points"),string.Join(" | ",Labels));
            int painting = Ui.Painting;
            yield return Tap("Discard tournament");
            CollectionAssert.AreEqual(new[] { "Start fresh?","This removes the saved championship and its points.","Keep it","Discard tournament" },Labels,"nothing behind the question can be used");
            yield return Tap("Keep it");
            Assert.AreEqual((GamePhase.Welcome,painting),(App.Flow.Current,Ui.Painting),"the same Home");

            yield return Tap(Solo);
            yield return Tap("Tournament");
            yield return Tap("Start tournament");
            CollectionAssert.AreEqual(new[] { "Continue the rivalry?","Resume your championship, or replace it with the new setup.","Resume tournament","Discard and start new","Back" },Labels);
            yield return Tap("Back");
            Assert.AreEqual((GamePhase.Setup,1),(App.Flow.Current,Tour.Saved.Round));
            Assert.IsTrue(Item("Tournament").IsSelected,"the choices are kept");
            yield return Tap("Start tournament");
            yield return Tap("Discard and start new");
            Assert.AreEqual((GamePhase.TourIntro,0),(App.Flow.Current,Tour.Active.Round));
        }

        [UnityTest]
        public IEnumerator HomeGoesOnWithASavedTournament([Values] bool friends)
        {
            Ui.Settings.Race.Drivers[0].Name = "Alber";
            Save(friends ? GameMode.Multiplayer : GameMode.SoloRace,friends ? 3 : 1,4,1);
            Ui.Settings.Race.Drivers[0].Name = "Somebody";
            Ui.Repaint();
            yield return Tap("Resume tournament");
            Assert.AreEqual((GamePhase.TourIntro,1),(App.Flow.Current,Tour.Round));
            Assert.AreEqual((friends ? GameMode.Multiplayer : GameMode.SoloRace,"Alber",friends ? 3 : 4),(Ui.Mode,Ui.Racers[0].Name,Ui.Racers.Length),"its own drivers");

            // It can also be thrown away.
            App.Race.Tour.Leave();
            yield return Go(GamePhase.TourExit,GamePhase.Welcome);
            yield return Tap("Discard tournament");
            yield return Tap("Discard tournament");
            Assert.IsNull(Tour.Saved);
            Assert.IsFalse(Has("Resume tournament"));
        }

        [UnityTest]
        public IEnumerator HomeSaysWhenATournamentIsTooOld()
        {
            BootstrapInfo.Saves.Write("tournament.v1.json","{\"version\":2,\"rules\":1}");
            Close();
            yield return null;
            yield return Open();
            Assert.IsTrue(Has("The game version has changed. Your previous tournament cannot resume; start a new tour."));
            var problems = new List<string>();
            yield return CheckLayout(problems);
            Report(problems);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator EveryModesMenusFitOnEveryIPhone()
        {
            var problems = new List<string>();
            foreach (var driver in Ui.Settings.Race.Drivers) driver.Name = LongName;
            Save(GameMode.SoloRace,1,12,11);
            Ui.Repaint();
            yield return CheckLayout(problems);
            yield return Go(GamePhase.TourResume);
            yield return CheckLayout(problems);
            yield return Go(GamePhase.Welcome);
            yield return Tap(Friends);
            yield return Tap("4 players");
            yield return CheckLayout(problems);
            Ui.OpenGarage(3);
            yield return CheckLayout(problems);
            yield return Tap("Done");
            yield return Tap("Tournament");
            yield return CheckLayout(problems);
            Ui.OpenRaces();
            for (int i = 3; i < 12; i++) yield return Tap("One race more");
            yield return CheckLayout(problems);
            yield return Tap("Done");
            yield return Tap("Start tournament");
            yield return CheckLayout(problems);
            yield return Tap("Back");
            yield return Tap("Home");
            yield return Tap(Clock);
            yield return CheckLayout(problems);
            Report(problems);
        }
    }
}
