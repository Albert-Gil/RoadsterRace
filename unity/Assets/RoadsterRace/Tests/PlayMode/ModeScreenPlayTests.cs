using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Rules;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.Tournaments;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.App;
using RoadsterRace.Runtime.UI;
using UnityEngine;
using UnityEngine.TestTools;
using Phase = UnityEngine.InputSystem.TouchPhase;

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
        private void Save(GameMode mode, int people, int races, int raced, bool leave = true)
        {
            var track = ModePlayTests.Newport.Track;
            Tour.Start(Tournament.Start(mode,Difficulty.Normal,1,people,2,Enumerable.Repeat(track.Id,races).ToArray(),CircuitVersions.Of,Ui.Settings.Race));
            int cars = Tour.Active.Drivers.Count;
            for (int race = 0; race < raced; race++)
            {
                Tour.BeginRound();
                Tour.Commit(track,Enumerable.Range(0,cars).Select(place => new Standing((race+place)%cars,1,true,60+place,place+1)).ToArray());
            }
            if (leave) Tour.Leave();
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

        // ---- Several people on one phone

        private static readonly string[] Names = { "Alber","Maya","Leo","Nina" };

        private void Say(params string[] labels)
        {
            foreach (string label in labels) Assert.IsTrue(Has(label),"no \"" + label + "\" on " + Ui.Page.Name + ": " + string.Join(" | ",Labels));
        }

        /// <summary>One lap with a finger, up to its preview.</summary>
        private IEnumerator DrawLap()
        {
            yield return Until(() => Ui.Drawing != null,"the circuit is read");
            yield return Frames(2);
            yield return Draw(1,1);
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the line is accepted: " + Ui.Drawing.Message);
            yield return Frames(3);
        }

        /// <summary>From Home to the race and back to the first line: every screen says whose turn it is, and every corner belongs to one person.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator FriendsDrawInTurnTakeTheirCornersAndRace()
        {
            for (int i = 0; i < 4; i++) Ui.Settings.Race.Drivers[i].Name = Names[i];
            yield return Tap(Friends);
            yield return Tap("4 players");
            yield return Tap("Start");
            Say("Stage 1 of 3: Draw your lines. One at a time, Alber first.","Stage 2 of 3: Take your corner. One corner for each driver.","Stage 3 of 3: Race. 2 laps, all together.");
            yield return new WaitForSecondsRealtime(StagesPage.Seconds+.3f);
            Assert.AreEqual("stages",Ui.Page.Name,"the phone first has to reach the first driver");
            yield return Tap("Draw now");

            var lines = new List<CompiledRoute>();
            for (int seat = 0; seat < 4; seat++)
            {
                Say(Names[seat] + ", player " + (seat+1) + " of 4");
                yield return DrawLap();
                Assert.IsFalse(Has("Race this line"),"the race waits for all");
                lines.Add(Ui.Drawing.Route);
                yield return Tap("Lock in my line");
                if (seat == 3) break;
                Assert.AreEqual((GamePhase.Handoff,"pass"),(App.Flow.Current,Ui.Page.Name));
                Assert.IsTrue(Ui.Page.Covers && Ui.Drawing == null,"nobody sees the line of the driver before");
                Say("Pass to " + Names[seat+1]);
                for (int i = 0; i < 4; i++) Say("Player " + (i+1) + ", " + Names[i] + ": " + (i <= seat ? "line locked in" : i == seat+1 ? "draws now" : "waits"));
                yield return Tap("Draw now");
            }

            Assert.AreEqual((GamePhase.Ready,"ready"),(App.Flow.Current,Ui.Page.Name));
            UiItem Pad(int seat) => Item("Player " + (seat+1) + ", " + Names[seat]);
            string Waiting() => string.Concat(Enumerable.Range(0,4).Select(seat => Pad(seat).Value() == "ready" ? "R" : "-"));
            for (int seat = 0; seat < 4; seat++)
            {
                var at = Pad(seat).Frame.center;
                Assert.AreEqual((Seats.IsRight(seat),Seats.IsOpposite(seat)),(at.x > Screen.width/2f,at.y > Screen.height/2f),"the corner of player " + (seat+1));
            }
            Touch(11,Phase.Began,Pad(1).Frame.center);
            Touch(12,Phase.Began,Pad(3).Frame.center);
            yield return Frames(2);
            Assert.AreEqual("-R-R",Waiting(),"two at the same time");
            Touch(13,Phase.Began,Pad(0).Frame.center);
            yield return Frames(3);
            Assert.AreEqual((GamePhase.Ready,"RR-R",false),(App.Flow.Current,Waiting(),App.Race.Preparing),"the race waits for player 3");
            Touch(14,Phase.Began,Pad(2).Frame.center);
            yield return Racing();
            for (int id = 11; id < 15; id++) Touch(id,Phase.Ended,Vector2.zero);
            yield return null;

            var session = App.Race.Session;
            Assert.AreEqual((GameMode.Multiplayer,4,2),(App.Race.Mode,session.Plan.Humans,session.Plan.Laps));
            CollectionAssert.AreEqual(lines,session.Plan.Routes);
            Assert.AreEqual(("1 of 2","0 of 4"),(Item("Leader lap").Value(),Item("Finished").Value()));
            // Eight thumbs land in the same frame.
            for (int seat = 0; seat < 4; seat++)
                foreach (Ability ability in Enum.GetValues(typeof(Ability)))
                {
                    var at = App.Race.PadsOf(seat)[ability].center;
                    Assert.AreEqual((Seats.IsRight(seat),Seats.IsOpposite(seat)),(at.x > Screen.width/2f,at.y > Screen.height/2f),ability + " of player " + (seat+1));
                    Assert.Less((at-Item("Player " + (seat+1) + ", " + ability).Frame.center).magnitude,1.5f,"touched where it is drawn");
                    Touch(20+seat*2+(int)ability,Phase.Began,at);
                }
            yield return Frames(4);
            foreach (var car in session.Race.Cars) Assert.IsTrue(car.State.ThrustReadyAt > car.State.Time && car.State.HopReadyAt > car.State.Time,"both abilities of every car");
            for (int id = 20; id < 28; id++) Touch(id,Phase.Ended,Vector2.zero);

            yield return Tap("Pause race");
            yield return Tap("Restart with the same lines");
            Assert.AreEqual((GamePhase.Ready,"----"),(App.Flow.Current,Waiting()),"everybody gets ready again");
            yield return Tap("New lines");
            Assert.AreEqual(GamePhase.Drawing,App.Flow.Current);
            Say("Alber, player 1 of 4");
        }

        /// <summary>U3.3.22: as on the web (showRaceLines in src/main.ts), one person sees his line in the race and several see none.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator OnlyOnePersonSeesTheLineInTheRace([Values(1,2,3,4)] int people)
        {
            yield return Tap(people == 1 ? Solo : Friends);
            if (people > 2) yield return Tap(people + " players");
            yield return Race();
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            yield return Frames(2);
            int Line() => App.GetComponentsInChildren<MeshFilter>(true).Single(f => f.sharedMesh && f.sharedMesh.name == "Route line").sharedMesh.vertexCount;
            Assert.AreEqual(people == 1,Line() > 0,"in the countdown");
            yield return Racing();
            Assert.AreEqual(people,App.Race.Session.Plan.Humans);
            Assert.AreEqual(people == 1,Line() > 0,"in the race");
        }

        /// <summary>With two, three and four people, whose names are as wide as possible; a screen reader finds everything too.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator EveryScreenOfFriendsFitsOnEveryIPhone()
        {
            var problems = new List<string>();
            foreach (var driver in Ui.Settings.Race.Drivers) driver.Name = LongName;
            yield return Tap(Friends);
            yield return Until(() => Ui.Circuit != null,"the circuit is read");
            CompiledRoute line = null;
            foreach (int people in new[] { 4,3,2 })
            {
                Ui.Players = people;
                Ui.StartRace();
                yield return Frames(3);
                if (people != 3) yield return CheckLayout(problems);
                Ui.BeginDrawing();
                yield return Frames(3);
                if (line == null)
                {
                    yield return DrawLap();
                    yield return CheckLayout(problems);
                    line = Ui.Drawing.Route;
                    yield return Tap("Lock in my line");
                    yield return CheckLayout(problems);
                    yield return ReaderOn();
                    CheckReader();
                    yield return Tap("Draw now");
                }
                while (!Ui.Turns.Complete) Ui.Turns.Accept(line);
                yield return Go(GamePhase.Preview,GamePhase.Ready);
                yield return CheckLayout(problems);
                if (people == 4) CheckReader();
                for (int seat = 0; seat < people; seat++) Assert.IsTrue(ScreenReader.Invoke(Item("Player " + (seat+1) + ", " + LongName)));
                yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
                Time.captureDeltaTime = .001f;
                yield return Frames(3);
                if (people == 4) yield return CheckLayout(problems);
                Time.captureDeltaTime = 1/60f;
                yield return Until(() => App.Flow.Current == GamePhase.Racing,"the race starts");
                Time.captureDeltaTime = .001f;
                yield return CheckLayout(problems);
                if (people == 4) CheckReader();
                Time.captureDeltaTime = 0;
                yield return Go(GamePhase.Paused,GamePhase.Welcome,GamePhase.Setup);
                yield return Until(() => Ui.Circuit != null,"the circuit is read again");
            }
            Report(problems);
        }

        // ---- What comes after the race

        /// <summary>The race to its end in one frame: as the app would, but without showing it.</summary>
        private IEnumerator RaceOn()
        {
            yield return Until(() => App.Flow.Current is GamePhase.Countdown or GamePhase.Racing,"the race is built");
            for (int i = 0; i < 40000 && App.Flow.Current is GamePhase.Countdown or GamePhase.Racing; i++) App.Race.Update(1/60.0);
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            yield return Frames(3);
            Assert.AreEqual("results",Ui.Page.Name);
        }

        /// <summary>From the stages or the line to the start, with the example line for everybody.</summary>
        private IEnumerator Race()
        {
            yield return Until(() => Ui.Circuit != null,"the circuit is read");
            do
            {
                if (App.Flow.Current != GamePhase.Drawing) Ui.BeginDrawing();
                yield return Frames(3);
                Ui.Drawing.Example();
                yield return Until(() => App.Flow.Current == GamePhase.Preview,"the example line is checked");
                yield return null;
                Ui.RaceThisLine();
                yield return null;
            }
            while (App.Flow.Current == GamePhase.Handoff);
            if (App.Flow.Current == GamePhase.Ready) yield return GetReady();
        }

        private IEnumerator GetReady()
        {
            for (int seat = 0; seat < Ui.Turns.Humans; seat++) Ui.GetReady(seat);
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator FriendsVoteOnWhatComesNext()
        {
            Ui.Settings.Race.Laps = 1;
            for (int i = 0; i < 2; i++) Ui.Settings.Race.Drivers[i].Name = Names[i];
            yield return Tap(Friends);
            yield return Race();
            yield return RaceOn();
            var lines = App.Race.Session.Plan.Routes;
            Say("Next race?","Result","Lap times");
            Assert.IsFalse(Has("Home") || Has("Restart with the same lines") || Has("Draw new lines"),"everybody decides, and Home is a choice");
            Assert.AreEqual("Waiting for players 1, 2",Item("Votes").Value());
            yield return Tap("Player 1: Home");
            Assert.AreEqual((true,"Waiting for player 2"),(Item("Player 1: Home").Selected(),Item("Votes").Value()));
            yield return Tap("Player 1: Race again");
            Assert.AreEqual((false,true),(Item("Player 1: Home").Selected(),Item("Player 1: Race again").Selected()),"a choice can change until all have chosen");
            yield return Tap("Player 2: Race again");
            Assert.AreEqual(GamePhase.Ready,App.Flow.Current,"everybody takes his corner again");
            yield return GetReady();
            yield return RaceOn();
            CollectionAssert.AreEqual(lines,App.Race.Session.Plan.Routes,"the same lines");

            yield return Tap("Player 1: New lines");
            yield return Tap("Player 2: Race again");
            Assert.AreEqual(GamePhase.Drawing,App.Flow.Current,"one who wants new lines is enough");
            Say("Alber, player 1 of 2");
            yield return Race();
            yield return RaceOn();
            yield return Tap("Player 2: Home");
            yield return Tap("Player 1: New lines");
            Assert.AreEqual("home",Ui.Page.Name,"one who wants to go home is enough");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ATimeTrialRacesTheClock()
        {
            Ui.Settings.Race.Drivers[0].Name = Names[0];
            yield return Tap(Clock);
            yield return Tap("Start");
            Say("Stage 1 of 2: Draw your line. One lap. Your finger sets the pace.","Stage 2 of 2: Race the clock. 2 laps. The fastest one counts.");
            yield return Tap("Draw now");
            yield return Race();
            yield return Racing();
            Assert.IsFalse(Has("Position"),"there is nobody else");
            Assert.AreEqual(("1 of 2","none yet"),(Item("Lap").Value(),Item("Best lap").Value()));
            var car = App.Race.Session.Race.Cars[0].State;
            for (int i = 0; i < 20000 && car.Lap < 2; i++) App.Race.Update(1/60.0);
            yield return Frames(3);
            Assert.AreEqual(("2 of 2",Words.Spoken(car.LapTimes[0])),(Item("Lap").Value(),Item("Best lap").Value()));
            Assert.AreEqual(Words.Spoken(0),Item("Time").Value(),"the clock begins again with every lap");
            yield return RaceOn();
            string best = Words.Time(car.LapTimes.Min());
            Say("Personal best lap.","Draw new lines","Home");
            Assert.AreEqual(best,Item("Alber · fastest lap").Value());
            Assert.AreEqual(Words.Time(car.LapTimes.Sum()),Item("Total").Value());
            Assert.AreEqual(("0",best),(Item("Thrust bursts").Value(),Item("Best lap").Value()));
            Assert.AreEqual(1,new[] { "Lap 1","Lap 2" }.Count(lap => Item(lap).Value().EndsWith(", fastest lap")));

            yield return Tap("Restart with the same lines");
            yield return Racing();
            Assert.AreEqual(Words.Spoken(car.LapTimes.Min()),Item("Best lap").Value(),"from the race before");
            yield return RaceOn();
            Say("Time trial complete.");
        }

        /// <summary>Two races from race setup to the champion. Leaving in between asks, and "Keep playing" loses nothing.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator ATournamentIsDrawnRacedAndWon()
        {
            Ui.Settings.Race.Laps = 1;
            yield return Tap(Solo);
            yield return Tap("Tournament");
            Ui.Races = 2;
            Ui.Repaint();
            yield return Tap("Start tournament");
            Assert.AreEqual((GamePhase.TourIntro,"stages"),(App.Flow.Current,Ui.Page.Name));
            Say("Newport Island, Custom Tour · race 1 of 2","Stage 2 of 2: Race. 1 lap against three CPU drivers.");
            Assert.AreEqual("1 Newport Island, now; 2 Newport Island",Item("Races").Value());
            Assert.IsFalse(Has("Back to race setup") || Has("Home"));

            IEnumerator Stay(GamePhase phase, string leave = "Save and exit")
            {
                yield return Tap(leave);
                Assert.AreEqual(GamePhase.TourExit,App.Flow.Current);
                Say("Take a pit stop?");
                CollectionAssert.AreEquivalent(new[] { "Keep playing","Save and exit" },Ui.Page.Items.Where(i => i.IsControl).Select(i => i.Label),"nothing behind the question can be used");
                yield return Tap("Keep playing");
                Assert.AreEqual(phase,App.Flow.Current);
            }
            yield return Stay(GamePhase.TourIntro);
            yield return Tap("Draw now");
            yield return Until(() => Ui.Drawing != null,"the circuit is read");
            Assert.IsFalse(Has("Home") || Has("Race setup"),"one way out");
            yield return Draw(1,.5f);
            var (drawing,points) = (Ui.Drawing,Ui.Drawing.Session.Samples.Count);
            yield return Stay(GamePhase.Drawing,"Leave tournament");
            Assert.AreEqual((drawing,points),(Ui.Drawing,Ui.Drawing.Session.Samples.Count),"the half line is still there");
            yield return Tap("Start again");
            yield return DrawLap();
            var route = Ui.Drawing.Route;
            yield return Stay(GamePhase.Preview,"Leave tournament");
            Assert.AreSame(route,Ui.Drawing.Route);
            yield return Tap("Race this line");
            yield return Racing();
            yield return Tap("Pause race");
            yield return Stay(GamePhase.Paused);
            yield return Tap("Resume");
            yield return RaceOn();
            Say("Championship, After race 1 of 2","The title race continues.","Standings","Race 1");
            Assert.AreEqual("1 Newport Island, complete; 2 Newport Island, next",Item("Races").Value());
            Assert.IsFalse(Has("Restart with the same lines") || Has("Draw new lines") || Has("All races"),"a counted race is not raced again");
            yield return Stay(GamePhase.Results);
            yield return Tap("Next race, Newport Island");
            Say("Newport Island, Custom Tour · race 2 of 2");
            yield return Race();
            yield return RaceOn();
            Say("Championship, Tournament complete · 2 races","Race 2","All races","Home");
            yield return Tap("All races");
            Assert.IsTrue(Labels.Any(label => label.StartsWith("Race 1, Newport Island: ")));
            yield return Tap("Race tournament again");
            Assert.AreEqual((GamePhase.TourIntro,0),(App.Flow.Current,Tour.Active.Round),"the championship again, without points");
            yield return Tap("Save and exit");
            yield return Tap("Save and exit");
            Assert.AreEqual("home",Ui.Page.Name);
            Say("Resume tournament");
        }

        /// <summary>Everything that follows a race, with the widest names: single race, Time Trial, tournament, alone and with friends.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator EveryResultFitsOnEveryIPhone()
        {
            var problems = new List<string>();
            foreach (var driver in Ui.Settings.Race.Drivers) driver.Name = LongName;
            Ui.Settings.Race.Laps = 6;
            Ui.Players = 4;
            yield return Tap(Friends);
            yield return Race();
            yield return RaceOn();
            yield return ReaderOn();
            yield return CheckLayout(problems);
            CheckReader();
            yield return Tap("Lap times");
            yield return CheckLayout(problems);
            Ui.GoHome();
            yield return Frames(3);

            foreach (int laps in new[] { 6,2 })
            {
                Ui.Settings.Race.Laps = laps;
                yield return Tap(Clock);
                yield return Tap("Start");
                if (laps == 2) yield return CheckLayout(problems);
                yield return Race();
                yield return Racing();
                Time.captureDeltaTime = .001f;
                if (laps == 6) yield return CheckLayout(problems);
                Time.captureDeltaTime = 0;
                if (App.Flow.Current == GamePhase.Paused) App.Race.Resume();
                yield return RaceOn();
                yield return CheckLayout(problems);
                Ui.GoHome();
                yield return Frames(3);
            }

            foreach (int people in new[] { 1,4 })
            {
                Ui.Players = people;
                Ui.Races = 12;
                Ui.GoSetup(people > 1 ? GameMode.Multiplayer : GameMode.SoloRace);
                yield return Frames(3);
                Ui.StartTour();
                yield return Frames(3);
                yield return CheckLayout(problems);
                CheckReader();
                yield return Tap("Save and exit");
                yield return CheckLayout(problems);
                CheckReader();
                yield return Tap("Save and exit");
                foreach (int raced in new[] { 1,12 })
                {
                    Save(people > 1 ? GameMode.Multiplayer : GameMode.SoloRace,people,12,raced,false);
                    Tour.BeginRound();
                    yield return Go(GamePhase.Results);
                    yield return CheckLayout(problems);
                    CheckReader();
                    if (raced == 12)
                    {
                        yield return Tap("All races");
                        yield return CheckLayout(problems);
                    }
                    yield return Go(GamePhase.Welcome);
                }
            }
            Report(problems);
        }

        // ---- The tutorial

        /// <summary>
        /// Every worker thread of Unity keeps text buffers, and a longer text than any before makes them grow. The warm-up's text comes first,
        /// or that happens in a race: rarely, on a worker that has had little to write, so the allocation test does not always see it.
        /// </summary>
        private static void NoTextIsLongerThanTheWarmUps()
        {
            int Words(string text) => text.Split(new[] { ' ','\n' },StringSplitOptions.RemoveEmptyEntries).Length;
            var field = typeof(UiHost).GetField("LongText",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var most = (string)field.GetValue(null);
            var texts = UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)
                .SelectMany(d => UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.TextElement>(d.rootVisualElement).ToList()).Select(t => t.text ?? "").ToArray();
            Assert.Greater(texts.Length,5,"the texts of the race page");
            CollectionAssert.IsEmpty(texts.Where(t => t.Length > most.Length || Words(t) > Words(most)).Select(t => t.Length + " letters, " + Words(t) + " words, more than " + most.Length + " and " + Words(most) + ": " + t));
        }

        /// <summary>One guided lap: a card for every step, and a race that stops until the ability it asks for is used.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheTutorialTeachesDrawingThrustAndHop()
        {
            Ui.Settings.Race.Drivers[0].Name = Names[0];
            Ui.Settings.Race.Laps = 5;
            yield return Tap(Lesson);
            Assert.AreEqual((GamePhase.TutorialIntro,"stages"),(App.Flow.Current,Ui.Page.Name));
            Say("Tutorial, Newport Island · 1 lap","Home");
            CollectionAssert.AreEqual(new[] { "Draw a line","Thrust","Hop" },Labels.Where(l => l.StartsWith("Stage ")).Select(l => l.Split(':')[1].Split('.')[0].Trim()));
            yield return Tap("Start tutorial");
            yield return Until(() => Ui.Drawing != null,"the circuit is read");
            yield return Frames(2);
            bool Card(string title) => Labels.Any(l => l.StartsWith(title));
            Assert.IsTrue(Card("Draw one lap."));
            Assert.IsFalse(Has("Home") || Has("Race setup") || Has("Start sector 1"),"one way out, and one stroke");
            Say("Leave tutorial");
            yield return Draw(1,.3f,false);
            Assert.IsFalse(Card("Draw one lap."),"nothing covers the course while the finger draws");
            Touch(1,UnityEngine.InputSystem.TouchPhase.Canceled,Vector2.zero);
            yield return Frames(2);
            yield return Tap("Show an example line");
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the example becomes the player's line");
            yield return Frames(2);
            var scene = (TestScene)typeof(UiHost).GetField("_scene",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(Ui);
            Assert.Greater(scene.Touches.Ink.Count,50,"the example is on the course");
            yield return Tap("Redraw");
            Assert.AreEqual((GamePhase.Drawing,0),(App.Flow.Current,scene.Touches.Ink.Count),"and Redraw takes it away");
            Assert.IsTrue(Card("Draw one lap."));
            yield return Tap("Show an example line");
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the example once more");
            yield return Frames(2);
            Assert.IsTrue(Card("Your line is ready."));
            yield return Tap("Race this line");
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            yield return Frames(2);
            StringAssert.StartsWith("Hands off the wheel.",Item("Coach").Value());
            NoTextIsLongerThanTheWarmUps();

            foreach (var (asked,other) in new[] { ("Thrust","Hop"),("Hop","Thrust") })
            {
                yield return Until(() => App.Flow.Current == GamePhase.Racing,"it runs");
                yield return Frames(2);
                Assert.AreEqual("Nothing now",Item("Coach").Value());
                for (int i = 0; i < 3000 && App.Flow.Current == GamePhase.Racing; i++) App.Race.Update(1/60.0);
                Assert.AreEqual(GamePhase.Coaching,App.Flow.Current);
                yield return Frames(2);
                StringAssert.StartsWith(asked + ".",Item("Coach").Value());
                StringAssert.EndsWith("Tap " + asked.ToUpperInvariant() + " now.",Item("Coach").Value());
                NoTextIsLongerThanTheWarmUps();
                Assert.AreEqual((true,false),(Item(asked).IsEnabled,Item(other).IsEnabled));
                yield return Tap(other);
                Assert.AreEqual(GamePhase.Coaching,App.Flow.Current,"the other one does nothing");
                yield return Tap(asked);
                Assert.AreEqual(GamePhase.Racing,App.Flow.Current);
            }
            Assert.AreEqual(1,App.Race.Session.Plan.Laps,"one lap, whatever race setup says");
            yield return RaceOn();
            Say("You’re ready to race.","Home","Try the tutorial again");
            Assert.AreEqual(Words.Time(App.Race.Session.Race.Cars[0].State.LapTimes[0]),Item("Alber · your lap").Value());
            Assert.IsFalse(Directory.Exists(_folder) && Directory.GetFiles(_folder).Any(f => Path.GetFileName(f).StartsWith("lap")),"it is no record");
            yield return Tap("Try the tutorial again");
            Assert.AreEqual(GamePhase.TutorialIntro,App.Flow.Current);
            yield return Go(GamePhase.Drawing);
            yield return Until(() => Ui.Drawing != null,"the circuit is read");
            yield return Tap("Leave tutorial");
            Assert.AreEqual("home",Ui.Page.Name,"nothing is lost, so nothing is asked");
            Assert.AreEqual(5,Ui.Settings.Race.Laps);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryStepOfTheTutorialFitsOnEveryIPhone()
        {
            var problems = new List<string>();
            Ui.Settings.Race.Drivers[0].Name = LongName;
            yield return Tap(Lesson);
            yield return ReaderOn();
            yield return CheckLayout(problems);
            CheckReader();
            yield return Tap("Start tutorial");
            yield return Until(() => Ui.Drawing != null,"the circuit is read");
            yield return CheckLayout(problems);
            CheckReader();
            Ui.Drawing.Example();
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the example becomes the player's line");
            yield return CheckLayout(problems);
            Ui.RaceThisLine();
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            Time.captureDeltaTime = .001f;
            yield return CheckLayout(problems);
            Time.captureDeltaTime = 0;
            foreach (var ability in new[] { Core.Host.Ability.Thrust,Core.Host.Ability.Hop })
            {
                if (App.Flow.Current == GamePhase.Paused) App.Race.Resume();
                for (int i = 0; i < 3000 && App.Flow.Current != GamePhase.Coaching; i++) App.Race.Update(1/60.0);
                Assert.AreEqual(ability,App.Race.Lesson.Awaiting);
                yield return CheckLayout(problems);
                CheckReader();
                if (App.Flow.Current == GamePhase.Paused) App.Race.Resume();
                for (int i = 0; i < 300 && App.Flow.Current != GamePhase.Coaching; i++) App.Race.Update(1/60.0);
                App.Race.Press(0,ability);
                yield return null;
            }
            yield return RaceOn();
            yield return CheckLayout(problems);
            CheckReader();
            Report(problems);
        }
    }
}
