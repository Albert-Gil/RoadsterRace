using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core;
using RoadsterRace.Core.Route;
using RoadsterRace.Runtime.Effects;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Vehicles;
using UnityEditor;
using UnityEngine;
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
        private GroundMarks _marks;
        private Course _course;

        [SetUp]
        public void Load()
        {
            _root = new GameObject("Car test");
            _meshes = new SceneMeshes();
            _course = Course.Load();
            _parts = _meshes.Read("Roadster","Body","Fixed brakes","Front left","Front right","Rear left","Rear right");
            _car = CarMesh.Join(_meshes,_parts);
            _marks = new GroundMarks(_root.transform,_meshes,4);
        }

        [TearDown]
        public void Release()
        {
            CarMotion.Reduced = false;
            _marks.Dispose();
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
                view.Present(new CarPose(0,0,0,0,speed,speed*t*Step),_course,0,0,m);
            }
            return _root.transform.Find("Roadster 1/Body").GetComponent<MeshRenderer>().sharedMaterial.GetVector("_Lean");
        }

        [Test]
        public void WheelsSteerAndTheBodyLeansWithinTheWebsLimits()
        {
            var view = new VehicleView(_root.transform,_course,0,_meshes,_parts,_car,_marks);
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
            var view = new VehicleView(_root.transform,_course,0,_meshes,_parts,_car,_marks);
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
