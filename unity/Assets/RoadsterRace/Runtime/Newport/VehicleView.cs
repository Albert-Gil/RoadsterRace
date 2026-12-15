using RoadsterRace.Core;
using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    public sealed class VehicleView
    {
        private readonly Transform _root, _shadow;
        private readonly Transform[] _wheels = new Transform[4];
        private readonly float[] _radii = new float[4];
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
            meshes.Attach(_root, parts[0].Mesh, paint);
            meshes.Attach(_root, parts[1].Mesh);
            for (int i = 0; i < 4; i++)
            {
                var part = parts[i+2];
                _wheels[i] = meshes.Attach(_root, part.Mesh);
                _wheels[i].localPosition = part.Pivot;
                _radii[i] = part.Radius * course.scale;
            }
        }

        public void Show(bool visible)
        {
            _root.gameObject.SetActive(visible);
            _shadow.gameObject.SetActive(visible);
        }

        public void Present(CarPose pose)
        {
            var yaw = Quaternion.Euler(0, pose.Heading * Mathf.Rad2Deg, 0);
            _root.SetPositionAndRotation(new Vector3(pose.X, pose.Y + _lift, pose.Z), yaw);
            _shadow.SetPositionAndRotation(new Vector3(pose.X + pose.Y * .35f, .117f, pose.Z + pose.Y * .42f), yaw);
            for (int i = 0; i < 4; i++)
                _wheels[i].localRotation = Quaternion.Euler(pose.Distance / _radii[i] * Mathf.Rad2Deg, 0, 0);
        }
    }
}
