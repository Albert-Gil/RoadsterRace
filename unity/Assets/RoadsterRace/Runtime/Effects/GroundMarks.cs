using System;
using RoadsterRace.Runtime.Newport;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadsterRace.Runtime.Effects
{
    /// <summary>
    /// What cars leave on the ground, in one mesh and one draw call for all of them: the soft shade below each car, where
    /// its body hides the sky, and its tire marks. The sun's shadow is separate.
    /// </summary>
    public sealed class GroundMarks : IDisposable
    {
        private struct Vertex
        {
            public Vector3 Position;
            public Color32 Color;
            public Vector4 Shape;
            public float Born;
        }

        private struct Trail
        {
            public Vector3 Left, Right, Across;
            public float Time;
            public byte Opacity;
            public bool Going;
            public int Next, DirtyFrom, DirtyTo;
        }

        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        /// <summary>Half the car's width and length inside the soft border, and the border itself, in metres.</summary>
        private const float HalfWidth = .95f, HalfLength = 2.7f, Soft = 1.1f;
        /// <summary>Marks per car (two for every .06 s), and half a tire's mark in metres.</summary>
        public const int Marks = 192;
        private const float HalfTire = .19f, Interval = .06f;
        private readonly Mesh _mesh;
        private NativeArray<Vertex> _vertices;
        private readonly Trail[] _trails;

        public GroundMarks(Transform parent, SceneMeshes assets, int cars)
        {
            _trails = new Trail[cars];
            int quads = cars*(1+Marks);
            _vertices = new NativeArray<Vertex>(quads*4,Allocator.Persistent);
            _mesh = assets.Own(new Mesh { name = "Ground marks" });
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(quads*4,new VertexAttributeDescriptor(VertexAttribute.Position),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,1));
            Puffs.Quads(_mesh,quads);
            var material = assets.Own(new Material(Resources.Load<Shader>("Newport/Ground")) { renderQueue = (int)RenderQueue.Transparent+30 });
            assets.Attach(parent,_mesh,material);
            _mesh.SetVertexBufferData(_vertices,0,0,_vertices.Length,0,Quiet);
        }

        /// <summary>The shade of one car: it spreads and fades as the car rises.</summary>
        public void Shade(int car, Vector3 ground, Quaternion rotation, float clearance)
        {
            float grow = Mathf.Min(1.6f,1+clearance*.08f), alpha = .62f/(1+clearance*.9f);
            var color = new Color32(0,0,0,(byte)(alpha*255));
            for (int k = 0; k < 4; k++)
            {
                float x = ((k&1)*2-1)*(HalfWidth+Soft), z = ((k>>1)*2-1)*(HalfLength+Soft);
                _vertices[car*4+k] = new Vertex { Position = ground+rotation*new Vector3(x*grow,0,z*grow), Color = color,
                    Shape = new Vector4(x,z,HalfWidth,HalfLength)/Soft, Born = -1 };
            }
        }

        public void Hide(int car)
        {
            for (int k = 0; k < 4; k++) _vertices[car*4+k] = default;
            Lift(car);
        }

        /// <summary>Both rear tires press a mark from where they were to here. Rubber is black; sand is pushed aside and darker.</summary>
        public void Press(int car, Vector3 left, Vector3 right, float time, bool sand)
        {
            ref var trail = ref _trails[car];
            byte opacity = 0;
            if (trail.Going)
            {
                float since = time-trail.Time;
                if (since < Interval) return;
                if (since < .25f && (left-trail.Left).sqrMagnitude < 25)
                {
                    // Every trail starts from nothing, so that it has no hard edge.
                    opacity = sand ? (byte)80 : (byte)190;
                    var across = (right-left).normalized*(HalfTire+.12f);
                    var before = trail.Across == Vector3.zero ? across : trail.Across;
                    var color = sand ? new Color32(82,64,44,0) : new Color32(12,12,14,0);
                    Quad(car,ref trail,trail.Left,left,before,across,color,opacity,time);
                    Quad(car,ref trail,trail.Right,right,before,across,color,opacity,time);
                    trail.Across = across;
                }
            }
            trail.Left = left; trail.Right = right; trail.Time = time; trail.Opacity = opacity; trail.Going = true;
        }

        private void Quad(int car, ref Trail trail, Vector3 from, Vector3 to, Vector3 before, Vector3 across, Color32 color, byte opacity, float time)
        {
            int at = (_trails.Length+car*Marks+trail.Next)*4;
            for (int k = 0; k < 4; k++)
            {
                int side = (k&1)*2-1;
                bool end = k > 1;
                color.a = end ? opacity : trail.Opacity;
                // The soft border of a tire is 0.12 m.
                _vertices[at+k] = new Vertex { Position = (end ? to+across*side : from+before*side), Color = color,
                    Shape = new Vector4(side*(HalfTire+.12f)/.12f,0,HalfTire/.12f,1), Born = time };
            }
            if (trail.DirtyTo == trail.DirtyFrom) trail.DirtyFrom = trail.DirtyTo = trail.Next;
            trail.Next++;
            trail.DirtyTo = trail.Next;
            if (trail.Next < Marks) return;
            Send(car,ref trail);
            trail.Next = 0;
        }

        /// <summary>The tires leave the ground or stop sliding: the next mark starts a new trail.</summary>
        public void Lift(int car)
        {
            _trails[car].Going = false;
            _trails[car].Across = Vector3.zero;
        }

        /// <summary>A new race: a clean road.</summary>
        public void Clear()
        {
            for (int i = _trails.Length*4; i < _vertices.Length; i++) _vertices[i] = default;
            for (int car = 0; car < _trails.Length; car++) _trails[car] = default;
            _mesh.SetVertexBufferData(_vertices,0,0,_vertices.Length,0,Quiet);
        }

        /// <summary>Call once per frame, after every car. Only what changed goes to the graphics card.</summary>
        public void Flush()
        {
            _mesh.SetVertexBufferData(_vertices,0,0,_trails.Length*4,0,Quiet);
            for (int car = 0; car < _trails.Length; car++) Send(car,ref _trails[car]);
        }

        private void Send(int car, ref Trail trail)
        {
            int at = (_trails.Length+car*Marks+trail.DirtyFrom)*4, count = (trail.DirtyTo-trail.DirtyFrom)*4;
            if (count > 0) _mesh.SetVertexBufferData(_vertices,at,at,count,0,Quiet);
            trail.DirtyFrom = trail.DirtyTo = 0;
        }

        /// <summary>Marks on the road now, for tests.</summary>
        public int Count(int car)
        {
            int n = 0;
            for (int i = 0; i < Marks; i++) if (_vertices[(_trails.Length+car*Marks+i)*4].Shape != Vector4.zero) n++;
            return n;
        }

        public void Dispose()
        {
            if (_vertices.IsCreated) _vertices.Dispose();
        }
    }
}
