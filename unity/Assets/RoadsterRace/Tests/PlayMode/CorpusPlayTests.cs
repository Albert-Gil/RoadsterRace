using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.Determinism;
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
    public sealed class CorpusPlayTests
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
        }

        [TearDown]
        public void Close()
        {
            CorpusRunner.Only = null;
            _scene.Corpus.Stop();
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

        [UnityTest]
        public IEnumerator TheButtonRunsOnAWorkerWhileTheSceneKeepsUpdatingAndWritesTheFile()
        {
            CorpusRunner.Only = id => id == "coastal-launch-1p-1l" || id == "solo-easy-coastal-launch-1l";
            var recorder = DiagnosticsRecorder.Instance;
            var corpus = _scene.Corpus;
            yield return Tap(Control.Circuit);
            yield return Tap(Control.Live);
            Assert.IsNotNull(_scene.Live);
            yield return Tap(Control.Stats);
            yield return Tap(Control.Corpus);
            Assert.IsTrue(corpus.Running);
            Assert.IsNull(_scene.Live,"the simulation on screen stops");
            Assert.IsFalse(recorder.Session.Gameplay,"not part of the frame figures");
            StringAssert.Contains("/80",corpus.Label);
            yield return Tap(Control.Stats);
            yield return Tap(Control.Live);
            Assert.IsNull(_scene.Live,"no simulation while the corpus runs");

            int frames = 0;
            double before = _scene.ReplayTime, start = Time.realtimeSinceStartupAsDouble;
            while (corpus.Running && Time.realtimeSinceStartupAsDouble-start < 120)
            {
                frames++;
                yield return null;
            }
            Assert.IsFalse(corpus.Running,"ended");
            Assert.Greater(frames,30,"the scene kept updating");
            Assert.AreNotEqual(before,_scene.ReplayTime);
            Assert.IsTrue(recorder.Session.Gameplay);
            Assert.AreEqual(2,corpus.Run.Outcomes.Count);
            Assert.IsTrue(corpus.Run.Outcomes.All(o => o.Status == "match"));
            // Two races are not a full run, and the button says so.
            Assert.AreEqual("Corpus · PROBLEM",corpus.Label);
            string json = File.ReadAllText(corpus.Path);
            File.Delete(corpus.Path);
            StringAssert.Contains("\"complete\": true",json);
            StringAssert.Contains("\"filtered\": true",json);
            StringAssert.Contains("\"buildId\"",json);
            StringAssert.Contains("\"seconds\"",json);
        }

        [UnityTest]
        public IEnumerator LeavingTheSceneStopsTheWorker()
        {
            yield return Tap(Control.Stats);
            yield return Tap(Control.Corpus);
            var run = _scene.Corpus.Run;
            string path = _scene.Corpus.Path;
            Assert.IsFalse(run.Ended);
            SceneManager.LoadScene(0);
            for (int i = 0; i < 2000 && !run.Ended; i++) yield return null;
            Assert.IsTrue(run.Ended);
            Assert.IsTrue(run.Problems.Contains("the run was stopped"),string.Join("; ",run.Problems));
            if (File.Exists(path)) File.Delete(path);
            _scene = Object.FindAnyObjectByType<BootstrapInfo>();
        }
    }
}
