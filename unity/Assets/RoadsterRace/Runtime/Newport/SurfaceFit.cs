using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Track;
using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    /// <summary>
    /// U2.2.1: fitVehicleToSurface in src/presentation/vehicle-grounding.ts for a simulated car: the pitch, roll, height and
    /// wheel travel that rest four tyres on the ground. Display only. The replay bakes the same fit against the web's snow
    /// triangles; here the heights come from the simulation's own ground query plus the drawn road's height above it.
    /// </summary>
    public readonly struct SurfaceFit
    {
        // sceneTuning.vehicle and the alpine road offset in src/presentation/themes.ts.
        public const float ContactGap = .01f, Travel = .22f, RoadOffset = .12f;
        /// <summary>A car this far above the ground is drawn level with its flight, not on the surface.</summary>
        public const float AirborneGap = .03f;

        /// <summary>Unity pitch and roll in radians (x, z), the body's offset from the pose height (y), the ground height (w).</summary>
        public readonly Vector4 Body;
        /// <summary>Travel of each wheel in metres.</summary>
        public readonly Vector4 Wheels;

        public SurfaceFit(Vector4 body, Vector4 wheels)
        {
            Body = body;
            Wheels = wheels;
        }

        /// <param name="tyres">The four tyre contacts in the car's frame, in metres.</param>
        /// <param name="lift">Body offset while airborne.</param>
        public static SurfaceFit On(TrackQueries ground, float x, float y, float z, float heading, Vector3[] tyres, float lift)
        {
            float ch = Mathf.Cos(heading), sh = Mathf.Sin(heading);
            float Height(Vector3 p) => (float)ground.GroundHeight(new TrackPoint(x + p.x, z + p.z)) + RoadOffset;

            float meanU = 0, meanV = 0, meanH = 0;
            var h = Vector4.zero;
            for (int i = 0; i < 4; i++)
            {
                h[i] = Height(Rotate(tyres[i], ch, sh, 0, 0));
                meanU += tyres[i].x / 4; meanV += tyres[i].z / 4; meanH += h[i] / 4;
            }
            float uu = 0, vv = 0, uv = 0, uh = 0, vh = 0;
            for (int i = 0; i < 4; i++)
            {
                float u = tyres[i].x - meanU, v = tyres[i].z - meanV, d = h[i] - meanH;
                uu += u*u; vv += v*v; uv += u*v; uh += u*d; vh += v*d;
            }
            float det = uu*vv - uv*uv;
            float side = (uh*vv - vh*uv)/det, along = (vh*uu - uh*uv)/det;
            float pitch = Mathf.Atan(along), roll = Mathf.Atan(side/Mathf.Sqrt(1 + along*along));

            float body = 0, surface = 0;
            var offsets = Vector4.zero;
            for (int i = 0; i < 4; i++)
            {
                var t = Rotate(tyres[i], ch, sh, pitch, roll);
                float floor = Height(t);
                offsets[i] = floor + ContactGap - t.y;
                body += offsets[i]/4;
                surface += (floor - side*(t.x*ch - t.z*sh) - along*(t.x*sh + t.z*ch))/4;
            }
            if (y > surface - RoadOffset + AirborneGap)
                return new SurfaceFit(new Vector4(-pitch, lift, roll, surface), Vector4.zero);
            float normal = Mathf.Cos(pitch)*Mathf.Cos(roll);
            for (int i = 0; i < 4; i++) offsets[i] = Mathf.Clamp((offsets[i] - body)*normal, -Travel, Travel);
            return new SurfaceFit(new Vector4(-pitch, body - y, roll, surface), offsets);
        }

        // rotateContact in vehicle-grounding.ts: roll, then pitch (nose up), then heading.
        private static Vector3 Rotate(Vector3 p, float ch, float sh, float pitch, float roll)
        {
            float cr = Mathf.Cos(roll), sr = Mathf.Sin(roll), cp = Mathf.Cos(pitch), sp = Mathf.Sin(pitch);
            float x = p.x*cr - p.y*sr, y = p.x*sr + p.y*cr, z = p.z*cp - y*sp;
            return new Vector3(x*ch + z*sh, y*cp + p.z*sp, -x*sh + z*ch);
        }
    }
}
