using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Runtime;
using RoadsterRace.Runtime.Diagnostics;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Venues;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
            // A background Editor may be unfocused after scene reload. Simulate foreground input.
            _scene.SendMessage("OnApplicationFocus",true);
            Assert.IsTrue(_scene.Flow.Go(RoadsterRace.Game.Flow.GamePhase.Diagnostics));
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
        public IEnumerator TiersUseAnIsolatedPipelineAndSeparateMeasuredRuns()
        {
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            Assert.AreNotSame(GraphicsSettings.defaultRenderPipeline,pipeline);
            Assert.IsTrue(pipeline.useSRPBatcher);
            Assert.AreEqual(.5f,pipeline.renderScale);
            Assert.AreEqual(1,pipeline.msaaSampleCount);
            Assert.AreEqual(2048,pipeline.mainLightShadowmapResolution);
            var camera = Camera.main;
            // Bloom and ambient occlusion belong to High. The other tiers draw no pass for them.
            var look = camera.GetUniversalAdditionalCameraData();
            Assert.IsFalse(look.renderPostProcessing);
            Assert.AreEqual(1,Shader.GetGlobalVector("_VenueTier").x);
            var pose = camera.transform.localToWorldMatrix;
            var record = DiagnosticsRecorder.Instance.Session.Record;
            int start = record.Runs.Count;
            void Tap(Control key)
            {
                var p = _scene.Layout[key].center;
                Send(22,Phase.Began,p);
                Send(22,Phase.Ended,p);
            }
            Tap(Control.Stats);
            yield return null;
            Tap(Control.Tier);
            yield return null;
            Assert.AreEqual(4,pipeline.msaaSampleCount);
            Assert.AreEqual(2f/3,pipeline.renderScale);
            Assert.IsTrue(look.renderPostProcessing);
            Assert.AreNotSame(pipeline.GetRenderer(0),look.scriptableRenderer);
            Assert.AreEqual("Medium",record.Runs[start].Context.Choice);
            Assert.AreEqual(.5,record.Runs[start].EndEnvironment.Scale.Value);
            Tap(Control.Tier);
            yield return null;
            Assert.AreEqual(1,pipeline.msaaSampleCount);
            Assert.AreEqual(1f/3,pipeline.renderScale);
            Assert.AreEqual(1024,pipeline.mainLightShadowmapResolution);
            Assert.IsFalse(look.renderPostProcessing);
            Assert.AreSame(pipeline.GetRenderer(0),look.scriptableRenderer);
            Assert.AreEqual("High",record.Runs[start+1].Context.Choice);
            Assert.AreEqual(pose,camera.transform.localToWorldMatrix);
            Tap(Control.Stats);
            yield return null;
            Tap(Control.Circuit);
            yield return null;
            Assert.IsTrue(_scene.Course.Tahoe);
            Assert.AreEqual("Low",record.Runs[start+2].Context.Choice);
            Assert.AreEqual(1f/3,pipeline.renderScale);
            Assert.IsTrue(_scene.Course.FitPoints().All(p=>camera.WorldToScreenPoint(p).z < pipeline.shadowDistance));
            Assert.AreEqual(1,((UniversalRenderPipelineAsset)GraphicsSettings.defaultRenderPipeline).msaaSampleCount);
        }

        /// <summary>U3.2.9: the switch for session B changes the samples of Medium and nothing else, and names the measured runs.</summary>
        [UnityTest]
        public IEnumerator TheMsaaSwitchChangesOnlyMedium()
        {
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            var look = Camera.main.GetUniversalAdditionalCameraData();
            var record = DiagnosticsRecorder.Instance.Session.Record;
            int start = record.Runs.Count;
            IEnumerator Tap(Control key)
            {
                var p = _scene.Layout[key].center;
                Send(22,Phase.Began,p);
                Send(22,Phase.Ended,p);
                yield return null;
            }
            void Is(int samples, float scale, int shadows, bool high)
            {
                Assert.AreEqual((samples,scale,shadows),(pipeline.msaaSampleCount,pipeline.renderScale,pipeline.mainLightShadowmapResolution));
                Assert.AreEqual(high,look.renderPostProcessing);
                Assert.AreEqual(high,look.scriptableRenderer != pipeline.GetRenderer(0));
            }
            Is(1,.5f,2048,false);
            yield return Tap(Control.Stats);
            yield return Tap(Control.Msaa);
            Is(4,.5f,2048,false);
            yield return Tap(Control.Tier);
            Is(4,2f/3,2048,true);
            yield return Tap(Control.Tier);
            Is(1,1f/3,1024,false);
            yield return Tap(Control.Tier);
            Is(4,.5f,2048,false);
            yield return Tap(Control.Msaa);
            Is(1,.5f,2048,false);
            CollectionAssert.AreEqual(new[] { "Medium","Medium 4x MSAA","High","Low","Medium 4x MSAA" },record.Runs.Skip(start).Select(run => run.Context.Choice));
            yield return Tap(Control.Tier);
            yield return Tap(Control.Msaa);
            Is(4,.5f,2048,false);
            Assert.AreEqual(1,((UniversalRenderPipelineAsset)GraphicsSettings.defaultRenderPipeline).msaaSampleCount,"the project's asset");
        }

        [UnityTest]
        public IEnumerator ReplaysShareTheRefinedMeshAndSplitDiagnosticRuns()
        {
            Assert.AreEqual(4,_scene.CarCount);
            CollectionAssert.IsSubsetOf(new[] { "electric_motor","forward_thrust","hop_thrusters" },_scene.GetComponents<AudioSource>().Where(s=>s.clip).Select(s=>s.clip.name).ToArray());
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
        public IEnumerator SwitchesCircuitWithTheSameCarsAndExportsDistinctReplayRuns()
        {
            void Tap(Control key)
            {
                var p = _scene.Layout[key].center;
                Send(22,Phase.Began,p);
                Send(22,Phase.Ended,p);
            }
            var first = _scene.transform.Find("Roadster 1");
            var last = _scene.transform.Find("Roadster 4");
            var island = _scene.transform.Find("Newport Island");
            var part = island.GetComponentInChildren<VenueScene>().GetComponentInChildren<MeshRenderer>();
            var shape = part.GetComponent<MeshFilter>().sharedMesh;
            var surface = part.sharedMaterial;
            Tap(Control.Circuit);
            yield return null;
            yield return null;
            Assert.IsTrue(island == null);
            Assert.IsTrue(shape == null && surface == null,"The baked scenery must not stay in memory");
            Assert.AreEqual("snowy-tahoe",_scene.Course.id);
            var snow = _scene.transform.Find("Snowy Tahoe/Snow road").GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(snow.bounds.max.y,60);
            Assert.IsTrue(last.gameObject.activeSelf);
            Assert.AreEqual(1.4812f,first.localScale.x,.0001f);
            var replay = new RoadsterRace.Core.Replay(_scene.Course.ticks,_scene.Course.every,_scene.Course.cars);
            Assert.AreEqual(replay.Sample(3,_scene.ReplayTime).Z,last.position.z,.001f);
            Tap(Control.Cars);
            yield return null;
            Assert.AreEqual(1,_scene.CarCount);
            Assert.IsFalse(last.gameObject.activeSelf);
            Assert.AreEqual(replay.Sample(0,_scene.ReplayTime).X,first.position.x,.001f);
            var recorder = DiagnosticsRecorder.Instance;
            var result = recorder.Export(false);
            try
            {
                var record = recorder.Session.Record;
                var load = record.CircuitLoads.Last();
                Assert.AreEqual("snowy-tahoe",load.CircuitId);
                Assert.IsFalse(load.Boot);
                var runs = record.Runs;
                Assert.AreEqual("coastal-launch",runs[runs.Count-3].Context.CircuitId);
                Assert.AreEqual("snowy-tahoe",runs[runs.Count-2].Context.CircuitId);
                Assert.AreEqual("rendering-only-replay-4",runs[runs.Count-2].Context.Mode);
                Assert.AreEqual("Snowy Tahoe",runs.Last().Context.CircuitName);
                Assert.AreEqual("rendering-only-replay-1",runs.Last().Context.Mode);
                Assert.AreEqual("fixed",runs.Last().Context.Camera);
                StringAssert.Contains("snowy-tahoe",result.Json);
                Assert.AreEqual(result.Json,File.ReadAllText(result.Path));
            }
            finally { File.Delete(result.Path); }
            Tap(Control.Circuit);
            yield return null;
            yield return null;
            Assert.IsTrue(snow == null);
            Assert.AreEqual("coastal-launch",_scene.Course.id);
            Assert.AreEqual(1,_scene.CarCount);
            Assert.AreSame(first,_scene.transform.Find("Roadster 1"));
            Assert.IsNotNull(_scene.transform.Find("Newport Island/Drawing start"));
            Assert.IsNotNull(_scene.transform.Find("Newport Island/Scenery/newport-harbour-props"));
            Assert.AreEqual(0,first.eulerAngles.x,.001f);
        }

        [UnityTest]
        public IEnumerator BakedSceneryIsLitFromTheSceneSunAndHoldsStillOnRequest()
        {
            var venue = _scene.GetComponentInChildren<VenueScene>();
            var sun = venue.Data.light.sun;
            Assert.Less(Vector3.Angle(new Vector3(sun[0],sun[1],sun[2]),Object.FindAnyObjectByType<Light>().transform.forward),.1f);
            var boat = venue.transform.Find("newport-boat-under-way-0");
            var before = boat.position;
            float start = Time.time;
            while (Time.time < start+.5f) yield return null;
            Assert.Greater(Vector3.Distance(before,boat.position),.1f);
            try
            {
                VenueMotion.ReducedMotion = true;
                yield return null;
                VenueMotion.At(venue.Data.cruises[0],0,out var rest,out _);
                Assert.Less(Vector3.Distance(rest,boat.position),.001f);
                Assert.AreEqual(0,Shader.GetGlobalFloat("_VenueTime"));
                yield return null;
                Assert.Less(Vector3.Distance(rest,boat.position),.001f);
            }
            finally { VenueMotion.ReducedMotion = false; }
        }

        [UnityTest]
        public IEnumerator RefreshDefaultsToSixtyAndTheDiagnosticSwitchSplitsAndLabelsRuns()
        {
            var recorder = DiagnosticsRecorder.Instance;
            var record = recorder.Session.Record;
            Assert.AreEqual(60,Application.targetFrameRate);
            Assert.AreEqual("capped-60",recorder.RefreshMode);
            int start = record.Runs.Count;
            void Tap(Control key)
            {
                var p = _scene.Layout[key].center;
                Send(23,Phase.Began,p);
                Send(23,Phase.Ended,p);
            }
            Tap(Control.Stats);
            yield return null;
            Tap(Control.Refresh);
            yield return null;
            Assert.AreEqual("native-max",recorder.RefreshMode);
            int expected = RoadsterRace.Core.Diagnostics.RefreshModes.TargetFor("native-max",
                new RoadsterRace.Runtime.Diagnostics.GenericDiagnosticsPlatform().ReadDevice().MaxFramesPerSecond
                ?? Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
            Assert.AreEqual(expected,Application.targetFrameRate);
            Tap(Control.Refresh);
            yield return null;
            Assert.AreEqual("capped-60",recorder.RefreshMode);
            Assert.AreEqual(60,Application.targetFrameRate);
            Assert.AreEqual("capped-60",record.Runs[start].Context.RefreshMode);
            Assert.AreEqual(60,record.Runs[start].EndEnvironment.TargetFrameRate);
            Assert.AreEqual("native-max",record.Runs[start+1].Context.RefreshMode);
            Assert.AreEqual(expected,record.Runs[start+1].EndEnvironment.TargetFrameRate);
        }

        [UnityTest]
        public IEnumerator FirstInkOfAStrokeIsTimedFromTheTouchEvent()
        {
            var probe = DiagnosticsRecorder.Instance.InkLatency;
            int before = probe.Samples.Count;
            Vector2 gate = Camera.main.WorldToScreenPoint(_scene.Course.startFinish.center);
            Send(31,Phase.Began,gate);
            yield return null;
            yield return null;
            Assert.AreEqual(before+1,probe.Samples.Count);
            Assert.GreaterOrEqual(probe.Samples[before].UpdateMs,0);
            Assert.Less(probe.Samples[before].UpdateMs,1000);
            Send(31,Phase.Moved,gate+Vector2.right);
            yield return null;
            Assert.AreEqual(before+1,probe.Samples.Count,"later points of the same stroke are not first-ink samples");
            Send(31,Phase.Ended,gate+Vector2.right);
            yield return null;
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
