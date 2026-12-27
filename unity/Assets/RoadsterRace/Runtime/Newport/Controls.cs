using System.Collections.Generic;
using RoadsterRace.Core;
using RoadsterRace.Runtime.Diagnostics;
using UnityEngine;
using Phase = UnityEngine.InputSystem.TouchPhase;

namespace RoadsterRace.Runtime.Newport
{
    public enum Control { None, Drawing, Thrust, Hop, Cars, Audio, Trace, Live, Circuit, Stats, Tier, Export, Copy, Refresh, Corpus, Home, Msaa }

    // All layout and hit testing use bottom-left screen pixels. Only OnGUI flips Y.
    public sealed class Controls
    {
        public readonly Rect Area, Safe;
        public readonly float Unit;
        /// <summary>Screen pixels per point.</summary>
        public readonly float Scale;
        public readonly bool Phone;
        private readonly Rect[] _buttons = new Rect[(int)Control.Msaa + 1];

        public Rect this[Control key] => _buttons[(int)key];

        public Controls(Rect safe, Vector2 screen, float scale, Course.Lens lens, bool tahoe = false)
        {
            Safe = safe;
            Scale = scale;
            float shortSide = Mathf.Min(screen.x, screen.y) / scale;
            Phone = shortSide <= 500;
            float u = Unit = scale * Mathf.Clamp(shortSide/430,1,1.6f);
            float margin = scale * (Phone ? lens.phoneRunoffClearancePixels : lens.clearancePixels);
            float x = safe.xMax - 38.8f*u, y = safe.yMin+4*u;
            _buttons[(int)Control.Thrust] = new Rect(x-36.8f*u,y,73.6f*u,73.6f*u);
            _buttons[(int)Control.Hop] = new Rect(x-33*u,y+79.6f*u,66*u,66*u);
            bool landscape = screen.x > screen.y;
            const int count = 5;
            float w = Mathf.Min(85*u,(safe.width-(count+1)*4*u)/count);
            int i = 0;
            for (Control key = Control.Cars; key <= Control.Stats; key++)
            {
                // Newport records a drawing trace; Tahoe switches between the replay and the simulation.
                if (key == (tahoe ? Control.Trace : Control.Live)) continue;
                float slot = i++ - (count-1)*.5f;
                _buttons[(int)key] = landscape
                    ? new Rect(safe.xMin+4*u,safe.center.y-slot*50*u-22*u,66*u,44*u)
                    : new Rect(safe.center.x+slot*(w+4*u)-w/2,safe.yMax-48*u,w,44*u);
            }
            float left = landscape ? 74*u : 0, right = landscape ? 78*u : 0;
            float bottom = landscape ? 0 : 152*u, top = landscape ? 0 : 52*u;
            Area = new Rect(safe.x+left+margin, safe.y+bottom+margin,
                Mathf.Max(1,safe.width-left-right-2*margin), Mathf.Max(1,safe.height-bottom-top-2*margin));
            var stats = new DiagnosticsOverlayLayout(safe,(int)screen.x,(int)screen.y);
            _buttons[(int)Control.Tier] = new Rect(safe.center.x-65*u,safe.yMax-100*u,130*u,44*u);
            _buttons[(int)Control.Refresh] = new Rect(safe.center.x-65*u,safe.yMax-152*u,130*u,44*u);
            // Below the rate button, or beside it where a phone on its side has no height left above the Stats text.
            _buttons[(int)Control.Corpus] = landscape ? new Rect(safe.center.x+69*u,safe.yMax-152*u,130*u,44*u)
                : new Rect(safe.center.x-65*u,safe.yMax-204*u,130*u,44*u);
            _buttons[(int)Control.Home] = new Rect(safe.center.x-65*u,safe.yMax-(landscape ? 204 : 256)*u,130*u,44*u);
            // U3.2.9: beside the tier it belongs to, or below the others where an upright phone has no width left.
            _buttons[(int)Control.Msaa] = landscape ? new Rect(safe.center.x+69*u,safe.yMax-100*u,130*u,44*u)
                : new Rect(safe.center.x-65*u,safe.yMax-308*u,130*u,44*u);
            _buttons[(int)Control.Export] = Flip(stats.Export,screen.y);
            _buttons[(int)Control.Copy] = Flip(stats.Copy,screen.y);
        }

        public static Rect Flip(Rect r, float height) => new Rect(r.x,height-r.yMax,r.width,r.height);

        public Control Hit(Vector2 p, bool stats)
        {
            if (!Safe.Contains(p)) return Control.None;
            if (stats)
            {
                if (this[Control.Tier].Contains(p)) return Control.Tier;
                if (this[Control.Refresh].Contains(p)) return Control.Refresh;
                if (this[Control.Corpus].Contains(p)) return Control.Corpus;
                if (this[Control.Home].Contains(p)) return Control.Home;
                if (this[Control.Msaa].Contains(p)) return Control.Msaa;
                if (this[Control.Export].Contains(p)) return Control.Export;
                if (this[Control.Copy].Contains(p)) return Control.Copy;
                return this[Control.Stats].Contains(p) ? Control.Stats : Control.None;
            }
            for (Control key = Control.Thrust; key <= Control.Stats; key++)
            {
                Rect r = this[key];
                if (!r.Contains(p)) continue;
                if ((key == Control.Thrust || key == Control.Hop) && (p-r.center).magnitude > r.width/2) continue;
                return key;
            }
            return Control.Drawing;
        }
    }

    /// <summary>A contact can acquire a target only at Began. Crossing another target never transfers it.</summary>
    public sealed class TouchOwners
    {
        private readonly Dictionary<int,Control> _contacts = new Dictionary<int,Control>();
        public readonly DrawingTrace Trace = new DrawingTrace();
        public readonly List<Vector3> Ink = new List<Vector3>();
        public bool Held(Control target) => _contacts.ContainsValue(target);
        public int Revision { get; private set; }

        public void CancelAll()
        {
            _contacts.Clear();
            if (!Trace.Complete) Discard();
        }

        public void Discard()
        {
            Trace.Clear();
            Ink.Clear();
            Revision++;
        }

        // Returns a pad at press time, a command on a matched release, or None.
        public Control Receive(int id, Phase phase, double time, Control hit, Vector3 point, Course course)
        {
            if (phase == Phase.Began)
            {
                if (hit == Control.None || _contacts.ContainsKey(id) || Held(hit)) return Control.None;
                if (hit == Control.Drawing)
                {
                    if (!course.InGate(point)) return Control.None;
                    Discard();
                }
                _contacts.Add(id,hit);
                if (hit == Control.Hop || hit == Control.Thrust) return hit;
            }
            if (!_contacts.TryGetValue(id,out var owner)) return Control.None;
            if (phase == Phase.Ended || phase == Phase.Canceled) _contacts.Remove(id);
            if (phase == Phase.Canceled)
            {
                if (owner == Control.Drawing) Discard();
                return Control.None;
            }
            if (owner == Control.Drawing)
            {
                if (phase != Phase.Began && phase != Phase.Moved && phase != Phase.Ended) return Control.None;
                Trace.Append(phase == Phase.Began ? 'b' : phase == Phase.Ended ? 'e' : 'm',id,time,point.x,point.z);
                Ink.Add(point);
                Revision++;
            }
            else if (phase == Phase.Ended && owner == hit && owner >= Control.Cars) return owner;
            return Control.None;
        }
    }
}
