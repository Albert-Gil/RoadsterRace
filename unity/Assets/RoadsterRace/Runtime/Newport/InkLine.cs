using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    public sealed class InkLine
    {
        private readonly LineRenderer _outline, _line;
        private int _revision = -1;
        public InkLine(Transform parent, Material material)
        {
            LineRenderer Create(string name, Color32 color, int order)
            {
                var node = new GameObject(name);
                node.transform.SetParent(parent,false);
                var line = node.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.startColor = line.endColor = color;
                line.numCornerVertices = line.numCapVertices = 4;
                line.positionCount = 0;
                line.sortingOrder = order;
                return line;
            }
            _outline = Create("Outline",new Color32(18,24,30,0),0);
            _line = Create("Ink",new Color32(255,76,72,0),1);
        }

        public void Fit(Camera camera, float pixelsPerPoint)
        {
            float depth = camera.WorldToScreenPoint(Vector3.zero).z;
            float unit = 2*depth*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad/2)*pixelsPerPoint/camera.pixelHeight;
            _outline.widthMultiplier = unit*14;
            _line.widthMultiplier = unit*10;
            _revision = -1;
        }

        /// <summary>True when the line was given new geometry this call.</summary>
        public bool Refresh(TouchOwners touches, Camera camera)
        {
            if (_revision == touches.Revision) return false;
            _revision = touches.Revision;
            _outline.positionCount = _line.positionCount = touches.Ink.Count;
            for (int i = 0; i < touches.Ink.Count; i++)
            {
                // Bias toward the eye on the same ray so the ink clears the gantry without drifting.
                var point = touches.Ink[i];
                var toward = (camera.transform.position-point).normalized;
                _outline.SetPosition(i,point+toward*12);
                _line.SetPosition(i,point+toward*12.2f);
            }
            return true;
        }
    }
}
