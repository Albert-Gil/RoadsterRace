using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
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
    public sealed class NewportPlayTests
    {
        private Touchscreen _device;
        private BootstrapInfo _scene;

        [UnitySetUp]
        public IEnumerator Open()
        {
            // DiagnosticsRecorderTests owns and removes its fake singleton.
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
            _device = InputSystem.AddDevice<Touchscreen>();
        }

        [TearDown]
        public void Close()
        {
            if (_device != null) InputSystem.RemoveDevice(_device);
        }

        private void Send(int id, Phase phase, Vector2 p, double time = -1)
        {
            InputSystem.QueueStateEvent(_device,new TouchState { touchId = id, phase = phase, position = p },time);
        }

        [UnityTest]
        public IEnumerator ReplaysShareTheRefinedMeshAndSplitDiagnosticRuns()
        {
            Assert.AreEqual(4,_scene.CarCount);
            Assert.AreEqual(3,_scene.GetComponents<AudioSource>().Count(s=>s.clip != null));
            Assert.IsTrue(_scene.Course.FitPoints().All(p=>p.sqrMagnitude < 10000));
            var first = _scene.transform.Find("Roadster 1");
            var second = _scene.transform.Find("Roadster 2");
            Assert.AreEqual(1.4812f,first.localScale.x,.0001f);
            Assert.AreEqual(9892,first.GetComponentsInChildren<MeshFilter>().Sum(m=>m.sharedMesh.triangles.Length/3));
            Assert.AreSame(first.Find("Body").GetComponent<MeshFilter>().sharedMesh,
                second.Find("Body").GetComponent<MeshFilter>().sharedMesh);
            var position = first.position;
            double start = _scene.ReplayTime;
            for (int i = 0; i < 120 && _scene.ReplayTime < start+.2; i++) yield return null;
            Assert.AreNotEqual(position,first.position);
            var button = _scene.Layout[Control.Cars].center;
            Send(42,Phase.Began,button);
            Send(42,Phase.Ended,button);
            yield return null;
            Assert.AreEqual(1,_scene.CarCount);
            Assert.IsFalse(second.gameObject.activeSelf);
            var result = DiagnosticsRecorder.Instance.Export(false);
            try
            {
                StringAssert.Contains("coastal-launch",result.Json);
                StringAssert.Contains("rendering-only-replay-4",result.Json);
                StringAssert.Contains("rendering-only-replay-1",result.Json);
                Assert.AreEqual(result.Json,File.ReadAllText(result.Path));
            }
            finally { File.Delete(result.Path); }
        }

        [UnityTest]
        public IEnumerator TwoPadsAndDrawingKeepEveryHistoryRecordIncludingSameFrameLift()
        {
            var owners = _scene.Touches;
            var thrust = _scene.Layout[Control.Thrust].center;
            var hop = _scene.Layout[Control.Hop].center;
            Vector2 gate = Camera.main.WorldToScreenPoint(_scene.Course.startFinish.center);
            Send(11,Phase.Began,thrust);
            Send(12,Phase.Began,hop);
            Send(13,Phase.Began,gate);
            yield return null;
            Assert.IsTrue(owners.Held(Control.Thrust) && owners.Held(Control.Hop) && owners.Held(Control.Drawing));
            Send(11,Phase.Moved,gate);
            Send(12,Phase.Moved,thrust);
            double t = InputState.currentTime + .001;
            Send(13,Phase.Moved,gate+Vector2.right,t);
            Send(13,Phase.Moved,gate+Vector2.right*2,t+.0025);
            Send(13,Phase.Ended,hop,t+.005);
            yield return null;
            Assert.AreEqual(4,owners.Trace.Count);
            StringAssert.Contains("\"pointer\":[13,13,13,13]",owners.Trace.ToJson());
            StringAssert.Contains(",250,250]",owners.Trace.ToJson());
            Assert.IsTrue(owners.Held(Control.Thrust) && owners.Held(Control.Hop));
            Send(11,Phase.Canceled,hop);
            Send(12,Phase.Ended,thrust);
            Send(14,Phase.Began,gate);
            yield return null;
            Assert.IsFalse(owners.Held(Control.Thrust) || owners.Held(Control.Hop));
            Assert.IsTrue(owners.Held(Control.Drawing));
            _scene.SendMessage("OnApplicationPause",true);
            Assert.IsFalse(owners.Held(Control.Drawing));
            Assert.AreEqual(0,owners.Trace.Count);
            _scene.SendMessage("OnApplicationPause",false);
        }
    }
}
