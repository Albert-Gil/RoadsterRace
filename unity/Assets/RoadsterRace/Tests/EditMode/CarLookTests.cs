using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RoadsterRace.Core;
using RoadsterRace.Core.Route;
using RoadsterRace.Runtime.Effects;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Vehicles;
using Unity.Profiling;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>U3.2.4: the car as one mesh, its movement, and the line in pace colours.</summary>
    public sealed class CarLookTests
    {
        private const float Step = 1/60f;
        private GameObject _root;
        private SceneMeshes _meshes;
        private SceneMeshes.Part[] _parts;
        private Mesh _car;
        private RaceEffects _effects;
        private Course _course;

        [SetUp]
        public void Load()
        {
            _root = new GameObject("Car test");
            _meshes = new SceneMeshes();
            _course = Course.Load();
            _parts = _meshes.Read("Roadster","Body","Fixed brakes","Front left","Front right","Rear left","Rear right");
            _car = CarMesh.Join(_meshes,_parts);
            _effects = new RaceEffects(_root.transform,_meshes,4,_course.scale);
        }

        [TearDown]
        public void Release()
        {
            CarMotion.Reduced = false;
            _effects.Dispose();
            // SceneMeshes.Dispose uses Destroy, which does not run in Edit Mode.
            var owned = (List<Object>)typeof(SceneMeshes).GetField("_owned",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(_meshes);
            Object.DestroyImmediate(_root);
            foreach (var item in owned) Object.DestroyImmediate(item);
        }

        [Test]
        public void EveryColourOfTheArtworkHasItsOwnMaterial()
        {
            var used = _parts.SelectMany(p => p.Mesh.colors32).Where(c => c.a == 0).Distinct().Select(c => CarMesh.Of(c).Name).Distinct().ToArray();
            CollectionAssert.AreEquivalent(CarMesh.Finishes.Select(f => f.Name),used);
            Assert.Throws<InvalidOperationException>(() => CarMesh.Of(new Color32(90,10,200,0)));
        }

        [Test]
        public void OneMeshKeepsEveryTriangleAndKnowsWhichPartsTurn()
        {
            Assert.AreEqual(_parts.Sum(p => p.Mesh.triangles.Length),_car.triangles.Length);
            var joints = new List<Vector4>();
            _car.GetUVs(1,joints);
            var points = _car.vertices;
            int[] Count(int joint) => new[] { joints.Count(j => (int)j.w == joint) };
            Assert.AreEqual(_parts[0].Mesh.vertexCount,Count(0)[0]);
            for (int wheel = 0; wheel < 4; wheel++)
            {
                Assert.AreEqual(1800,Count(wheel+1)[0],"wheel " + wheel);
                Assert.AreEqual(150,Count(wheel+5)[0],"the brake of wheel " + wheel);
            }
            for (int i = 0; i < points.Length; i++)
                if (joints[i].w > 0) Assert.Less(Vector3.Distance(points[i],joints[i]),.6f,"a part is joined to another wheel");
        }

        private Vector4 Drive(VehicleView view, float seconds, Func<float, CarMotion> motion, float speed = 20)
        {
            for (int t = 0; t <= seconds*60; t++)
            {
                var m = motion(t*Step);
                m.Time = t*Step;
                _effects.Begin(m.Time);
                view.Present(new CarPose(0,0,0,0,speed,speed*t*Step),_course,0,0,m);
            }
            return _root.transform.Find("Roadster 1/Body").GetComponent<MeshRenderer>().sharedMaterial.GetVector("_Lean");
        }

        [Test]
        public void WheelsSteerAndTheBodyLeansWithinTheWebsLimits()
        {
            var view = new VehicleView(_root.transform,_course,0,_meshes,_parts,_car,_effects);
            var lean = Drive(view,1,_ => new CarMotion { Steering = 9, Acceleration = -30 });
            Assert.AreEqual(.43f,lean.w,.001f);
            Assert.AreEqual(.045f,lean.y,.001f);
            Assert.AreEqual(.035f,lean.x,.001f,"the nose dips when braking");
            view.Rest();
            lean = Drive(view,1,_ => new CarMotion { Steering = -.5f, Acceleration = 2 });
            Assert.AreEqual(-.07f,lean.w,.001f);
            Assert.AreEqual(-.016f,lean.y,.001f);
            Assert.AreEqual(-.008f,lean.x,.001f);
            view.Rest();
            CarMotion.Reduced = true;
            lean = Drive(view,1,_ => new CarMotion { Steering = 9, Acceleration = -30 });
            Assert.AreEqual(new Vector2(0,0),new Vector2(lean.x,lean.y));
            Assert.AreEqual(.43f,lean.w,.001f,"steering is not decoration");
        }

        [Test]
        public void BrakeLampsAndTheLandingDipFollowTheRaceClock()
        {
            var view = new VehicleView(_root.transform,_course,0,_meshes,_parts,_car,_effects);
            var material = _root.transform.Find("Roadster 1/Body").GetComponent<MeshRenderer>().sharedMaterial;
            Drive(view,1,_ => new CarMotion { Acceleration = -4 });
            Assert.Greater(material.GetFloat("_Brake"),.99f);
            view.Rest();
            // In the air until half a second, then 0.11 s later the body is at its lowest.
            var lean = Drive(view,.61f,t => new CarMotion { Airborne = t < .5f });
            Assert.AreEqual(.09f,lean.z,.004f);
            Assert.Less(material.GetFloat("_Brake"),.01f);
            // The same moment again, as in a pause, changes nothing.
            var held = lean;
            view.Present(new CarPose(0,0,0,0,20,20*.6f),_course,0,0,new CarMotion { Time = 36*Step });
            Assert.Less(Vector4.Distance(held,material.GetVector("_Lean")),.0001f);
        }

        [Test]
        public void TheLineShowsItsPaceAndHasTheWebsWidths()
        {
            Assert.AreEqual(new Color32(255,76,72,255),RouteLine.Pace(DrawingPace.PaceMin));
            Assert.AreEqual(new Color32(255,209,90,255),RouteLine.Pace((DrawingPace.PaceMin+DrawingPace.PaceMax)/2));
            Assert.AreEqual(new Color32(76,232,121,255),RouteLine.Pace(DrawingPace.PaceMax+5));

            var line = new RouteLine(_root.transform,_meshes);
            var camera = new GameObject("Camera",typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(_root.transform);
            line.Fit(camera,3);
            Assert.AreEqual(5,line.Size.x);
            Assert.AreEqual(7,line.Size.y);
            Assert.AreEqual(6f/camera.pixelHeight,line.Size.z,1e-6f);
            var node = _root.transform.Find("Route line").gameObject;
            Assert.IsFalse(node.activeSelf);

            // A stroke that starts fast and ends slowly.
            var touches = new TouchOwners();
            double time = 0;
            for (int i = 0; i < 200; i++)
            {
                touches.Ink.Add(new Vector3(i,0,0));
                line.Stamp(touches,time);
                time += i < 100 ? .001 : .2;
            }
            touches.CancelAll();
            for (int i = 0; i < 200; i++) touches.Ink.Add(new Vector3(i,0,0));
            Assert.IsTrue(line.Refresh(touches,_course.Length()));
            Assert.IsFalse(line.Refresh(touches,_course.Length()),"nothing new");
            Assert.IsTrue(node.activeSelf);
            var colors = node.GetComponent<MeshFilter>().sharedMesh.colors32;
            Assert.AreEqual(RouteLine.Pace(99),colors[20]);
            Assert.AreEqual(RouteLine.Pace(0),colors[colors.Length-20]);
            line.Show(null);
            Assert.IsFalse(node.activeSelf);
        }

        private int Alive(Puffs.Kind kind, float time) => _effects.Puffs.Alive(0,kind,time);

        [Test]
        public void EachMoveOfTheCarMakesItsOwnEffectAndThePoolNeverGrows()
        {
            var view = new VehicleView(_root.transform,_course,0,_meshes,_parts,_car,_effects);
            Drive(view,1,_ => new CarMotion());
            Assert.AreEqual(0,_effects.Marks.Count(0)+Alive(Puffs.Kind.Puff,1)+Alive(Puffs.Kind.Jet,1),"plain driving leaves nothing");

            Drive(view,1,_ => new CarMotion { Drifting = true });
            Assert.That(_effects.Marks.Count(0),Is.InRange(24,34),"two marks for every .06 s");
            Assert.That(Alive(Puffs.Kind.Puff,1),Is.InRange(15,50),"tire smoke");

            Drive(view,1.5f,_ => new CarMotion { Thrust = true });
            Assert.AreEqual(0,_effects.Marks.Count(0),"the clock went back: a clean road");
            Assert.AreEqual(4,Alive(Puffs.Kind.Jet,1.5f));
            Assert.That(Alive(Puffs.Kind.Puff,1.5f),Is.InRange(85,Puffs.PerCar));
            Assert.AreEqual(0,Alive(Puffs.Kind.Puff,2.4f),"vapour clears within a second");

            Drive(view,.5f,t => new CarMotion { HopAge = Mathf.Max(0,t-.1f), Airborne = t > .1f });
            Assert.AreEqual(12,Alive(Puffs.Kind.Puff,.5f));
            Assert.AreEqual(4,Alive(Puffs.Kind.Jet,.31f));
            Assert.AreEqual(0,Alive(Puffs.Kind.Jet,.5f),"the Hop pulse is over");

            Drive(view,.7f,t => new CarMotion { Airborne = t < .5f });
            Assert.AreEqual(1,Alive(Puffs.Kind.Ring,.7f),"one ring for one landing");

            Drive(view,1,_ => new CarMotion { Sand = .8f });
            Assert.Greater(Alive(Puffs.Kind.Puff,1),6,"dust");

            CarMotion.Reduced = true;
            Drive(view,1,t => new CarMotion { Sand = .8f, Drifting = true, Thrust = true, Contacts = t > .5f ? 1 : 0 });
            Assert.AreEqual(0,_effects.Marks.Count(0)+Alive(Puffs.Kind.Puff,1)+Alive(Puffs.Kind.Ring,1));
            Assert.AreEqual(4,Alive(Puffs.Kind.Jet,1),"Thrust itself stays visible");
        }

        [Test]
        public void ARecoveryBreaksTheTrailAndAPauseHoldsIt()
        {
            var view = new VehicleView(_root.transform,_course,0,_meshes,_parts,_car,_effects);
            Drive(view,1,_ => new CarMotion { Drifting = true, Thrust = true });
            int marks = _effects.Marks.Count(0), puffs = Alive(Puffs.Kind.Puff,1);
            for (int i = 0; i < 60; i++)
            {
                _effects.Begin(1);
                view.Present(new CarPose(0,0,20,0,20,20),_course,0,0,new CarMotion { Time = 1, Drifting = true, Thrust = true });
            }
            Assert.AreEqual(marks,_effects.Marks.Count(0));
            Assert.AreEqual(puffs,Alive(Puffs.Kind.Puff,1));
            // The car is put back 30 m away. No mark or vapour may cross the gap.
            _effects.Begin(1.1f);
            view.Present(new CarPose(30,0,20,0,20,20),_course,0,0,new CarMotion { Time = 1.1f, Drifting = true, Thrust = true, Recoveries = 1 });
            Assert.AreEqual(marks,_effects.Marks.Count(0));
            Assert.AreEqual(puffs,Alive(Puffs.Kind.Puff,1));
        }

        [UnityTest]
        public IEnumerator ABusyRaceAllocatesNothingPerFrame()
        {
            var views = Enumerable.Range(0,4).Select(i => new VehicleView(_root.transform,_course,i,_meshes,_parts,_car,_effects)).ToArray();
            float time = 0;
            void Frame()
            {
                time += Step;
                _effects.Begin(time);
                for (int i = 0; i < 4; i++)
                    views[i].Present(new CarPose(i*4,0,time*20,0,20,20*time),_course,i,0,new CarMotion
                    {
                        Time = time, Steering = 1, Acceleration = -3, Drifting = i < 2, Thrust = true, Sand = i > 2 ? .9f : 0,
                        Airborne = time % 1 > .6f, HopAge = Mathf.Max(0,time % 1-.6f), Contacts = (int)(time*2),
                    });
                _effects.Flush();
            }
            for (int i = 0; i < 300; i++) Frame();
            var found = new List<string>();
            yield return Allocations(() => { for (int i = 0; i < 600; i++) Frame(); },found);
            Assert.IsEmpty(found,"allocated in 600 frames");
        }

        private static readonly ProfilerMarker Block = new ProfilerMarker("CarLookTests.Block");
        private static byte[] s_control;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Control() => s_control = new byte[77];

        /// <summary>
        /// Every managed allocation of the block on this thread, with its callers, as the Unity Profiler recorded it. Unity's own
        /// Is.Not.AllocatingGCMemory() is not used: now and then it counts one that the block did not make, even for an empty block and more
        /// so while other threads allocate, and it does not say what it counted (OI-24). The control at the end has to be found, so a block that was
        /// not read cannot pass.
        /// </summary>
        private static IEnumerator Allocations(Action block, List<string> found)
        {
            bool editor = ProfilerDriver.profileEditor, driver = ProfilerDriver.enabled, on = Profiler.enabled, stacks = Profiler.enableAllocationCallstacks;
            int controls = 0;
            try
            {
                ProfilerDriver.ClearAllFrames();
                ProfilerDriver.profileEditor = Profiler.enableAllocationCallstacks = ProfilerDriver.enabled = Profiler.enabled = true;
                yield return null;
                yield return null;
                Block.Begin();
                block();
                Control();
                Block.End();
                for (int i = 0; i < 6; i++) yield return null;
                Profiler.enabled = false;
                // The profiler hands its frames over later, after it has stopped.
                for (double end = EditorApplication.timeSinceStartup+20; !Read(found,ref controls) && EditorApplication.timeSinceStartup < end;) yield return null;
            }
            finally
            {
                ProfilerDriver.ClearAllFrames();
                Profiler.enabled = on;
                ProfilerDriver.enabled = driver;
                ProfilerDriver.profileEditor = editor;
                Profiler.enableAllocationCallstacks = stacks;
            }
            Assert.AreEqual(1,controls,"the control of the measurement was found once");
        }

        private static bool Read(List<string> found, ref int controls)
        {
            var stack = new List<ulong>();
            for (int f = Mathf.Max(0,ProfilerDriver.firstFrameIndex); f <= ProfilerDriver.lastFrameIndex; f++)
            {
                using var view = ProfilerDriver.GetRawFrameDataView(f,0);
                if (!view.valid) continue;
                int marker = view.GetMarkerId("CarLookTests.Block"), alloc = view.GetMarkerId("GC.Alloc"), first = 0;
                while (first < view.sampleCount && view.GetSampleMarkerId(first) != marker) first++;
                if (first == view.sampleCount) continue;
                for (int i = first+1, last = first+view.GetSampleChildrenCountRecursive(first); i <= last; i++)
                {
                    if (view.GetSampleMarkerId(i) != alloc) continue;
                    view.GetSampleCallstack(i,stack);
                    string at = string.Join(" < ",stack.Select(a => view.ResolveMethodInfo(a).methodName).Where(name => !string.IsNullOrEmpty(name) && name.Contains("::")).Take(8));
                    if (at.Contains("CarLookTests.Control")) controls++;
                    else found.Add($"{view.GetSampleMetadataAsLong(i,0)} bytes: {at}");
                }
                return true;
            }
            return false;
        }

        [UnityTest]
        public IEnumerator AnAllocationInTheBlockIsFoundAndNamed()
        {
            var found = new List<string>();
            yield return Allocations(() => s_control = new byte[1000],found);
            Assert.AreEqual(1,found.Count,string.Join("\n",found));
            StringAssert.Contains(nameof(AnAllocationInTheBlockIsFoundAndNamed),found[0]);
        }

        [Test]
        public void EveryShaderOfTheGameCompiles()
        {
            var shaders = AssetDatabase.FindAssets("t:Shader",new[] { "Assets/RoadsterRace" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            Assert.GreaterOrEqual(shaders.Length,5);
            foreach (string path in shaders)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                var material = new Material(shader);
                for (int pass = 0; pass < material.passCount; pass++) ShaderUtil.CompilePass(material,pass,true);
                Object.DestroyImmediate(material);
                Assert.IsFalse(ShaderUtil.ShaderHasError(shader),path);
            }
        }
    }
}
