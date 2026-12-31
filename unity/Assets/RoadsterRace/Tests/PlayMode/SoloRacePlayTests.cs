using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.State;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Saves;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Sounds;
using RoadsterRace.Runtime.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>U3.2.7: the whole of Solo Race, connected: from Home to the results and on, with simulated fingers. Not device evidence.</summary>
    public sealed class SoloRacePlayTests : UiPlay
    {
        private static readonly int PaintId = Shader.PropertyToID("_Paint"), FinishId = Shader.PropertyToID("_Finish");

        private Material Body(int car) => App.transform.Find("Roadster " + (car+1)).GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
        private float Height => Camera.main.transform.position.y;
        private float Share => (float)(Ui.Circuit.Camera.View.Pose.Distance/Ui.Circuit.Camera.View.Frame.Course.Distance);

        private IEnumerator Finish()
        {
            for (int i = 0; i < 100000 && App.Flow.Current is GamePhase.Countdown or GamePhase.Racing; i++) App.Race.Update(.05);
            yield return Frames(3);
            Assert.AreEqual((GamePhase.Results,"results"),(App.Flow.Current,Ui.Page.Name));
        }

        /// <summary>The race that these presses give without any screen.</summary>
        private static (string Hash, int Ticks, string Took) Alone(RacePlan plan, IEnumerable<(int Tick, Ability Ability)> presses)
        {
            var alone = new RaceSession(plan);
            var took = Effects(alone);
            foreach (var (at,ability) in presses) Assert.IsTrue(alone.Press(at,0,ability));
            for (int i = 0; i < 100000 && alone.Phase != RacePhase.Results; i++) alone.Advance(1/60.0);
            return End(alone,took);
        }

        private static (string Hash, int Ticks, string Took) End(RaceSession session, List<(int Tick, Ability Ability)> took) =>
            (StateHash.Compute(session.Race.Snapshot()).ToString(),session.Tick,string.Join(" ",took));

        /// <summary>The presses that the player's car obeys, with the tick for which they counted; a car ignores some.</summary>
        private static List<(int Tick, Ability Ability)> Effects(RaceSession session)
        {
            var state = session.Race.Cars[0].State;
            var took = new List<(int Tick, Ability Ability)>();
            double thrusts = 0, hops = 0;
            session.Stepped += now =>
            {
                if (state.ThrustCount > thrusts) took.Add((now.Tick-1,Ability.Thrust));
                if (state.HopCount > hops) took.Add((now.Tick-1,Ability.Hop));
                (thrusts,hops) = (state.ThrustCount,state.HopCount);
            };
            return took;
        }

        /// <summary>
        /// The gate of U3.2.7: the full path in each difficulty with the three actions of the results, the chosen paint on the car, and a
        /// race that is bit for bit the one without any screen. The presses are noted when the finger lands, not when the car obeys, so
        /// that a press that is lost or late on its way to the race is found (U3.2.8.b.8).
        /// </summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator TheFullPathInEachDifficulty([ValueSource(nameof(Ways))] (Difficulty Difficulty, string Paint, string Id) way)
        {
            var paint = Paint.Of(way.Id);
            yield return Tap("Solo Race, vs 3 CPU");
            // The app rolls the CPU lines at every visit. With the same ones each time, the presses below always count.
            typeof(UiHost).GetField("_seed",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(Ui,1);
            // The warm-up has dressed the cars already, so the paint has to change for the race itself.
            yield return Until(() => Ui.Circuit != null,"the circuit is loaded");
            yield return Tap(way.Difficulty + " computer rivals");
            yield return Tap("1 lap");
            yield return Tap(Ui.Page.Items.First(i => i.Label.EndsWith("Change driver")).Label);
            yield return Tap(way.Paint + " paint");
            yield return Tap("Done");
            yield return Tap("Start");
            if (Ui.Page.Name == "stages") yield return Tap("Draw now");
            yield return Draw(1,1);
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the line is accepted: " + Ui.Drawing.Message);
            yield return Frames(3);
            yield return Tap("Race this line");
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            Time.captureDeltaTime = 1/60f;
            yield return null;
            var session = App.Race.Session;
            Assert.IsNotNull(session.Standings,"the places are ready with the race");
            StringAssert.IsMatch("^[1-4] of 4$",Item("Position").Value(),"and on the screen from the first moment");
            for (int car = 0; car < 4; car++)
            {
                var own = Ui.Racers[car].Paint;
                Assert.AreEqual((Vector4)own.Color.linear,Body(car).GetVector(PaintId),own.Name + " on car " + (car+1));
                Assert.AreEqual(own.Id == "glacier" ? .86f : .5f,Body(car).GetVector(FinishId).x,own.Name + " finish");
            }
            Assert.AreSame(paint,Ui.Racers[0].Paint);

            // A finger that is put down now lands before the next tick, whatever the app does with it.
            var landed = new List<(int Tick, Ability Ability)>();
            var took = Effects(session);
            void Land(int id, Ability ability)
            {
                Touch(id,Phase.Began,App.Race.Pads[ability].center);
                if (App.Flow.Current == GamePhase.Racing && !session.Race.Cars[0].State.Finished) landed.Add((session.Tick,ability));
            }
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"the race starts");
            for (int frame = 0; App.Flow.Current != GamePhase.Results && frame < 30000; frame++)
            {
                if (frame % 400 == 40) Land(1,Ability.Thrust);
                if (frame % 400 == 60) Touch(1,Phase.Ended,App.Race.Pads[Ability.Thrust].center);
                if (frame % 800 == 200) Land(2,Ability.Hop);
                if (frame % 800 == 220) Touch(2,Phase.Ended,App.Race.Pads[Ability.Hop].center);
                yield return null;
            }
            yield return Frames(3);
            Assert.AreEqual((GamePhase.Results,"results"),(App.Flow.Current,Ui.Page.Name));
            var raced = End(session,took);
            Assert.AreEqual(Alone(session.Plan,landed),raced,"the screens changed the race");
            Assert.IsTrue(took.Any(p => p.Ability == Ability.Thrust) && took.Any(p => p.Ability == Ability.Hop),"both pads did something: " + raced.Took);
            CollectionAssert.AreEqual(landed,took,"a press that the car ignores could be lost without a trace: choose another moment for it");
            Debug.Log($"[U3.2.7] {way.Difficulty}: {session.Tick} ticks, {landed.Count} presses landed, {took.Count} took effect, hash {raced.Hash}");
            // The comparison notices a Hop that is dropped, one tick late or never made.
            var hop = took.First(p => p.Ability == Ability.Hop);
            Assert.Contains(hop,landed);
            foreach (var (fault,presses) in new[]
            {
                ("dropped",landed.Where(p => p != hop)), ("late",landed.Select(p => p == hop ? (p.Tick+1,p.Ability) : p)), ("extra",landed.Append((hop.Tick-60,Ability.Hop))),
            }) Assert.AreNotEqual(Alone(session.Plan,presses),raced,"a Hop is " + fault);

            yield return Tap("Restart with the same lines");
            yield return Until(() => App.Race.Session != session && App.Flow.Current == GamePhase.Racing,"the same race again");
            Assert.AreSame(session.Plan,App.Race.Session.Plan);
            Assert.AreEqual((Vector4)paint.Color.linear,Body(0).GetVector(PaintId),"the paint stays");
            yield return Finish();
            yield return Tap("Draw new lines");
            Assert.AreEqual((GamePhase.Drawing,0),(App.Flow.Current,Ui.Drawing.Session.Samples.Count));
            Assert.IsNull(App.Race.Session);
            yield return Draw(1,1);
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"another line: " + Ui.Drawing.Message);
            yield return Frames(3);
            yield return Tap("Race this line");
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"another race");
            yield return Finish();
            yield return Tap("Home");
            Assert.AreEqual((GamePhase.Welcome,"home"),(App.Flow.Current,Ui.Page.Name));
        }

        private static readonly (Difficulty, string, string)[] Ways =
        {
            (Difficulty.Easy,"Crimson","crimson"), (Difficulty.Normal,"Stainless steel gray","glacier"), (Difficulty.Hard,"Ultraviolet","ultraviolet"),
        };

        /// <summary>PAR-053 and PAR-065: the camera follows the player's car, two fingers beside the pads zoom, and the zoom is kept.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator TheCameraFollowsThePlayerAndTwoFingersZoom()
        {
            Ui.Settings.FollowCamera = true;
            yield return OpenPreview();
            float whole = Height, shadows = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset.shadowDistance;
            Ui.RaceThisLine();
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            Time.captureDeltaTime = 1/60f;
            yield return Frames(30);
            Assert.AreEqual(whole,Height,.01f,"the countdown shows the whole course");
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"the race starts");
            yield return Frames(120);
            float near = Share;
            Assert.Less(near,.7f);
            Assert.Less(UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset.shadowDistance,shadows*.8f,"the shadows are as fine as the picture");
            var at = Camera.main.WorldToViewportPoint(App.transform.Find("Roadster 1").position);
            Assert.IsTrue(at.x > .2f && at.x < .8f && at.y > .2f && at.y < .8f,"the car is in the middle: " + at);

            // A thumb on a pad and a finger on the course are not two fingers on the course.
            var frame = Ui.Frame();
            Vector2 middle = frame.Screen/2, thrust = App.Race.Pads[Ability.Thrust].center;
            float apart = frame.Screen.x*.1f;
            var zoom = Ui.Circuit.Camera.Zoom;
            Touch(1,Phase.Began,thrust);
            Touch(2,Phase.Began,middle);
            yield return null;
            Touch(2,Phase.Moved,middle-new Vector2(apart,0));
            yield return null;
            Assert.AreEqual(1,zoom.Factor);
            Touch(3,Phase.Began,middle+new Vector2(apart,0));
            yield return null;
            Assert.IsTrue(zoom.Pinching && App.Race.Pads.Held(Ability.Thrust),"both at once");
            Touch(3,Phase.Moved,middle);
            yield return null;
            Assert.AreEqual(2,zoom.Factor,.6f,"half as far apart is twice as much road");
            float kept = (float)zoom.Factor;
            Assert.Greater(kept,1.2f);
            foreach (int id in new[] { 1,2,3 }) Touch(id,Phase.Ended,middle);
            yield return Frames(90);
            Assert.Greater(Share,near*1.15f);
            Assert.AreEqual(1,Ui.Settings.ZoomFactor,"storing can take a frame, so it waits");

            Assert.IsTrue(App.Race.Pause());
            yield return Frames(3);
            Assert.AreEqual(kept,Ui.Settings.ZoomFactor,1e-6);
            yield return Until(() => !Ui.Circuit.Camera.View.Gliding,"back to the whole course");
            Assert.AreEqual(whole,Height,.01f);
            // What the settings do on Home; the next race has to notice.
            Ui.Settings.ZoomFactor = 1;
            Assert.IsTrue(App.Race.Resume());
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"goes on");
            yield return Frames(120);
            Assert.AreEqual(1,zoom.Factor);
            Assert.AreEqual(near,Share,.1f);

            Ui.Settings.FollowCamera = false;
            yield return Frames(60);
            yield return Until(() => !Ui.Circuit.Camera.View.Gliding,"the whole course when the player wants it");
            Assert.AreEqual(whole,Height,.01f);
            Ui.Settings.FollowCamera = true;
            yield return Frames(60);
            Assert.Less(Share,.7f);
            // Reduce Motion: back to the whole course at once, without the glide.
            Ui.Calm = true;
            Assert.IsTrue(App.Race.Pause());
            yield return Frames(2);
            Assert.AreEqual(whole,Height,.01f,"no glide with Reduce Motion");
            Ui.Calm = false;
            Assert.IsTrue(App.Race.Resume());
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"the race again");
            yield return Frames(60);
            var player = App.Race.Session.Race.Cars[0].State;
            for (int i = 0; i < 100000 && !player.Finished; i++) App.Race.Update(1/60.0);
            yield return Frames(2);
            if (App.Flow.Current == GamePhase.Racing) Assert.IsFalse(Ui.Circuit.Camera.View.Racing,"after his finish the player sees the others");
            yield return Finish();
            Assert.IsTrue(App.Race.Restart());
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"again");
            yield return Frames(2);
            Assert.AreEqual(whole,Height,.01f,"every race begins with the whole course");
        }

        /// <summary>
        /// U3.2.8.b.9: the results come one frame after the player's finish, while the camera is on its way back. The next race still
        /// begins with the whole course.
        /// </summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator AFinishRightBeforeTheResultsLeavesNoGlide()
        {
            Ui.Settings.FollowCamera = true;
            Ui.Calm = false;
            yield return OpenPreview();
            float whole = Height;
            // One person: with several the camera stays on their cars until the last one is home. A recorded race with rivals who are slower.
            var race = ModePlayTests.Newport.Races.First(r => r.Set == "solo-u2" && r.Difficulty == Difficulty.Easy);
            var line = App.Race.Compile(Ui.Circuit.Track,race.Lines[0]);
            yield return Until(() => line.IsCompleted,"the recorded line");
            Assert.IsTrue(line.Result.Ok);
            Assert.IsTrue(App.Race.Start(new RaceSetup(Ui.Circuit.Track,line.Result.Route) { Rivals = race.Cars-1, Difficulty = Difficulty.Easy, Seed = race.Seed }));
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"the race starts");
            Time.captureDeltaTime = 1/60f;
            yield return Frames(90);
            Assert.Less(Height,whole*.9f,"the camera follows the player");
            var cars = App.Race.Session.Race.Cars;
            for (int i = 0; i < 100000 && !cars[0].State.Finished; i++) App.Race.Update(1/60.0);
            Assert.AreEqual((true,true,GamePhase.Racing),(cars[0].State.Finished,cars.Any(c => !c.State.Finished),App.Flow.Current),"the player is not the last, tick " + App.Race.Session.Tick);
            yield return null;
            Assert.IsTrue(Ui.Circuit.Camera.View.Gliding,"on the way back");
            Assert.Less(Height,whole*.95f);
            for (int i = 0; i < 100000 && App.Flow.Current == GamePhase.Racing; i++) App.Race.Update(1/60.0);
            Assert.AreEqual(GamePhase.Results,App.Flow.Current);
            yield return null;
            Assert.IsTrue(App.Race.Restart());
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"again");
            yield return null;
            Assert.IsFalse(Ui.Circuit.Camera.View.Gliding);
            Assert.AreEqual(whole,Height,.01f,"the next race begins with the whole course");
        }

        // ---- The first half second of the results (U3.2.8.b.13, OI-26)

        private float _opened;
        private Vector2[] _pads;
        private RaceSession _raced;

        /// <summary>An iPhone 16 Pro with its layout in points, small enough for the test's screen: UI Toolkit finds no control outside it.</summary>
        private static UiFrame Phone(bool side)
        {
            var phone = Screens().First(s => s.Name == (side ? "16 Pro on its side, text 1" : "16 Pro, text 1")).Frame;
            float by = Mathf.Min(1,Screen.width/phone.Screen.x,Screen.height/phone.Screen.y);
            return new UiFrame(phone.Screen*by,new Rect(phone.Safe.position*by,phone.Safe.size*by),phone.Scale*by,1);
        }


        /// <summary>A race on this phone, up to the frame in which the results open.</summary>
        private IEnumerator OpenResults(bool side)
        {
            var frame = Phone(side);
            Ui.Frame = () => frame;
            yield return OpenRace();
            _raced = App.Race.Session;
            _pads = new[] { App.Race.Pads[Ability.Thrust].center,App.Race.Pads[Ability.Hop].center };
            for (int i = 0; i < 100000 && App.Flow.Current == GamePhase.Racing; i++) App.Race.Update(.05);
            yield return Until(() => Ui.Page is ResultsPage,"the results open");
            _opened = Time.unscaledTime;
        }

        private float Since => Time.unscaledTime-_opened;

        private void NothingHappened(string what)
        {
            Assert.AreEqual((GamePhase.Results,"results",false),(App.Flow.Current,Ui.Page.Name,App.Race.Preparing),$"{what}, {Since:0.000} s after the results opened");
            Assert.AreSame(_raced,App.Race.Session,what);
            Assert.IsTrue(Item("Result").IsSelected,what);
        }

        private void NothingIsLit(string what)
        {
            foreach (var item in Ui.Page.Items.Where(i => i.IsControl))
                Assert.IsFalse((bool)item.Element.GetType().GetProperty("Held").GetValue(item.Element),what + " lights up " + item.Label);
        }

        /// <summary>A thumb that is late for a pad lands where Restart now is. The results stay, also when it is lifted after the half second.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator AThumbThatIsLateForAPadLeavesTheResults([Values(Ability.Thrust,Ability.Hop)] Ability pad, [Values(false,true)] bool side)
        {
            yield return OpenResults(side);
            int taps = 0;
            for (; Since < .4f; taps++)
            {
                yield return Tap(_pads[taps%2]);
                NothingHappened("tap " + taps);
            }
            Assert.GreaterOrEqual(taps,4,"both pads, more than once");
            Assert.IsTrue(Item("Restart with the same lines").Frame.Contains(_pads[0]),"Restart lies under Thrust, or this proves nothing");
            Assert.AreEqual(!side,Item("Restart with the same lines").Frame.Contains(_pads[1]),"and under Hop on an upright phone");
            var held = _pads[pad == Ability.Thrust ? 0 : 1];
            Touch(1,Phase.Began,held);
            yield return null;
            Assert.Less(Since,.5f,"it began in time");
            NothingIsLit("a thumb");
            yield return Until(() => Since > .7f,"longer than the page waits");
            NothingIsLit("a thumb that stays");
            Touch(1,Phase.Ended,held);
            yield return Frames(3);
            NothingHappened("a thumb that stayed");
            // The control: the same tap, later, does restart the race.
            yield return Tap(_pads[0]);
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the same tap restarts the race now",10);
            Debug.Log($"[U3.2.8.b.13] {pad}, side {side}: {taps} early taps, frame step {Time.unscaledDeltaTime:0.0000} s");
        }

        /// <summary>No button of the page takes an early touch, and each action works with the first later one.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator TheResultsTakeTouchesAfterHalfASecond([Values("Restart with the same lines","Draw new lines","Home")] string action, [Values(false,true)] bool side)
        {
            yield return OpenResults(side);
            // The page has its layout only after its first frame.
            yield return null;
            var controls = Ui.Page.Items.Where(i => i.IsControl).ToArray();
            CollectionAssert.AreEquivalent(new[] { "Home","Result","Lap times","Draw new lines","Restart with the same lines" },controls.Select(i => i.Label));
            foreach (var control in controls)
            {
                Assert.Less(Since,.45f,"still early");
                yield return Tap(control.Frame.center);
                NothingHappened("early on " + control.Label);
            }
            // One frame for the moment the page was built and one for this test's own clock.
            yield return Until(() => Since >= .5f+2/60f,"half a second");
            yield return Tap(Item(action).Frame.center);
            yield return Until(() => App.Flow.Current == (action == "Home" ? GamePhase.Welcome : action == "Draw new lines" ? GamePhase.Drawing : GamePhase.Countdown),action,10);
        }

        /// <summary>Turning the phone builds the page again. That neither ends the half second nor begins another one.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator TurningThePhoneKeepsTheHalfSecond()
        {
            yield return OpenResults(false);
            var side = Phone(true);
            var upright = Phone(false);
            Ui.Frame = () => side;
            yield return Frames(3);
            yield return Tap(Item("Restart with the same lines").Frame.center);
            Assert.Less(Since,.5f);
            NothingHappened("after a turn");
            yield return Until(() => Since >= .5f+2/60f,"half a second");
            Ui.Frame = () => upright;
            yield return Frames(3);
            yield return Tap(Item("Restart with the same lines").Frame.center);
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"no second wait",10);
        }

        /// <summary>PAR-032: turning the phone pauses the countdown and the race, and the player goes on when he wants to.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator TurningThePhonePausesTheRace()
        {
            var measured = Ui.Frame;
            var upright = Screens().First(s => !s.Frame.Landscape).Frame;
            var side = Screens().First(s => s.Frame.Landscape && s.Name.StartsWith("SE")).Frame;
            Ui.Frame = () => upright;
            yield return OpenPreview();
            Ui.RaceThisLine();
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            Time.captureDeltaTime = 1/60f;
            yield return Frames(10);
            Ui.Frame = () => side;
            yield return Frames(3);
            Assert.AreEqual((GamePhase.Paused,"paused"),(App.Flow.Current,Ui.Page.Name),"in the countdown");
            Assert.IsTrue(App.Race.Resume());
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"the race starts");
            yield return Frames(60);
            Touch(1,Phase.Began,App.Race.Pads[Ability.Thrust].center);
            yield return null;
            Assert.IsTrue(App.Race.Pads.Held(Ability.Thrust));
            Ui.Frame = () => upright;
            yield return Frames(3);
            Assert.AreEqual((GamePhase.Paused,"paused"),(App.Flow.Current,Ui.Page.Name),"in the race");
            Assert.IsFalse(App.Race.Pads.Held(Ability.Thrust));
            int tick = App.Race.Session.Tick;
            yield return Frames(20);
            Assert.AreEqual(tick,App.Race.Session.Tick);
            // Another safe area on the same side is no turn.
            Assert.IsTrue(App.Race.Resume());
            yield return Until(() => App.Flow.Current == GamePhase.Racing,"goes on");
            var moved = new UiFrame(upright.Screen,new Rect(0,0,upright.Screen.x,upright.Screen.y-9),upright.Scale,1);
            Ui.Frame = () => moved;
            yield return Frames(5);
            Assert.AreEqual(GamePhase.Racing,App.Flow.Current);
            Touch(1,Phase.Ended,Vector2.zero);
            Ui.Frame = measured;
            yield return Frames(2);
        }

        [UnityTest]
        public IEnumerator TheChoicesAreThereAtTheNextStart()
        {
            string path = Path.Combine(Application.temporaryCachePath,"roadster-start-" + Guid.NewGuid().ToString("N"));
            BootstrapInfo.Saves = new SaveFolder(path);
            try
            {
                yield return Close();
                yield return Open();
                yield return Tap("Solo Race, vs 3 CPU");
                yield return Tap("Hard computer rivals");
                yield return Tap("5 laps");
                yield return Tap("Player 1, Stainless steel gray. Change driver");
                yield return Tap("Cobalt blue paint");
                yield return Tap("Done");
                yield return Tap("Settings");
                yield return Tap("Sound");
                yield return Tap("Race camera: Whole course");
                yield return Tap("Graphics: Low");
                yield return Close();
                yield return Open();
                var settings = Ui.Settings;
                Assert.AreEqual((5,"cobalt",false,GraphicsChoice.Low),(settings.Race.Laps,settings.Race.Drivers[0].Paint,settings.FollowCamera,settings.Graphics));
                Assert.AreEqual((Difficulty.Normal,true),(settings.Difficulty,Ui.Sound),"these two last until the app closes, as on the web");
                Assert.AreEqual(1f/3,UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset.renderScale,1e-4f,"the stored graphics are applied");
            }
            finally
            {
                BootstrapInfo.Saves = NoSaves.None;
                if (Directory.Exists(path)) Directory.Delete(path,true);
            }
        }

        private new IEnumerator Close()
        {
            base.Close();
            yield return null;
        }

        /// <summary>U3.3.17: iPhone session B exported no stroke, although four laps were drawn on this screen.</summary>
        [UnityTest]
        public IEnumerator EveryStrokeOfTheDrawingScreenIsInTheExport()
        {
            yield return NewRecord();
            var probe = DiagnosticsRecorder.Instance.InkLatency;
            yield return OpenDrawing();
            int before = probe.Samples.Count;
            // Far from the gate no stroke begins, so there is nothing to time.
            Touch(4,Phase.Began,On(Ui.Circuit.Drawing.ExampleLine()[200]));
            yield return Frames(2);
            Touch(4,Phase.Ended,On(Ui.Circuit.Drawing.ExampleLine()[200]));
            yield return Frames(2);
            Assert.AreEqual(before,probe.Samples.Count,"a touch that draws nothing");
            var line = Ui.Circuit.Drawing.ExampleLine();
            Touch(1,Phase.Began,On(line[0]));
            yield return Frames(2);
            Assert.AreEqual(before+1,probe.Samples.Count);
            Picture();
            for (int i = 1; i < 20; i++)
            {
                Touch(1,Phase.Moved,On(line[i]));
                yield return null;
            }
            Touch(1,Phase.Ended,On(line[20]));
            yield return Frames(2);
            Assert.AreEqual(before+1,probe.Samples.Count,"one for the stroke, however many points it has");
            yield return Draw(2,1);
            yield return Until(() => App.Flow.Current == GamePhase.Preview,"the line is accepted: " + Ui.Drawing.Message);
            Assert.AreEqual(before+2,probe.Samples.Count);
            foreach (var sample in probe.Samples.Skip(before)) Assert.That(sample.UpdateMs,Is.InRange(0,1000));
            Assert.GreaterOrEqual(probe.Samples[before].SubmitMs ?? -1,probe.Samples[before].UpdateMs,"the picture with it was submitted afterwards");
            var ink = Export().Element("inkLatencyProxy");
            Assert.AreEqual(before+2,ink.Element("samples").Elements().Count(),ink.ToString());
        }

        /// <summary>U3.3.17: a stop of 150 ms planted where the test scene opens is named in the export, with the parts that were measured.</summary>
        [UnityTest]
        public IEnumerator TheExportNamesWhatTheAppDidInALongFrame()
        {
            yield return NewRecord();
            yield return Go(GamePhase.Setup);
            void Stop(GamePhase from, GamePhase to) => System.Threading.Thread.Sleep(150);
            App.Flow.Changed += Stop;
            Assert.IsTrue(App.Flow.Go(GamePhase.Diagnostics));
            App.Flow.Changed -= Stop;
            Picture();
            yield return Frames(12);
            var frames = Export().Element("longFrames");
            Assert.AreEqual("0",frames.Element("dropped").Value);
            var frame = frames.Element("frames").Elements().Single(f => f.ToString().Contains("goes to Diagnostics"));
            Debug.Log("[U3.3.17] " + frame);
            Assert.GreaterOrEqual((double)frame.Element("ms"),150);
            var did = frame.Element("did").Elements().ToDictionary(d => d.Element("what").Value,d => d.Element("ms").Value);
            foreach (string part in new[] { "opens the test scene","updates the app","prepares the picture","sounds of the phase" })
                Assert.IsTrue(did.TryGetValue(part,out string ms) && ms.Length > 0,part + " is measured: " + frame);
            CollectionAssert.Contains(did.Keys,"fits the circuit to the screen");
        }

        /// <summary>
        /// A test process draws no picture of its own accord. Without a graphics card, as in the export's own test run, Unity says that it
        /// cannot create its textures, and still goes through the steps of the picture, which is what these tests look at.
        /// </summary>
        private static void Picture()
        {
            bool card = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            LogAssert.ignoreFailingMessages = !card;
            Camera.main.Render();
            LogAssert.ignoreFailingMessages = false;
        }

        /// <summary>
        /// One recorder lives as long as the process, and its lists end at a fixed length: in a full run the tests before had filled
        /// the one of the long frames. A test about what is recorded begins with an empty record.
        /// </summary>
        private static IEnumerator NewRecord()
        {
            UnityEngine.Object.DestroyImmediate(DiagnosticsRecorder.Instance.gameObject);
            var host = new GameObject("Diagnostics");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<DiagnosticsRecorder>();
            host.AddComponent<DiagnosticsOverlay>();
            yield return Frames(2);
        }

        private static System.Xml.Linq.XElement Export()
        {
            var result = DiagnosticsRecorder.Instance.Export(false);
            File.Delete(result.Path);
            return DiagnosticsRecorderTests.Read(result.Json);
        }

        /// <summary>The warm-up is a race that nobody sees, hears or can touch, and it runs once.</summary>
        [UnityTest]
        public IEnumerator TheWarmUpStaysBehindTheMenu()
        {
            yield return Tap("Solo Race, vs 3 CPU");
            int rehearsed = 0;
            for (float end = Time.realtimeSinceStartup+60; Ui.Circuit == null && Time.realtimeSinceStartup < end;)
            {
                if (Ui.Rehearsing != null) rehearsed++;
                Assert.AreEqual((GamePhase.Setup,"setup"),(App.Flow.Current,Ui.Page.Name));
                Assert.IsNull(App.Race.Session);
                yield return null;
            }
            Assert.IsNotNull(Ui.Circuit);
            Assert.Greater(rehearsed,30);
            Assert.IsNull(Ui.Rehearsing);
            yield return null;
            Assert.AreEqual(0,Camera.main.cullingMask);
            Assert.IsFalse(Enumerable.Range(1,4).Any(i => App.transform.Find("Roadster " + i).gameObject.activeSelf));
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue))) Assert.AreEqual(cue == SoundCue.UiSelect ? 1 : 0,App.Sound.Played(cue),cue.ToString());
            yield return Tap("Home");
            Assert.IsNull(Ui.Circuit);
            yield return Tap("Solo Race, vs 3 CPU");
            while (Ui.Circuit == null)
            {
                Assert.IsNull(Ui.Rehearsing,"once is enough");
                yield return null;
            }
        }

        /// <summary>U3.2.8.b.4: the drawing is let go when the race begins, however the player goes on, and the race does not need it.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator ARaceKeepsNoDrawing()
        {
            var kept = new List<string>();
            void Look(string where)
            {
                if (Ui.Drawing != null) kept.Add(where);
            }
            yield return OpenPreview();
            Assert.IsNotNull(Ui.Drawing);
            var line = Ui.Drawing.Route;
            Ui.RaceThisLine();
            yield return Until(() => App.Flow.Current == GamePhase.Countdown,"the race is built");
            yield return null;
            Look("countdown");
            Assert.AreSame(line,App.Race.Session.Plan.Routes[0],"the race has the line");
            yield return Racing();
            Look("race");

            // Turning the phone still pauses the race and fits the circuit into the new screen.
            var measured = Ui.Frame;
            var other = Screens().First(s => s.Frame.Landscape != measured().Landscape).Frame;
            var before = Ui.Circuit.Camera.View.Frame;
            Ui.Frame = () => other;
            yield return Frames(3);
            Assert.AreEqual("paused",Ui.Page.Name);
            Assert.AreNotSame(before,Ui.Circuit.Camera.View.Frame,"fitted again");
            Look("pause");
            Ui.Frame = measured;
            yield return Frames(3);
            Assert.IsTrue(App.Race.Resume());
            yield return Racing();
            yield return Finish();
            Look("results");
            for (int i = 0; i < 3; i++)
            {
                var last = App.Race.Session;
                Assert.IsTrue(App.Race.Restart());
                yield return Until(() => App.Race.Session != last && App.Flow.Current == GamePhase.Countdown,"the race again");
                yield return Frames(3);
                Look("countdown after restart " + i);
                App.SendMessage("OnApplicationPause",true);
                App.SendMessage("OnApplicationPause",false);
                yield return Frames(3);
                Assert.AreEqual("paused",Ui.Page.Name);
                Look("interruption " + i);
            }
            yield return Tap("Home");
            Look("Home");
            Assert.IsEmpty(kept);
        }

        /// <summary>Home keeps neither the race nor the circuit, and going round again and again leaves nothing behind.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator HomeLetsGoOfTheRaceAndTheCircuit()
        {
            List<WeakReference> races = new List<WeakReference>(), circuits = new List<WeakReference>();
            var counts = new List<string>();
            for (int round = 0; round < 4; round++)
            {
                yield return OpenRace();
                Remember(races,circuits);
                yield return Finish();
                yield return Tap("Home");
                Time.captureDeltaTime = 0;
                yield return Frames(5);
                counts.Add(Living());
            }
            Debug.Log("[U3.2.7] objects after each round: " + string.Join(" | ",counts));
            Assert.AreEqual(counts[1],counts[2]);
            Assert.AreEqual(counts[2],counts[3]);
            for (int i = 0; i < 5; i++) { GC.Collect(); yield return null; }
            // Nothing of the rounds before; the last one is asked for by itself.
            string Held() => string.Join(", ",Enumerable.Range(0,3).SelectMany(r => new[] { circuits[r].IsAlive ? $"circuit {r+1}" : null, races[r].IsAlive ? $"race {r+1}" : null }).Where(n => n != null));
            string held = Held(), later = held;
            // It failed once by chance (OI-35). Whether more collections find it does not save the test, but says what kind of fault it is.
            int more = 0;
            for (; later != "" && more < 20; more++) { yield return null; GC.Collect(); GC.WaitForPendingFinalizers(); later = Held(); }
            Assert.IsEmpty(held,$"still held; after {more} more collections: {(later == "" ? "nothing" : later)}");
            for (int i = 0; i < 5; i++) { yield return null; GC.Collect(); GC.WaitForPendingFinalizers(); }
            Assert.IsFalse(circuits[3].IsAlive,"the last circuit is still held");
            Assert.IsFalse(races[3].IsAlive,"the last race is still held");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Remember(List<WeakReference> races, List<WeakReference> circuits)
        {
            races.Add(new WeakReference(App.Race.Session));
            circuits.Add(new WeakReference(Ui.Circuit));
        }

        private static string Living() => string.Join(" ",new[] { typeof(GameObject),typeof(Mesh),typeof(Material),typeof(AudioClip),typeof(RenderTexture) }
            .Select(t => t.Name + " " + Resources.FindObjectsOfTypeAll(t).Length));

        /// <summary>Menu music, one motor, silence in a pause, and the buttons as on the web.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator EveryScreenHasItsSound()
        {
            AudioSource[] Playing(string clip) => App.GetComponents<AudioSource>().Where(s => s.clip && s.clip.name == clip && s.isPlaying && s.volume > .001f).ToArray();
            var sound = App.Sound;
            yield return Until(() => Playing("menu_background").Length == 1,"music on Home",5);
            App.SendMessage("OnApplicationFocus",false);
            Assert.IsFalse(App.GetComponents<AudioSource>().Any(s => s.isPlaying),"no music when the app is left on Home");
            App.SendMessage("OnApplicationFocus",true);
            yield return Until(() => Playing("menu_background").Length == 1,"music when it is back",5);
            yield return OpenPreview();
            Assert.IsEmpty(Playing("menu_background"));
            int back = sound.Played(SoundCue.UiBack), confirm = sound.Played(SoundCue.UiConfirm);
            yield return Tap("Race this line");
            Assert.AreEqual((back,confirm),(sound.Played(SoundCue.UiBack),sound.Played(SoundCue.UiConfirm)),"the race has its own sounds");
            yield return Racing();
            Assert.AreEqual((3,1),(sound.Played(SoundCue.Countdown),sound.Played(SoundCue.Start)));
            yield return Frames(60);
            Assert.AreEqual(1,Playing("electric_motor").Length,"the test scene's motor is off");
            Touch(1,Phase.Began,App.Race.Pads[Ability.Thrust].center);
            yield return Frames(3);
            Touch(1,Phase.Ended,App.Race.Pads[Ability.Thrust].center);
            Assert.GreaterOrEqual(sound.Played(SoundCue.Thrust),1);
            App.SendMessage("OnApplicationFocus",false);
            Assert.IsFalse(App.GetComponents<AudioSource>().Any(s => s.isPlaying),"silent when the app is left");
            App.SendMessage("OnApplicationFocus",true);
            yield return Frames(5);
            Assert.IsFalse(App.GetComponents<AudioSource>().Any(s => s.isPlaying),"and in the pause");
            yield return Tap("Sound");
            Assert.IsFalse(Ui.Sound);
            yield return Tap("Resume");
            yield return Racing();
            yield return Frames(60);
            Assert.IsEmpty(Playing("electric_motor"),"sound is off");
            Ui.SetSound(true);
            yield return Frames(30);
            Assert.AreEqual(1,Playing("electric_motor").Length);
            Assert.IsTrue(App.Race.Pause());
            yield return Frames(3);
            yield return Tap("Home");
            Assert.AreEqual(back+1,sound.Played(SoundCue.UiBack),"heard although Home begins with silence");
            yield return Until(() => Playing("menu_background").Length == 1,"music again",5);
        }

        /// <summary>Auto graphics measure the race but change only after it.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator AutoGraphicsWaitForTheEndOfTheRace()
        {
            Ui.SetGraphics(GraphicsChoice.Auto);
            yield return OpenRace();
            var pipeline = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
            float before = pipeline.renderScale;
            Time.captureDeltaTime = 0;
            Application.targetFrameRate = 18;
            for (float end = Time.realtimeSinceStartup+9; Time.realtimeSinceStartup < end && App.Flow.Current == GamePhase.Racing;)
            {
                yield return null;
                Assert.AreEqual(before,pipeline.renderScale,"never during a race");
            }
            Application.targetFrameRate = 60;
            yield return Finish();
            Assert.Less(pipeline.renderScale,before,Ui.GraphicsNote);
            StringAssert.StartsWith("Auto · Low",Ui.GraphicsNote);
        }

        [TearDown]
        public void Restore() => Application.targetFrameRate = 60;
    }
}
