using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadsterRace.Runtime.Newport
{
    // One lifetime for the generated meshes and materials. Replays share a single car mesh set.
    public sealed class SceneMeshes : System.IDisposable
    {
        private readonly List<Object> _owned = new List<Object>();
        public readonly Material Surface;
        public readonly Material Road, Terrain;
        public SceneMeshes(bool scenery = false)
        {
            Surface = Own(new Material(Resources.Load<Shader>("Newport/Surface")));
            if (!scenery) return;
            Road = Own(new Material(Surface));
            Road.SetFloat("_Road",1);
            Terrain = Own(new Material(Surface));
            Terrain.SetFloat("_Terrain",1);
        }

        public T Own<T>(T resource) where T : Object
        {
            _owned.Add(resource);
            return resource;
        }

        public void Dispose()
        {
            foreach (var item in _owned) Object.Destroy(item);
            _owned.Clear();
        }

        public Transform Attach(Transform parent, Mesh mesh, Material material = null, bool cast = false)
        {
            var node = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            node.transform.SetParent(parent, false);
            node.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material ? material : Surface;
            renderer.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return node.transform;
        }

        public readonly struct Part
        {
            public readonly Mesh Mesh;
            public readonly Vector3 Pivot;
            public readonly float Radius;
            public Part(Mesh mesh, Vector3 pivot, float radius)
            {
                Mesh = mesh; Pivot = pivot; Radius = radius;
            }
        }

        public Part[] Read(string asset, params string[] names)
        {
            var bytes = Resources.Load<TextAsset>("Newport/" + asset).bytes;
            using var stream = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress);
            using var reader = new BinaryReader(new BufferedStream(stream, 32768));
            Vector3 Point() => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            var parts = new Part[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                Vector3 pivot = Point();
                float radius = reader.ReadSingle();
                int count = reader.ReadInt32();
                var indices = new int[reader.ReadInt32()];
                var vertices = new Vector3[count];
                var colors = new Color32[count];
                var normals = new Vector3[count];
                for (int j = 0; j < count; j++)
                {
                    vertices[j] = Point();
                    normals[j] = new Vector3(reader.ReadSByte(), reader.ReadSByte(), reader.ReadSByte()) / 127;
                    reader.ReadByte();
                    colors[j] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
                }
                for (int j = 0; j < indices.Length; j++) indices[j] = reader.ReadInt32();
                var mesh = Own(new Mesh { name = names[i], indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                    vertices = vertices, normals = normals, colors32 = colors, triangles = indices });
                parts[i] = new Part(mesh, pivot, radius);
            }
            return parts;
        }
    }
}
