using System;
using System.Collections.Generic;
using System.Text;

namespace RoadsterRace.Core
{
    // U0.4 EncodedEvents for a whole, flat circuit. No frame resampling, smoothing or pacing.
    public sealed class DrawingTrace
    {
        private readonly StringBuilder _ops = new StringBuilder();
        private readonly List<long> _time = new List<long>();
        private readonly List<int> _pointer = new List<int>(), _x = new List<int>(), _z = new List<int>();
        private long _lastTime;
        private int _lastX, _lastZ;
        public bool Complete => Count > 0 && _ops[Count - 1] == 'e';
        public int Count => _ops.Length;

        public void Clear()
        {
            _ops.Clear(); _time.Clear(); _pointer.Clear(); _x.Clear(); _z.Clear();
            _lastTime = _lastX = _lastZ = 0;
        }

        public void Append(char op, int id, double seconds, double x, double z)
        {
            // JS Math.round ties toward +infinity. Quantize absolute values before differencing.
            long time = checked((long)Math.Floor(seconds * 1000 * 100 + .5));
            int mmX = checked((int)Math.Floor(x * 1000 + .5)), mmZ = checked((int)Math.Floor(z * 1000 + .5));
            if (Complete || (Count == 0 ? op != 'b' : (op != 'm' && op != 'e') || id != _pointer[0] || time < _lastTime))
                throw new InvalidOperationException("Invalid drawing event sequence");
            _ops.Append(op);
            _pointer.Add(id); _time.Add(time - _lastTime); _x.Add(mmX - _lastX); _z.Add(mmZ - _lastZ);
            _lastTime = time; _lastX = mmX; _lastZ = mmZ;
        }

        public string ToJson()
        {
            if (!Complete) throw new InvalidOperationException("Unfinished drawing");
            return "{\"op\":\"" + _ops + "\",\"pointer\":[" + string.Join(",", _pointer)
                + "],\"time\":[" + string.Join(",", _time) + "],\"x\":[" + string.Join(",", _x)
                + "],\"z\":[" + string.Join(",", _z) + "]}";
        }
    }
}
