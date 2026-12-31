using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Progression;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.TimeTrial;
using RoadsterRace.Game.Tournaments;
using RoadsterRace.Game.Tutorial;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.UI;
using UnityEngine;
using UnityEngine.TestTools;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>
    /// U3.3.7: Time Trial, multiplayer, tournaments and the tutorial in the running app, phase by phase. Their screens come with U3.3.4,
    /// so a test does what a screen will do: it starts the race and places the pads of the other people. The lines are drawn with a
    /// finger; where a race recorded from the web is repeated, its own line then goes into the race. Presses are touches on the pads.
    /// </summary>
    public sealed class ModePlayTests : UiPlay
    {
        private const string LapFile = "lap-coastal-launch.v1.json", TourFile = "tournament.v1.json", MedalFile = "progression.v1.json";
        private static RaceScript s_newport;
        private readonly Dictionary<(int Seat, Ability Ability), int> _down = new Dictionary<(int Seat, Ability Ability), int>();
        private string _folder;
        private int _finger, _most;

        internal static RaceScript Newport
        {
            get
            {
                if (s_newport != null) return s_newport;
                using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Corpus/coastal-launch").bytes),CompressionMode.Decompress);
                return s_newport = RaceScript.Read(stream);
            }
        }

        private static ScriptedRace Stored(string id) => Newport.Races.First(r => r.Id == "coastal-launch-" + id);
        private static Ability Kind(RecordedPress press) => press.Ability == "hop" ? Ability.Hop : Ability.Thrust;
        private string InFolder(string file) => Path.Combine(_folder,file);
        private Transform Ghost => App.transform.Find("Ghost");
        private Transform Car(int seat) => App.transform.Find("Roadster " + (seat+1));

        [SetUp]
        public void Fingers()
        {
            _down.Clear();
            (_finger,_most,_folder) = (100,0,null);
        }

        [TearDown]
        public void Restore()
        {
            Application.targetFrameRate = 60;
            BootstrapInfo.Saves = NoSaves.None;
            if (_folder != null && Directory.Exists(_folder)) Directory.Delete(_folder,true);
        }

        /// <summary>The app starts again with a folder of its own.</summary>
        private IEnumerator OpenWithStorage()
        {
            _folder ??= Path.Combine(Application.temporaryCachePath,"roadster-modes-" + Guid.NewGuid().ToString("N"));
            BootstrapInfo.Saves = new SaveFolder(_folder);
            Close();
            yield return null;
            yield return Open();
        }

        private IEnumerator OpenSetup()
        {
            Ui.Settings.FollowCamera = true;
            yield return Go(GamePhase.Setup);
            yield return Until(() => Ui.Circuit != null,"the circuit is read");
        }

        /// <summary>One person draws the lap; the preview shows it.</summary>
        private IEnumerator DrawLine()
        {
            Time.captureDeltaTime = 0;
            yield return Go(GamePhase.Drawing);
            yield return Draw(1,1);
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the line is accepted: " + Ui.Drawing.Message);
            yield return Frames(3);
        }

        private IEnumerator Started()
        {
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            yield return Frames(2);
            Assert.AreEqual("race",Ui.Page.Name);
            PlacePads();
        }

        private IEnumerator Again()
        {
            Assert.IsTrue(App.Race.Restart());
            yield return Until(() => !App.Race.Preparing,"the race is built");
            yield return Started();
        }

        /// <summary>From race setup, a tour or the results to the countdown: one line after another, the device changes hands, all get ready.</summary>
        private IEnumerator Begin(GameMode mode, ScriptedRace race, Tournament tour = null)
        {
            var turns = new DrawingTurns(mode,race.Lines.Count);
            for (var next = GamePhase.Drawing; !turns.Complete;)
            {
                yield return DrawLine();
                var line = App.Race.Compile(Newport.Track,race.Lines[turns.Turn]);
                yield return Until(() => line.IsCompleted,"the recorded line is checked");
                next = turns.Accept(line.Result.Route);
                Assert.AreEqual(!turns.Complete ? GamePhase.Handoff : turns.Humans > 1 ? GamePhase.Ready : GamePhase.Countdown,next);
                if (next != GamePhase.Countdown) yield return Go(next);
            }
            for (int seat = 0; seat < turns.Humans; seat++) Assert.AreEqual(seat == turns.Humans-1,turns.Ready(seat),"the race waits for all");
            Assert.IsTrue(App.Race.Start(turns.Race(Newport.Track,race.Laps,mode,Difficulty.Normal,1,tour),mode));
            yield return Started();
        }

        /// <summary>A finger lands on a pad and stays until the next press there, so that many are down at once.</summary>
        private void Press(int seat, Ability ability)
        {
            var at = App.Race.PadsOf(seat)[ability].center;
            if (_down.TryGetValue((seat,ability),out int old)) Touch(old,Phase.Ended,at);
            Touch(_down[(seat,ability)] = _finger++,Phase.Began,at);
        }

        private void LiftAll()
        {
            foreach (var finger in _down) Touch(finger.Value,Phase.Ended,App.Race.PadsOf(finger.Key.Seat)[finger.Key.Ability].center);
            _down.Clear();
        }

        /// <summary>Plays the race to its end, a pause or a tick, one tick a frame. With a recording its presses are made, and every tick must have its hash.</summary>
        private IEnumerator Play(ScriptedRace race = null, Action each = null, int until = int.MaxValue)
        {
            var session = App.Race.Session;
            int next = race?.Presses.TakeWhile(p => p.Tick < session.Tick).Count() ?? 0, compared = 0;
            void Check(RaceSession s)
            {
                if (race.Hashes[s.Tick] != StateHash.Compute(s.Race.Snapshot())) Assert.Fail($"{race.Id} differs at tick {s.Tick}");
                compared++;
            }
            int from = session.Tick;
            if (race != null) session.Stepped += Check;
            Time.captureDeltaTime = 1/60f;
            Application.targetFrameRate = -1;
            for (int i = 0; App.Flow.Current is GamePhase.Countdown or GamePhase.Racing && session.Tick < until && i < 20000; i++)
            {
                for (; race != null && App.Flow.Current == GamePhase.Racing && next < race.Presses.Count && race.Presses[next].Tick == session.Tick; next++)
                    Press(race.Presses[next].Seat,Kind(race.Presses[next]));
                yield return null;
                _most = Mathf.Max(_most,Enumerable.Range(0,Seats.Most).Sum(s => (App.Race.PadsOf(s).Held(Ability.Thrust) ? 1 : 0)+(App.Race.PadsOf(s).Held(Ability.Hop) ? 1 : 0)));
                each?.Invoke();
            }
            Application.targetFrameRate = 60;
            if (race == null) yield break;
            session.Stepped -= Check;
            Assert.AreEqual(session.Tick-from,compared,"compared ticks");
            if (App.Flow.Current != GamePhase.Results) yield break;
            Assert.AreEqual(race.Ticks,session.Tick);
            CollectionAssert.AreEqual(race.FinishTimes,session.Race.Cars.Select(c => c.State.FinishTime.Value));
            LiftAll();
            yield return Frames(3);
        }

        // ---- Time Trial

        /// <summary>The recorded race three times: without a best lap, against its ghost, and with the ghost switched off.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheGhostOfATimeTrialChangesNothing([Values(true,false)] bool storage)
        {
            if (storage) yield return OpenWithStorage();
            yield return OpenSetup();
            var race = Stored("1p-1l");
            yield return Begin(GameMode.TimeTrial,race);
            Assert.AreEqual(1,App.Race.Session.Race.Cars.Count);
            yield return Play(race,() =>
            {
                Assert.IsFalse(Ghost.gameObject.activeSelf,"there is no best lap yet");
                if (storage && App.Flow.Current == GamePhase.Racing) Assert.IsFalse(File.Exists(InFolder(LapFile)),"nothing is written while racing");
            });
            Assert.IsTrue(App.Race.Trial.NewBest);
            double best = App.Race.Session.Race.Cars[0].State.FinishTime.Value;
            if (storage)
            {
                yield return Until(() => File.Exists(InFolder(LapFile)),"the best lap is stored",10);
                var next = new LapStore(new SaveFolder(_folder)).Load(LapRecord.KeyOf(Newport.Track));
                yield return Until(() => next.IsCompleted,"the next start reads it",10);
                Assert.AreEqual(best,next.Result.Duration,1e-9);
            }

            yield return Again();
            Assert.IsFalse(Ghost.gameObject.activeSelf,"not in the first countdown");
            int shown = 0;
            yield return Play(race,() =>
            {
                if (App.Flow.Current != GamePhase.Racing || App.Race.Session.Tick == 0) return;
                Assert.IsTrue(Ghost.gameObject.activeSelf,"the ghost is there from the first tick");
                // The same line and presses: the ghost drives inside the car.
                Assert.Less((Ghost.position-Car(0).position).magnitude,1,"tick " + App.Race.Session.Tick);
                shown++;
            });
            Assert.Greater(shown,1000);
            Assert.IsFalse(Ghost.gameObject.activeSelf,"not behind the results");
            Assert.IsFalse(App.Race.Trial.NewBest);

            Ui.Settings.Race.Ghost = false;
            yield return Again();
            yield return Play(race,() => Assert.IsFalse(Ghost.gameObject.activeSelf,"switched off"));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ABestLapIsStoredAtThePauseAndNotWhileRacing()
        {
            yield return OpenWithStorage();
            yield return OpenSetup();
            yield return DrawLine();
            Assert.IsTrue(App.Race.Start(new RaceSetup(Ui.Circuit.Track,Ui.Drawing.Route) { Laps = 2 },GameMode.TimeTrial));
            yield return Started();
            var session = App.Race.Session;
            int second = 0;
            yield return Play(null,() =>
            {
                Assert.IsFalse(File.Exists(InFolder(LapFile)),"tick " + session.Tick);
                bool lap = App.Race.Trial.NewBest;
                if (lap && ++second > 1) Assert.IsTrue(Ghost.gameObject.activeSelf,"the second lap runs against the first");
                if (second != 60) return;
                // The app is left and comes back.
                App.SendMessage("OnApplicationPause",true);
                App.SendMessage("OnApplicationPause",false);
            });
            Assert.AreEqual(GamePhase.Paused,App.Flow.Current);
            yield return Until(() => File.Exists(InFolder(LapFile)),"the best lap is stored",10);
            Assert.IsTrue(Ghost.gameObject.activeSelf,"it waits with the race");
        }

        // ---- Several people

        [UnityTest, Timeout(600000)]
        public IEnumerator PeopleOnOneDeviceRaceWithTheirOwnPads([Values("2p-1l","2p-1l-hazard","3p-1l")] string id)
        {
            yield return OpenSetup();
            var race = Stored(id);
            yield return Begin(GameMode.Multiplayer,race);
            var cars = App.Race.Session.Race.Cars;
            Assert.AreEqual(race.Lines.Count,cars.Count);
            Assert.AreEqual(cars.Count,App.Race.Session.Plan.Humans);

            // A finger belongs to one person until it is lifted.
            App.Race.Receive(50,Phase.Began,App.Race.PadsOf(1)[Ability.Thrust].center);
            App.Race.Receive(50,Phase.Began,App.Race.PadsOf(0)[Ability.Thrust].center);
            Assert.AreEqual((true,false),(App.Race.PadsOf(1).Held(Ability.Thrust),App.Race.PadsOf(0).Held(Ability.Thrust)));
            App.Race.Receive(50,Phase.Ended,App.Race.PadsOf(1)[Ability.Thrust].center);

            int alone = 0;
            yield return Play(race,() =>
            {
                if (App.Flow.Current != GamePhase.Racing || App.Race.Session.Tick < 60) return;
                Assert.IsTrue(Ui.Circuit.Camera.View.Racing,"the camera follows until the last car is home");
                if (cars[0].State.Finished) alone++;
                for (int i = 0; i < cars.Count; i++)
                {
                    if (cars[i].State.Finished) continue;
                    var at = Camera.main.WorldToViewportPoint(Car(i).position);
                    Assert.IsTrue(at.z > 0 && at.x > 0 && at.x < 1 && at.y > 0 && at.y < 1,$"car {i+1} is at {at} in tick {App.Race.Session.Tick}");
                }
            });
            Debug.Log($"[U3.3.7] {id}: {_most} pads held at once, {alone} frames after player 1 had finished");
            Assert.AreEqual(race.Lines.Count*2,_most,"fingers on every pad at once");
            // In this race player 1 is home first, three seconds before the other.
            if (id == "2p-1l-hazard") Assert.Greater(alone,150);
        }

        /// <summary>
        /// U3.3.15 (OI-31, Q285 A): a car is gone after its last finish, not at the end of an earlier lap, and the others race on as if
        /// nothing had happened. The race again brings every car back.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator AFinishedCarIsGoneAndTheOthersRaceOn()
        {
            yield return OpenSetup();
            var race = Stored("4p-2l");
            yield return DrawLine();
            var lines = new CompiledRoute[race.Lines.Count];
            for (int seat = 0; seat < lines.Length; seat++)
            {
                var line = App.Race.Compile(Newport.Track,race.Lines[seat]);
                yield return Until(() => line.IsCompleted,"the recorded line is checked");
                lines[seat] = line.Result.Route;
            }
            yield return Go(GamePhase.Ready);
            Assert.IsTrue(App.Race.Start(new RaceSetup(Newport.Track,lines) { Laps = race.Laps, GridRotation = race.GridRotation },GameMode.Multiplayer));
            yield return Started();
            for (int round = 0; round < 2; round++)
            {
                if (round > 0) yield return Again();
                var cars = App.Race.Session.Race.Cars;
                int laps = 0, alone = 0, home = 0;
                float finish = 0;
                var eye = Camera.main.transform.position;
                for (int i = 0; i < 4; i++) Assert.IsTrue(Car(i).gameObject.activeSelf,"every car is at the start");
                yield return Play(race,() =>
                {
                    int done = 0;
                    for (int i = 0; i < cars.Count; i++)
                    {
                        var s = cars[i].State;
                        if (s.Finished) done++;
                        else if (s.Lap > 1) laps++;
                        Assert.AreEqual(!s.Finished && !s.RecoveryWaiting && s.Time >= s.RecoveringUntil,Car(i).gameObject.activeSelf,$"car {i+1} in tick {App.Race.Session.Tick}");
                    }
                    float moved = (Camera.main.transform.position-eye).magnitude;
                    eye = Camera.main.transform.position;
                    if (App.Flow.Current != GamePhase.Racing || App.Race.Session.Tick < 60) return;
                    if (done > home) finish = Mathf.Max(finish,moved/eye.y);
                    if (done > 0) alone++;
                    home = done;
                });
                Debug.Log($"[U3.3.15] race {round+1}: {alone} frames with a car at home and others racing; in the frame of a finish the camera moves {finish:P1} of its height at most");
                Assert.Greater(laps,0,"cars in their second lap");
                Assert.Greater(alone,60);
                // It eases over to the cars that are left, as on the web. At once it would be 17% for the first of them.
                Assert.That(finish,Is.InRange(.001f,.04f),"the camera does not jump");
            }
        }

        // ---- Tournaments

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryRoundOfATournamentCountsOnce()
        {
            yield return OpenWithStorage();
            yield return OpenSetup();
            var race = Stored("4p-1l");
            Assert.AreEqual(1,race.GridRotation,"the recording is a second round");
            var tour = App.Race.Tour;
            tour.Start(Tournament.Start(GameMode.Multiplayer,Difficulty.Normal,1,4,1,new[] { Newport.Track.Id,Newport.Track.Id },CircuitVersions.Of,Ui.Settings.Race));
            TournamentDesk OnDisk() => new TournamentDesk(new SaveFolder(_folder),CircuitVersions.Of,new MedalStore(NoSaves.None),new ChallengeStore(NoSaves.None));
            yield return Go(GamePhase.TourIntro);
            yield return Begin(GameMode.Multiplayer,race,tour.Active);
            Assert.AreEqual(0,App.Race.Session.Plan.GridRotation);
            yield return Play(null,null,300);
            // Home, a call, the phone locks: nothing of an unfinished round is stored.
            App.SendMessage("OnApplicationPause",true);
            App.SendMessage("OnApplicationPause",false);
            Assert.AreEqual(0,OnDisk().Saved.Round);
            Assert.IsTrue(App.Race.Resume());
            string before = File.ReadAllText(InFolder(TourFile));
            var session = App.Race.Session;
            yield return Play(null,() =>
            {
                if (App.Flow.Current == GamePhase.Racing) Assert.AreEqual(before.Length,new FileInfo(InFolder(TourFile)).Length,"nothing is written while racing");
                if (session.Phase != RacePhase.Results) return;
                // The frame of the finish. Closing the app right now loses nothing and counts nothing twice.
                Assert.AreEqual(1,OnDisk().Saved.Round);
                App.SendMessage("OnApplicationPause",true);
                App.SendMessage("OnApplicationPause",false);
            });
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            yield return Frames(3);
            Assert.AreEqual((1,0,1),(tour.Active.Round,tour.Round,OnDisk().Saved.Round));
            Assert.AreEqual(20,tour.Active.Series.Standings().Sum(row => row.Points),"10, 6, 4 and 0 points, once");
            Assert.IsFalse(tour.Commit(session),"the round is counted");
            Assert.IsFalse(App.Race.Restart(),"a counted round is not raced again");

            tour.BeginRound();
            yield return Begin(GameMode.Multiplayer,race,tour.Active);
            Assert.AreEqual(1,App.Race.Session.Plan.GridRotation);
            _most = 0;
            yield return Play(race);
            Assert.AreEqual(8,_most,"eight fingers at once");
            Assert.AreEqual((2,true),(tour.Active.Round,tour.Active.Complete));
            Assert.IsTrue(OnDisk().Saved.Complete);
        }

        // ---- Medals

        private Medals Stored() => new MedalStore(new SaveFolder(_folder)).Collection.Of(Newport.Track.Id);

        /// <summary>A clean lap is noted while racing and stored at the pause, here because the app is left; the finish comes at the finish.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator MedalsAreStoredWhenNobodyRaces()
        {
            yield return OpenWithStorage();
            yield return OpenSetup();
            yield return DrawLine();
            var line = App.Race.Compile(Newport.Track,Stored("1p-1l").Lines[0]);
            yield return Until(() => line.IsCompleted,"the recorded line is checked");
            Assert.IsTrue(App.Race.Start(new RaceSetup(Newport.Track,line.Result.Route) { Laps = 2 },GameMode.TimeTrial));
            yield return Started();
            var session = App.Race.Session;
            int second = 0;
            yield return Play(null,() =>
            {
                Assert.IsFalse(File.Exists(InFolder(MedalFile)),"tick " + session.Tick);
                if (session.Race.Cars[0].State.LapTimes.Length == 0 || ++second != 60) return;
                App.SendMessage("OnApplicationPause",true);
                App.SendMessage("OnApplicationPause",false);
            });
            Assert.AreEqual((GamePhase.Paused,Medals.Clean),(App.Flow.Current,Stored()));
            string before = File.ReadAllText(InFolder(MedalFile));
            Assert.IsTrue(App.Race.Resume());
            yield return Play(null,() =>
            {
                if (App.Flow.Current == GamePhase.Racing) Assert.AreEqual(before,File.ReadAllText(InFolder(MedalFile)),"nothing is written while racing");
            });
            Assert.AreEqual((GamePhase.Results,Medals.Clean | Medals.Finish),(App.Flow.Current,Stored()));
        }

        /// <summary>A Solo Race that is won on Normal, also when it was started again. The person has the line of a CPU driver on Hard.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator AWonSoloRaceGivesTheRivalMedal()
        {
            yield return OpenWithStorage();
            yield return OpenSetup();
            yield return DrawLine();
            Assert.IsTrue(App.Race.Start(new RaceSetup(Newport.Track,Ui.Drawing.Route) { Rivals = 3, Difficulty = Difficulty.Hard, Seed = 1 }));
            yield return Started();
            // Which line wins is found out in the same simulation first, with Thrust at the same ticks, so the race in the app is that race.
            void Thrusts(RaceSession race) { for (int tick = 1; tick < 6000; tick += 300) race.Press(tick,0,Ability.Thrust); }
            RaceSetup wins = null;
            var routes = App.Race.Session.Plan.Routes.Skip(1).ToArray();
            for (int i = 0; i < 27 && wins == null; i++)
            {
                var setup = new RaceSetup(Newport.Track,routes[i%3]) { Rivals = 1+i/3%3, Laps = 1+i/9, Difficulty = Difficulty.Normal, Seed = 1 };
                var tried = App.Race.Rehearse(setup);
                yield return Until(() => tried.IsCompleted,"the race is built",60);
                Thrusts(tried.Result);
                while (tried.Result.Phase != RacePhase.Results) tried.Result.Advance(1/60.0);
                if (tried.Result.Standings.Standings().Single(s => s.Player == 0).Rank == 1) wins = setup;
            }
            Assert.IsNotNull(wins,"no line wins");
            yield return Go(GamePhase.Paused);
            yield return DrawLine();
            Assert.IsTrue(App.Race.Start(wins));
            yield return Started();
            yield return Go(GamePhase.Paused);
            yield return Again();
            var session = App.Race.Session;
            Thrusts(session);
            yield return Play();
            Assert.AreEqual((GamePhase.Results,1),(App.Flow.Current,session.Standings.Standings().Single(s => s.Player == 0).Rank),"the person has to win here");
            Assert.AreEqual(Medals.Finish | Medals.Rival,Stored() & (Medals.Finish | Medals.Rival));
        }

        // ---- The tutorial

        [UnityTest, Timeout(600000)]
        public IEnumerator TheTutorialFreezesAndAcceptsOnlyWhatItAsksFor()
        {
            yield return OpenWithStorage();
            yield return OpenSetup();
            yield return DrawLine();
            Assert.IsTrue(App.Race.Start(TutorialRun.Race(Ui.Circuit.Track,Ui.Drawing.Route),GameMode.Tutorial));
            yield return Started();
            var session = App.Race.Session;
            var page = Ui.Page;

            // The same lap without an app: what is asked where, and the result.
            var alone = new RaceSession(session.Plan);
            var lesson = new TutorialRun(alone);
            var asked = new List<(int Tick, Ability Ability)>();
            while (alone.Phase != RacePhase.Results)
            {
                alone.Advance(1/60.0);
                if (!alone.Held) continue;
                asked.Add((alone.Tick,lesson.Awaiting.Value));
                Assert.IsTrue(lesson.Press(lesson.Awaiting.Value));
            }
            CollectionAssert.AreEqual(new[] { Ability.Thrust,Ability.Hop },asked.Select(a => a.Ability));

            foreach (var (tick,ability) in asked)
            {
                yield return Play();
                Assert.AreEqual((GamePhase.Coaching,tick,(Ability?)ability),(App.Flow.Current,session.Tick,App.Race.Lesson.Awaiting));
                yield return null;
                Assert.AreSame(page,Ui.Page,"the page of the race stays");
                var eye = Camera.main.transform.position;
                yield return Frames(20);
                Assert.AreEqual(tick,session.Tick);
                Assert.AreEqual(0,(Camera.main.transform.position-eye).magnitude,1e-4f,"the picture stands still");

                // The other ability does nothing.
                Press(0,ability == Ability.Thrust ? Ability.Hop : Ability.Thrust);
                yield return Frames(2);
                Assert.AreEqual((GamePhase.Coaching,tick),(App.Flow.Current,session.Tick));
                LiftAll();
                yield return null;
                if (ability == Ability.Hop)
                {
                    // Interrupted in the middle: after the countdown the race is frozen again and asks the same.
                    App.SendMessage("OnApplicationPause",true);
                    App.SendMessage("OnApplicationPause",false);
                    Assert.AreEqual(GamePhase.Paused,App.Flow.Current);
                    yield return Frames(3);
                    Assert.IsTrue(App.Race.Resume());
                    yield return Until(() => App.Flow.Current == GamePhase.Coaching,"the race is frozen again");
                    yield return null;
                    page = Ui.Page;
                    Assert.AreEqual((tick,(Ability?)ability),(session.Tick,App.Race.Lesson.Awaiting));
                }
                var car = session.Race.Cars[0].State;
                var before = (car.ThrustCount,car.HopCount);
                Press(0,ability);
                yield return null;
                car = session.Race.Cars[0].State;
                Assert.AreEqual(GamePhase.Racing,App.Flow.Current);
                Assert.AreEqual(ability == Ability.Thrust ? (before.ThrustCount+1,before.HopCount) : (before.ThrustCount,before.HopCount+1),(car.ThrustCount,car.HopCount),"it works at once");
                LiftAll();
            }
            yield return Play();
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            Assert.AreEqual((alone.Tick,StateHash.Compute(alone.Race.Snapshot())),(session.Tick,StateHash.Compute(session.Race.Snapshot())));
            yield return Frames(3);
            CollectionAssert.IsEmpty(Directory.Exists(_folder) ? Directory.GetFiles(_folder).Select(Path.GetFileName).Where(f => f.StartsWith("lap") || f.StartsWith("tour") || f == MedalFile || f.StartsWith("challenge")) : Array.Empty<string>(),"the tutorial stores nothing");

            // Once more: it asks again.
            yield return Again();
            Assert.IsNull(App.Race.Lesson.Progress.ThrustAt);
            yield return Play();
            Assert.AreEqual((GamePhase.Coaching,asked[0].Tick),(App.Flow.Current,App.Race.Session.Tick));
        }
    }
}
