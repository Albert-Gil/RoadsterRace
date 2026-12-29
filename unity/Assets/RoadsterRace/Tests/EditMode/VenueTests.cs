using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Venues;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>Baked scenery (unity/Tools/venue-bake.mjs) as the app loads it.</summary>
    public sealed class VenueTests
    {
        private GameObject _root;
        private VenueScene _venue;
        private MeshRenderer[] _parts;

        [OneTimeSetUp]
        public void Load()
        {
            _root = new GameObject("Venue test");
            _venue = VenueScene.Load("coastal-launch",_root.transform);
            _parts = _venue.GetComponentsInChildren<MeshRenderer>();
        }

        [OneTimeTearDown]
        public void Release()
        {
            // OnDestroy does not run in Edit Mode.
            var owned = _parts.Select(p => (Object)p.GetComponent<MeshFilter>().sharedMesh).Concat(_parts.Select(p => p.sharedMaterial))
                .Append(Sea.GetComponent<MeshFilter>().sharedMesh).Append(Sea.sharedMaterial).Distinct().ToArray();
            Object.DestroyImmediate(_root);
            foreach (var item in owned) Object.DestroyImmediate(item);
        }

        private MeshRenderer Sea => _root.transform.Find("Sea").GetComponent<MeshRenderer>();
        private static Mesh Shape(MeshRenderer part) => part.GetComponent<MeshFilter>().sharedMesh;

        [Test]
        public void EveryListedPartIsLoadedWithItsShapeSurfaceAndPictures()
        {
            Assert.AreEqual(Course.Load().version,_venue.Data.version);
            Assert.AreEqual(_venue.Data.meshes.Length,_parts.Length);
            for (int i = 0; i < _parts.Length; i++)
            {
                var from = _venue.Data.meshes[i];
                var mesh = Shape(_parts[i]);
                var surface = _venue.Data.materials[from.material];
                Assert.AreEqual(from.name,_parts[i].name);
                Assert.AreEqual(from.vertices,mesh.vertexCount,from.name);
                Assert.AreEqual(from.indices,mesh.GetIndexCount(0),from.name);
                Assert.Less(mesh.triangles.Max(),mesh.vertexCount,from.name);
                Assert.AreEqual(surface.texture >= 0,_parts[i].sharedMaterial.GetTexture("_Map") != null,from.name);
                Assert.AreEqual(from.cast ? ShadowCastingMode.On : ShadowCastingMode.Off,_parts[i].shadowCastingMode,from.name);
                if (from.wave) continue;
                var box = new Bounds(mesh.vertices[0],Vector3.zero);
                foreach (var v in mesh.vertices) box.Encapsulate(v);
                Assert.Less(Vector3.Distance(box.min,mesh.bounds.min)+Vector3.Distance(box.max,mesh.bounds.max),.01f,from.name);
            }
            Assert.IsEmpty(_root.GetComponentsInChildren<Collider>());
        }

        [Test]
        public void SurfacesGetTheGamesOwnGrainShelterAndMirror()
        {
            Material Of(string name) => _parts.Select(p => p.sharedMaterial).First(m => m.name == name);
            // surfaceFinishes in src/presentation/themes.ts: asphalt is kind 0, sand is kind 1.
            Assert.AreEqual(new Vector4(0,.1f,.27f,.13f),Of("asphalt").GetVector("_Grain"));
            Assert.AreEqual(1,Of("terrain").GetVector("_Grain").x);
            Assert.AreEqual(.65f,Of("architecture-glass").GetVector("_Mirror").x);
            Assert.AreEqual(Vector4.zero,Of("water").GetVector("_Mirror"));
            Assert.Greater(Of("terrain").GetFloat("_Shelter"),0);
            Assert.AreEqual(0,Of("curb").GetFloat("_Shelter"),"painted edges stay clean");
            Assert.AreEqual(10,((Texture2DArray)Shader.GetGlobalTexture("_VenueGrain")).depth);
            // The skyline covers the island: left edge, near edge, 1/width, 1/depth.
            var at = Shader.GetGlobalVector("_VenueSkylineAt");
            Assert.AreEqual(new Vector2(-115,-87),new Vector2(at.x,at.y));
            Assert.AreEqual(238,1/at.z,.001f);
            Assert.AreEqual(-.46f,_venue.Water.Value,.0001f);
        }

        [Test]
        public void OneSeaTakesOverTheBakedWaterLayersAtTheSameHeight()
        {
            // The layers stay in the scene, so that visual-compare can still match every part with the web game.
            CollectionAssert.AreEquivalent(new[] { "open-water","water-depth-coastal","sea-glint_merged","lagoon-shelf_merged","coherent-shore-surf" },
                _parts.Where(p => !p.enabled).Select(p => p.name));
            Assert.AreEqual(_venue.Water.Value,Shape(Sea).bounds.center.y,.0001f);
            Assert.IsTrue(Sea.sharedMaterial.shader.isSupported);
            Assert.IsFalse(Sea.transform.IsChildOf(_venue.transform));
            CollectionAssert.AreEquivalent(new[] { "terrain","wet-sand" },
                _parts.Select(p => p.sharedMaterial).Distinct().Where(m => m.GetFloat("_Beach") > 0).Select(m => m.name));
            var tall = Shader.GetGlobalVector("_VenueShoreTall");
            Assert.AreEqual(new Vector2(-8,72),new Vector2(tall.x,tall.y));
        }

        [Test]
        public void PicturesKeepTheirDisplayValuesAndAreCompressed()
        {
            foreach (var picture in _venue.Data.textures)
            {
                var texture = Resources.Load<Texture2D>("Venues/coastal-launch/" + picture.name);
                Assert.IsFalse(texture.isDataSRGB,picture.name);
                // iOS compresses only powers of two (OI-33), so the import enlarges the others; the baked file keeps its size.
                Assert.AreEqual(Mathf.NextPowerOfTwo(picture.width),texture.width,picture.name);
                Assert.AreEqual(Mathf.NextPowerOfTwo(picture.height),texture.height,picture.name);
                Assert.IsTrue(UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(texture.graphicsFormat),picture.name + " is " + texture.format);
                Assert.Greater(texture.mipmapCount,1,picture.name);
            }
        }

        [Test]
        public void VisibleObstaclesCoverEveryBarrierFootprint()
        {
            var solid = new List<Vector3>();
            for (int i = 0; i < _parts.Length; i++)
                if (_venue.Data.materials[_venue.Data.meshes[i].material].order == 0 && _venue.Data.meshes[i].cruise < 0) solid.AddRange(Shape(_parts[i]).vertices);
            foreach (var barrier in Course.Load().barriers)
            {
                var p = barrier.footprint;
                foreach (var corner in p)
                    Assert.IsTrue(solid.Any(v => v.y > .02f && Mathf.Abs(v.x-corner.x) < .01f && Mathf.Abs(v.z-corner.z) < .01f),barrier.id + " " + corner);
                bool Inside(Vector3 v)
                {
                    bool result = false;
                    for (int i = 0, j = p.Length-1; i < p.Length; j = i++)
                        if (p[i].z > v.z != p[j].z > v.z && v.x < (p[j].x-p[i].x)*(v.z-p[i].z)/(p[j].z-p[i].z)+p[i].x) result = !result;
                    return result;
                }
                Assert.IsTrue(solid.Any(v => v.y > barrier.height-.1f && Inside(v)),barrier.id + " is lower than its barrier");
            }
        }

        [Test]
        public void BoatsFollowTheWebFormula()
        {
            // unity/Tools/venue-bake.mjs `cruise` gave these for the first boat; the bake checks that function against the web game.
            var boat = _venue.Data.cruises[0];
            void Same(float time, Vector3 place, float yaw, float roll)
            {
                VenueMotion.At(boat,time,out var position,out var rotation);
                Assert.Less(Vector3.Distance(place,position),.002f);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(0,yaw*Mathf.Rad2Deg,roll*Mathf.Rad2Deg),rotation),.05f);
            }
            Same(0,new Vector3(119.744837f,-1.104f,36.928152f),-.531351f,0);
            Same(61,new Vector3(-15.023268f,-1.149844f,94.193727f),-1.659122f,-.022512f);
        }
    }
}
