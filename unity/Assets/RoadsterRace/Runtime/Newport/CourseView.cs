using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    public static class CourseView
    {
        // Same perspective search as scene.ts. Offset the eye for asymmetric safe insets,
        // keeping the full viewport for edge-to-edge scenery.
        public static void Fit(Camera camera, Course course, Rect area, Vector2 screen, bool phone)
        {
            var lens = course.camera;
            float fov = course.Tahoe ? lens.terrainVerticalFov : lens.verticalFov;
            camera.fieldOfView = fov * Mathf.Rad2Deg;
            camera.aspect = screen.x / screen.y;
            camera.nearClipPlane = 1;
            camera.farClipPlane = 3000;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = course.Tahoe ? new Color32(177,211,227,255) : Venues.VenueSky.Haze(course.id);
            // Keep the near hillside below the sightline to the valley on larger screens too.
            float pitch = phone || course.Tahoe ? lens.compactElevationDegrees : lens.elevationDegrees;
            float ty = Mathf.Tan(fov / 2), tx = ty * camera.aspect;
            float dx = (area.center.x * 2 / screen.x - 1) * tx;
            float dy = (area.center.y * 2 / screen.y - 1) * ty;
            float rx = tx * area.width / screen.x, ry = ty * area.height / screen.y;
            var points = course.FitPoints();
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) bounds.Encapsulate(p);
            var center = bounds.center;
            center.y = 0;
            float best = float.PositiveInfinity;
            void TryAngle(float yaw)
            {
                var rotation = Quaternion.Euler(pitch, -yaw, 0);
                var inverse = Quaternion.Inverse(rotation);
                float distance = 0;
                foreach (var point in points)
                {
                    var v = inverse * (point - center);
                    distance = Mathf.Max(distance, Mathf.Max(Mathf.Abs(v.x-dx*v.z)/rx, Mathf.Abs(v.y-dy*v.z)/ry) - v.z);
                }
                if (distance >= best * .995f) return;
                best = distance;
                camera.transform.SetPositionAndRotation(center - rotation * new Vector3(dx,dy,1) * distance, rotation);
            }
            TryAngle(lens.azimuthDegrees);
            // Some circuits have one authored direction.
            for (float yaw = lens.azimuthStep > 0 ? 0 : 360; yaw < (course.Tahoe ? 360 : 180); yaw += lens.azimuthStep) TryAngle(yaw);
        }

        public static Vector3 Ground(Camera camera, Vector2 screenPoint)
        {
            // Construct the direction directly. Subtracting two distant unprojected
            // positions in ScreenPointToRay loses millimetres at whole-course distances.
            Vector3 v = camera.ScreenToViewportPoint(screenPoint);
            float t = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
            Vector3 ray = camera.transform.rotation * new Vector3((2*v.x-1)*t*camera.aspect,(2*v.y-1)*t,1);
            var eye = camera.transform.position;
            return eye - ray * (eye.y / ray.y);
        }
    }
}
