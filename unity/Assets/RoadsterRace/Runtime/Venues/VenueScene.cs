using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RoadsterRace.Runtime.Venues
{
    /// <summary>
    /// A circuit's scenery as the web game draws it, baked by unity/Tools/venue-bake.mjs. Visual only: no colliders, and
    /// nothing here is read by the race. It owns its meshes and materials and releases them when it is destroyed.
    /// </summary>
    public sealed class VenueScene : MonoBehaviour
    {
#pragma warning disable 0649 // Filled by JsonUtility.
        [Serializable] public sealed class Light
        {
            public float[] sun, sunColor, sunShine, sky, skyShine, ground, positive, neutral, negative;
            public float shade, exposure, contrast;
        }
        [Serializable] public sealed class Picture { public string name; public int width, height, aniso; public bool repeatU, repeatV; }
        [Serializable] public sealed class Surface
        {
            public string name;
            public float[] color, glow, shine, behind, scroll, pulse;
            public float alpha, gloss, range, wave;
            public bool lit, twoSided, cull, turn;
            /// <summary>0 is solid. Blended surfaces draw from 1 up.</summary>
            public int order;
            public int texture;
        }
        [Serializable] public sealed class Part
        {
            public string name;
            public int material, vertices, indices, cruise;
            public bool uv, wave, cast, turn;
            public float[] low, high;
        }
        /// <summary>Fine relief and tone that the game adds to a surface, and how much it mirrors the sky (Finish.json).</summary>
        [Serializable] public sealed class Finish { public string name; public int kind; public float scale, normal, variation, mirror, rough; public bool walls; }
        [Serializable] private sealed class FinishList { public Finish[] finishes; }
        [Serializable] public sealed class Header
        {
            public string circuit;
            public int version;
            public Light light;
            public Picture[] textures;
            public Surface[] materials;
            public Part[] meshes;
            public VenueMotion.Cruise[] cruises;
        }
#pragma warning restore 0649

        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        private static readonly VertexAttributeDescriptor Position = new VertexAttributeDescriptor(VertexAttribute.Position);
        private static readonly VertexAttributeDescriptor Normal = new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.SNorm8,4);
        private static readonly VertexAttributeDescriptor Tint = new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4);
        private static readonly VertexAttributeDescriptor Uv = new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2);
        private static readonly VertexAttributeDescriptor Travel = new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,3);
        private static readonly VertexAttributeDescriptor[] Plain = { Position,Normal,Tint }, Pictured = { Position,Normal,Tint,Uv };
        private static readonly VertexAttributeDescriptor[] Surf = { Position,Tint,Uv,Travel }, Turning = { Position,Normal,Tint,Travel };

        private readonly List<Object> _owned = new List<Object>();
        public Header Data { get; private set; }
        /// <summary>The height of the sea or lake, where the circuit has one.</summary>
        public float? Water { get; private set; }
        /// <summary>Where the sunlight goes: each circuit has its own time of day.</summary>
        public Vector3 Sun => Point(Data.light.sun);

        public static VenueScene Load(string circuit, Transform parent)
        {
            string folder = "Venues/" + circuit + "/";
            var file = Resources.Load<TextAsset>(folder + "Venue");
            if (!file) throw new InvalidOperationException("No baked scenery for " + circuit + " (unity/Tools/venue-bake.mjs)");
            var node = new GameObject("Scenery");
            node.transform.SetParent(parent,false);
            var scene = node.AddComponent<VenueScene>();
            scene.Build(file.GetData<byte>(),folder);
            Resources.UnloadAsset(file);
            return scene;
        }

        private void Build(NativeArray<byte> bytes, string folder)
        {
            int length = bytes.Slice(0,4).SliceConvert<int>()[0], at = 4 + length;
            Data = JsonUtility.FromJson<Header>(Encoding.UTF8.GetString(bytes.GetSubArray(4,length).ToArray()));
            Shine(Data.light);
            VenueSky.Of(Data.circuit);
            bool sheltered = Place(folder+"Skyline","_VenueSkyline","_VenueSkylineAt","_VenueSkylineTall");
            var materials = Materials(folder,sheltered);
            var movers = new Transform[Data.cruises.Length];
            foreach (var part in Data.meshes)
            {
                if (part.name == "open-water" || part.name == Harbour) Water = part.high[1];
                int stride = part.wave ? 36 : part.turn ? 32 : part.uv ? 28 : 20;
                bool wide = part.vertices > 65535;
                var mesh = new Mesh { name = part.name };
                _owned.Add(mesh);
                mesh.SetVertexBufferParams(part.vertices,part.wave ? Surf : part.turn ? Turning : part.uv ? Pictured : Plain);
                mesh.SetVertexBufferData(bytes,at,0,part.vertices*stride,0,Quiet);
                at += part.vertices*stride;
                mesh.SetIndexBufferParams(part.indices,wide ? IndexFormat.UInt32 : IndexFormat.UInt16);
                int size = part.indices*(wide ? 4 : 2);
                mesh.SetIndexBufferData(bytes,at,0,size,Quiet);
                at += (size+3)/4*4;
                var bounds = new Bounds();
                bounds.SetMinMax(Point(part.low),Point(part.high));
                mesh.subMeshCount = 1;
                mesh.SetSubMesh(0,new SubMeshDescriptor(0,part.indices) { bounds = bounds, vertexCount = part.vertices },Quiet);
                mesh.bounds = bounds;
                // Tests read the shapes back in the Editor. A player keeps only the graphics card's copy.
                mesh.UploadMeshData(!Application.isEditor);

                var node = new GameObject(part.name,typeof(MeshFilter),typeof(MeshRenderer));
                node.transform.SetParent(transform,false);
                node.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = node.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = materials[part.material];
                renderer.shadowCastingMode = part.cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (part.cruise >= 0) movers[part.cruise] = node.transform;
            }
            gameObject.AddComponent<VenueMotion>().Begin(Data,movers,materials);
            if (!Water.HasValue) return;
            if (Array.Exists(Data.meshes,m => m.name == Harbour))
            {
                // Green-blue and calm: grey ships and dark decks stand out, and their shade shows how high they are.
                var sea = Flood(Water.Value);
                sea.SetFloat("_Open",70);
                sea.SetVector("_Deep",new Vector4(.009f,.150f,.200f));
                sea.SetVector("_Ocean",new Vector4(.006f,.098f,.145f));
                sea.SetVector("_Air",new Vector4(900,.06f,.08f,.42f));
            }
            else if (Place(folder+"Shore","_VenueShore","_VenueShoreAt","_VenueShoreTall"))
            {
                // Only here is the shore map of this circuit loaded.
                foreach (var m in materials) if (m.name == "terrain" || m.name == "wet-sand") m.SetFloat("_Beach",1);
                Flood(Water.Value);
            }
        }

        // The baked layers that the sea takes over. They stay in the scene, switched off, so that the scenery can still be
        // compared with the web game part by part.
        private static readonly string[] Layers = { "open-water","water-depth-coastal","sea-glint_merged","lagoon-shelf_merged","coherent-shore-surf",Harbour };
        // Deep water on every side: no beach, no surf.
        private const string Harbour = "fleet-harbor-water";

        /// <summary>The sea stands beside the baked scenery, not in it.</summary>
        private Material Flood(float level)
        {
            foreach (var layer in GetComponentsInChildren<MeshRenderer>()) if (Array.IndexOf(Layers,layer.name) >= 0) layer.enabled = false;
            const float Far = 2600;
            var mesh = new Mesh { name = "Sea", vertices = new[] { new Vector3(-Far,level,-Far),new Vector3(-Far,level,Far),new Vector3(Far,level,-Far),new Vector3(Far,level,Far) },
                triangles = new[] { 0,1,2,2,1,3 } };
            mesh.UploadMeshData(!Application.isEditor);
            var material = new Material(Resources.Load<Shader>("Venues/Sea")) { name = "Sea", renderQueue = (int)RenderQueue.Transparent };
            _owned.Add(mesh);
            _owned.Add(material);
            var node = new GameObject("Sea",typeof(MeshFilter),typeof(MeshRenderer));
            node.transform.SetParent(transform.parent,false);
            node.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return material;
        }

        // A picture with its place on the ground (`placed` in venue-bake.mjs): six numbers and a PNG.
        private bool Place(string file, string picture, string place, string tall)
        {
            var source = Resources.Load<TextAsset>(file);
            if (!source) return false;
            var bytes = source.GetData<byte>();
            var at = bytes.GetSubArray(0,24).Reinterpret<float>(1);
            var made = new Texture2D(2,2,TextureFormat.RGBA32,false,true) { name = picture, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            _owned.Add(made);
            made.LoadImage(bytes.GetSubArray(24,bytes.Length-24).ToArray(),true);
            Shader.SetGlobalTexture(picture,made);
            Shader.SetGlobalVector(place,new Vector4(at[0],at[1],1/at[2],1/at[3]));
            Shader.SetGlobalVector(tall,new Vector4(at[4],at[5]));
            Resources.UnloadAsset(source);
            return true;
        }

        // Painted lines and lamps stay clean, as on the web.
        private static bool Sheltered(Surface s) => s.lit && s.order == 0 && s.name != "error" && s.name != "start-glow" && s.name != "checker" && s.name != "curb" && s.name != "accent";

        private static Finish[] Finishes(string folder)
        {
            var file = Resources.Load<TextAsset>(folder+"Finish");
            return file ? JsonUtility.FromJson<FinishList>(file.text).finishes : Array.Empty<Finish>();
        }

        // Every kind of surface in one texture, so that a material only names its layer. The app keeps it for all circuits.
        private static Texture2DArray _grain;
        private static void Grain()
        {
            var source = _grain ? null : Resources.Load<TextAsset>("Venues/shared/Grain");
            if (source)
            {
                var sheet = new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                sheet.LoadImage(source.bytes,false);
                int size = sheet.width, kinds = sheet.height/size;
                _grain = new Texture2DArray(size,size,kinds,TextureFormat.RGBA32,true,true)
                    { name = "Surface grain", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
                for (int i = 0; i < kinds; i++)
                    _grain.SetPixelData(sheet.GetPixelData<Color32>(0).GetSubArray(i*size*size,size*size),0,i);
                _grain.Apply(true,true);
                if (Application.isPlaying) Destroy(sheet); else DestroyImmediate(sheet);
                Resources.UnloadAsset(source);
            }
            if (_grain) Shader.SetGlobalTexture("_VenueGrain",_grain);
        }

        private Material[] Materials(string folder, bool sheltered)
        {
            var pictures = new Texture2D[Data.textures.Length];
            for (int i = 0; i < pictures.Length; i++)
            {
                var source = Data.textures[i];
                var picture = pictures[i] = Resources.Load<Texture2D>(folder + source.name);
                if (!picture) throw new InvalidOperationException("Missing picture " + folder + source.name);
                picture.wrapModeU = source.repeatU ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                picture.wrapModeV = source.repeatV ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                picture.filterMode = FilterMode.Trilinear;
                picture.anisoLevel = source.aniso;
            }
            var shader = Resources.Load<Shader>("Venues/Surface");
            var finishes = Finishes(folder);
            Grain();
            var materials = new Material[Data.materials.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                var from = Data.materials[i];
                var m = materials[i] = new Material(shader) { name = from.name };
                _owned.Add(m);
                if (from.texture >= 0) m.SetTexture("_Map",pictures[from.texture]);
                m.SetVector("_Paint",Four(from.color,from.alpha));
                m.SetVector("_Glow",Four(from.glow,0));
                m.SetVector("_Shine",Four(from.shine,from.gloss));
                m.SetVector("_Behind",Four(from.behind,0));
                m.SetVector("_Scroll",new Vector4(from.scroll[0],from.scroll[1]));
                m.SetFloat("_Lit",from.lit ? 1 : 0);
                m.SetFloat("_Range",from.range);
                m.SetFloat("_TwoSided",from.twoSided ? 1 : 0);
                m.SetFloat("_Wave",from.wave);
                m.SetFloat("_Turn",from.turn ? 1 : 0);
                m.SetFloat("_Shelter",sheltered && Sheltered(from) ? .57f : 0);
                var finish = Array.Find(finishes,f => f.name == from.name);
                if (finish != null && from.lit && from.name != "water")
                {
                    m.SetVector("_Grain",new Vector4(finish.kind,1/finish.scale,finish.normal,finish.variation));
                    m.SetVector("_Mirror",new Vector4(finish.mirror,finish.rough,finish.walls ? 1 : 0));
                }
                m.SetFloat("_Cull",(float)(from.cull ? CullMode.Back : CullMode.Off));
                bool blended = from.order > 0;
                m.SetFloat("_Target",(float)(blended ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                m.SetFloat("_Write",blended ? 0 : 1);
                m.renderQueue = blended ? (int)RenderQueue.Transparent + from.order : (int)RenderQueue.Geometry;
            }
            return materials;
        }

        private static void Shine(Light light)
        {
            Shader.SetGlobalVector("_VenueSun",Four(light.sunColor,light.shade));
            Shader.SetGlobalVector("_VenueSunShine",Four(light.sunShine,0));
            Shader.SetGlobalVector("_VenueSky",Four(light.sky,0));
            Shader.SetGlobalVector("_VenueSkyShine",Four(light.skyShine,0));
            Shader.SetGlobalVector("_VenueGround",Four(light.ground,0));
            Shader.SetGlobalVector("_VenueFinish",new Vector4(light.exposure,light.contrast));
            Shader.SetGlobalVector("_VenueBright",Four(light.positive,light.positive[3]));
            Shader.SetGlobalVector("_VenueMiddle",Four(light.neutral,light.neutral[3]));
            Shader.SetGlobalVector("_VenueDark",Four(light.negative,light.negative[3]));
        }

        private static Vector3 Point(float[] v) => new Vector3(v[0],v[1],v[2]);
        private static Vector4 Four(float[] v, float w) => new Vector4(v[0],v[1],v[2],w);

        private void OnDestroy()
        {
            foreach (var item in _owned) Destroy(item);
        }
    }
}
