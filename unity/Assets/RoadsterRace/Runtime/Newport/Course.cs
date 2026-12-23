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

        public string id;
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

        public bool Tahoe => id == "snowy-tahoe";
        public string Name => Tahoe ? "Snowy Tahoe" : "Newport Island";

        public static Course Load(bool tahoe = false) => JsonUtility.FromJson<Course>(
            Resources.Load<TextAsset>(tahoe ? "Newport/Tahoe" : "Newport/Course").text);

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
