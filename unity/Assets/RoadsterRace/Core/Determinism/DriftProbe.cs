using System;

namespace RoadsterRace.Core.Determinism
{
    /// <summary>
    /// How far last-bit differences grow in one minute at 60 Hz. A synthetic point follows eight waypoints with the same kinds
    /// of formulas as a race step (heading by atan2, exponential smoothing, sine and cosine velocity). It is not the race
    /// simulation: no track, barriers, contacts or rules, so its size only indicates what NET-02.3 must measure.
    /// </summary>
    public static class DriftProbe
    {
        public const int Runs = 16;
        public const int Seconds = 60;
        public const int TicksPerSecond = 60;

        /// <summary>Values stored per run and second: x, z, heading, speed, waypoints passed.</summary>
        public const int Fields = 5;

        private static readonly double[] WaypointX = { 0, 60, 110, 90, 30, 50, 10, -30 };
        private static readonly double[] WaypointZ = { 0, 10, 60, 120, 110, 70, 60, 30 };

        public static long[] Run()
        {
            var output = new long[Runs * Seconds * Fields];
            int o = 0;
            for (int run = 0; run < Runs; run++)
            {
                const double dt = 1.0 / TicksPerSecond;
                double x = run * 0.1, z = run * -0.07, vx = 0, vz = 0, heading = 0, speed = 0, rate = 0;
                int passed = 0;
                for (int second = 0; second < Seconds; second++)
                {
                    for (int tick = 0; tick < TicksPerSecond; tick++)
                    {
                        double dx = WaypointX[(passed + 1) & 7] - x, dz = WaypointZ[(passed + 1) & 7] - z;
                        if (Math.Sqrt(dx * dx + dz * dz) < 12)
                        {
                            passed++;
                            dx = WaypointX[(passed + 1) & 7] - x;
                            dz = WaypointZ[(passed + 1) & 7] - z;
                        }
                        double acceleration = Clamp((18 + 4 * (passed & 3) - speed) * 2.5, -16, 9);
                        double wantedRate = Clamp(MathProbe.AngleDelta(heading, Math.Atan2(dx, dz)) * 4.8, -2.8, 2.8);
                        rate += (wantedRate - rate) * (1 - Math.Exp(-7 * dt));
                        heading += rate * dt;
                        double travel = speed > 0.05 ? Math.Atan2(vx, vz) : heading;
                        double slip = MathProbe.AngleDelta(travel, heading), limit = 45 / Math.Max(2, speed);
                        travel += Clamp(slip * 6, -limit, limit) * dt;
                        double saturation = Math.Min(1, Math.Abs(slip));
                        double next = Math.Max(0, speed + acceleration * dt) * Math.Exp(-(0.12 * saturation * saturation) * dt);
                        double nx = Math.Sin(travel) * next, nz = Math.Cos(travel) * next;
                        speed = Math.Sqrt(nx * nx + nz * nz);
                        x += (vx + nx) / 2 * dt;
                        z += (vz + nz) / 2 * dt;
                        vx = nx;
                        vz = nz;
                    }
                    output[o++] = MathProbe.Bits(x);
                    output[o++] = MathProbe.Bits(z);
                    output[o++] = MathProbe.Bits(heading);
                    output[o++] = MathProbe.Bits(speed);
                    output[o++] = MathProbe.Bits(passed);
                }
            }
            return output;
        }

        private static double Clamp(double value, double low, double high)
        {
            return Math.Max(low, Math.Min(high, value));
        }
    }
}
