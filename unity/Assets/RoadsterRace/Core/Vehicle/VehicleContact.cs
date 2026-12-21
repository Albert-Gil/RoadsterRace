using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;

namespace RoadsterRace.Core.Vehicle
{
    /// <summary>
    /// CONTACT_RULES in src/core/vehicle-contact.ts. Version 3 (owner Q173 A, GAME-06): pairs still overlapping when the
    /// starting ghost ends stay ghosted with each other until they separate, and the ghost lasts 3 s (180 ticks).
    /// </summary>
    public static class ContactRules
    {
        public const int Version = 3;
        public const double Restitution = 0.1;
        public const double Friction = 0.2;
        public const int Passes = 4;
        public const double GhostStartSeconds = 3;
    }

    /// <summary>ContactBody: the planar pose a car-to-car test reads (position x/z, velocity, heading, height, movement).</summary>
    public struct ContactBody
    {
        public double X, Z, VX, VZ, Heading, Elevation;
        /// <summary>"airborne" or "grounded"; null for a pose with no movement (the staggered grid's test bodies).</summary>
        public string Movement;

        public ContactBody(double x, double z, double vx, double vz, double heading, double elevation, string movement)
        {
            X = x; Z = z; VX = vx; VZ = vz; Heading = heading; Elevation = elevation; Movement = movement;
        }
    }

    /// <summary>A car-to-car contact: the unit normal from the first body to the second, the overlap depth and the midpoint.</summary>
    public readonly struct CarContact
    {
        public double NormalX { get; }
        public double NormalZ { get; }
        public double Depth { get; }
        public double PointX { get; }
        public double PointZ { get; }

        public CarContact(double nx, double nz, double depth, double px, double pz)
        {
            NormalX = nx; NormalZ = nz; Depth = depth; PointX = px; PointZ = pz;
        }
    }

    /// <summary>
    /// NET-02.2b.2: vehicleContact in src/core/vehicle-contact.ts (sweptContact and contactImpulse follow in NET-02.2b.3). Each car is a capsule
    /// along its heading of length carLength and width carWidth. The arithmetic follows the TypeScript operation for
    /// operation, with the Q146 shared math, so results match the twin bit for bit.
    /// </summary>
    public static class VehicleContact
    {
        /// <summary>VEHICLE_DIMENSIONS.height in src/core/vehicle-size.ts.</summary>
        public const double VehicleHeight = 1.388625;

        private static double Clamp(double v, double lo, double hi) => Max(lo, Min(hi, v));
        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        // closest(a, b, p): the point of segment ab nearest p (dot(d, d) || 1 guards a zero-length segment).
        private static void Closest(double ax, double az, double bx, double bz, double px, double pz, out double x, out double z)
        {
            double dx = bx - ax, dz = bz - az, dd = dx * dx + dz * dz;
            if (dd == 0 || double.IsNaN(dd)) dd = 1;
            double t = Clamp(((px - ax) * dx + (pz - az) * dz) / dd, 0, 1);
            x = Lerp(ax, bx, t);
            z = Lerp(az, bz, t);
        }

        /// <summary>vehicleContact with the circuit's car size.</summary>
        public static CarContact? Contact(in ContactBody a, in ContactBody b, TrackDefinition track, TrackQueries queries) =>
            Contact(a, b, track, queries, track.CarWidth);

        /// <summary>
        /// vehicleContact(a, b, track) for a track whose carWidth is <paramref name="carWidth"/> (staggeredGrid widens it by
        /// 0.25 m). Null when the capsules are apart or, at the contact point, a car height or more apart vertically.
        /// </summary>
        public static CarContact? Contact(in ContactBody a, in ContactBody b, TrackDefinition track, TrackQueries queries, double carWidth)
        {
            bool terrain = track.Terrain != null;
            if (!terrain && System.Math.Abs(a.Elevation - b.Elevation) >= VehicleHeight) return null;
            double h = (track.CarLength - carWidth) / 2;
            double adx = Sin(a.Heading) * h, adz = Cos(a.Heading) * h, bdx = Sin(b.Heading) * h, bdz = Cos(b.Heading) * h;
            double a0x = a.X - adx, a0z = a.Z - adz, a1x = a.X + adx, a1z = a.Z + adz;
            double b0x = b.X - bdx, b0z = b.Z - bdz, b1x = b.X + bdx, b1z = b.Z + bdz;
            double dax = a1x - a0x, daz = a1z - a0z, dbx = b1x - b0x, dbz = b1z - b0z, cross = dax * dbz - daz * dbx;
            double abx = b0x - a0x, abz = b0z - a0z;
            double px, pz, qx, qz;
            bool crossing = false;
            px = pz = qx = qz = 0;
            if (System.Math.Abs(cross) > 1e-9)
            {
                double t = (abx * dbz - abz * dbx) / cross, u = (abx * daz - abz * dax) / cross;
                if (t >= 0 && t <= 1 && u >= 0 && u <= 1)
                {
                    px = qx = Lerp(a0x, a1x, t);
                    pz = qz = Lerp(a0z, a1z, t);
                    crossing = true;
                }
            }
            if (!crossing)
            {
                // The four endpoint pairs in their TypeScript order; a stable sort by squared length keeps the first shortest.
                Closest(b0x, b0z, b1x, b1z, a0x, a0z, out double c0x, out double c0z);
                Closest(b0x, b0z, b1x, b1z, a1x, a1z, out double c1x, out double c1z);
                Closest(a0x, a0z, a1x, a1z, b0x, b0z, out double c2x, out double c2z);
                Closest(a0x, a0z, a1x, a1z, b1x, b1z, out double c3x, out double c3z);
                double S(double x0, double z0, double x1, double z1) { double x = x0 - x1, z = z0 - z1; return x * x + z * z; }
                double s0 = S(a0x, a0z, c0x, c0z), s1 = S(a1x, a1z, c1x, c1z), s2 = S(c2x, c2z, b0x, b0z), s3 = S(c3x, c3z, b1x, b1z);
                px = a0x; pz = a0z; qx = c0x; qz = c0z; double best = s0;
                if (s1 < best) { best = s1; px = a1x; pz = a1z; qx = c1x; qz = c1z; }
                if (s2 < best) { best = s2; px = c2x; pz = c2z; qx = b0x; qz = b0z; }
                if (s3 < best) { px = c3x; pz = c3z; qx = b1x; qz = b1z; }
            }
            double dx = qx - px, dz = qz - pz, length = Hypot(dx, dz), depth = carWidth - length;
            if (depth < 0) return null;
            double mx = Lerp(px, qx, .5), mz = Lerp(pz, qz, .5);
            if (terrain)
            {
                // Grounded bodies tilt with the continuous hill: compare them at the common contact position.
                double height = queries.TerrainSurface(new TrackPoint(mx, mz)).Height;
                double AtContact(in ContactBody body) => body.Elevation +
                    (body.Movement == "airborne" ? 0 : height - queries.TerrainSurface(new TrackPoint(body.X, body.Z)).Height);
                if (System.Math.Abs(AtContact(a) - AtContact(b)) >= VehicleHeight) return null;
            }
            double cx = b.X - a.X, cz = b.Z - a.Z, nlen = Hypot(cx, cz);
            double nx, nz;
            if (length > 1e-7) { nx = dx / length; nz = dz / length; }
            else if (nlen > 1e-7) { nx = cx / nlen; nz = cz / nlen; }
            else { nx = Cos(a.Heading); nz = -Sin(a.Heading); }
            return new CarContact(nx, nz, depth, mx, mz);
        }

    }
}
