using System;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Cameras;
using UnityEngine;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.Cameras
{
    /// <summary>
    /// U3.2.2: puts the view that <see cref="CourseView"/> chooses on a Unity camera, and turns touches into course points and
    /// pinches. All the maths is in Game, in double precision, so a touch and the picture never disagree by a rounding.
    /// </summary>
    public sealed class CourseCamera
    {
        private readonly Camera _camera;
        private readonly CourseFit _fit;
        private readonly Vec3[] _cars = new Vec3[8];
        private Vector2 _pixels;

        /// <param name="zoomFactor">The player's stored zoom, 1 for the default view.</param>
        public CourseCamera(Camera camera, TrackDefinition track, TrackQueries queries = null, double zoomFactor = 1)
        {
            _camera = camera;
            queries ??= new TrackQueries(track);
            Surface = new DrawingSurface(track, queries);
            _fit = new CourseFit(track, queries, Surface);
            Zoom = new RaceZoom(track.Length, zoomFactor);
        }

        public DrawingSurface Surface { get; }
        public RaceZoom Zoom { get; }
        public ScreenArea Area { get; private set; }
        /// <summary>Null until the first <see cref="SetScreen"/>.</summary>
        public CourseView View { get; private set; }

        /// <summary>
        /// The phone is being turned: raised before the picture changes, while touches still mean the old one. Cancel the
        /// stroke and pause the race here.
        /// </summary>
        public event Action Turning;

        /// <summary>
        /// Calculates the fixed view of this screen and of the same phone turned, for <see cref="SetScreen"/> to use later: on terrain
        /// that takes over a second. It belongs into the loading of a circuit and may run on another thread.
        /// </summary>
        public void Prepare(Vector2 pixels, Rect safe, float scale)
        {
            var insets = InsetsOf(pixels, safe, scale);
            double width = pixels.x / scale, height = pixels.y / scale;
            _fit.Frame(ScreenArea.WithRails(width, height, insets));
            _fit.Frame(ScreenArea.WithRails(height, width, ScreenArea.Turned(width, height, insets)));
        }

        private static Insets InsetsOf(Vector2 pixels, Rect safe, float scale) =>
            new Insets(safe.xMin / scale, (pixels.x - safe.xMax) / scale, (pixels.y - safe.yMax) / scale, safe.yMin / scale);

        /// <summary>
        /// Fits the course into the screen without its safe insets and control rails. True when that changed the picture; a
        /// sector view must then be shown again. Call it every frame or whenever the screen may have changed.
        /// </summary>
        /// <param name="scale">Pixels per point.</param>
        /// <param name="drawing">False on menus, where the course is only a background.</param>
        public bool SetScreen(Vector2 pixels, Rect safe, float scale, int players = 1, bool drawing = true)
        {
            double width = pixels.x / scale, height = pixels.y / scale;
            var insets = InsetsOf(pixels, safe, scale);
            var area = drawing ? ScreenArea.WithRails(width, height, insets, players) : new ScreenArea(width, height, default);
            if (View != null && area.Equals(Area) && pixels == _pixels) return false;
            if (View != null && area.Portrait != Area.Portrait)
            {
                Zoom.Release();
                Turning?.Invoke();
            }
            Area = area;
            _pixels = pixels;
            var frame = _fit.Frame(area, drawing);
            if (View == null) View = new CourseView(frame);
            else View.SetFrame(frame);
            _camera.orthographic = false;
            _camera.aspect = (float)frame.Aspect;
            _camera.fieldOfView = (float)(2 * Math.Atan(frame.Tangent)) * Mathf.Rad2Deg;
            _camera.transform.rotation = Quaternion.LookRotation(-ToUnity(frame.Away), ToUnity(frame.Up));
            Apply();
            return true;
        }

        public static Vector3 ToUnity(Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);

        private void Apply()
        {
            _camera.nearClipPlane = Mathf.Max(1, (float)View.Pose.Distance / 100);
            _camera.farClipPlane = Mathf.Max(1000, (float)View.Frame.Course.Distance + 600);
            _camera.transform.position = ToUnity(View.Position);
        }

        /// <summary>Shows a sector, or the whole course for null.</summary>
        public void Show(CameraPose? pose, bool glide, bool reduceMotion)
        {
            View.Show(pose, glide && !reduceMotion ? CourseView.SectorGlideMs : 0);
            Apply();
        }

        /// <summary>Moves a glide on; call it every frame that does not follow cars.</summary>
        public void Tick(float seconds)
        {
            if (!View.Gliding) return;
            View.Advance(seconds * 1000);
            Apply();
        }

        /// <summary>One player: follows that player's drawn car.</summary>
        public void Follow(int car, Vector3 position, float seconds)
        {
            View.Follow(car, new Vec3(position.x, position.y, position.z), Zoom.Span, seconds * 1000);
            Apply();
        }

        /// <summary>Several players on one phone: shows every car that still races, the first <paramref name="count"/>.</summary>
        public void Share(Vector3[] positions, int count, float seconds)
        {
            for (int i = 0; i < count; i++) _cars[i] = new Vec3(positions[i].x, positions[i].y, positions[i].z);
            View.Share(new ReadOnlySpan<Vec3>(_cars, 0, count), seconds * 1000);
            Apply();
        }

        public void EndRace(bool reduceMotion)
        {
            Zoom.Release();
            View.EndRace(reduceMotion);
            Apply();
        }

        /// <summary>A touch on the course while one player races with the Follow camera. Touches on a pad never come here.</summary>
        public void Pinch(int id, Phase phase, Vector2 position)
        {
            double x = position.x / _pixels.x * Area.Width, y = position.y / _pixels.y * Area.Height;
            if (phase == Phase.Began) Zoom.Down(id, x, y);
            else if (phase == Phase.Moved) Zoom.Move(id, x, y, View.Frame);
            else if (phase == Phase.Ended || phase == Phase.Canceled) Zoom.Up(id);
        }

        /// <summary>The course point under a screen position in pixels, or null beside the course's surface.</summary>
        public TrackPoint? Ground(Vector2 position, TrackPoint? previous = null) =>
            Surface.Hit(View.Position, View.Frame.Ray(position.x / _pixels.x, position.y / _pixels.y), previous);

        /// <summary>Where a drawn point appears, in points from the bottom left. Compare touches in points too.</summary>
        public (double X, double Y) Project(TrackPoint point)
        {
            var (x, y) = View.Frame.Project(Surface.Place(point), View.Position);
            return (x * Area.Width, y * Area.Height);
        }
    }
}
