using RoadsterRace.Core;
using RoadsterRace.Core.Geometry;
using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    public sealed class VehicleView
    {
        private readonly Transform _root, _shadow;
        private readonly Transform[] _wheels = new Transform[4];
        private readonly float[] _radii = new float[4];
        private readonly Vector3[] _rest = new Vector3[4];
        private readonly Vector3[] _tyres = new Vector3[4];
        private readonly float _lift;
        public readonly Color Paint;

        public VehicleView(Transform parent, Course course, int seat, SceneMeshes meshes, SceneMeshes.Part[] parts, Mesh shadow)
        {
            ColorUtility.TryParseHtmlString(course.paints[seat], out Paint);
            var paint = meshes.Own(new Material(meshes.Surface));
            paint.SetColor("_Paint", Paint);
            _root = new GameObject("Roadster " + (seat+1)).transform;
            _root.SetParent(parent, false);
            _root.localScale = Vector3.one * course.scale;
            _lift = course.lift;
            _shadow = meshes.Attach(parent, shadow);
            meshes.Attach(_root, parts[0].Mesh, paint, cast: true);
            meshes.Attach(_root, parts[1].Mesh);
            for (int i = 0; i < 4; i++)
            {
                var part = parts[i+2];
                _wheels[i] = meshes.Attach(_root, part.Mesh);
                _wheels[i].localPosition = _rest[i] = part.Pivot;
                _radii[i] = part.Radius * course.scale;
                _tyres[i] = new Vector3(part.Pivot.x,part.Pivot.y-part.Radius,part.Pivot.z) * course.scale;
            }
        }

        public void Show(bool visible)
        {
            _root.gameObject.SetActive(visible);
            _shadow.gameObject.SetActive(visible);
        }

        /// <summary>A replayed car.</summary>
        public void Present(CarPose pose, Course course, int seat, double seconds)
        {
            if (!course.Tahoe)
            {
                Place(pose,course,Quaternion.Euler(0, pose.Heading * Mathf.Rad2Deg, 0),_lift,Vector4.zero,
                    new Vector3(pose.X + pose.Y * .35f, .117f, pose.Z + pose.Y * .42f));
                return;
            }
            // The four tyre contacts were fitted to the snow triangles at each trace sample.
            float frame = (float)(seconds*60/course.every);
            int count = course.cars[seat].x.Length;
            int index = Mathf.Min((int)frame,count-2);
            int a = seat*count+index;
            Present(pose,course,new SurfaceFit(Vector4.Lerp(course.fits[a],course.fits[a+1],frame-index),
                Vector4.Lerp(course.suspension[a],course.suspension[a+1],frame-index)));
        }

        /// <summary>A simulated car, rested on the simulation's own ground.</summary>
        public void Present(CarPose pose, Course course, TrackQueries ground) =>
            Present(pose,course,SurfaceFit.On(ground,pose.X,pose.Y,pose.Z,pose.Heading,_tyres,_lift));

        private void Present(CarPose pose, Course course, SurfaceFit fit)
        {
            var body = fit.Body;
            Place(pose,course,Quaternion.Euler(0, pose.Heading * Mathf.Rad2Deg, 0)
                * Quaternion.Euler(body.x*Mathf.Rad2Deg,0,body.z*Mathf.Rad2Deg),body.y,fit.Wheels,
                new Vector3(pose.X,body.w+.025f,pose.Z));
        }

        private void Place(CarPose pose, Course course, Quaternion rotation, float lift, Vector4 travel, Vector3 shadow)
        {
            var offset = new Vector3(0,lift,0);
            _root.SetPositionAndRotation(new Vector3(pose.X,pose.Y,pose.Z)+offset,rotation);
            _shadow.SetPositionAndRotation(shadow,rotation);
            for (int i = 0; i < 4; i++)
            {
                _wheels[i].localPosition = _rest[i] + Vector3.up*(travel[i]/course.scale);
                _wheels[i].localRotation = Quaternion.Euler(pose.Distance / _radii[i] * Mathf.Rad2Deg, 0, 0);
            }
        }
    }
}
