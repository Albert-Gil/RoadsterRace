using System.Collections.Generic;
using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    // The app's own marks: gates and the car's contact shadow. Built in metres, +Y up, +Z forward. No colliders.
    public sealed class IslandGeometry
    {
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _indices = new List<int>();
        private const int White = 0xeeeadd, Dark = 0x242c33;
        private static readonly Vector3 Up = Vector3.up;

        private void Vertex(Vector3 p, int rgb)
        {
            _points.Add(p);
            _colors.Add(new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,0));
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color, int other = -1)
        {
            int i = _points.Count;
            Vertex(a,color); Vertex(b,color); Vertex(c,other < 0 ? color : other); Vertex(d,other < 0 ? color : other);
            if (Vector3.Cross(c-a,d-b).y < 0)
                _indices.AddRange(new[] { i,i+2,i+1,i,i+3,i+2 });
            else _indices.AddRange(new[] { i,i+1,i+2,i,i+2,i+3 });
        }

        private void Block(Vector3 center, Vector3 width, Vector3 length, float height, int color)
        {
            var a = center - (width + length) / 2;
            var b = a + width; var c = b + length; var d = a + length;
            var lift = Up * height;
            Quad(a+lift,b+lift,c+lift,d+lift,color);
            Quad(a,b,b+lift,a+lift,color); Quad(b,c,c+lift,b+lift,color);
            Quad(c,d,d+lift,c+lift,color); Quad(d,a,a+lift,d+lift,color);
        }

        public Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_points);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        public static Mesh SnowGate(Course course)
        {
            var g = new IslandGeometry();
            g.Chequers(course,.17f);
            return g.Finish("Snow gate");
        }

        private void Chequers(Course course, float height)
        {
            var gate = course.startFinish;
            for (int row = 0; row < 2; row++)
            for (int cell = 0; cell < 16; cell++)
            {
                Vector3 Corner(int a, int b) => course.AtGate(a-1,(b/16f-.5f)*gate.width)+Up*height;
                Quad(Corner(row,cell),Corner(row,cell+1),Corner(row+1,cell+1),Corner(row+1,cell),
                    (cell+row)%2==0 ? White : Dark);
            }
        }

        public static Mesh TouchGate(Course course)
        {
            var g = new IslandGeometry();
            float a = -course.startFinish.leadIn, b = course.gateRules.startBeyond, c = course.HalfSpan;
            Vector3 At(float x, float z) => course.AtGate(x,z)+Up*.103f;
            void Edge(Vector3 p, Vector3 q)
            {
                var w = Vector3.Cross(Up,(q-p).normalized)*.21f;
                g.Quad(p-w,p+w,q+w,q-w,0x56f29d);
            }
            Edge(At(a,-c),At(a,c)); Edge(At(b,-c),At(b,c));
            Edge(At(a,c),At(b,c)); Edge(At(a,-c),At(b,-c));
            return g.Finish("Drawing start");
        }

        public static Mesh Contact(float scale)
        {
            var g = new IslandGeometry();
            g.Block(Vector3.zero,Vector3.right*2.36f*scale,Vector3.forward*5.26f*scale,.001f,0x252326);
            return g.Finish("Roadster contact");
        }
    }
}
