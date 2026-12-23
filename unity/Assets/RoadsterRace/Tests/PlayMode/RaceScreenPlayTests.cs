using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.App;
using RoadsterRace.Runtime.Newport;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>U3.1.5: a played race on Newport is drawn, and two simulated thumbs press Thrust and Hop. Not device evidence.</summary>
    public sealed class RaceScreenPlayTests
    {
        private BootstrapInfo _app;
        private Touchscreen _device;

        [UnitySetUp]
        public IEnumerator Open()
        {
            SceneManager.LoadScene(0);
            yield return null;
            yield return null;
            _app = Object.FindAnyObjectByType<BootstrapInfo>();
            _app.SendMessage("OnApplicationFocus",true);
            _device = InputSystem.AddDevice<Touchscreen>();
            Time.captureDeltaTime = 1/60f;
        }

        [TearDown]
        public void Close()
        {
            Time.captureDeltaTime = 0;
            if (_device != null) InputSystem.RemoveDevice(_device);
        }

        private void Touch(int id,Phase phase,Vector2 position) =>
            InputSystem.QueueStateEvent(_device,new TouchState { touchId = id,phase = phase,position = position });

        private IEnumerator StartNewport(int rivals)
        {
            using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Corpus/coastal-launch").bytes),CompressionMode.Decompress);
            var script = RaceScript.Read(stream);
            var race = script.Races.First(r => r.Set == "solo-u2");
            Assert.IsTrue(_app.Flow.Back());
            foreach (var phase in new[] { GamePhase.Setup,GamePhase.Drawing,GamePhase.Preview }) Assert.IsTrue(_app.Flow.Go(phase));
            var line = _app.Race.Compile(script.Track,race.Lines[0]);
            while (!line.IsCompleted) yield return null;
            Assert.IsTrue(_app.Race.Start(new RaceSetup(script.Track,line.Result.Route) { Rivals = rivals,Difficulty = race.Difficulty.Value,Seed = race.Seed }));
            for (float end = Time.realtimeSinceStartup+60; _app.Flow.Current != GamePhase.Countdown && Time.realtimeSinceStartup < end;) yield return null;
            Assert.AreEqual(GamePhase.Countdown,_app.Flow.Current);
            _app.Race.Pads.Place(Ability.Thrust,_app.Layout[Control.Thrust]);
            _app.Race.Pads.Place(Ability.Hop,_app.Layout[Control.Hop]);
        }

        // Unity's own count of managed allocations on this thread, as in RaceAllocationTests.
        private static int Allocations(System.Action action)
        {
            var recorder = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            action();
            recorder.enabled = false;
            int count = recorder.sampleBlockCount;
            recorder.CollectFromAllThreads();
            return count;
        }

        private GameObject Car(int seat) => _app.transform.Find("Roadster " + (seat+1)).gameObject;

        [UnityTest]
        public IEnumerator TheCarsFollowTheRaceAndTwoThumbsPressBothPads()
        {
            yield return StartNewport(1);
            yield return null;
            CollectionAssert.AreEqual(new[] { true,true,false,false },Enumerable.Range(0,4).Select(i => Car(i).activeSelf).ToArray());
            var pads = _app.Race.Pads;
            Vector2 thrust = pads[Ability.Thrust].center, hop = pads[Ability.Hop].center;

            // Held since the countdown: nothing happens until the finger lands again.
            Touch(1,Phase.Began,thrust);
            for (int i = 0; i < 400 && _app.Flow.Current != GamePhase.Racing; i++) yield return null;
            var session = _app.Race.Session;
            for (int i = 0; i < 60; i++) yield return null;
            Assert.AreEqual(0,session.Race.Cars[0].State.ThrustCount);
            Touch(1,Phase.Ended,thrust);
            yield return null;

            Touch(1,Phase.Began,thrust);
            Touch(2,Phase.Began,hop);
            yield return null;
            Assert.IsTrue(pads.Held(Ability.Thrust) && pads.Held(Ability.Hop));
            for (int i = 0; i < 3; i++) yield return null;
            var state = session.Race.Cars[0].State;
            Assert.AreEqual(1,state.ThrustCount);
            Assert.AreEqual(1,state.HopCount);
            Assert.AreEqual(0,session.Race.Cars[1].State.ThrustCount+session.Race.Cars[1].State.HopCount,"only the player's car");

            for (int seat = 0; seat < 2; seat++)
            {
                var pose = session.Pose(seat);
                Assert.AreEqual(pose.X,Car(seat).transform.position.x,.001f);
                Assert.AreEqual(pose.Z,Car(seat).transform.position.z,.001f);
            }
            Assert.Greater(session.Pose(0).Y,.05f,"the hop is visible");

            // An interruption pauses the race and lets both pads go; their fingers do nothing afterwards.
            _app.SendMessage("OnApplicationFocus",false);
            Assert.AreEqual(GamePhase.Paused,_app.Flow.Current);
            Assert.IsFalse(pads.Held(Ability.Thrust) || pads.Held(Ability.Hop));
            Touch(3,Phase.Began,thrust);
            yield return null;
            Assert.IsFalse(pads.Held(Ability.Thrust));
            _app.SendMessage("OnApplicationFocus",true);

            Assert.IsTrue(_app.Flow.Go(GamePhase.Welcome));
            yield return null;
            Assert.IsFalse(Car(0).activeSelf || Car(1).activeSelf);
            Assert.IsTrue(_app.Flow.Go(GamePhase.Diagnostics));
            yield return null;
            Assert.IsTrue(Car(0).activeSelf && Car(3).activeSelf,"the test scene has its four cars again");
        }

        [UnityTest]
        public IEnumerator DrawingARaceAllocatesNothing()
        {
            yield return StartNewport(3);
            for (int i = 0; i < 400 && _app.Flow.Current != GamePhase.Racing; i++) yield return null;
            var session = _app.Race.Session;
            for (int i = 0; i < 120; i++) yield return null;
            // The simulation has its own check (RaceAllocationTests); it allocates the first time some events happen.
            var scene = (TestScene)typeof(BootstrapInfo).GetField("_test",BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_app);
            var pads = _app.Race.Pads;
            Vector2 thrust = pads[Ability.Thrust].center, hop = pads[Ability.Hop].center;
            System.Action frame = () =>
            {
                scene.Reframe();
                scene.PresentRace(session);
                pads.Receive(1,Phase.Began,thrust,out _);
                pads.Receive(2,Phase.Began,hop,out _);
                pads.Receive(1,Phase.Ended,thrust,out _);
                pads.Receive(2,Phase.Canceled,hop,out _);
            };
            Assert.AreEqual(1,Allocations(() => System.GC.KeepAlive(new byte[64])),"a deliberate allocation is counted");
            int from = session.Tick;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                Assert.AreEqual(0,Allocations(frame),"tick " + session.Tick);
            }
            Assert.AreEqual(from+60,session.Tick,"the measured frames ran the race");
        }
    }
}
