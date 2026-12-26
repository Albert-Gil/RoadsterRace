using System;

namespace RoadsterRace.Game.Cameras
{
    /// <summary>
    /// The player's zoom while racing, from pinch, + and - or the mouse wheel. It is kept as a factor of each circuit's default
    /// view, so one choice fits every circuit; the caller stores <see cref="Factor"/> when <see cref="Changed"/> is raised.
    /// </summary>
    public sealed class RaceZoom
    {
        private const double Step = 1.25, WheelLimit = 200, WheelRate = .002;
        private readonly double _default;
        private (int Id, double X, double Y) _a = (NoTouch, 0, 0), _b = (NoTouch, 0, 0);
        private double _startGap, _startSpan;
        private const int NoTouch = int.MinValue;

        public RaceZoom(double courseLength, double factor = 1)
        {
            _default = RaceCamera.DefaultSpanFor(courseLength);
            Factor = factor;
        }

        public double Factor { get; private set; }
        /// <summary>The span asked for, in metres. The camera itself stops at the whole course.</summary>
        public double Span => Math.Max(RaceCamera.MinSpan, Factor * _default);
        public bool Pinching => _a.Id != NoTouch && _b.Id != NoTouch;

        /// <summary>A zoom step or a whole pinch ended.</summary>
        public event Action Changed;

        private void Set(CourseFrame frame, double span)
        {
            var (min, max) = RaceCamera.SpanLimits(frame);
            Factor = Math.Max(min, Math.Min(max, span)) / _default;
        }

        public void In(CourseFrame frame) => By(frame, 1 / Step);
        public void Out(CourseFrame frame) => By(frame, Step);
        public void Wheel(CourseFrame frame, double delta) => By(frame, Math.Exp(Math.Max(-WheelLimit, Math.Min(WheelLimit, delta)) * WheelRate));

        private void By(CourseFrame frame, double factor)
        {
            Set(frame, Span * factor);
            Changed?.Invoke();
        }

        /// <summary>The player's stored zoom, for the race that begins.</summary>
        public void Restore(double factor) => Factor = factor;

        public void Reset()
        {
            Factor = 1;
            Changed?.Invoke();
        }

        /// <summary>A touch on the course, not on a pad. The second one starts the pinch; a third is ignored.</summary>
        public void Down(int id, double x, double y)
        {
            if (Pinching || _a.Id == id || _b.Id == id) return;
            if (_a.Id == NoTouch) _a = (id, x, y);
            else _b = (id, x, y);
            if (!Pinching) return;
            _startGap = Gap();
            _startSpan = Span;
        }

        public void Move(int id, double x, double y, CourseFrame frame)
        {
            if (id == _a.Id) _a = (id, x, y);
            else if (id == _b.Id) _b = (id, x, y);
            else return;
            if (!Pinching) return;
            double gap = Gap();
            if (gap > 0 && _startGap > 0) Set(frame, _startSpan * _startGap / gap);
        }

        /// <summary>A lifted or cancelled touch.</summary>
        public void Up(int id)
        {
            bool pinching = Pinching;
            if (id == _a.Id) _a = (NoTouch, 0, 0);
            else if (id == _b.Id) _b = (NoTouch, 0, 0);
            else return;
            if (pinching) Changed?.Invoke();
        }

        /// <summary>The race stopped: forget the touches and keep the zoom.</summary>
        public void Release()
        {
            Up(_a.Id == NoTouch ? _b.Id : _a.Id);
            _a = _b = (NoTouch, 0, 0);
        }

        private double Gap() => Math.Sqrt((_a.X - _b.X) * (_a.X - _b.X) + (_a.Y - _b.Y) * (_a.Y - _b.Y));
    }
}
