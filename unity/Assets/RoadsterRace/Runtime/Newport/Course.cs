using System;
using RoadsterRace.Core;
using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    [Serializable]
    public sealed class Course
    {
        [Serializable] public sealed class Barrier { public string id; public float height; public Vector3[] footprint; }
        [Serializable] public sealed class Gate { public Vector3 center, forward; public float width, leadIn; }
        [Serializable] public sealed class Tolerance { public float lateralTolerance, startBeyond; }
        [Serializable] public sealed class Islet { public Vector3 center; public float tangent, length, width, top; }
        [Serializable] public sealed class Lens
        {
            public float verticalFov, terrainVerticalFov, elevationDegrees, compactElevationDegrees, azimuthDegrees, azimuthStep;
            public float phoneRunoffClearancePixels, clearancePixels;
        }

        public string id, name;
        public int version, ticks, every;
        public float roadWidth, water, scale, lift, envelope;
        public Vector3[] left, right, branch;
        public Vector4[] fits, suspension;
        public Vector3 island;
        public Gate startFinish;
        public Tolerance gateRules;
        public Barrier[] barriers;
        public Islet[] islets;
        public Lens camera;
        public string[] paints;
        public PositionColumns[] cars;
        /// <summary>Height of the road below each car of the replay, car after car. Only on circuits with roads above each other.</summary>
        public float[] floor;

        public bool Tahoe => id == "snowy-tahoe";
        /// <summary>Decks, ramps or bridges: the road is not at one height.</summary>
        public bool Raised => floor != null && floor.Length > 0;
        public string Name => Tahoe ? "Snowy Tahoe" : Raised ? name : "Newport Island";

        public static Course Load(bool tahoe = false) => Load(tahoe ? "snowy-tahoe" : "coastal-launch");

        public static Course Load(string circuit) => JsonUtility.FromJson<Course>(Resources.Load<TextAsset>("Newport/" + circuit switch
        {
            "coastal-launch" => "Course",
            "snowy-tahoe" => "Tahoe",
            "san-diego-fleet" => "Fleet",
            "lax" => "Lax",
            _ => throw new ArgumentException("No course data for " + circuit + " (unity/Tools/newport.mjs)"),
        }).text);

        /// <summary>Height of the road below a car of the replay.</summary>
        public float Floor(int car, double seconds)
        {
            if (!Raised) return 0;
            int count = cars[car].x.Length;
            float frame = Mathf.Clamp((float)(seconds*60/every),0,count-1);
            int index = Mathf.Min((int)frame,count-2), a = car*count+index;
            // Over the edge of a deck the road ends at once: no slope between the deck and the water.
            return Mathf.Abs(floor[a+1]-floor[a]) > 1 ? floor[frame-index < .5f ? a : a+1] : Mathf.Lerp(floor[a],floor[a+1],frame-index);
        }

        public Vector3 AtGate(float along, float across)
        {
            var g = startFinish;
            return g.center + g.forward * along + Vector3.Cross(Vector3.up, g.forward) * across;
        }

        /// <summary>Metres around the middle of the road, for the pace of a drawn line.</summary>
        public float Length()
        {
            float sum = 0;
            for (int i = 0; i < left.Length; i++)
                sum += Vector3.Distance(left[i]+right[i],left[(i+1)%left.Length]+right[(i+1)%right.Length])*.5f;
            return sum;
        }

        public float HalfSpan => startFinish.width * .5f + gateRules.lateralTolerance;

        public bool InGate(Vector3 point)
        {
            var delta = point - startFinish.center;
            float along = Vector3.Dot(delta, startFinish.forward);
            return along >= -startFinish.leadIn - .001f && along <= gateRules.startBeyond + .001f
                && Mathf.Abs(Vector3.Cross(delta, startFinish.forward).y) <= HalfSpan + .001f;
        }

        public Vector3[] FitPoints()
        {
            int n = left.Length + right.Length + (branch?.Length ?? 0) + 4;
            var p = new Vector3[n * 2];
            left.CopyTo(p, 0); right.CopyTo(p, left.Length);
            branch?.CopyTo(p, left.Length + right.Length);
            int i = n - 4;
            foreach (float side in new[] { -HalfSpan, HalfSpan })
            {
                p[i++] = AtGate(-startFinish.leadIn, side);
                p[i++] = AtGate(gateRules.startBeyond, side);
            }
            for (i = 0; i < n; i++) p[i+n] = p[i] + Vector3.up * envelope;
            return p;
        }
    }
}
