using System.Collections;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Newport;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.PlayMode
{
    public sealed class LiveRacePlayTests
    {
        private Touchscreen _device;
        private BootstrapInfo _scene;

        [UnitySetUp]
        public IEnumerator Open()
        {
            if (!DiagnosticsRecorder.Instance)
            {
                var host = new GameObject("Diagnostics");
                Object.DontDestroyOnLoad(host);
                host.AddComponent<DiagnosticsRecorder>();
                host.AddComponent<DiagnosticsOverlay>();
            }
            SceneManager.LoadScene(0);
            yield return null;
            yield return null;
            _scene = Object.FindAnyObjectByType<BootstrapInfo>();
            _scene.SendMessage("OnApplicationFocus",true);
            _device = InputSystem.AddDevice<Touchscreen>();
            yield return Tap(Control.Circuit);
            Assert.IsTrue(_scene.Course.Tahoe);
        }

        [TearDown]
        public void Close()
        {
            Time.captureDeltaTime = 0;
            if (_device != null) InputSystem.RemoveDevice(_device);
        }

        private IEnumerator Tap(Control key)
        {
            var p = _scene.Layout[key].center;
            InputSystem.QueueStateEvent(_device,new TouchState { touchId = 5, phase = Phase.Began, position = p });
            InputSystem.QueueStateEvent(_device,new TouchState { touchId = 5, phase = Phase.Ended, position = p });
            yield return null;
            yield return null;
        }

        private IEnumerator Until(System.Func<bool> done, int frames)
        {
            for (int i = 0; i < frames && !done(); i++) yield return null;
            Assert.IsTrue(done(),"not reached in " + frames + " frames");
        }

        [UnityTest]
        public IEnumerator OneSimulatedCarDrivesTheTahoeSceneAndPauseFreezesIt()
        {
            Assert.IsNull(_scene.Live,"the replay stays the default");
            yield return Tap(Control.Cars);
            Assert.AreEqual(1,_scene.CarCount);
            // Whole frames of simulated time, so the test does not depend on the machine.
            Time.captureDeltaTime = 1/20f;
            yield return Tap(Control.Live);
            var live = _scene.Live;
            Assert.IsNotNull(live);
            Assert.AreEqual(RacePhase.Countdown,live.Phase);
            Assert.AreEqual("snowy-tahoe-1p-1l",live.Host.Script.Id);
            var export = DiagnosticsRecorder.Instance.Export(false);
            System.IO.File.Delete(export.Path);
            StringAssert.Contains("live-simulation-1",export.Json);
            var car = _scene.transform.Find("Roadster 1");
            Assert.IsEmpty(Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None),"no Unity physics");
            Assert.IsEmpty(Object.FindObjectsByType<Collider>(FindObjectsSortMode.None),"no Unity physics");
            yield return Until(() => live.Host.Tick > 600,1000);
            var pose = live.Pose(0);
            Assert.AreEqual(pose.X,car.position.x,.001f);
            Assert.AreEqual(pose.Z,car.position.z,.001f);
            Assert.AreEqual(pose.Y,car.position.y,.6f);
            Assert.Greater(pose.Speed,5);

            _scene.SendMessage("OnApplicationPause",true);
            int tick = live.Host.Tick;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(tick,live.Host.Tick);
            _scene.SendMessage("OnApplicationPause",false);
            // Taps on the pads must not reach the scripted car.
            yield return Tap(Control.Thrust);
            yield return Tap(Control.Hop);
            RaceHost ended = null;
            live.RaceEnded += host => ended = host;
            yield return Until(() => ended != null,1500);
            Assert.AreEqual(ended.Script.Ticks,ended.Tick);
            Assert.AreEqual(ended.Script.FinishTimes[0],ended.Race.Cars[0].State.FinishTime);

            yield return Tap(Control.Live);
            Assert.IsNull(_scene.Live);
            Assert.Less(_scene.ReplayTime,1);
        }
    }
}
