using System.Collections.Generic;
using System.IO.Compression;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Vehicles;
using RoadsterRace.Runtime.Venues;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>U3.4.1: circuits with roads above each other. What is drawn must be where the race says it is.</summary>
    [TestFixture("san-diego-fleet")]
    [TestFixture("lax")]
    public sealed class RaisedVenueTests
    {
        private readonly string _id;
        private GameObject _root;
        private VenueScene _venue;
        private MeshRenderer[] _parts;
        private Course _course;
        private RaceScript _race;
        // Solid triangles by the 4 m square of ground they stand over.
        private readonly Dictionary<(int, int), List<(Vector3 a, Vector3 b, Vector3 c, string part)>> _solid = new Dictionary<(int, int), List<(Vector3, Vector3, Vector3, string)>>();

        public RaisedVenueTests(string id) => _id = id;

        [OneTimeSetUp]
        public void Load()
        {
            _root = new GameObject("Raised venue test");
            _venue = VenueScene.Load(_id,_root.transform);
            _parts = _venue.GetComponentsInChildren<MeshRenderer>();
            _course = Course.Load(_id);
            using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Corpus/" + _id).bytes),CompressionMode.Decompress);
            _race = RaceScript.Read(stream);
            for (int i = 0; i < _parts.Length; i++)
            {
                if (_venue.Data.materials[_venue.Data.meshes[i].material].order > 0 || !_parts[i].enabled) continue;
                var mesh = Shape(_parts[i]);
                var v = mesh.vertices;
                var t = mesh.triangles;
                for (int k = 0; k < t.Length; k += 3)
                {
                    Vector3 a = v[t[k]], b = v[t[k+1]], c = v[t[k+2]];
                    var low = Vector3.Min(a,Vector3.Min(b,c));
                    var high = Vector3.Max(a,Vector3.Max(b,c));
                    if (high.x < -220 || low.x > 220 || high.z < -260 || low.z > 340) continue;
                    for (int x = Square(Mathf.Max(low.x,-220)); x <= Square(Mathf.Min(high.x,220)); x++)
                        for (int z = Square(Mathf.Max(low.z,-260)); z <= Square(Mathf.Min(high.z,340)); z++)
                        {
                            if (!_solid.TryGetValue((x,z),out var list)) _solid[(x,z)] = list = new List<(Vector3, Vector3, Vector3, string)>();
                            list.Add((a,b,c,_parts[i].name));
                        }
                }
            }
        }

        [OneTimeTearDown]
        public void Release()
        {
            // OnDestroy does not run in Edit Mode.
            var all = _root.GetComponentsInChildren<MeshRenderer>();
            var owned = all.Select(p => (Object)Shape(p)).Concat(all.Select(p => p.sharedMaterial)).Distinct().ToArray();
            Object.DestroyImmediate(_root);
            foreach (var item in owned) Object.DestroyImmediate(item);
        }

        private static int Square(float v) => Mathf.FloorToInt(v/4);
        private static Mesh Shape(MeshRenderer part) => part.GetComponent<MeshFilter>().sharedMesh;

        /// <summary>The heights of everything solid straight above and below a point on the ground plan.</summary>
        private IEnumerable<(float y, string part)> Surfaces(float x, float z)
        {
            if (!_solid.TryGetValue((Square(x),Square(z)),out var list)) yield break;
            foreach (var (a,b,c,part) in list)
            {
                float area = (b.x-a.x)*(c.z-a.z)-(c.x-a.x)*(b.z-a.z);
                if (Mathf.Abs(area) < 1e-6f) continue;
                float u = ((b.x-x)*(c.z-z)-(c.x-x)*(b.z-z))/area, v = ((c.x-x)*(a.z-z)-(a.x-x)*(c.z-z))/area, w = 1-u-v;
                if (u > -1e-4f && v > -1e-4f && w > -1e-4f) yield return (u*a.y+v*b.y+w*c.y,part);
            }
        }

        [Test]
        public void SceneryRaceAndReplayAreOfTheSameCircuit()
        {
            Assert.AreEqual(_id,_course.id);
            Assert.AreEqual(_id,_venue.Data.circuit);
            Assert.AreEqual(_course.version,_venue.Data.version);
            Assert.AreEqual(_race.Track.Version,_venue.Data.version);
            Assert.AreEqual(_race.Track.Name,_course.Name);
            Assert.AreEqual(4,_course.cars.Length);
            Assert.Less(_venue.Sun.y,-.5f);
            Assert.IsEmpty(_root.GetComponentsInChildren<Collider>());
        }

        [Test]
        public void TheDrawnRoadIsWhereTheRaceDrives()
        {
            var track = _race.Track;
            var wrong = new List<string>();
            int seen = 0, flights = 0;
            foreach (var p in track.Centerline.Skip(1))
            {
                // The race's own height of this part of the road, not of a road that crosses above or below it.
                float height = (float)(track.Decks != null ? _race.Queries.DeckPlanningHeight(p) ?? -99 : _race.Queries.RoadHeight(p.CourseProgress ?? 0));
                if (!_race.Queries.SupportBelow(p,height+.1).HasValue || _race.Queries.SupportBelow(p,height+.1) < height-.1) { flights++; continue; }
                seen++;
                var here = Surfaces((float)p.X,(float)p.Z).ToArray();
                if (!here.Any(s => Mathf.Abs(s.y-height) < .08f)) wrong.Add($"no road at {p.X:0.0},{p.Z:0.0} height {height:0.00}: {string.Join(" ",here.Select(s => s.part + s.y.ToString(" 0.00")))}");
                // Nothing solid where a car drives, but paint: the web lays it up to 18 cm high. 1.5 m is higher than the car.
                foreach (var s in here) if (s.y > height+.2f && s.y < height+1.5f) wrong.Add($"{s.part} {s.y-height:0.00} m above the road at {p.X:0.0},{p.Z:0.0}");
            }
            Assert.IsEmpty(wrong,string.Join("\n",wrong.Take(20)));
            Assert.Greater(seen,200);
            Assert.AreEqual(track.Decks != null,flights > 0,"only Fleet's ways across the water have no road");
        }

        [Test]
        public void EveryBarrierIsVisible()
        {
            var points = _parts.Where((p,i) => _venue.Data.materials[_venue.Data.meshes[i].material].order == 0 && p.enabled).SelectMany(p => Shape(p).vertices).ToLookup(v => (Square(v.x),Square(v.z)));
            var wrong = new List<string>();
            foreach (var barrier in _race.Track.Barriers)
            {
                var foot = barrier.Footprint.Select(p => new Vector2((float)p.X,(float)p.Z)).ToArray();
                float bottom = (float)(barrier.BaseHeight ?? 0), height = (float)barrier.Height;
                var side = Enumerable.Range(0,foot.Length).Select(i => foot[(i+1)%foot.Length]-foot[i]).OrderByDescending(e => e.sqrMagnitude).First().normalized;
                bool Inside(Vector3 v)
                {
                    bool result = false;
                    for (int i = 0, j = foot.Length-1; i < foot.Length; j = i++)
                    {
                        if (foot[i].y > v.z != foot[j].y > v.z && v.x < (foot[j].x-foot[i].x)*(v.z-foot[i].y)/(foot[j].y-foot[i].y)+foot[i].x) result = !result;
                        // On the edge or just outside it is as good.
                        var edge = foot[i]-foot[j];
                        var at = new Vector2(v.x,v.z)-foot[j];
                        if ((at-edge*Mathf.Clamp01(Vector2.Dot(at,edge)/edge.sqrMagnitude)).sqrMagnitude < .09f) return true;
                    }
                    return result;
                }
                float top = 0, from = float.MaxValue, to = float.MinValue;
                for (int x = Square(foot.Min(p => p.x)-.3f); x <= Square(foot.Max(p => p.x)+.3f); x++)
                    for (int z = Square(foot.Min(p => p.y)-.3f); z <= Square(foot.Max(p => p.y)+.3f); z++)
                        foreach (var v in points[(x,z)])
                        {
                            // Above the paint, and not a bridge over the barrier.
                            if (v.y < bottom+.25f || v.y > bottom+height+.5f || !Inside(v)) continue;
                            float along = v.x*side.x+v.z*side.y;
                            top = Mathf.Max(top,(v.y-bottom)/height); from = Mathf.Min(from,along); to = Mathf.Max(to,along);
                        }
                // Aircraft and towers do not fill their boxes to the top.
                float length = foot.Max(p => Vector2.Dot(p,side))-foot.Min(p => Vector2.Dot(p,side));
                if (top < .6f || to-from < length*.6f) wrong.Add($"{barrier.Id} at {foot[0]}: {top:0.00} of its height, {(to-from)/length:0.00} of its length");
            }
            Assert.IsEmpty(wrong,$"{wrong.Count} of {_race.Track.Barriers.Count}:\n" + string.Join("\n",wrong.Take(20)));
        }

        [Test]
        public void ReplayedCarsStandOnTheRoadAndTheirShadeUnderThem()
        {
            var replay = new Replay(_course.ticks,_course.every,_course.cars);
            int driving = 0, flying = 0;
            for (int car = 0; car < 4; car++)
                for (int tick = 0; tick < _course.ticks; tick += _course.every)
                {
                    var pose = replay.Sample(car,tick/60.0);
                    float floor = _course.Floor(car,tick/60.0);
                    var below = _race.Queries.SupportBelow(new TrackPoint(pose.X,pose.Z),pose.Y+.05);
                    // Poses are stored in centimetres: beside an edge the two can fall on different sides of it.
                    if (below.HasValue && Mathf.Abs((float)below.Value-floor) > .02f && Mathf.Abs((float)below.Value-floor) < 1) Assert.Fail($"car {car} tick {tick}: floor {floor}, road {below}");
                    Assert.Greater(pose.Y,floor-.03f,$"car {car} tick {tick} is under its road");
                    var motion = CarMotion.Of(_course,replay,car,tick/60.0);
                    Assert.AreEqual(floor,motion.Ground,.001f);
                    Assert.Less(Mathf.Abs(motion.Pitch),.2501f);
                    if (motion.Airborne) flying++; else driving++;
                }
            Assert.Greater(driving,flying);
            Assert.Greater(flying,20);
        }

        [Test]
        public void ACarOnASlopeLiftsItsNoseAndOverWaterItsShadeFalls()
        {
            var track = _race.Track;
            var steep = track.Centerline.Skip(4).Take(track.Centerline.Count-8).Select((p,i) => (p,next: track.Centerline[i+5]))
                .Select(s => (s.p,s.next,rise: Height(s.next)-Height(s.p))).Where(s => s.rise > .15f && s.rise < 1 && OnRoad(s.p) && OnRoad(s.next)).OrderByDescending(s => s.rise).First();
            RaceState On(TrackPoint p, float y, string movement, float turn) => new RaceState
            {
                Position = new StatePoint { X = p.X, Z = p.Z, CourseProgress = p.CourseProgress }, Elevation = y, Movement = movement, Speed = 30,
                Heading = Mathf.Atan2((float)(steep.next.X-steep.p.X),(float)(steep.next.Z-steep.p.Z))+turn,
            };
            float road = Height(steep.p);
            var up = new CarMotion().On(_race.Queries,track,On(steep.p,road,"ground",0),_course.water);
            Assert.AreEqual(road,up.Ground,.1f);
            Assert.That(up.Pitch,Is.InRange(.03f,.35f));
            if (track.Decks == null) return;
            Assert.AreEqual(-up.Pitch,new CarMotion().On(_race.Queries,track,On(steep.p,road,"ground",Mathf.PI),_course.water).Pitch,.01f,"driving down");
            // Between the ships.
            var jump = track.Jumps[0];
            double along = jump.RampLength+jump.Gap/2;
            var gap = new TrackPoint(jump.From.X+jump.Forward.X*along,jump.From.Z+jump.Forward.Z*along);
            var state = On(gap,29,"airborne",0);
            var over = new CarMotion { Airborne = true, Pitch = .1f }.On(_race.Queries,track,state,_course.water);
            Assert.AreEqual(-1.6f,over.Ground,.001f);
            Assert.AreEqual(.1f,over.Pitch,"in the air the nose follows the flight");
        }

        private bool OnRoad(TrackPoint p) => _race.Queries.SupportBelow(p,Height(p)+.1) > Height(p)-.1;

        private float Height(TrackPoint p) => (float)(_race.Track.Decks != null ? _race.Queries.DeckPlanningHeight(p) ?? 0 : _race.Queries.RoadHeight(p.CourseProgress ?? 0));

        [Test]
        public void WaterRadarsAndSkyBelongToTheCircuit()
        {
            var sea = _root.transform.Find("Sea");
            var haze = Shader.GetGlobalVector("_VenueHaze");
            Assert.Less(Vector4.Distance(haze,((Color)VenueSky.Haze(_id)).linear),.001f);
            if (_id == "lax") { Assert.IsNull(sea); Assert.IsNull(_venue.Water); return; }
            var water = sea.GetComponent<MeshRenderer>();
            Assert.AreEqual(-1.6f,Shape(water).bounds.center.y,.001f);
            Assert.Greater(water.sharedMaterial.GetFloat("_Open"),0,"a harbour has no beach");
            CollectionAssert.AreEqual(new[] { "fleet-harbor-water" },_parts.Where(p => !p.enabled).Select(p => p.name));
            // Foam lies on the sea and is drawn after it.
            var foam = _parts.Single(p => p.name.StartsWith("fleet-waterline-foam"));
            Assert.Greater(foam.sharedMaterial.renderQueue,water.sharedMaterial.renderQueue);
            Assert.Greater(foam.bounds.min.y,-1.6f);
            // Every corner of a radar knows its axis and speed, and stays inside the bounds for the whole turn.
            var radars = _parts.Single(p => p.sharedMaterial.GetFloat("_Turn") > 0);
            var axes = new List<Vector3>();
            Shape(radars).GetUVs(1,axes);
            CollectionAssert.AreEquivalent(new[] { .45f,8f },axes.Select(a => a.z).Distinct());
            var corners = Shape(radars).vertices;
            var room = Shape(radars).bounds;
            room.Expand(.01f);
            for (int i = 0; i < corners.Length; i++)
                for (int k = 0; k < 8; k++)
                {
                    var arm = Quaternion.Euler(0,k*45,0)*new Vector3(corners[i].x-axes[i].x,0,corners[i].z-axes[i].y);
                    Assert.IsTrue(room.Contains(new Vector3(axes[i].x+arm.x,corners[i].y,axes[i].y+arm.z)));
                }
        }
    }
}
