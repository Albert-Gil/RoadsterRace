using System;
using RoadsterRace.Runtime.Newport;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadsterRace.Runtime.Effects
{
    /// <summary>
    /// Vapour, dust, smoke, landing rings and nozzle jets of every car: one mesh of a fixed size and one draw call. Each car
    /// has its own ring of puffs, so a busy car cannot take another's. Nothing is allocated after the start.
    /// </summary>
    public sealed class Puffs : IDisposable
    {
        public enum Kind { Puff, Ring, Jet }

        private struct Vertex
        {
            public Vector3 Origin;
            public Color32 Color;
            public Vector4 Place, Move, Look;
        }

        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        /// <summary>Puffs, and jets (four behind the car and four below it), per car.</summary>
        public const int PerCar = 160, Jets = 8;
        private const int Block = PerCar+Jets;
        private static readonly int Now = Shader.PropertyToID("_EffectNow");
        private readonly Mesh _mesh;
        private readonly int _cars;
        private readonly int[] _next;
        private NativeArray<Vertex> _vertices;
        private int _dirtyFrom = int.MaxValue, _dirtyTo;
        private uint _seed = 1;

        public Puffs(Transform parent, SceneMeshes assets, int cars)
        {
            _cars = cars;
            _next = new int[cars];
            int quads = cars*Block;
            _vertices = new NativeArray<Vertex>(quads*4,Allocator.Persistent);
            _mesh = assets.Own(new Mesh { name = "Puffs" });
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(quads*4,new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2,VertexAttributeFormat.Float32,4));
            Quads(_mesh,quads);
            var material = assets.Own(new Material(Resources.Load<Shader>("Newport/Puff")) { renderQueue = (int)RenderQueue.Transparent+50 });
            assets.Attach(parent,_mesh,material);
            Clear();
        }

        /// <summary>Two triangles for every four points. The mesh is never skipped: cars go anywhere on a circuit.</summary>
        internal static void Quads(Mesh mesh, int quads)
        {
            var indices = new ushort[quads*6];
            for (int i = 0; i < quads; i++)
                for (int k = 0; k < 6; k++) indices[i*6+k] = (ushort)(i*4+(k < 3 ? k : k == 3 ? 2 : k == 4 ? 1 : 3));
            mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices,0,0,indices.Length,Quiet);
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,indices.Length),Quiet);
            mesh.bounds = new Bounds(Vector3.zero,Vector3.one*4000);
        }

        /// <summary>A repeatable number from 0 to 1. The same race always looks the same.</summary>
        public float Chance()
        {
            _seed = _seed*1664525+1013904223;
            return (_seed >> 8)/16777216f;
        }

        public void Emit(int car, Kind kind, Vector3 origin, Vector3 velocity, float time, float life, float size, float growth, Color32 color)
        {
            Write(car*Block+_next[car],kind,origin,velocity,time,life,size,growth,kind == Kind.Ring ? .3f : Mathf.Min(1.2f,size),color,Chance());
            _next[car] = (_next[car]+1)%PerCar;
        }

        /// <summary>A jet is part of the car: it is written again every frame while it burns.</summary>
        public void Jet(int car, int index, Vector3 origin, Vector3 reach, float width, float spread, float time, Color32 color) =>
            Write(car*Block+PerCar+index,Kind.Jet,origin,reach,time-.05f,.1f,width,spread,.15f,color,.5f);

        private void Write(int quad, Kind kind, Vector3 origin, Vector3 velocity, float time, float life, float size, float growth, float toward, Color32 color, float own)
        {
            for (int k = 0; k < 4; k++)
                _vertices[quad*4+k] = new Vertex
                {
                    Origin = origin, Color = color, Place = new Vector4((k&1)*2-1,(k>>1)*2-1,time,life),
                    Move = new Vector4(velocity.x,velocity.y,velocity.z,(float)kind), Look = new Vector4(size,growth,toward,own),
                };
            _dirtyFrom = Mathf.Min(_dirtyFrom,quad);
            _dirtyTo = Mathf.Max(_dirtyTo,quad+1);
        }

        public void Clear()
        {
            for (int i = 0; i < _vertices.Length; i++) _vertices[i] = default;
            Array.Clear(_next,0,_cars);
            _seed = 1;
            _dirtyFrom = 0;
            _dirtyTo = _cars*Block;
        }

        /// <summary>Call once per frame with the race clock.</summary>
        public void Flush(float time)
        {
            Shader.SetGlobalFloat(Now,time);
            if (_dirtyTo > _dirtyFrom) _mesh.SetVertexBufferData(_vertices,_dirtyFrom*4,_dirtyFrom*4,(_dirtyTo-_dirtyFrom)*4,0,Quiet);
            _dirtyFrom = int.MaxValue;
            _dirtyTo = 0;
        }

        /// <summary>Puffs of one kind that can be seen at a time, for tests.</summary>
        public int Alive(int car, Kind kind, float time)
        {
            int n = 0;
            for (int i = 0; i < Block; i++)
            {
                var v = _vertices[(car*Block+i)*4];
                if (v.Place.w > 0 && v.Move.w == (float)kind && time >= v.Place.z && time < v.Place.z+v.Place.w) n++;
            }
            return n;
        }

        public void Dispose()
        {
            if (_vertices.IsCreated) _vertices.Dispose();
        }
    }
}
