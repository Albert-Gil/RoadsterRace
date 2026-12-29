using RoadsterRace.Core.Geometry;
using RoadsterRace.Game.TimeTrial;
using RoadsterRace.Runtime.Newport;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadsterRace.Runtime.Vehicles
{
    /// <summary>
    /// The best lap as a see-through car (U3.3.8). It is only a picture: no contact, sound, smoke, shadow or place in the race.
    /// Give it the pose of `TimeTrialRun.Ghost` once per frame.
    /// </summary>
    public sealed class GhostCar
    {
        private static readonly int Travel = Shader.PropertyToID("_Travel");
        private readonly Transform _root;
        private readonly Material _material;
        private readonly Vector3[] _tyres = new Vector3[4];
        private readonly float _lift, _scale;

        public bool Shown => _root.gameObject.activeSelf;

        /// <param name="parts">The roadster's parts, for the places of its tyres.</param>
        /// <param name="car">The joined car of <see cref="CarMesh"/>, shared with the real cars.</param>
        public GhostCar(Transform parent, Course course, SceneMeshes meshes, SceneMeshes.Part[] parts, Mesh car)
        {
            // After the route line and all smoke: the ghost writes depth, which would cut out what is drawn behind it later.
            _material = meshes.Own(new Material(Resources.Load<Shader>("Newport/Ghost")) { name = "Ghost", renderQueue = (int)RenderQueue.Transparent+60 });
            _root = new GameObject("Ghost").transform;
            _root.SetParent(parent,false);
            _root.localScale = Vector3.one * course.scale;
            _scale = course.scale;
            _lift = course.lift;
            meshes.Attach(_root,car,_material);
            for (int i = 0; i < 4; i++)
            {
                var part = parts[i+2];
                _tyres[i] = new Vector3(part.Pivot.x,part.Pivot.y-part.Radius,part.Pivot.z) * course.scale;
            }
            _root.gameObject.SetActive(false);
        }

        /// <summary>Shows the ghost at a pose, or hides it when there is none.</summary>
        /// <param name="terrain">The ground of a circuit with hills. Without it the road is level under the car, at the pose's own height.</param>
        public void Present(bool there, in ReplayFrame pose, TrackQueries terrain = null)
        {
            if (there != Shown) _root.gameObject.SetActive(there);
            if (!there) return;
            float x = (float)pose.X, y = (float)pose.Y, z = (float)pose.Z, heading = (float)pose.Heading, lift = _lift;
            var turn = Quaternion.Euler(0,heading*Mathf.Rad2Deg,0);
            var wheels = Vector4.zero;
            if (terrain != null)
            {
                var fit = SurfaceFit.On(terrain,x,y,z,heading,_tyres,_lift);
                turn *= Quaternion.Euler(fit.Body.x*Mathf.Rad2Deg,0,fit.Body.z*Mathf.Rad2Deg);
                lift = fit.Body.y;
                wheels = fit.Wheels/_scale;
            }
            _root.SetPositionAndRotation(new Vector3(x,y+lift,z),turn);
            _material.SetVector(Travel,wheels);
        }
    }
}
