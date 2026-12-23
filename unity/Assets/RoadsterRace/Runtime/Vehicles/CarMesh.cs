using System;
using System.Collections.Generic;
using RoadsterRace.Runtime.Newport;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadsterRace.Runtime.Vehicles
{
    /// <summary>
    /// The whole roadster as one mesh, so that a car is one draw call instead of six. Its shader turns, steers and lifts the
    /// wheels, steers the brakes without spinning them, and leans the body.
    /// </summary>
    public static class CarMesh
    {
        /// <summary>One material of the car artwork, in linear light (src/presentation/roadster-geometry.js).</summary>
        public readonly struct Finish
        {
            public readonly string Name;
            public readonly Color32 Baked;
            public readonly Vector3 Color;
            public readonly float Metal, Rough, Coat, Glow;
            public readonly bool BrakeLamp;

            public Finish(string name, float r, float g, float b, float metal, float rough, float coat = 0, float glow = 0, bool brake = false)
            {
                Name = name; Color = new Vector3(r,g,b); Metal = metal; Rough = rough; Coat = coat; Glow = glow; BrakeLamp = brake;
                byte Byte(float v) => (byte)Math.Floor(v*255+.5);
                Baked = new Color32(Byte(r),Byte(g),Byte(b),0);
            }
        }

        // The bake keeps only a colour per point. Each material has its own colour, so the colour names the material.
        public static readonly Finish[] Finishes =
        {
            new Finish("blade",.14f,.17f,.19f,.75f,.34f),
            new Finish("dark glass",.025f,.043f,.056f,.1f,.07f,.35f),
            new Finish("side glass",.055f,.075f,.085f,.1f,.07f,.35f),
            new Finish("black",.022f,.023f,.026f,0,.55f),
            new Finish("satin",.042f,.044f,.047f,.2f,.42f),
            new Finish("wheel well",.028f,.03f,.032f,0,.9f),
            new Finish("chrome",.72f,.74f,.75f,1,.12f),
            new Finish("steel",.68f,.71f,.73f,1,.26f),
            new Finish("head lamp",.95f,.97f,1,0,.2f,0,2.2f),
            new Finish("tail lamp",.95f,.10f,.06f,0,.3f,0,.7f,true),
            new Finish("side lamp",1,.55f,.12f,0,.3f,0,1.1f),
            new Finish("number plate",.93f,.93f,.9f,0,.5f),
            new Finish("tire",.035f,.035f,.038f,0,.86f),
            new Finish("rim lip",.52f,.56f,.59f,1,.2f),
            new Finish("rim barrel",.10f,.13f,.15f,.9f,.4f),
            new Finish("spokes",.32f,.36f,.40f,1,.24f),
            new Finish("hub",.04f,.042f,.045f,.4f,.4f),
            new Finish("wheel nut",.75f,.76f,.77f,1,.2f),
            new Finish("brake disc",.27f,.29f,.30f,.9f,.35f),
            new Finish("brake caliper",.65f,.055f,.035f,.1f,.35f,.6f),
        };

        public static Finish Of(Color32 baked)
        {
            // Two materials differ by only one step of a byte, so take the nearest.
            int nearest = -1, least = 4;
            for (int i = 0; i < Finishes.Length; i++)
            {
                var c = Finishes[i].Baked;
                int r = Math.Abs(c.r-baked.r), g = Math.Abs(c.g-baked.g), b = Math.Abs(c.b-baked.b);
                if (Math.Max(r,Math.Max(g,b)) > 1 || r+g+b >= least) continue;
                nearest = i;
                least = r+g+b;
            }
            if (nearest >= 0) return Finishes[nearest];
            throw new InvalidOperationException($"The car has a colour without a material: {baked.r},{baked.g},{baked.b}");
        }

        /// <summary>Joins body, brakes and the four wheels (in that order).</summary>
        public static Mesh Join(SceneMeshes owner, SceneMeshes.Part[] parts)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var looks = new List<Vector4>();    // metal, roughness, clear coat, glow (below zero: brake lamp)
            var joints = new List<Vector4>();   // wheel centre, and 0 body, 1 to 4 turning wheel, 5 to 8 its still brake
            var triangles = new List<int>();
            for (int p = 0; p < parts.Length; p++)
            {
                var mesh = parts[p].Mesh;
                int first = points.Count;
                var v = mesh.vertices;
                var tint = mesh.colors32;
                normals.AddRange(mesh.normals);
                for (int i = 0; i < v.Length; i++)
                {
                    var joint = Vector4.zero;
                    if (p >= 2) joint = Joint(parts[p].Pivot,p-1);
                    else if (p == 1)
                    {
                        int wheel = 2;
                        for (int k = 3; k < 6; k++) if ((parts[k].Pivot-v[i]).sqrMagnitude < (parts[wheel].Pivot-v[i]).sqrMagnitude) wheel = k;
                        joint = Joint(parts[wheel].Pivot,wheel+3);
                    }
                    points.Add(p >= 2 ? v[i]+parts[p].Pivot : v[i]);
                    joints.Add(joint);
                    if (tint[i].a > 0)
                    {
                        // Paint: the driver's colour, shaded by the artwork.
                        colors.Add(new Color(tint[i].r/255f,tint[i].g/255f,tint[i].b/255f,1));
                        looks.Add(Vector4.zero);
                        continue;
                    }
                    var finish = Of(tint[i]);
                    colors.Add(new Color(finish.Color.x,finish.Color.y,finish.Color.z,0));
                    looks.Add(new Vector4(finish.Metal,finish.Rough,finish.Coat,finish.BrakeLamp ? -finish.Glow : finish.Glow));
                }
                foreach (int index in mesh.triangles) triangles.Add(first+index);
            }
            var car = owner.Own(new Mesh { name = "Body", indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
            car.SetVertices(points);
            car.SetNormals(normals);
            car.SetColors(colors);
            car.SetUVs(0,looks);
            car.SetUVs(1,joints);
            car.SetTriangles(triangles,0);
            // Room for the lean and for wheels that follow rough ground.
            var bounds = car.bounds;
            bounds.Expand(.6f);
            car.bounds = bounds;
            return car;
        }

        private static Vector4 Joint(Vector3 pivot, int index) => new Vector4(pivot.x,pivot.y,pivot.z,index);
    }
}
