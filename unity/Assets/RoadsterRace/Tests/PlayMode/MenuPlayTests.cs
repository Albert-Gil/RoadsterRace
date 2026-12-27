using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Computer;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Saves;
using RoadsterRace.Runtime.UI;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>U3.2.5: Home, race setup, the garage, Settings, the touch test and the error screen.</summary>
    public sealed class MenuPlayTests : UiPlay
    {
        [UnityTest]
        public IEnumerator HomeLeadsToSetupAndEveryChoiceIsKept()
        {
            Assert.AreEqual("home",Ui.Page.Name);
            Assert.AreEqual(0,Camera.main.cullingMask,"a full page needs no circuit behind it");
            yield return Tap("Solo Race, vs 3 CPU");
            Assert.AreEqual(GamePhase.Setup,App.Flow.Current);
            Assert.AreEqual("setup",Ui.Page.Name);
            var settings = Ui.Settings;
            Assert.IsTrue(Item("Normal computer rivals").IsSelected && Item("2 laps").IsSelected && Item("Drawing view: Auto").IsSelected,"the web's defaults");
            yield return Tap("Hard computer rivals");
            yield return Tap("5 laps");
            yield return Tap("Drawing view: By sector");
            Assert.AreEqual((Difficulty.Hard,5,DrawingMode.Sectors),(settings.Difficulty,settings.Race.Laps,settings.Race.DrawingMode));
            Assert.IsTrue(Item("5 laps").IsSelected && !Item("2 laps").IsSelected);

            yield return Tap("Player 1, Stainless steel gray. Change driver");
            Assert.AreEqual("garage",Ui.Page.Name);
            yield return Tap("Crimson paint");
            Assert.AreEqual("crimson",settings.Race.Drivers[0].Paint);
            Assert.IsTrue(Item("Crimson paint").IsSelected && !Item("Stainless steel gray paint").IsSelected);
            yield return Tap("Done");
            Assert.IsTrue(Item("5 laps").IsSelected);
            Assert.IsNotNull(Item("Player 1, Crimson. Change driver"));

            int painting = Ui.Painting;
            for (int i = 0; i < 6; i++)
            {
                yield return Tap("Home");
                Assert.AreEqual("home",Ui.Page.Name);
                Assert.AreNotEqual(painting,Ui.Painting,"another painting on every visit");
                painting = Ui.Painting;
                yield return Tap("Solo Race, vs 3 CPU");
            }
            Assert.IsTrue(Item("Hard computer rivals").IsSelected);
        }

        [UnityTest]
        public IEnumerator SettingsApplyAtOnceAndGoBackWhereTheyCameFrom()
        {
            yield return Tap("Solo Race, vs 3 CPU");
            yield return Tap("Settings");
            Assert.AreEqual("settings",Ui.Page.Name);
            Assert.AreEqual(GamePhase.Setup,App.Flow.Current);
            Assert.IsTrue(Item("Sound").IsSelected);
            yield return Tap("Sound");
            Assert.IsFalse(Ui.Sound || Item("Sound").IsSelected);
            yield return Tap("Sound");
            Assert.IsTrue(Ui.Sound);
            yield return Tap("Race camera: Whole course");
            Assert.IsFalse(Ui.Settings.FollowCamera);
            yield return Tap("Race camera: Follow");
            Assert.IsTrue(Ui.Settings.FollowCamera);
            Ui.Settings.ZoomFactor = 1.5;
            yield return Tap("Reset race zoom");
            Assert.AreEqual(1,Ui.Settings.ZoomFactor);
            yield return Tap("Graphics: Low");
            Assert.AreEqual(GraphicsChoice.Low,Ui.Settings.Graphics);
            StringAssert.StartsWith("Fixed",Ui.GraphicsNote);
            yield return Tap("Graphics: Auto");
            StringAssert.Contains("on this device",Ui.GraphicsNote);
            yield return Tap("Close settings");
            Assert.AreEqual("setup",Ui.Page.Name);
            yield return Tap("Settings");
            yield return Tap("Home");
            Assert.AreEqual((GamePhase.Welcome,"home"),(App.Flow.Current,Ui.Page.Name));
            yield return Tap("Settings");
            yield return Tap("Home");
            Assert.AreEqual("home",Ui.Page.Name);
        }

        [UnityTest]
        public IEnumerator TheTestSceneIsBehindSettingsAndItsStatsLeadBack()
        {
            yield return Tap("Settings");
            yield return Tap("Test scene");
            Assert.AreEqual(GamePhase.Diagnostics,App.Flow.Current);
            Assert.IsNull(Ui.Page);
            Assert.AreNotEqual(0,Camera.main.cullingMask,"the circuit is drawn");
            // U3.2.9: the menu's dark ground stayed in front of it.
            var screens = Object.FindAnyObjectByType<UnityEngine.UIElements.UIDocument>().rootVisualElement;
            Assert.IsTrue(screens.resolvedStyle.display == UnityEngine.UIElements.DisplayStyle.None || screens.resolvedStyle.backgroundColor.a == 0,"and nothing covers it");
            yield return Tap(App.Layout[RoadsterRace.Runtime.Newport.Control.Stats].center);
            yield return Tap(App.Layout[RoadsterRace.Runtime.Newport.Control.Home].center);
            Assert.AreEqual((GamePhase.Welcome,"home"),(App.Flow.Current,Ui.Page.Name));
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex,screens.resolvedStyle.display,"Home shows");
            StringAssert.Contains("\"settings\"",Export());
        }

        /// <summary>
        /// U3.2.8.b.7: the test scene is left from Tahoe with Live on, however it was opened. Nothing of it stays: Home shows, the circuit
        /// is the one that is raced, and the export has one new run for Home and none in between.
        /// </summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator LeavingTheTestSceneLeavesNothingBehind([Values] bool fromSetup)
        {
            const string newport = "coastal-launch";
            if (fromSetup) yield return Tap("Solo Race, vs 3 CPU");
            yield return Tap("Settings");
            yield return Tap("Test scene");
            Assert.AreEqual(GamePhase.Diagnostics,App.Flow.Current);
            IEnumerator Press(RoadsterRace.Runtime.Newport.Control control) => Tap(App.Layout[control].center);
            yield return Press(RoadsterRace.Runtime.Newport.Control.Circuit);
            yield return Press(RoadsterRace.Runtime.Newport.Control.Live);
            Assert.IsTrue(App.Course.Tahoe && App.Live != null,"Live on Tahoe");
            yield return Frames(30);
            var before = Runs();
            Assert.AreEqual("snowy-tahoe",before[before.Count-1].CircuitId);
            yield return Press(RoadsterRace.Runtime.Newport.Control.Stats);
            yield return Press(RoadsterRace.Runtime.Newport.Control.Home);
            yield return Frames(10);

            Assert.AreEqual((GamePhase.Welcome,"home"),(App.Flow.Current,Ui.Page?.Name));
            Assert.AreEqual(newport,App.Course.id);
            Assert.IsNull(App.Live);
            Assert.AreEqual(0,App.Touches.Ink.Count);
            var gate = App.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Drawing start");
            Assert.IsFalse(gate.gameObject.activeInHierarchy,"the gate");
            for (int i = 1; i <= 4; i++) Assert.IsFalse(App.transform.Find("Roadster " + i).gameObject.activeInHierarchy,"car " + i);
            var after = Runs();
            // The first export ended the run that was open, so Live has a second one.
            CollectionAssert.AreEqual(new[] { ("snowy-tahoe","live-simulation-4"),(newport,"home") },after.Skip(before.Count),"no run in between");

            yield return OpenRace();
            Assert.AreEqual((newport,newport),(Ui.Circuit.Track.Id,App.Race.Session.Plan.Track.Id));
            Assert.AreEqual(newport,App.Course.id);
        }

        /// <summary>
        /// U3.2.9: what the owner compares in session B. The switch of the test scene counts in the real race at Medium, and the export says
        /// so. High and Low, chosen in Settings, stay as they are.
        /// </summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator TheMsaaSwitchCountsInTheRace()
        {
            var pipeline = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
            Ui.SetGraphics(GraphicsChoice.Medium);
            Assert.AreEqual((1,.5f),(pipeline.msaaSampleCount,pipeline.renderScale));
            yield return Tap("Settings");
            yield return Tap("Test scene");
            yield return Tap(App.Layout[RoadsterRace.Runtime.Newport.Control.Stats].center);
            yield return Tap(App.Layout[RoadsterRace.Runtime.Newport.Control.Msaa].center);
            yield return Tap(App.Layout[RoadsterRace.Runtime.Newport.Control.Home].center);
            Ui.SetGraphics(GraphicsChoice.High);
            Assert.AreEqual((4,2f/3),(pipeline.msaaSampleCount,pipeline.renderScale));
            Ui.SetGraphics(GraphicsChoice.Low);
            Assert.AreEqual((1,1f/3),(pipeline.msaaSampleCount,pipeline.renderScale));
            Ui.SetGraphics(GraphicsChoice.Medium);
            yield return OpenRace();
            yield return Frames(30);
            Assert.AreEqual(GamePhase.Racing,App.Flow.Current);
            Assert.AreEqual((4,.5f),(pipeline.msaaSampleCount,pipeline.renderScale));
            StringAssert.IsMatch("\"mode\"\\s*:\\s*\"race\"[^{}]*\"choice\"\\s*:\\s*\"Medium 4x MSAA\"",Export());
        }

        /// <summary>The runs of the export, in order. Only a run has these three side by side.</summary>
        private static List<(string CircuitId, string Mode)> Runs() =>
            System.Text.RegularExpressions.Regex.Matches(Export(),"\"circuitId\"\\s*:\\s*\"([^\"]*)\"\\s*,\\s*\"circuitName\"\\s*:\\s*\"[^\"]*\"\\s*,\\s*\"mode\"\\s*:\\s*\"([^\"]*)\"")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => (m.Groups[1].Value,m.Groups[2].Value)).ToList();

        public enum Failure { TheCircuitDoesNotLoad, TheCompilerFails, TheRaceBreaks }

        /// <summary>
        /// U3.2.8.b.12, PAR-038: whatever breaks shows the error screen; its button leads to Home, and from there a whole race works. The
        /// faults are planted, because nothing in the app is known to cause them.
        /// </summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator AfterAnErrorTheNextRaceWorks([Values] Failure failure)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            LogAssert.Expect(LogType.Exception,new System.Text.RegularExpressions.Regex(".+"));
            if (failure == Failure.TheCircuitDoesNotLoad)
            {
                yield return Tap("Solo Race, vs 3 CPU");
                typeof(UiHost).GetField("_loading",any).SetValue(Ui,System.Threading.Tasks.Task.FromException<RaceCircuit>(new System.IO.IOException("planted")));
            }
            else if (failure == Failure.TheCompilerFails)
            {
                yield return OpenDrawing();
                yield return Draw(1,1,lift: false);
                var end = On(Ui.Circuit.Example.Last());
                typeof(RaceCircuit).GetProperty("Track").SetValue(Ui.Circuit,null);
                Touch(1,Phase.Ended,end);
            }
            else
            {
                yield return OpenPreview();
                Assert.IsTrue(App.Race.Start(new RoadsterRace.Core.Host.RaceSetup(Ui.Circuit.Track,new RoadsterRace.Core.Route.CompiledRoute[1])));
            }
            yield return Until(() => App.Flow.Current == GamePhase.Error,"the error screen");
            yield return Frames(2);
            Assert.AreEqual("error",Ui.Page.Name);
            // No way but Home.
            foreach (GamePhase phase in System.Enum.GetValues(typeof(GamePhase))) Assert.AreEqual(phase == GamePhase.Welcome,App.Flow.CanGo(phase),phase.ToString());
            Assert.IsFalse(App.Race.Restart());
            yield return Tap("Try again");
            Assert.AreEqual((GamePhase.Welcome,"home"),(App.Flow.Current,Ui.Page.Name));
            Assert.IsNull(App.Race.Session);
            Assert.IsNull(Ui.Circuit,"the circuit is loaded again");

            yield return OpenRace();
            for (int i = 0; i < 100000 && App.Flow.Current is GamePhase.Countdown or GamePhase.Racing; i++) App.Race.Update(.05);
            yield return Frames(3);
            Assert.AreEqual((GamePhase.Results,"results"),(App.Flow.Current,Ui.Page.Name));
            Assert.IsTrue(App.Race.Session.Race.Cars.All(c => c.State.Finished));
        }

        [UnityTest]
        public IEnumerator EveryTouchStaysWithItsCornerInTheTouchTest()
        {
            yield return Tap("Settings");
            yield return Tap("Touch test");
            var page = (TouchTestPage)Ui.Page;
            Vector2 At(int player) => Item("Player " + player + " touch pad").Frame.center;
            Assert.Less(At(1).y,At(4).y);
            Assert.Less(At(1).x,At(2).x);
            for (int i = 1; i <= 4; i++) Touch(i,Phase.Began,At(i));
            yield return null;
            for (int i = 0; i < 4; i++) Assert.AreEqual((1,1),(page.Held(i),page.Presses(i)));
            // Player 1 slides into player 2's corner: nothing changes hands.
            Touch(1,Phase.Moved,At(2));
            yield return null;
            Assert.AreEqual((1,1),(page.Held(0),page.Held(1)));
            Touch(1,Phase.Ended,At(2));
            Touch(2,Phase.Canceled,At(2));
            yield return null;
            Assert.AreEqual((0,0),(page.Held(0),page.Cancels(0)));
            Assert.AreEqual((0,1),(page.Held(1),page.Cancels(1)),"only the cancelled one counts as cancelled");
            Assert.AreEqual((1,1),(page.Held(2),page.Held(3)),"the others are still held");
            for (int i = 3; i <= 4; i++) Touch(i,Phase.Ended,At(i));
            yield return null;
            yield return Tap("Reset counts");
            for (int i = 0; i < 4; i++) Assert.AreEqual((0,0,0),(page.Held(i),page.Presses(i),page.Cancels(i)));
            yield return Tap("Back to settings");
            Assert.AreEqual("settings",Ui.Page.Name);
        }

        [UnityTest]
        public IEnumerator TheNameIsTypedAboveTheKeyboardAndCleaned()
        {
            yield return Tap("Solo Race, vs 3 CPU");
            yield return Tap("Player 1, Stainless steel gray. Change driver");
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return Tap("Driver name");
                var page = (GaragePage)Ui.Page;
                Assert.IsTrue(page.Typing,"a tap gives it the keyboard");
                float keys = Ui.Frame().Screen.y*.4f;
                Ui.Keyboard = () => keys;
                yield return Frames(3);
                Assert.GreaterOrEqual(Item("Driver name").Frame.yMin,keys,"the name stays above the keyboard");
                Assert.IsFalse(Item("Done").Frame.height > 0,"only the car and the name stay");
                var field = Object.FindAnyObjectByType<UIDocument>().rootVisualElement.Q<TextField>();
                Assert.AreEqual(18,field.maxLength);
                field.value = "  José  Łukasz ";
                yield return null;
                field.Blur();
                Ui.Keyboard = () => 0;
                yield return Frames(3);
                Assert.IsFalse(page.Typing);
                Assert.AreEqual("José Łukasz",Ui.Settings.Race.Drivers[0].Name);
                Assert.AreEqual("José Łukasz",Item("Driver name").Value());
                Assert.Greater(Item("Done").Frame.height,0);
                yield return Tap("Driver name");
                field.value = "";
                yield return Tap("Done");
                if (Ui.Page.Name == "garage") yield return Tap("Done");
                Assert.IsNotNull(Item("Player 1, Stainless steel gray. Change driver"),"no name gives the default one");
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }

        [UnityTest]
        public IEnumerator EveryMenuFitsOnEveryIPhone()
        {
            var problems = new List<string>();
            yield return CheckLayout(problems);
            Ui.OpenSettings();
            yield return CheckLayout(problems);
            Ui.OpenTouchTest();
            yield return CheckLayout(problems);
            Ui.GoHome();
            // The longest name and paint.
            Ui.Settings.Race.Drivers[0].Name = "WWWWWWWWWWWWWWWWWW";
            Ui.GoSetup();
            yield return Frames(2);
            yield return CheckLayout(problems);
            Ui.OpenGarage();
            yield return CheckLayout(problems);
            yield return Go(GamePhase.Error);
            yield return CheckLayout(problems);
            Report(problems);
        }

        /// <summary>
        /// U3.2.8.b.5: one way out of the error screen, by touch and by screen reader, to Home.
        /// </summary>
        [UnityTest]
        public IEnumerator TheErrorScreenOffersOneWayOut()
        {
            yield return OpenDrawing();
            yield return Go(GamePhase.Error);
            Assert.AreEqual("error",Ui.Page.Name);
            Assert.IsNull(Ui.Drawing,"nothing of the failed race is kept");
            yield return ReaderOn();
            CheckReader();
            var controls = Ui.Page.Items.Where(i => i.IsControl).ToArray();
            Assert.AreEqual("Try again",controls.Single().Label);
            Assert.IsTrue(controls[0].IsEnabled);
            Assert.AreEqual(AccessibilityRole.Button,Node("Try again").role);
            yield return Tap("Try again");
            Assert.AreEqual((GamePhase.Welcome,"home"),(App.Flow.Current,Ui.Page.Name));
            Assert.IsNull(Ui.Circuit,"a clean start");
            Assert.IsNull(App.Race.Session);
            yield return Go(GamePhase.Setup,GamePhase.Error);
            Assert.IsTrue(ScreenReader.Invoke(Item("Try again")));
            yield return Frames(3);
            Assert.AreEqual("home",Ui.Page.Name);
        }

        [UnityTest]
        public IEnumerator AScreenReaderFindsAndUsesTheMenus()
        {
            Assert.IsNull(AssistiveSupport.activeHierarchy);
            yield return ReaderOn();
            CheckReader();
            Assert.AreEqual(AccessibilityRole.Header,Node("Roadster Race").role);
            Assert.IsTrue(ScreenReader.Invoke(Item("Solo Race, vs 3 CPU")));
            yield return Frames(3);
            CheckReader();
            Assert.AreEqual(AccessibilityRole.StaticText,Node("Newport Island, CLUB 2, 351 metres").role);
            Assert.IsTrue(ScreenReader.Invoke(Item("Hard computer rivals")));
            Assert.IsTrue((Node("Hard computer rivals").state & AccessibilityState.Selected) != 0,"the choice is spoken");
            foreach (string page in new[] { "Settings","Player 1, Stainless steel gray. Change driver" })
            {
                Assert.IsTrue(ScreenReader.Invoke(Item(page)));
                yield return Frames(3);
                CheckReader();
                if (page == "Settings") Assert.AreEqual(AccessibilityRole.Toggle,Node("Sound").role);
                else
                {
                    Assert.AreEqual("Player 1",Node("Driver name").value);
                    Assert.IsTrue(ScreenReader.Invoke(Item("Driver name")),"a double tap opens the name field");
                    Assert.IsTrue(((GaragePage)Ui.Page).Typing);
                }
                Ui.Back();
                yield return Frames(3);
            }
            yield return Go(GamePhase.Diagnostics);
            Assert.IsNull(AssistiveSupport.activeHierarchy,"the test scene has nothing to read");
        }

        [UnityTest]
        public IEnumerator PagesFadeInAndSlideOnlyWithoutReduceMotion()
        {
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Ui.Calm = false;
            Ui.OpenSettings();
            yield return null;
            Assert.Less(root[0].resolvedStyle.opacity,1);
            Assert.Greater(root[0].resolvedStyle.translate.x,0);
            yield return Until(() => root[0].resolvedStyle.opacity == 1,"the page is there",2);
            Assert.AreEqual(0,root[0].resolvedStyle.translate.x);
            Ui.Calm = true;
            Ui.Back();
            yield return null;
            Assert.AreEqual(0,root[0].resolvedStyle.translate.x);
            Assert.Less(root[0].resolvedStyle.opacity,1);
        }
    }
}
