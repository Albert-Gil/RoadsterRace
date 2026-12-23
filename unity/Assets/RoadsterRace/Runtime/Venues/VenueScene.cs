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
            public bool lit, twoSided, cull;
            /// <summary>0 is solid. Blended surfaces draw from 1 up.</summary>
            public int order;
            public int texture;
        }
        [Serializable] public sealed class Part
        {
            public string name;
            public int material, vertices, indices, cruise;
            public bool uv, wave, cast;
            public float[] low, high;
        }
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
        private static readonly VertexAttributeDescriptor[] Surf = { Position,Tint,Uv,Travel };

        private readonly List<Object> _owned = new List<Object>();
        public Header Data { get; private set; }
        /// <summary>The height of the sea or lake, where the circuit has one.</summary>
        public float? Water { get; private set; }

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
            var materials = Materials(folder);
            var movers = new Transform[Data.cruises.Length];
            foreach (var part in Data.meshes)
            {
                if (part.name == "open-water") Water = part.high[1];
                int stride = part.wave ? 36 : part.uv ? 28 : 20;
                bool wide = part.vertices > 65535;
                var mesh = new Mesh { name = part.name };
                _owned.Add(mesh);
                mesh.SetVertexBufferParams(part.vertices,part.wave ? Surf : part.uv ? Pictured : Plain);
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
        }

        private Material[] Materials(string folder)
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
            VenueSky.Coast();
        }

        private static Vector3 Point(float[] v) => new Vector3(v[0],v[1],v[2]);
        private static Vector4 Four(float[] v, float w) => new Vector4(v[0],v[1],v[2],w);

        private void OnDestroy()
        {
            foreach (var item in _owned) Destroy(item);
        }
    }
}
