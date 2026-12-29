using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using RoadsterRace.Core;
using RoadsterRace.Game.TimeTrial;
using RoadsterRace.Runtime.Effects;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Vehicles;
using RoadsterRace.Tests.PlayMode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>U3.3.8: the see-through car of the best lap. It only takes a pose; U3.3.7 connects it.</summary>
    public sealed class GhostCarTests
    {
        private GameObject _root;
        private SceneMeshes _meshes;
        private RaceEffects _effects;
        private VehicleView _car;
        private GhostCar _ghost;

        private void Build(Course course)
        {
            _root = new GameObject("Ghost test");
            _meshes = new SceneMeshes();
            var parts = _meshes.Read("Roadster","Body","Fixed brakes","Front left","Front right","Rear left","Rear right");
            var mesh = CarMesh.Join(_meshes,parts);
            _effects = new RaceEffects(_root.transform,_meshes,1,course.scale);
            _car = new VehicleView(_root.transform,course,0,_meshes,parts,mesh,_effects);
            _ghost = new GhostCar(_root.transform,course,_meshes,parts,mesh);
        }

        [TearDown]
        public void Release()
        {
            if (!_root) return;
            _effects.Dispose();
            // SceneMeshes.Dispose uses Destroy, which does not run in Edit Mode.
            var owned = (List<Object>)typeof(SceneMeshes).GetField("_owned",BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_meshes);
            Object.DestroyImmediate(_root);
            foreach (var item in owned) Object.DestroyImmediate(item);
        }

        private Transform Ghost => _root.transform.Find("Ghost");
        private Transform Car => _root.transform.Find("Roadster 1");

        /// <summary>A lap as the recorder keeps it, from the recorded race of a circuit.</summary>
        private static LapRecord Lap(Course course)
        {
            var replay = new Replay(course.ticks,course.every,course.cars);
            var lap = new LapRecord("test",course.ticks);
            for (int tick = 0; tick < course.ticks; tick += 3)
            {
                var pose = replay.Sample(0,tick/60.0);
                lap.Add(new ReplayFrame { T = tick/60.0, X = pose.X, Y = pose.Y, Z = pose.Z, Heading = pose.Heading });
                lap.Duration = tick/60.0;
            }
            return lap;
        }

        private static ReplayFrame Frame(CarPose pose) => new ReplayFrame { X = pose.X, Y = pose.Y, Z = pose.Z, Heading = pose.Heading };

        [Test]
        public void ItFollowsARecordedLapAndIsGoneAfterIt()
        {
            var course = Course.Load();
            Build(course);
            Assert.IsFalse(_ghost.Shown,"hidden until there is a lap");
            var lap = Lap(course);
            var last = Vector3.zero;
            float travelled = 0;
            for (double time = 0; time <= lap.Duration; time += 1/60.0)
            {
                bool there = lap.Pose(time,out var pose);
                _ghost.Present(there,pose);
                Assert.IsTrue(_ghost.Shown);
                Assert.Less(Vector3.Distance(Ghost.position,new Vector3((float)pose.X,(float)pose.Y+course.lift,(float)pose.Z)),.001f);
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(Ghost.eulerAngles.y,(float)pose.Heading*Mathf.Rad2Deg)),.05f);
                if (time > 0) travelled += Vector3.Distance(last,Ghost.position);
                last = Ghost.position;
            }
            Assert.Greater(travelled,300,"a whole lap of Newport");
            _ghost.Present(lap.Pose(lap.Duration+.1,out var after),after);
            Assert.IsFalse(_ghost.Shown);
        }

        [Test]
        public void ItStandsWhereACarWouldStandOnFlatAndRaisedRoad()
        {
            var course = Course.Load();
            Build(course);
            foreach (float height in new[] { 0f, 3f, 24f })
            {
                var pose = new CarPose(-20,height,-35,.7f,20,5);
                _car.Present(pose,course,0,0);
                _ghost.Present(true,Frame(pose));
                Assert.Less(Vector3.Distance(Car.position,Ghost.position),.0001f);
                Assert.Less(Quaternion.Angle(Car.rotation,Ghost.rotation),.01f);
                Assert.AreEqual(Car.localScale,Ghost.localScale);
            }
        }

        [Test]
        public void ItRestsOnTheGroundOfTahoeLikeACar()
        {
            var course = Course.Load(true);
            Build(course);
            var ground = RaceHostTests.Script.Queries;
            var replay = new Replay(course.ticks,course.every,course.cars);
            float steepest = 0;
            for (int tick = 0; tick < course.ticks; tick += 30)
            {
                var pose = replay.Sample(0,tick/60.0);
                _car.Present(pose,course,ground);
                _ghost.Present(true,Frame(pose),ground);
                Assert.Less(Vector3.Distance(Car.position,Ghost.position),.0001f,"tick " + tick);
                Assert.Less(Quaternion.Angle(Car.rotation,Ghost.rotation),.02f,"tick " + tick);
                steepest = Mathf.Max(steepest,Vector3.Angle(Ghost.up,Vector3.up));
            }
            Assert.Greater(steepest,3,"the lap has slopes");
        }

        [Test]
        public void ItIsOnlyAPicture()
        {
            Build(Course.Load());
            _ghost.Present(true,new ReplayFrame());
            var renderers = Ghost.GetComponentsInChildren<Renderer>();
            Assert.AreEqual(1,renderers.Length);
            Assert.AreEqual(ShadowCastingMode.Off,renderers[0].shadowCastingMode);
            Assert.IsEmpty(Ghost.GetComponentsInChildren<Collider>());
            Assert.IsEmpty(Ghost.GetComponentsInChildren<AudioSource>());
            // It writes depth, so anything see-through that came after it would be cut out behind it.
            foreach (var other in _root.GetComponentsInChildren<Renderer>(true))
                if (other != renderers[0]) Assert.Less(other.sharedMaterial.renderQueue,renderers[0].sharedMaterial.renderQueue,other.name);
        }

        [UnityTest]
        public IEnumerator ItAllocatesNothingPerFrame()
        {
            var course = Course.Load(true);
            Build(course);
            var ground = RaceHostTests.Script.Queries;
            var lap = Lap(course);
            double time = 0;
            void Next()
            {
                time += 1/60.0;
                // Shown on the ground, shown on a road, and hidden.
                _ghost.Present(lap.Pose(time,out var pose),pose,ground);
                _ghost.Present(lap.Pose(time,out pose),pose);
                if ((int)(time*60)%50 == 0) _ghost.Present(false,default);
            }
            for (int i = 0; i < 120; i++) Next();
            var meter = new AllocationMeter();
            yield return meter.Open();
            meter.Run(() => { for (int i = 0; i < 600; i++) Next(); });
            yield return meter.Read();
            meter.Close();
            Assert.IsEmpty(meter.All,"allocated in 600 frames");
        }
    }
}
