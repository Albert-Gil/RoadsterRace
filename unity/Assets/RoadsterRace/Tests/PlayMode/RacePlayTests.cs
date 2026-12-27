using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.UI;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>U3.2.6: the stage screen, drawing, preview, the race, pause and results, with simulated fingers.</summary>
    public sealed class RacePlayTests : UiPlay
    {
        [UnityTest, Timeout(400000)]
        public IEnumerator ASoloRaceFromHomeToTheResultsAndAgain()
        {
            var runs = DiagnosticsRecorder.Instance.Session.Record.Runs;
            int before = runs.Count;
            yield return Tap("Solo Race, vs 3 CPU");
            yield return Tap("Start");
            Assert.AreEqual("stages",Ui.Page.Name);
            yield return Until(() => Ui.Circuit != null,"the circuit is read");
            yield return Tap("Draw now");
            Assert.AreEqual(GamePhase.Drawing,App.Flow.Current);
            Assert.AreNotEqual(0,Camera.main.cullingMask,"the circuit is behind the page");

            yield return Draw(1,1);
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the line is accepted: " + Ui.Drawing.Message);
            yield return Frames(3);
            Assert.AreEqual("preview",Ui.Page.Name);
            yield return Tap("Race this line");
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            Time.captureDeltaTime = 1/60f;
            yield return Frames(3);
            var session = App.Race.Session;
            Assert.AreEqual((4,2),(session.Race.Cars.Count,session.Plan.Laps));
            var state = session.Race.Cars[0].State;
            var presses = new List<(int Tick, Ability Ability)>();
            session.Stepped += now =>
            {
                if (state.ThrustCount > presses.Count(p => p.Ability == Ability.Thrust)) presses.Add((now.Tick-1,Ability.Thrust));
                if (state.HopCount > presses.Count(p => p.Ability == Ability.Hop)) presses.Add((now.Tick-1,Ability.Hop));
            };
            // The page of the countdown stays for the race.
            var page = Ui.Page;
            Assert.AreEqual("race",page.Name);
            Assert.IsFalse(Item("Thrust").IsEnabled,"the pads wait for the start");
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"the race starts");
            Assert.AreSame(page,Ui.Page);
            yield return Frames(90);
            Assert.IsTrue(Item("Thrust").IsEnabled);
            string rank = Item("Position").Value().Substring(0,1);
            CollectionAssert.Contains(Object.FindAnyObjectByType<UIDocument>().rootVisualElement.Query<Label>().ToList().Select(l => l.text),"P1 #" + rank,"the pad shows the place");

            // Two thumbs own their pads apart from each other.
            float scale = Ui.Frame().Scale;
            Rect thrust = Item("Thrust").Frame, hop = Item("Hop").Frame;
            Assert.AreEqual(73.6f*scale,thrust.width,.6f);
            Assert.AreEqual(66*scale,hop.width,.6f);
            Assert.Less((thrust.center-App.Race.Pads[Ability.Thrust].center).magnitude,1,"touched where it is drawn");
            Assert.Less((hop.center-App.Race.Pads[Ability.Hop].center).magnitude,1,"touched where it is drawn");
            Touch(1,Phase.Began,thrust.center);
            yield return null;
            Touch(2,Phase.Began,hop.center);
            yield return null;
            Assert.IsTrue(App.Race.Pads.Held(Ability.Thrust) && App.Race.Pads.Held(Ability.Hop));
            Touch(1,Phase.Canceled,thrust.center);
            yield return Frames(2);
            Assert.IsFalse(App.Race.Pads.Held(Ability.Thrust));
            Assert.IsTrue(App.Race.Pads.Held(Ability.Hop),"the other thumb keeps its pad");
            Touch(2,Phase.Ended,hop.center);
            yield return Frames(2);
            Assert.AreEqual((1,1),((int)state.ThrustCount,(int)state.HopCount),"each touch once");
            StringAssert.EndsWith("s",Item("Thrust").Value());

            // A call interrupts the race; it waits for the player.
            App.SendMessage("OnApplicationPause",true);
            App.SendMessage("OnApplicationPause",false);
            yield return Frames(3);
            Assert.AreEqual("paused",Ui.Page.Name);
            int tick = session.Tick;
            yield return Frames(10);
            Assert.AreEqual(tick,session.Tick);
            yield return Tap("Resume");
            Assert.AreEqual(GamePhase.Countdown,App.Flow.Current);
            yield return Until(() => App.Flow.Current == GamePhase.Results,"the race ends",300);
            yield return Frames(3);
            Assert.AreEqual("results",Ui.Page.Name);

            // The screens changed nothing: the same presses without any screen give the same race.
            var alone = new RaceSession(session.Plan);
            foreach (var (at,ability) in presses) Assert.IsTrue(alone.Press(at,0,ability));
            for (int i = 0; i < 100000 && alone.Phase != RacePhase.Results; i++) alone.Advance(1/60.0);
            Assert.AreEqual(session.Tick,alone.Tick);
            Assert.AreEqual(StateHash.Compute(alone.Race.Snapshot()),StateHash.Compute(session.Race.Snapshot()));

            // The table has every car in the order of the times, with the player's name.
            var places = Ui.Page.Items.Where(i => i.Value != null && i.Label.Contains(", ")).Select(i => i.Label).ToArray();
            var order = session.Race.Cars.Select((car,i) => (Time: car.State.FinishTime.Value,Name: Ui.Racers[i].Name)).OrderBy(c => c.Time).Select(c => c.Name).ToArray();
            Assert.AreEqual(4,places.Length,string.Join(" | ",places));
            for (int i = 0; i < 4; i++) StringAssert.Contains(order[i],places[i]);
            yield return Tap("Lap times");
            Assert.IsTrue(Item("Lap times").IsSelected);

            yield return Tap("Restart with the same lines");
            yield return Until(() => App.Race.Session != session && App.Flow.Current == GamePhase.Racing,"the same race again");
            Assert.AreSame(session.Plan,App.Race.Session.Plan);
            yield return null;
            // The menu works while a thumb stays on a pad.
            Touch(1,Phase.Began,thrust.center);
            yield return null;
            Assert.IsTrue(App.Race.Pads.Held(Ability.Thrust));
            yield return Tap("Pause race");
            Assert.AreEqual(GamePhase.Paused,App.Flow.Current);
            Assert.IsFalse(App.Race.Pads.Held(Ability.Thrust));
            Touch(1,Phase.Ended,thrust.center);
            yield return null;
            yield return Tap("New lines");
            Assert.AreEqual("drawing",Ui.Page.Name);
            Assert.AreEqual(0,Ui.Drawing.Session.Samples.Count);
            yield return Tap("Home");
            Assert.AreEqual(GamePhase.Welcome,App.Flow.Current);
            Assert.IsNull(Ui.Drawing);

            string[] modes = runs.Skip(before).Select(r => r.Context.Mode).ToArray();
            foreach (string mode in new[] { "setup","stages","drawing","preview","results" }) CollectionAssert.Contains(modes,mode,string.Join(" ",modes));
            Assert.IsTrue(modes.Any(m => m.StartsWith("race")),string.Join(" ",modes));
        }

        [UnityTest]
        public IEnumerator OneFingerDrawsAndAnInterruptionStartsAgain()
        {
            yield return OpenDrawing();
            var turn = Ui.Drawing;
            var line = Ui.Circuit.Drawing.ExampleLine();
            Touch(1,Phase.Began,On(line[line.Length/2]));
            yield return null;
            Touch(1,Phase.Ended,On(line[line.Length/2]));
            yield return Frames(3);
            Assert.AreEqual(DrawingTurn.MissedBox,turn.Message);
            Assert.IsNotNull(Item(DrawingTurn.MissedBox),"the message is on the screen and can be read out");

            yield return Draw(1,.4f,false);
            Assert.IsNull(turn.Message);
            int drawn = turn.Session.Samples.Count;
            Assert.Greater(drawn,20);
            // A second finger and a finger on the rail draw nothing.
            Touch(2,Phase.Began,On(line[line.Length*3/4]));
            yield return null;
            Touch(2,Phase.Moved,On(line[line.Length*3/4+3]));
            yield return null;
            Touch(2,Phase.Ended,On(line[line.Length*3/4+3]));
            yield return null;
            Assert.IsTrue(turn.Session.Pointer.HasValue);
            Assert.AreEqual(drawn,turn.Session.Samples.Count);
            Touch(1,Phase.Canceled,On(line[line.Length*4/10]));
            yield return Frames(3);
            Assert.AreEqual(DrawingTurn.Interrupted,turn.Message);
            Assert.AreEqual(0,turn.Session.Samples.Count);

            // Turning the phone cancels the stroke before the picture moves (one frame, one fit).
            yield return Draw(1,.4f,false);
            var measured = Ui.Frame;
            var other = Screens().First(s => s.Frame.Landscape != measured().Landscape).Frame;
            Ui.Frame = () => other;
            yield return Frames(3);
            Assert.AreEqual(DrawingTurn.Interrupted,turn.Message);
            Ui.Frame = measured;
            Touch(1,Phase.Ended,Vector2.one);
            yield return Frames(3);

            yield return Draw(1,.5f);
            Assert.AreEqual(GamePhase.Drawing,App.Flow.Current);
            Assert.IsNotNull(turn.Message,"half a lap is no lap");
            yield return Tap("Start again");
            Assert.AreNotSame(turn,Ui.Drawing);
            Assert.IsNull(Ui.Drawing.Message);
            yield return Tap("Race setup");
            Assert.AreEqual("setup",Ui.Page.Name);
            Assert.IsNull(Ui.Drawing);
        }

        [UnityTest]
        public IEnumerator ALapCanBeDrawnBySectors()
        {
            Ui.Settings.Race.DrawingMode = DrawingMode.Sectors;
            yield return OpenDrawing();
            var turn = Ui.Drawing;
            Assert.IsTrue(turn.Sectors.Value.Overview);
            yield return Tap("Start sector 1");
            Assert.IsFalse(turn.Sectors.Value.Overview);
            yield return Until(() => Item("Sector 1 of 2") != null,"the first sector");
            yield return Frames(5);
            yield return Draw(1,.45f);
            yield return Frames(5);
            Assert.IsTrue(turn.Session.CanContinue,turn.Message);
            Assert.IsNotNull(Item("Restart this sector"));
            int kept = turn.Session.Samples.Count;
            yield return Tap("Undo the last stroke");
            Assert.Less(turn.Session.Samples.Count,kept);
            yield return Frames(5);

            // The whole circuit in one stroke stays possible.
            yield return Tap("Start again");
            yield return Tap("Draw whole circuit");
            yield return Frames(5);
            yield return Draw(1,1);
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the line is accepted: " + Ui.Drawing.Message);
        }

        [UnityTest]
        public IEnumerator TheStagesGoOnByThemselvesButWaitForAScreenReader()
        {
            yield return Go(GamePhase.Setup);
            yield return Until(() => Ui.Circuit != null,"the circuit is read");
            Ui.StartRace();
            float opened = Time.realtimeSinceStartup;
            yield return Until(() => App.Flow.Current == GamePhase.Drawing,"three seconds later",10);
            Assert.Greater(Time.realtimeSinceStartup-opened,StagesPage.Seconds-.2f);
            yield return Go(GamePhase.Setup);
            yield return ReaderOn();
            Ui.StartRace();
            for (float end = Time.realtimeSinceStartup+StagesPage.Seconds+1; Time.realtimeSinceStartup < end;) yield return null;
            Assert.AreEqual("stages",Ui.Page.Name);
            CheckReader();
            Assert.IsTrue(ScreenReader.Invoke(Item("Draw now")));
            yield return Frames(3);
            Assert.AreEqual(GamePhase.Drawing,App.Flow.Current);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator EveryRaceScreenFitsOnEveryIPhone()
        {
            var problems = new List<string>();
            // Long words where the player's own can be.
            Ui.Settings.Race.Drivers[0].Name = "Maximiliana Wolf";
            Ui.Settings.Race.Laps = 6;
            Ui.Settings.Race.DrawingMode = DrawingMode.Sectors;
            yield return Go(GamePhase.Setup);
            yield return Until(() => Ui.Circuit != null,"the circuit is read");
            yield return ReaderOn();
            Ui.StartRace();
            yield return Frames(3);
            yield return CheckLayout(problems);
            AssistiveSupport.screenReaderStatusOverride = AssistiveSupport.ScreenReaderStatusOverride.ForceDisabled;
            Ui.BeginDrawing();
            yield return Frames(3);
            yield return CheckLayout(problems);
            yield return Tap("Start sector 1");
            yield return Frames(5);
            var line = Ui.Circuit.Drawing.ExampleLine();
            yield return Draw(1,.45f);
            yield return Frames(3);
            Touch(1,Phase.Began,On(line[0]));
            yield return null;
            Touch(1,Phase.Ended,On(line[0]));
            yield return Frames(3);
            Assert.AreEqual(DrawingTurn.MissedEnd,Ui.Drawing.Message);
            yield return CheckLayout(problems);
            yield return Tap("Start again");
            yield return Tap("Draw whole circuit");
            yield return Frames(5);
            yield return Draw(1,1);
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the line is accepted: " + Ui.Drawing.Message);
            yield return Frames(3);
            yield return CheckLayout(problems);
            yield return Go(GamePhase.Ready);
            yield return CheckLayout(problems);
            Ui.RaceThisLine();
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            Time.captureDeltaTime = .001f;
            yield return Frames(3);
            yield return CheckLayout(problems);
            Time.captureDeltaTime = 1/60f;
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"the race starts");
            Time.captureDeltaTime = .001f;
            yield return CheckLayout(problems);
            Assert.IsTrue(App.Race.Pause());
            yield return Frames(3);
            yield return CheckLayout(problems);
            Assert.IsTrue(App.Race.Resume());
            for (int i = 0; i < 100000 && App.Flow.Current != GamePhase.Results; i++) App.Race.Update(.05);
            yield return Frames(3);
            yield return CheckLayout(problems);
            yield return Tap("Lap times");
            yield return CheckLayout(problems);
            Report(problems);
        }

        [UnityTest]
        public IEnumerator AScreenReaderFindsAndUsesTheRaceScreens()
        {
            yield return OpenPreview();
            yield return ReaderOn();
            CheckReader();
            Assert.IsTrue(ScreenReader.Invoke(Item("Race this line")));
            yield return Racing();
            CheckReader();
            var state = App.Race.Session.Race.Cars[0].State;
            // A thumb on the pad that is also reported as an activation counts once.
            Touch(1,Phase.Began,Item("Thrust").Frame.center);
            yield return null;
            Touch(1,Phase.Ended,Item("Thrust").Frame.center);
            yield return null;
            ScreenReader.Invoke(Item("Thrust"));
            ScreenReader.Invoke(Item("Hop"));
            yield return Frames(4);
            Assert.AreEqual((1,1),((int)state.ThrustCount,(int)state.HopCount),"the second one was activated without a touch");
            StringAssert.IsMatch("^[1-4] of 4$",Item("Position").Value());
            Assert.IsTrue(ScreenReader.Invoke(Item("Pause race")));
            yield return Frames(3);
            CheckReader();
            Assert.AreEqual(AccessibilityRole.Toggle,Node("Sound").role);
            App.Race.Resume();
            for (int i = 0; i < 100000 && App.Flow.Current != GamePhase.Results; i++) App.Race.Update(.05);
            yield return Frames(3);
            CheckReader();
            Assert.IsTrue(ScreenReader.Invoke(Item("Lap times")));
            yield return Frames(3);
            CheckReader();
            Assert.IsTrue(ScreenReader.Invoke(Item("Draw new lines")));
            yield return Frames(3);
            CheckReader();
        }

        /// <summary>
        /// U3.2.8.b.1: a new text size or safe area builds the page again in the middle of a race. It then shows where the race is, and
        /// not the beginning of the countdown.
        /// </summary>
        [UnityTest]
        public IEnumerator ARebuiltRacePageShowsWhereTheRaceIs()
        {
            yield return OpenPreview();
            yield return ReaderOn();
            Ui.RaceThisLine();
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            // The race almost stands still while the page is checked.
            Time.captureDeltaTime = .0001f;
            yield return Frames(3);
            var session = App.Race.Session;
            var measured = Ui.Frame;
            var normal = measured();
            var narrow = new Rect(normal.Safe.x,normal.Safe.y,normal.Safe.width-30*normal.Scale,normal.Safe.height);
            var changes = new[]
            {
                ("larger text",new UiFrame(normal.Screen,normal.Safe,normal.Scale,1.35f)), ("another safe area",new UiFrame(normal.Screen,narrow,normal.Scale,normal.Text)),
            };
            var lights = typeof(RacePage).GetField("_lit",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var problems = new List<string>();
            IEnumerator Check(string when, string count, string under, int lit, string spoken)
            {
                foreach (var (change,frame) in changes)
                {
                    var before = Item("Race").Element;
                    Ui.Frame = () => frame;
                    yield return Frames(3);
                    Assert.AreEqual("race",Ui.Page.Name);
                    Assert.AreNotSame(before,Item("Race").Element,"the page was built again");
                    var labels = Item("Race").Element.Query<Label>().ToList();
                    var shown = (labels[0].text,labels[1].text,(int)lights.GetValue(Ui.Page),Node("Race").value);
                    if (shown != (count,under,lit,spoken)) problems.Add($"{when}, {change}: {shown}");
                }
                Ui.Frame = measured;
                yield return Frames(3);
            }
            foreach (int second in new[] { 3,2,1 })
            {
                for (int i = 0; i < 100 && session.CountdownSeconds > second; i++) App.Race.Update(.05);
                Assert.AreEqual((GamePhase.Countdown,second),(App.Flow.Current,session.CountdownSeconds));
                // The page has shown this second before it is built again.
                yield return Frames(2);
                yield return Check("second " + second,second.ToString(),"YOUR LINE. YOUR MOMENT.",4-second,"Starts in " + second);
            }
            for (int i = 0; i < 100 && App.Flow.Current != GamePhase.Racing; i++) App.Race.Update(.05);
            yield return Frames(3);
            yield return Check("racing","","",0,"Running");
            Report(problems);
        }

        /// <summary>
        /// Q216 A: racing frames create no garbage. The race moves on before each measured call, so that the clock really changes.
        /// Whole frames were compared with Unity's profiler; see ADR-0013.
        /// </summary>
        [UnityTest]
        public IEnumerator TheRacePageCreatesNoGarbage()
        {
            yield return OpenRace();
            yield return Frames(60);
            Touch(1,Phase.Began,Item("Thrust").Frame.center);
            Touch(2,Phase.Began,Item("Hop").Frame.center);
            yield return null;
            Touch(1,Phase.Ended,Item("Thrust").Frame.center);
            Touch(2,Phase.Ended,Item("Hop").Frame.center);
            yield return Frames(20);
            var recorder = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            recorder.FilterToCurrentThread();
            object kept = null;
            int Allocations(System.Action action)
            {
                recorder.enabled = false; recorder.enabled = true;
                action();
                recorder.enabled = false;
                return recorder.sampleBlockCount;
            }
            var counts = new List<int>();
            System.Action update = Ui.Update;
            // Three seconds, so that the ghost start ends and its message goes.
            for (int i = 0; i < 180; i++)
            {
                yield return null;
                App.Race.Update(1/60f);
                counts.Add(Allocations(update));
            }
            int control = Allocations(() => { for (int i = 0; i < 5; i++) kept = new byte[100]; });
            recorder.CollectFromAllThreads();
            Assert.AreEqual(5,control,"the measurement sees deliberate garbage " + kept);
            Assert.AreEqual(0,counts.Max(),string.Join(" ",counts));
        }
    }
}
