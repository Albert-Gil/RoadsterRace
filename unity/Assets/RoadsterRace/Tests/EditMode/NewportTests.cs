using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core;
using RoadsterRace.Runtime.Newport;
using UnityEngine;
using Object = UnityEngine.Object;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Tests.EditMode
{
    public sealed class NewportTests
    {
        private Course _course;
        [SetUp] public void Load() => _course = Course.Load();

        [Test]
        public void ContractIncludesBothEdgesFullGateAndAuthoritativeParcels()
        {
            Assert.AreEqual("coastal-launch",_course.id);
            Assert.AreEqual(8,_course.version);
            Assert.AreEqual(269,_course.left.Length);
            Assert.AreEqual(_course.left[0],_course.left[268]);
            Assert.AreEqual(16,_course.roadWidth);
            Assert.AreEqual(16,Vector3.Distance(_course.left[0],_course.right[0]));
            Assert.AreEqual(new Vector3(-20.7f,0,-34.5f),_course.startFinish.center);
            Assert.IsTrue(_course.InGate(_course.AtGate(-30,16)));
            Assert.IsTrue(_course.InGate(_course.AtGate(8,-16)));
            Assert.IsFalse(_course.InGate(_course.AtGate(8.01f,0)));
            Assert.IsFalse(_course.InGate(_course.AtGate(0,16.01f)));
            CollectionAssert.AreEqual(new[] {"gantry-support","grandstand","coastal-gardens","apex-rocks"},
                _course.barriers.Select(b=>b.id));
        }

        [Test]
        public void TahoeContractAndFourTrajectoriesRetainWorldHeightsAndTiming()
        {
            var course = Course.Load(true);
            Assert.AreEqual("snowy-tahoe",course.id);
            Assert.AreEqual(6,course.version);
            Assert.AreEqual(476,course.left.Length);
            Assert.AreEqual(178,course.branch.Length);
            Assert.AreEqual(16,course.roadWidth);
            Assert.AreEqual(60.792736f,course.left.Max(p=>p.y),.0001f);
            Assert.AreEqual(new Vector3(-25.565452f,0,-55),course.startFinish.center);
            Assert.AreEqual(21,course.barriers.Length);
            Assert.AreEqual(16,course.barriers.Single(b=>b.id=="fallen-timber").footprint.Max(p=>p.x)
                - course.barriers.Single(b=>b.id=="fallen-timber").footprint.Min(p=>p.x));
            Assert.AreEqual(_course.scale,course.scale);
            Assert.AreEqual(2,course.every);
            Assert.AreEqual(4*999,course.fits.Length);
            Assert.AreEqual(course.fits.Length,course.suspension.Length);
            var replay = new Replay(course.ticks,course.every,course.cars);
            Assert.AreEqual(1996/60.0,replay.Duration);
            Assert.AreEqual(4,replay.Count);
            var heights = new[] {20.34f,.68f,0,36.39f};
            for (int i=0; i<4; i++)
            {
                var middle = replay.Sample(i,1000/60.0);
                Assert.AreEqual(heights[i],middle.Y,.0001f);
                Assert.AreEqual(-29.4f,replay.Sample(i,0).X);
                Assert.AreEqual(course.cars[i].z.Sum()/100f,replay.Sample(i,replay.Duration).Z);
                Assert.AreEqual(0,replay.Sample(i,replay.Duration).Y);
            }
            Assert.AreEqual(-2.456f,replay.Sample(0,1000/60.0).Heading,.0001f);
            Assert.AreEqual(20.53f,replay.Sample(0,1000/60.0).X,.0001f);
            Assert.Greater(course.fits[500].z,.65f);
        }

        [TestCase(1320,2868,0,102,0,186,3,true)]
        [TestCase(2868,1320,186,63,96,0,3,true)]
        [TestCase(2868,1320,96,63,186,0,3,true)]
        [TestCase(1320,2868,0,102,0,186,3)]
        [TestCase(2868,1320,186,63,96,0,3)]
        [TestCase(2868,1320,96,63,186,0,3)]
        [TestCase(667,320,0,0,0,0,1)]
        [TestCase(320,568,0,0,0,0,1)]
        [TestCase(2048,1536,0,40,0,0,2)]
        public void FitsEntireEnvelopeAndRoundTrips(int w,int h,int left,int bottom,int right,int top,int scale,bool tahoe=false)
        {
            if (tahoe) _course = Course.Load(true);
            var size = new Vector2(w,h);
            var safe = new Rect(left,bottom,w-left-right,h-bottom-top);
            var layout = new Controls(safe,size,scale,_course.camera,tahoe);
            Rect r = layout.Area;
            var camera = new GameObject().AddComponent<Camera>();
            try
            {
                // Free Aspect may clamp pixelRect to a fractional Editor window on scaled displays.
                camera.targetTexture = new RenderTexture(w,h,0);
                CourseView.Fit(camera,_course,r,size,layout.Phone);
                foreach (var point in _course.FitPoints())
                {
                    var v = camera.WorldToViewportPoint(point);
                    Assert.IsTrue(v.z > camera.nearClipPlane && v.z < camera.farClipPlane);
                    Assert.That(v.x*w,Is.InRange(r.xMin-.05f,r.xMax+.05f));
                    Assert.That(v.y*h,Is.InRange(r.yMin-.05f,r.yMax+.05f));
                    if (point.y == 0)
                    {
                        Vector3 projected = CourseView.Ground(camera,camera.WorldToScreenPoint(point));
                        Assert.Less(Vector3.Distance(projected,point),.001f);
                    }
                }
                foreach (Control key in new[] { Control.Thrust,Control.Hop,Control.Cars,Control.Audio,Control.Trace,Control.Live,Control.Circuit,Control.Stats })
                {
                    if (key == (tahoe ? Control.Trace : Control.Live)) { Assert.AreEqual(Rect.zero,layout[key]); continue; }
                    var button = layout[key];
                    Assert.IsTrue(safe.Contains(button.min) && safe.Contains(button.max-Vector2.one));
                    Assert.IsFalse(r.Overlaps(button));
                    Assert.AreEqual(key,layout.Hit(button.center,false));
                    Assert.GreaterOrEqual(button.height,44*scale);
                }
                Assert.That(layout[Control.Thrust].width/layout.Unit,Is.EqualTo(73.6f).Within(.01f));
                // U1.7.3: the diagnostic rate switch sits under the Stats overlay's tier button, inside the safe area.
                var rate = layout[Control.Refresh];
                Assert.IsTrue(safe.Contains(rate.min) && safe.Contains(rate.max-Vector2.one));
                Assert.IsFalse(rate.Overlaps(layout[Control.Tier]) || rate.Overlaps(layout[Control.Export]) || rate.Overlaps(layout[Control.Copy]));
                Assert.AreEqual(Control.Refresh,layout.Hit(rate.center,true));
                Assert.AreNotEqual(Control.Refresh,layout.Hit(rate.center,false));
                Assert.GreaterOrEqual(rate.height,44*scale);
                // NET-02.3.2: the corpus button sits under it, clear of the Stats text and the export buttons.
                var corpus = layout[Control.Corpus];
                var text = Controls.Flip(new RoadsterRace.Runtime.Diagnostics.DiagnosticsOverlayLayout(safe,w,h).Label,h);
                Assert.IsTrue(safe.Contains(corpus.min) && safe.Contains(corpus.max-Vector2.one));
                Assert.IsFalse(corpus.Overlaps(rate) || corpus.Overlaps(layout[Control.Tier]) || corpus.Overlaps(layout[Control.Stats])
                    || corpus.Overlaps(layout[Control.Export]) || corpus.Overlaps(layout[Control.Copy]));
                // The rate button already touches the text on the smallest phone layouts.
                if (!rate.Overlaps(text)) Assert.IsFalse(corpus.Overlaps(text));
                Assert.AreEqual(Control.Corpus,layout.Hit(corpus.center,true));
                Assert.AreNotEqual(Control.Corpus,layout.Hit(corpus.center,false));
                Assert.GreaterOrEqual(corpus.height,44*scale);
                // U3.1.5: the two UI framework buttons share the row under it.
                foreach (Control key in new[] { Control.Toolkit,Control.Canvas })
                {
                    var button = layout[key];
                    Assert.IsTrue(safe.Contains(button.min) && safe.Contains(button.max-Vector2.one));
                    foreach (Control other in new[] { Control.Tier,Control.Refresh,Control.Corpus,Control.Stats,Control.Export,Control.Copy })
                        Assert.IsFalse(button.Overlaps(layout[other]),key + " over " + other);
                    if (!rate.Overlaps(text)) Assert.IsFalse(button.Overlaps(text),key + " over the Stats text");
                    Assert.AreEqual(key,layout.Hit(button.center,true));
                    Assert.AreNotEqual(key,layout.Hit(button.center,false));
                    Assert.GreaterOrEqual(button.height,44*scale);
                }
                Assert.IsFalse(layout[Control.Toolkit].Overlaps(layout[Control.Canvas]));
                Assert.That(layout[Control.Hop].width/layout.Unit,Is.EqualTo(66).Within(.01f));
            }
            finally { DestroyCamera(camera); }
        }

        [Test]
        public void ReplayDecodesGridAndEveryDeltaThroughFinalSample()
        {
            var replay = new Replay(_course.ticks,_course.every,_course.cars);
            Assert.AreEqual(4,replay.Count);
            Assert.AreEqual(1228/60.0,replay.Duration);
            Assert.AreEqual(-24.54f,replay.Sample(0,0).X);
            Assert.AreEqual(-34.13f,replay.Sample(0,0).Z);
            Assert.AreEqual(1.571f,replay.Sample(0,0).Heading);
            for (int i = 0; i < 4; i++)
            {
                var car = _course.cars[i];
                var end = replay.Sample(i,replay.Duration);
                Assert.AreEqual(car.x.Sum()/100f,end.X);
                Assert.AreEqual(car.z.Sum()/100f,end.Z);
                Assert.AreEqual(car.yaw.Sum()/1000f,end.Heading);
                Assert.Greater(replay.Sample(i,5).Distance,0);
            }
            Assert.Greater(replay.Sample(0,4.5).Y,7);
            _course.cars[0].x = Array.Empty<int>();
            Assert.Throws<ArgumentException>(()=>new Replay(1228,2,_course.cars));
        }

        [Test]
        public void HeadingWrapAndShortLastInterval()
        {
            var c = new PositionColumns { x = new[] { 0,200,100 }, z = new int[3], y = new int[3],
                yaw = new[] { 3100,-6200,0 } };
            var replay = new Replay(3,2,new[] {c});
            Assert.AreEqual(Math.PI,replay.Sample(0,1/60.0).Heading,.0001);
            Assert.AreEqual(2.5,replay.Sample(0,2.5/60).X,.0001);
            Assert.AreEqual(3,replay.Sample(0,3/60.0).X);
        }

        [Test]
        public void LeaveReenterCancelAndForeignFingerNeverTransferOwnership()
        {
            var input = new TouchOwners();
            Control Send(int id,Phase phase,Control key) => input.Receive(id,phase,1,key,_course.startFinish.center,_course);
            Assert.AreEqual(Control.Thrust,Send(1,Phase.Began,Control.Thrust));
            Assert.AreEqual(Control.Hop,Send(2,Phase.Began,Control.Hop));
            Send(3,Phase.Began,Control.Drawing);
            Send(4,Phase.Began,Control.Drawing);
            Send(1,Phase.Moved,Control.Drawing);
            Send(2,Phase.Moved,Control.Thrust);
            Send(4,Phase.Ended,Control.Drawing);
            Assert.AreEqual(1,input.Trace.Count);
            Send(3,Phase.Moved,Control.Hop);
            Assert.AreEqual(2,input.Trace.Count);
            Send(2,Phase.Canceled,Control.Thrust);
            Assert.IsFalse(input.Held(Control.Hop));
            Assert.IsTrue(input.Held(Control.Thrust));
            input.CancelAll();
            Assert.AreEqual(Control.None,Send(1,Phase.Ended,Control.Export));
            Assert.IsFalse(input.Held(Control.Thrust));
            Assert.AreEqual(0,input.Trace.Count);
            Assert.Throws<InvalidOperationException>(()=>input.Trace.ToJson());
        }

        [Serializable] private sealed class Columns
        {
#pragma warning disable CS0649
            public string op;
            public int[] pointer, time, x, z;
#pragma warning restore CS0649
        }

        [Test]
        public void CaptureFixtureThroughScreenProjectionAndExportU04()
        {
            string json = File.ReadAllText("Assets/RoadsterRace/Tests/EditMode/Clean.bytes");
            var data = JsonUtility.FromJson<Columns>(json);
            var camera = new GameObject().AddComponent<Camera>();
            try
            {
                var size = new Vector2(440,956);
                camera.targetTexture = new RenderTexture((int)size.x,(int)size.y,0);
                var layout = new Controls(new Rect(Vector2.zero,size),size,1,_course.camera);
                CourseView.Fit(camera,_course,layout.Area,size,layout.Phone);
                var input = new TouchOwners();
                int ms100 = 0, x = 0, z = 0;
                for (int i = 0; i < data.op.Length; i++)
                {
                    ms100 += data.time[i]; x += data.x[i]; z += data.z[i];
                    Vector2 screen = camera.WorldToScreenPoint(new Vector3(x/1000f,0,z/1000f));
                    var phase = data.op[i] == 'b' ? Phase.Began : data.op[i] == 'm' ? Phase.Moved : Phase.Ended;
                    input.Receive(data.pointer[i],phase,ms100/100000.0,layout.Hit(screen,false),CourseView.Ground(camera,screen),_course);
                }
                string result = input.Trace.ToJson();
                Assert.AreEqual(json,result);
                Directory.CreateDirectory("Builds");
                File.WriteAllText("Builds/newport-clean.json",result);
            }
            finally { DestroyCamera(camera); }
        }

        private static void DestroyCamera(Camera camera)
        {
            var target = camera.targetTexture;
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(camera.gameObject);
        }
    }
}
