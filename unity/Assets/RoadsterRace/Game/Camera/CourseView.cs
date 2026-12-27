using System;

namespace RoadsterRace.Game.Cameras
{
    /// <summary>
    /// What the camera shows now: the fixed course, a sector while drawing, or the followed cars while racing, with the glides
    /// between them. The caller moves time on; nothing here allocates while racing or gliding.
    /// </summary>
    public sealed class CourseView
    {
        /// <summary>A drawing glide between sectors, and the return to the whole course after the finish.</summary>
        public const double SectorGlideMs = 420, ReturnGlideMs = 700;
        private const double VelocityTauMs = 150, LongestFrameMs = 250, Teleport = 25;

        private CameraPose _from, _to;
        private double _elapsed, _duration;
        private Vec3 _car;
        private double _velocityX, _velocityZ;
        private int _followed = -1;

        public CourseView(CourseFrame frame)
        {
            Frame = frame;
            Pose = frame.Course;
        }

        public CourseFrame Frame { get; private set; }
        public CameraPose Pose { get; private set; }
        /// <summary>The race camera is in use; it differs from the fixed view.</summary>
        public bool Racing { get; private set; }
        /// <summary>The view is gliding: a new lap must wait, but a finger that catches the line's end may call <see cref="Hold"/>.</summary>
        public bool Gliding => _duration > 0;
        /// <summary>The smoothed velocity of the followed car, in m/s.</summary>
        public (double X, double Z) Velocity => (_velocityX, _velocityZ);
        public Vec3 Position => Frame.Position(Pose);

        /// <summary>The screen changed. A race goes on from the same pose; every other view starts at the whole course.</summary>
        public void SetFrame(CourseFrame frame)
        {
            Frame = frame;
            _duration = 0;
            if (!Racing) Pose = frame.Course;
        }

        /// <summary>Shows a pose, or the whole course for null, at once or with a glide.</summary>
        public void Show(CameraPose? pose, double glideMs = 0)
        {
            var goal = pose ?? Frame.Course;
            Racing = false;
            _followed = -1;
            _duration = 0;
            // Web: a move of less than 10 cm is not worth a glide.
            if (glideMs > 0 && (Frame.Position(goal) - Position).Length > .1)
            {
                _from = Pose;
                _to = goal;
                _elapsed = 0;
                _duration = glideMs;
            }
            else Pose = goal;
        }

        /// <summary>Stops a glide where it is.</summary>
        public void Hold() => _duration = 0;

        /// <summary>
        /// Leaves the race camera: after the finish, or when the player chooses the whole course. Without motion it also ends a glide
        /// that is under way, for example when the results come right after the player's finish.
        /// </summary>
        public void EndRace(bool reduceMotion)
        {
            if (Racing || reduceMotion && Gliding) Show(null, reduceMotion ? 0 : ReturnGlideMs);
        }

        /// <summary>Moves a glide on. Call once per frame.</summary>
        public void Advance(double dtMs)
        {
            if (!Gliding) return;
            _elapsed += Math.Max(0, dtMs);
            double t = Math.Min(1, _elapsed / _duration), k = t * t * (3 - 2 * t);
            Pose = new CameraPose(Vec3.Lerp(_from.Center, _to.Center, k), _from.Distance + (_to.Distance - _from.Distance) * k);
            if (t >= 1) _duration = 0;
        }

        /// <summary>Follows one drawn car this frame.</summary>
        public void Follow(int index, Vec3 car, double span, double dtMs)
        {
            dtMs = Math.Min(LongestFrameMs, dtMs);
            double x = car.X - _car.X, z = car.Z - _car.Z;
            // Another car, or a jump that no car can drive (a recovery): the velocity starts again.
            if (_followed != index || x * x + z * z > Teleport * Teleport || dtMs <= 0) _velocityX = _velocityZ = 0;
            else
            {
                double k = 1 - Math.Exp(-dtMs / VelocityTauMs);
                _velocityX += (x / (dtMs / 1000) - _velocityX) * k;
                _velocityZ += (z / (dtMs / 1000) - _velocityZ) * k;
            }
            _followed = index;
            _car = car;
            Aim(RaceCamera.Follow(Frame, car, _velocityX, _velocityZ, span), dtMs, false);
        }

        /// <summary>Frames every car that still races this frame. The caller owns the buffer.</summary>
        public void Share(ReadOnlySpan<Vec3> cars, double dtMs)
        {
            Aim(RaceCamera.Contain(Frame, RaceCamera.Shared(Frame, cars), cars), Math.Min(LongestFrameMs, dtMs), true);
            // U3.2.8.a.2: a recovery puts a car elsewhere at once, and the easing would follow too late to show it.
            Pose = RaceCamera.Contain(Frame, Pose, cars);
        }

        private void Aim(CameraPose goal, double dtMs, bool shared)
        {
            // As on the web, the race always starts from the whole course, also when a glide back had not ended.
            if (!Racing) Pose = Frame.Course;
            _duration = 0;
            Racing = true;
            Pose = RaceCamera.Smooth(Pose, goal, dtMs, shared);
        }
    }
}
