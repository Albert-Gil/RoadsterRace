using System;

namespace RoadsterRace.Core
{
    [Serializable]
    public sealed class PositionColumns
    {
        public int[] x, z, y, yaw;
    }

    public readonly struct CarPose
    {
        public readonly float X, Y, Z, Heading, Speed, Distance;

        public CarPose(float x, float y, float z, float heading, float speed, float distance)
        {
            X = x; Y = y; Z = z; Heading = heading; Speed = speed; Distance = distance;
        }

        /// <summary>Linear between two poses, turning the short way round.</summary>
        public static CarPose Between(CarPose a, CarPose b, float t)
        {
            float delta = (float)Math.IEEERemainder(b.Heading - a.Heading, 2 * Math.PI);
            return new CarPose(a.X+(b.X-a.X)*t, a.Y+(b.Y-a.Y)*t, a.Z+(b.Z-a.Z)*t,
                a.Heading+delta*t, a.Speed+(b.Speed-a.Speed)*t, a.Distance+(b.Distance-a.Distance)*t);
        }
    }

    /// <summary>U0.3 positions only. Ticks are absolute, including a possible short final interval.</summary>
    public sealed class Replay
    {
        private readonly CarPose[][] _cars;
        private readonly int _ticks, _every;
        public double Duration => _ticks / 60.0;
        public int Count => _cars.Length;

        public Replay(int ticks, int every, PositionColumns[] columns)
        {
            if (ticks <= 0 || every <= 0 || columns.Length == 0) throw new ArgumentException("Missing trajectory");
            _ticks = ticks;
            _every = every;
            int samples = (ticks - 1) / every + 2;
            _cars = new CarPose[columns.Length][];
            for (int seat = 0; seat < columns.Length; seat++)
            {
                var c = columns[seat];
                if (c.x.Length != samples || c.y.Length != samples || c.z.Length != samples || c.yaw.Length != samples)
                    throw new ArgumentException("Incomplete position columns");
                var frames = _cars[seat] = new CarPose[samples];
                int x = 0, y = 0, z = 0, yaw = 0;
                float distance = 0;
                for (int i = 0; i < samples; i++)
                {
                    x += c.x[i]; y += c.y[i]; z += c.z[i]; yaw += c.yaw[i];
                    float step = i == 0 ? 0 : (float)Math.Sqrt(c.x[i]*c.x[i] + c.z[i]*c.z[i]) / 100;
                    distance += step;
                    float speed = step * 60 / Math.Min(every, ticks - (i - 1) * every);
                    frames[i] = new CarPose(x/100f, y/100f, z/100f, yaw/1000f, speed, distance);
                }
            }
        }

        public CarPose Sample(int seat, double seconds)
        {
            double tick = Math.Max(0, seconds * 60);
            var frames = _cars[seat];
            if (tick >= _ticks) return frames[frames.Length - 1];
            int i = (int)(tick / _every);
            float t = (float)((tick - i * _every) / Math.Min(_every, _ticks - i * _every));
            return CarPose.Between(frames[i],frames[i+1],t);
        }
    }
}
