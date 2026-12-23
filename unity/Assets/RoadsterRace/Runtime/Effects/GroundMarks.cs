using System;
using RoadsterRace.Runtime.Newport;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadsterRace.Runtime.Effects
{
    /// <summary>
    /// The soft shade below every car, in one mesh and one draw call for all of them. It is where the car's own body hides
    /// the sky; the sun's shadow is separate.
    /// </summary>
    public sealed class GroundMarks : IDisposable
    {
        private struct Vertex
        {
            public Vector3 Position;
            public Color32 Color;
            public Vector4 Shape;
        }

        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        /// <summary>Half the car's width and length inside the soft border, and the border itself, in metres (Ground.shader).</summary>
        private const float HalfWidth = .95f, HalfLength = 2.7f, Soft = 1.1f;
        private readonly Mesh _mesh;
        private NativeArray<Vertex> _vertices;
        private readonly int _cars;

        public GroundMarks(Transform parent, SceneMeshes assets, int cars)
        {
            _cars = cars;
            int quads = cars;
            _vertices = new NativeArray<Vertex>(quads*4,Allocator.Persistent);
            _mesh = assets.Own(new Mesh { name = "Ground marks" });
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(quads*4,new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4));
            var indices = new ushort[quads*6];
            for (int i = 0; i < quads; i++)
                for (int k = 0; k < 6; k++) indices[i*6+k] = (ushort)(i*4+(k < 3 ? k : k == 3 ? 2 : k == 4 ? 1 : 3));
            _mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt16);
            _mesh.SetIndexBufferData(indices,0,0,indices.Length,Quiet);
            _mesh.SetSubMesh(0,new SubMeshDescriptor(0,indices.Length),Quiet);
            // Cars go anywhere on a circuit, and there is only this one object to skip.
            _mesh.bounds = new Bounds(Vector3.zero,Vector3.one*4000);
            var material = assets.Own(new Material(Resources.Load<Shader>("Newport/Ground")) { renderQueue = (int)RenderQueue.Transparent+30 });
            assets.Attach(parent,_mesh,material);
            Flush();
        }

        /// <summary>The shade of one car: it spreads and fades as the car rises.</summary>
        public void Shade(int car, Vector3 ground, Quaternion rotation, float clearance)
        {
            float grow = Mathf.Min(1.6f,1+clearance*.08f), alpha = .62f/(1+clearance*.9f);
            var color = new Color32(0,0,0,(byte)(alpha*255));
            for (int k = 0; k < 4; k++)
            {
                float x = ((k&1)*2-1)*(HalfWidth+Soft), z = ((k>>1)*2-1)*(HalfLength+Soft);
                _vertices[car*4+k] = new Vertex { Position = ground+rotation*new Vector3(x*grow,0,z*grow), Color = color, Shape = new Vector4(x,z,HalfWidth,HalfLength) };
            }
        }

        public void Hide(int car)
        {
            for (int k = 0; k < 4; k++) _vertices[car*4+k] = default;
        }

        /// <summary>Call once per frame, after every car.</summary>
        public void Flush() => _mesh.SetVertexBufferData(_vertices,0,0,_cars*4,0,Quiet);

        public void Dispose()
        {
            if (_vertices.IsCreated) _vertices.Dispose();
        }
    }
}
