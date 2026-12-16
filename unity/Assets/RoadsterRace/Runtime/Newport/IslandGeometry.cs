using System.Collections.Generic;
using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    // Batches are built in metres, +Y up, +Z forward. No colliders or alternate driving surface.
    public sealed class IslandGeometry
    {
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _indices = new List<int>();
        private const int Sand = 0xdec697, Foam = 0xe7ede0, Water = 0x207e94, Dark = 0x242c33;
        private const int White = 0xeeeadd, Red = 0xbd303b;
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

        private void Shore(Vector3 center, float rx, float rz, float angle, float top, float water)
        {
            var turn = Quaternion.Euler(0,angle*Mathf.Rad2Deg,0);
            Vector3 Rim(int i)
            {
                float a = i * Mathf.PI / 64;
                float r = 1 + .035f*Mathf.Sin(3*a+.7f) + .018f*Mathf.Cos(7*a);
                return turn * new Vector3(rx*Mathf.Cos(a),0,rz*Mathf.Sin(a)) * r;
            }
            for (int i = 0; i < 128; i++)
            {
                var a = Rim(i); var b = Rim(i+1);
                Vector3 At(Vector3 v, float r, float y) => center + v*r + Up*y;
                void Band(float inner, float outer, float y, float end, int color, int fade)
                {
                    Quad(At(a,inner,y),At(b,inner,y),At(b,outer,end),At(a,outer,end),color,fade);
                }
                Band(0,.975f,top,top,0xe4d1aa,Sand);
                Band(.975f,1,top,water+.22f,0xc3ac84,0xd5c49e);
                Band(1,1.008f,water+.22f,water+.21f,Foam,0xa0ded1);
                Band(1.008f,1.25f,water+.21f,water+.01f,0x71cabe,Water);
            }
        }

        public static Mesh Terrain(Course course)
        {
            var g = new IslandGeometry();
            g.Quad(new Vector3(-800,course.water,-800),new Vector3(-800,course.water,800),
                new Vector3(800,course.water,800),new Vector3(800,course.water,-800),Water);
            g.Shore(Vector3.zero,course.island.x,course.island.z,0,-.035f,course.water);
            foreach (var s in course.islets)
                g.Shore(s.center,s.length/2,s.width/2,s.tangent,s.top,course.water);
            return g.Finish("Newport Island");
        }

        public static Mesh Road(Course course)
        {
            var g = new IslandGeometry();
            float distance = 0, arrow = 14;
            for (int i = 0; i < course.left.Length - 1; i++)
            {
                int j = i+1;
                Vector3 Across(int k, float t, float h) => Vector3.Lerp(course.left[k],course.right[k],t)+Up*h;
                void Strip(float a, float b, float h, int color)
                {
                    g.Quad(Across(i,a,h),Across(i,b,h),Across(j,b,h),Across(j,a,h),color);
                }
                // A pair of soft rubber tracks follows the same bounded edges as the asphalt.
                void Wear(float a,float b,int start,int end)
                {
                    g.Quad(Across(i,a,.04f),Across(j,a,.04f),Across(j,b,.04f),Across(i,b,.04f),start,end);
                }
                const int asphalt = 0x4b4949, rubber = 0x403f41;
                Wear(0,.27f,asphalt,asphalt); Wear(.27f,.38f,asphalt,rubber);
                Wear(.38f,.50f,rubber,asphalt); Wear(.50f,.62f,asphalt,rubber);
                Wear(.62f,.73f,rubber,asphalt); Wear(.73f,1,asphalt,asphalt);
                int kerb = (int)(distance / 4) % 2 == 0 ? White : Red;
                Strip(0,.05f,.06f,kerb); Strip(.95f,1,.06f,kerb);
                Strip(.05f,.062f,.07f,White); Strip(.938f,.95f,.07f,White);
                Vector3 p = Across(i,.5f,.08f), step = Across(j,.5f,.08f)-p;
                distance += step.magnitude;
                if (distance < arrow) continue;
                arrow += 34;
                var forward = step.normalized;
                foreach (float sign in new[] {-1f,1f})
                {
                    var q = p + Vector3.Cross(Up,forward)*sign - forward*1.25f;
                    g.Quad(p,q,q-forward*.48f,p-forward*.48f,White);
                }
            }
            g.Chequers(course,.09f);
            return g.Finish("Road and gate");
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

        public static Mesh Parcels(Course course)
        {
            var g = new IslandGeometry();
            foreach (var barrier in course.barriers) AppendParcel(g,barrier,course.startFinish);
            return g.Finish("Protected parcels");
        }

        public static Mesh Parcel(Course.Barrier barrier, Course.Gate gate)
        {
            var g = new IslandGeometry();
            AppendParcel(g,barrier,gate);
            return g.Finish(barrier.id);
        }

        private static void AppendParcel(IslandGeometry g, Course.Barrier barrier, Course.Gate gate)
        {
            var p = barrier.footprint;
            var center = Vector3.zero;
            foreach (var v in p) center += v;
            center /= p.Length;
            float h = barrier.height;
            if (barrier.id == "gantry-support")
            {
                var opposite = gate.center*2-center;
                var cast = new Vector3(.5f,0,.6f)*h;
                g.Block(gate.center+cast+Up*.095f,gate.forward*.92f,opposite-center,.001f,0x302e32);
                foreach (var foot in new[] {center,opposite})
                {
                    g.Block(foot+cast*.5f,gate.forward*.82f,cast,.001f,0x9d8b6b);
                    g.Block(foot,p[1]-p[0],p[3]-p[0],h,Dark);
                }
                g.Block(gate.center+Up*(h-.65f),gate.forward*.92f,opposite-center,.65f,Dark);
                g.Block(gate.center+Up*h,gate.forward*.94f,(opposite-center)*.3f,.04f,Red);
            }
            else if (barrier.id == "grandstand")
            {
                var w = p[1]-p[0]; var d = p[3]-p[0];
                g.Block(center+new Vector3(.5f,0,.6f)*h,w,d,.001f,0x968769);
                g.Block(center,w,d,.38f,0x99978c);
                for (int k = 0; k < 5; k++)
                    g.Block(center+d*(k-2)*.17f,w*.9f,d*.17f,.6f+k*.8f,0x4caaff);
                foreach (var v in p) g.Block(Vector3.Lerp(v,center,.1f),w*.01f,d*.028f,h,Dark);
                g.Block(center+Up*(h-.26f),w,d,.26f,White);
                for (int k = 0; k < 16; k++) g.Block(center+Up*h+w*(k-7.5f)/16,w*.004f,d,.04f,0xbbbdbb);
            }
            else
            {
                for (int i = 0; i < p.Length; i++)
                {
                    var a = p[i]; var b = p[(i+1)%p.Length];
                    var inward = Vector3.Cross(b-a,Up).normalized;
                    if (Vector3.Dot(inward,center-a)<0) inward = -inward;
                    var mid = (a+b)/2 + inward*.25f;
                    g.Quad(a+Up*.16f,b+Up*.16f,center+Up*.16f,center+Up*.16f,
                        barrier.id == "apex-rocks" ? 0x486736 : 0x7d9952);
                    g.Block(mid,inward*.5f,b-a,h,0x626963);
                    g.Block(mid+Up*h,inward*.5f,b-a,.08f,White);
                    var shade = new Vector3(.5f,0,.6f)*h;
                    if (Vector3.Dot(inward,shade)<0)
                        g.Block((a+b+shade)/2,b-a,shade,.002f,0x998968);
                }
                if (barrier.id == "coastal-gardens")
                    g.Block(new Vector3(-17,.17f,-3),Vector3.right*29,Vector3.forward*16,.002f,0x485934);
            }
        }

        public static Mesh Contact(float scale)
        {
            var g = new IslandGeometry();
            g.Block(Vector3.zero,Vector3.right*2.36f*scale,Vector3.forward*5.26f*scale,.001f,0x252326);
            return g.Finish("Roadster contact");
        }
    }
}
