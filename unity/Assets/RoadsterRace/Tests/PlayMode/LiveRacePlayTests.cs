using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            Assert.IsTrue(_scene.Flow.Go(RoadsterRace.Game.Flow.GamePhase.Diagnostics));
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

        [UnityTest]
        public IEnumerator FourCarsRaceBackToBackAtMediumAndExportTheStepTimes()
        {
            Assert.AreEqual(4,_scene.CarCount);
            var recorder = DiagnosticsRecorder.Instance;
            Time.captureDeltaTime = 1/60f;
            yield return Tap(Control.Live);
            var live = _scene.Live;
            var ended = new List<RaceHost>();
            live.RaceEnded += ended.Add;
            // A different frame rate for each race.
            foreach (float frame in new[] { 1/60f,1/24f,1/13f })
            {
                Time.captureDeltaTime = frame;
                int race = ended.Count;
                yield return Until(() => ended.Count > race,4000);
                Assert.AreEqual(RacePhase.Results,live.Phase);
                Assert.IsFalse(recorder.Session.Gameplay,"results are not gameplay");
                for (int seat = 0; seat < 4; seat++)
                {
                    var pose = live.Pose(seat);
                    Assert.AreEqual(pose.X,_scene.transform.Find("Roadster " + (seat+1)).position.x,.001f);
                }
                yield return Until(() => live.Phase == RacePhase.Countdown,400);
                Assert.IsTrue(recorder.Session.Gameplay,"the countdown is");
            }
            foreach (var host in ended)
            {
                Assert.AreEqual(host.Script.Ticks,host.Tick,host.Script.Id);
                CollectionAssert.AreEqual(host.Script.FinishTimes,host.Race.Cars.Select(c=>c.State.FinishTime.Value),host.Script.Id);
            }
            CollectionAssert.AreEqual(new[] { "Easy","Normal","Hard" },ended.Select(h=>h.Script.Difficulty.ToString()));
            var export = recorder.Export(false);
            File.Delete(export.Path);
            Directory.CreateDirectory("Builds");
            File.WriteAllText("Builds/u22-headless.json",export.Json);
            var run = recorder.Session.Record.Runs.Last();
            Assert.AreEqual("live-simulation-4",run.Context.Mode);
            Assert.AreEqual("Medium",run.Context.Choice);
            Assert.AreEqual(4,run.Context.Cars);
            Assert.AreEqual(3,run.Simulation.Races.Count);
            CollectionAssert.AreEqual(new[] { "0acb7ee8f47bf7f8","c0badeaca5959dcf","ea1b1d17980b9be7" },run.Simulation.Races.Select(r=>r.Hash));
            Assert.IsTrue(run.Simulation.Races.All(r=>r.Match));
            // Tick 0 is hashed before the first step.
            Assert.AreEqual(ended.Sum(h=>h.Check.Compared-1),run.Simulation.Hash.Count);
            Assert.AreEqual(ended.Sum(h=>h.Tick),run.Simulation.Step.Count);
            Assert.Greater(run.Simulation.Step.P95.Value,0);
            Assert.AreEqual(0,run.Simulation.DroppedMs);
            Assert.Greater(run.Frames.ExcludedIntervals,0);
            StringAssert.Contains("\"stepUs\"",export.Json);

            // Switching to one car starts its own race; leaving the circuit ends the simulation.
            yield return Tap(Control.Cars);
            Assert.AreEqual("snowy-tahoe-1p-1l",_scene.Live.Host.Script.Id);
            yield return Tap(Control.Circuit);
            Assert.IsNull(_scene.Live);
            Assert.IsFalse(_scene.Course.Tahoe);
        }
    }
}
