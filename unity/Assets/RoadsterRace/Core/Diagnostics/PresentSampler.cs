using System.Collections.Generic;

namespace RoadsterRace.Core.Diagnostics
{
    /// <summary>One drawable as the platform reported it, both times on the platform's host clock (ms).</summary>
    public struct PresentSample
    {
        /// <summary>When the frame was handed over for presentation (CPU side).</summary>
        public double SubmittedMs;
        /// <summary>When it appeared on the display. Zero or less: it was never shown.</summary>
        public double PresentedMs;
    }

    /// <summary>One run's present-to-present statistics.</summary>
    public sealed class PresentSummary
    {
        public FrameSummary Intervals;
        /// <summary>Frames submitted during active gameplay that the system never showed.</summary>
        public int NotShown;
        /// <summary>Present times at or before the previous one (not measured).</summary>
        public int OutOfOrder;
        /// <summary>Reports lost because the native buffer was full. The interval across a loss is not measured.</summary>
        public int Lost;
    }

    /// <summary>
    /// Present-to-present intervals from actual display times (U2.0). Reports arrive a few frames late, so a frame belongs to
    /// the state in force when it was submitted, not when its report is read: <see cref="Mark"/> records each state change on the
    /// host clock. An interval is active only when both its frames and every state between them are active gameplay.
    /// Pure: never fed Update times.
    /// </summary>
    public sealed class PresentSampler
    {
        private struct Boundary
        {
            public double AtMs;
            public IntervalKind Kind;
        }

        private readonly FrameSampler _intervals;
        private readonly Queue<Boundary> _ahead = new Queue<Boundary>();
        private bool _started;
        private IntervalKind _kind;
        private IntervalKind _span;
        private bool _hasLast;
        private double _last;
        private int _notShown;
        private int _outOfOrder;
        private int _lost;

        public PresentSampler(double? targetFps)
        {
            _intervals = new FrameSampler(targetFps);
        }

        public double? EpochOffsetMs
        {
            get => _intervals.EpochOffsetMs;
            set => _intervals.EpochOffsetMs = value;
        }

        public int ActiveFrames => _intervals.ActiveFrames;
        public double ActiveElapsedMs => _intervals.ActiveElapsedMs;

        /// <summary>From <paramref name="hostMs"/> on, submitted frames have this state. Frames before the first mark are ignored.</summary>
        public void Mark(double hostMs, IntervalKind kind)
        {
            _ahead.Enqueue(new Boundary { AtMs = hostMs, Kind = kind });
        }

        public void Add(PresentSample sample)
        {
            while (_ahead.Count > 0 && _ahead.Peek().AtMs <= sample.SubmittedMs)
            {
                _kind = _ahead.Dequeue().Kind;
                _span = Worse(_span, _kind);
                _started = true;
            }
            if (!_started)
            {
                return;
            }
            if (!(sample.PresentedMs > 0))
            {
                // Never shown: the next shown frame closes the interval from the last one the player saw.
                if (_kind == IntervalKind.Active) _notShown++;
                return;
            }
            if (_hasLast)
            {
                if (sample.PresentedMs <= _last)
                {
                    _outOfOrder++;
                    return;
                }
                _intervals.Record(sample.PresentedMs - _last, _span, sample.PresentedMs);
            }
            _hasLast = true;
            _last = sample.PresentedMs;
            _span = _kind;
        }

        /// <summary>Reports were lost, so the next interval would span an unknown number of frames: skip it.</summary>
        public void Gap(int lost)
        {
            if (lost <= 0)
            {
                return;
            }
            if (_started) _lost += lost;
            _hasLast = false;
        }

        // Hidden outranks excluded, which outranks active.
        private static IntervalKind Worse(IntervalKind a, IntervalKind b)
        {
            return a == IntervalKind.Hidden || b == IntervalKind.Hidden ? IntervalKind.Hidden
                : a == IntervalKind.Active ? b : a;
        }

        public PresentSummary Summary()
        {
            return new PresentSummary { Intervals = _intervals.Summary(), NotShown = _notShown, OutOfOrder = _outOfOrder, Lost = _lost };
        }
    }
}
