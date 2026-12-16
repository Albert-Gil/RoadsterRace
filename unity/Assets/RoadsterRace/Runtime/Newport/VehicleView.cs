using RoadsterRace.Core;
using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    public sealed class VehicleView
    {
        private readonly Transform _root, _shadow;
        private readonly Transform[] _wheels = new Transform[4];
        private readonly float[] _radii = new float[4];
        private readonly Vector3[] _rest = new Vector3[4];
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
            }
        }

        public void Show(bool visible)
        {
            _root.gameObject.SetActive(visible);
            _shadow.gameObject.SetActive(visible);
        }

        public void Present(CarPose pose, Course course, int seat, double seconds)
        {
            var rotation = Quaternion.Euler(0, pose.Heading * Mathf.Rad2Deg, 0);
            var offset = new Vector3(0,_lift,0);
            var travel = Vector4.zero;
            var shadow = new Vector3(pose.X + pose.Y * .35f, .117f, pose.Z + pose.Y * .42f);
            if (course.Tahoe)
            {
                // The four tyre contacts were fitted to the snow triangles at each trace sample.
                float frame = (float)(seconds*60/course.every);
                int count = course.cars[seat].x.Length;
                int index = Mathf.Min((int)frame,count-2);
                int a = seat*count+index;
                var fit = Vector4.Lerp(course.fits[a],course.fits[a+1],frame-index);
                travel = Vector4.Lerp(course.suspension[a],course.suspension[a+1],frame-index);
                rotation *= Quaternion.Euler(fit.x*Mathf.Rad2Deg,0,fit.z*Mathf.Rad2Deg);
                offset.y = fit.y;
                shadow = new Vector3(pose.X,fit.w+.025f,pose.Z);
            }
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
