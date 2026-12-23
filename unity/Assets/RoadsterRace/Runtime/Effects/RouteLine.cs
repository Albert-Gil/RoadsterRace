using System.Collections.Generic;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Runtime.Newport;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadsterRace.Runtime.Effects
{
    /// <summary>
    /// The player's line: 10 points wide with a 14 point outline while drawing, 8 and 11 in a race, at any zoom. Red is slow,
    /// yellow is medium and green is fast, over the same speeds as the web game.
    /// </summary>
    public sealed class RouteLine
    {
        private static readonly Color Slow = new Color32(255,76,72,255), Medium = new Color32(255,209,90,255), Fast = new Color32(76,232,121,255);
        private static readonly int Width = Shader.PropertyToID("_Width"), Fade = Shader.PropertyToID("_Fade");
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly GameObject _node;
        private readonly List<Vector3> _points = new List<Vector3>(), _before = new List<Vector3>(), _after = new List<Vector3>();
        private readonly List<Vector2> _edges = new List<Vector2>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _triangles = new List<int>();
        private readonly List<Vector3> _path = new List<Vector3>();
        private readonly List<Color32> _pace = new List<Color32>();
        private readonly List<double> _times = new List<double>();
        private readonly List<DrawSample> _samples = new List<DrawSample>();
        private float _unit = .002f;
        private bool _racing;
        private int _revision = -1;

        public int Points => _path.Count;
        /// <summary>Half the line and half the outline in points, and one point as a share of the picture's half height.</summary>
        public Vector4 Size => _material.GetVector(Width);

        public RouteLine(Transform parent, SceneMeshes assets)
        {
            _mesh = assets.Own(new Mesh { name = "Route line" });
            _mesh.MarkDynamic();
            _material = assets.Own(new Material(Resources.Load<Shader>("Newport/Route")) { renderQueue = (int)RenderQueue.Transparent+40 });
            _node = assets.Attach(parent,_mesh,_material).gameObject;
            Dress();
            Build();
        }

        /// <summary>The pace colour of a speed in metres per second.</summary>
        public static Color32 Pace(double speed)
        {
            float t = Mathf.Clamp01((float)((speed-DrawingPace.PaceMin)/(DrawingPace.PaceMax-DrawingPace.PaceMin)))*2;
            return t < 1 ? Color.Lerp(Slow,Medium,t) : Color.Lerp(Medium,Fast,t-1);
        }

        public void Fit(Camera camera, float pixelsPerPoint)
        {
            _unit = 2*pixelsPerPoint/camera.pixelHeight;
            Dress();
        }

        private void Dress()
        {
            _material.SetVector(Width,_racing ? new Vector4(4,5.5f,_unit) : new Vector4(5,7,_unit));
            // While drawing, the line moves toward the eye on the same ray, so that it clears the gantry without drifting.
            _material.SetVector(Fade,_racing ? new Vector4(.92f,.35f,0) : new Vector4(1,.7f,12));
        }

        /// <summary>The line that the player's car follows in a race, or null for none.</summary>
        public void Show(CompiledRoute route)
        {
            _racing = route != null;
            _path.Clear();
            _pace.Clear();
            if (route != null)
                foreach (var p in route.Points)
                {
                    _path.Add(new Vector3((float)p.Point.X,(float)(p.Point.Y ?? 0)+.32f,(float)p.Point.Z));
                    _pace.Add(Pace(p.DesiredSpeed));
                }
            _revision = -1;
            Dress();
            Build();
        }

        /// <summary>The time of the newest ink point, in seconds. The pace of a line needs it.</summary>
        public void Stamp(TouchOwners touches, double seconds)
        {
            if (_times.Count > touches.Ink.Count) _times.Clear();
            while (_times.Count < touches.Ink.Count) _times.Add(seconds);
        }

        /// <summary>The line under the finger. True when it was given new geometry this call.</summary>
        public bool Refresh(TouchOwners touches, float trackLength)
        {
            if (_revision == touches.Revision) return false;
            _revision = touches.Revision;
            _racing = false;
            _path.Clear();
            _pace.Clear();
            _samples.Clear();
            for (int i = 0; i < touches.Ink.Count; i++)
            {
                var p = touches.Ink[i];
                _path.Add(p);
                _samples.Add(new DrawSample(new TrackPoint(p.x,p.z),(i < _times.Count ? _times[i] : _times.Count > 0 ? _times[_times.Count-1] : 0)*1000));
            }
            var speeds = DrawingPace.GestureSpeeds(_samples,trackLength);
            foreach (double speed in speeds) _pace.Add(Pace(speed));
            Dress();
            Build();
            return true;
        }

        private void Build()
        {
            _points.Clear(); _before.Clear(); _after.Clear(); _edges.Clear(); _colors.Clear(); _triangles.Clear();
            int last = _path.Count-1;
            void Pair(int i, float end)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    _points.Add(_path[i]);
                    _before.Add(_path[Mathf.Max(0,i-1)]);
                    _after.Add(_path[Mathf.Min(last,i+1)]);
                    _edges.Add(new Vector2(side,end));
                    _colors.Add(_pace[i]);
                }
            }
            if (last > 0)
            {
                Pair(0,-1);
                for (int i = 0; i <= last; i++) Pair(i,0);
                Pair(last,1);
                for (int i = 0; i+3 < _points.Count; i += 2)
                {
                    _triangles.Add(i); _triangles.Add(i+1); _triangles.Add(i+2);
                    _triangles.Add(i+2); _triangles.Add(i+1); _triangles.Add(i+3);
                }
            }
            _mesh.Clear();
            _mesh.indexFormat = _points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _mesh.SetVertices(_points);
            _mesh.SetNormals(_before);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0,_edges);
            _mesh.SetUVs(1,_after);
            _mesh.SetTriangles(_triangles,0);
            var bounds = _mesh.bounds;
            bounds.Expand(30);
            _mesh.bounds = bounds;
            _node.SetActive(last > 0);
        }
    }
}
