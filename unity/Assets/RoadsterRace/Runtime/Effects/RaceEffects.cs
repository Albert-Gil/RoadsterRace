using System;
using RoadsterRace.Core;
using RoadsterRace.Runtime.Newport;
using RoadsterRace.Runtime.Vehicles;
using UnityEngine;

namespace RoadsterRace.Runtime.Effects
{
    /// <summary>
    /// Everything a moving car leaves behind: tire marks, thrust vapour, Hop gas, landing rings, dust and smoke. It is
    /// driven by the race clock only, so a pause holds it and a new race starts clean. Two draw calls for all cars.
    /// </summary>
    public sealed class RaceEffects : IDisposable
    {
        private struct Trail
        {
            public Vector3 Position;
            public float Time, Vapour, Dust;
            public bool Known, Airborne, Hopped;
            public int Contacts, Recoveries;
        }

        private static readonly Color32 Vapour = new Color32(225,239,243,176), Core = new Color32(230,251,255,205), Gas = new Color32(238,248,255,180),
            Smoke = new Color32(200,202,204,50), Ripple = new Color32(236,240,238,150);
        // Outlets of the artwork (exhaust-pose.ts and vehicle.ts), before the car's scale.
        private static readonly Vector3[] Rear = { new Vector3(-.51f,.6f,-2.5f), new Vector3(-.185f,.6f,-2.5f), new Vector3(.185f,.6f,-2.5f), new Vector3(.51f,.6f,-2.5f) };
        private static readonly Vector3[] Below = { new Vector3(-.52f,.2f,-1.8f), new Vector3(.52f,.2f,-1.8f), new Vector3(-.52f,.2f,1.8f), new Vector3(.52f,.2f,1.8f) };
        private readonly Trail[] _trails;
        private readonly float _scale;
        private float _now;

        /// <summary>The height of the circuit's water.</summary>
        public float Water { get; set; }
        public GroundMarks Marks { get; }
        public Puffs Puffs { get; }

        public RaceEffects(Transform parent, SceneMeshes assets, int cars, float scale)
        {
            _trails = new Trail[cars];
            _scale = scale;
            Marks = new GroundMarks(parent,assets,cars);
            Puffs = new Puffs(parent,assets,cars);
        }

        /// <summary>A new race or replay.</summary>
        public void Clear()
        {
            Marks.Clear();
            Puffs.Clear();
            Array.Clear(_trails,0,_trails.Length);
        }

        public void Hide(int car)
        {
            Marks.Hide(car);
            _trails[car].Known = false;
        }

        /// <summary>Call first in every frame, with the seconds of the race. When they go back, a new race has begun.</summary>
        public void Begin(float seconds)
        {
            if (seconds < _now) Clear();
            _now = seconds;
        }

        /// <summary>One car, once per frame. ground is the point below its middle; left and right are where its rear tires touch.</summary>
        public void Present(int car, CarPose pose, CarMotion motion, Vector3 position, Quaternion rotation, Vector3 ground, float clearance, Vector3 left, Vector3 right)
        {
            ref var trail = ref _trails[car];
            Marks.Shade(car,ground,rotation,clearance);
            float step = _now-trail.Time;
            var from = trail.Position;
            bool jumped = !trail.Known || step > .25f || (position-from).sqrMagnitude > 64 || motion.Recoveries > trail.Recoveries;
            if (jumped)
            {
                Marks.Lift(car);
                trail.Vapour = trail.Dust = 0;
            }
            else if (step > 0) Leave(car,ref trail,pose,motion,position,rotation,ground,from,step,left,right);
            if (step > 0 || jumped) Burn(car,motion,position,rotation,ground);
            trail.Position = position; trail.Time = _now; trail.Known = true; trail.Airborne = motion.Airborne;
            trail.Contacts = motion.Contacts; trail.Recoveries = motion.Recoveries;
            trail.Hopped = motion.HopAge > 0;
        }

        private void Leave(int car, ref Trail trail, CarPose pose, CarMotion motion, Vector3 position, Quaternion rotation, Vector3 ground, Vector3 from, float step, Vector3 left, Vector3 right)
        {
            float now = _now;
            var forward = rotation*Vector3.forward;
            bool down = !motion.Airborne, calm = CarMotion.Reduced;
            bool slide = motion.Drifting && motion.Sand < .2f && pose.Speed > 4;
            if (down && !calm && (slide || motion.Sand > .3f && pose.Speed > 3)) Marks.Press(car,left,right,now,!slide);
            else Marks.Lift(car);
            if (calm) return;

            if (motion.Thrust)
            {
                // 120 puffs a second, spread over the way the car went since the last frame.
                trail.Vapour += step*120;
                int count = Mathf.Min(12,(int)trail.Vapour);
                trail.Vapour -= count;
                for (int i = 0; i < count; i++)
                {
                    float share = (i+Puffs.Chance())/count;
                    var at = Vector3.Lerp(from,position,share)+rotation*(Rear[(i+(int)(now*60))&3]*_scale);
                    var drift = forward*(pose.Speed*.55f-6)+rotation*new Vector3((Puffs.Chance()-.5f)*2.2f,.5f+Puffs.Chance()*.8f,0);
                    Puffs.Emit(car,Puffs.Kind.Puff,at,drift,now-step*(1-share),.8f,.5f,2.1f,Vapour);
                }
            }
            else trail.Vapour = 0;

            if (down && pose.Speed > 2 && (motion.Sand > .08f || slide))
            {
                trail.Dust += step*(slide ? 44 : Mathf.Lerp(10,34,motion.Sand)*Mathf.Clamp01(pose.Speed/16));
                while (trail.Dust >= 1)
                {
                    trail.Dust--;
                    var at = (Puffs.Chance() < .5f ? left : right)+Vector3.up*.35f;
                    var drift = forward*(pose.Speed*(slide ? .3f : .22f))+rotation*new Vector3((Puffs.Chance()-.5f)*2.4f,.7f+Puffs.Chance(),0);
                    if (slide) Puffs.Emit(car,Puffs.Kind.Puff,at,drift,now,.6f+Puffs.Chance()*.4f,.4f+Puffs.Chance()*.35f,2.2f,Smoke);
                    else Puffs.Emit(car,Puffs.Kind.Puff,at,drift,now,.95f,.55f,2.1f,new Color32(214,196,152,(byte)(150*Mathf.Clamp01(motion.Sand+.15f))));
                }
            }
            if (motion.HopAge > 0 && !trail.Hopped)
                for (int i = 0; i < 12; i++)
                {
                    // Gas from the four nozzles meets the ground and runs outward.
                    var at = new Vector3(0,.3f,0)+ground+rotation*Vector3.Scale(Below[i&3]*_scale,new Vector3(1,0,1));
                    float angle = (i+Puffs.Chance())*Mathf.PI/6;
                    Puffs.Emit(car,Puffs.Kind.Puff,at,new Vector3(Mathf.Cos(angle)*6.5f,.6f,Mathf.Sin(angle)*6.5f),now,.6f,.55f,1.9f,Gas);
                }
            if (trail.Airborne && down)
            {
                Puffs.Emit(car,Puffs.Kind.Ring,ground+Vector3.up*.1f,Vector3.zero,now,.85f,1.6f,5.5f,Ripple);
                Burst(car,ground,10,5.5f,now,motion.Sand);
            }
            if (motion.Contacts > trail.Contacts) Burst(car,ground+Vector3.up*.4f,7,3.5f,now,motion.Sand);
        }

        private void Burst(int car, Vector3 at, int count, float speed, float now, float sand)
        {
            var color = sand > .2f ? new Color32(214,196,152,150) : new Color32(204,202,196,105);
            for (int i = 0; i < count; i++)
            {
                float angle = (i+Puffs.Chance())*2*Mathf.PI/count;
                var way = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Puffs.Emit(car,Puffs.Kind.Puff,at+way*1.3f+Vector3.up*.3f,way*speed+Vector3.up*.6f,now,.65f,.5f,1.8f,color);
            }
        }

        // The bright cores at the nozzles, while they burn.
        private void Burn(int car, CarMotion motion, Vector3 position, Quaternion rotation, Vector3 ground)
        {
            if (motion.Thrust)
                for (int i = 0; i < 4; i++)
                {
                    float pulse = CarMotion.Reduced ? 1 : 1+Mathf.Sin(_now*55+i)*.14f;
                    Puffs.Jet(car,i,position+rotation*(Rear[i]*_scale),rotation*new Vector3(0,0,-3.1f*pulse),.2f,.9f,_now,Core);
                }
            if (motion.HopAge <= 0 || motion.HopAge >= .22f) return;
            for (int i = 0; i < 4; i++)
            {
                var at = position+rotation*(Below[i]*_scale);
                float reach = Mathf.Clamp(at.y-ground.y+.05f,.3f,2.8f);
                Puffs.Jet(car,4+i,at,Vector3.down*reach,.16f,2.4f,_now,Gas);
            }
        }

        /// <summary>A car fell into the water.</summary>
        public void Splash(int car, Vector3 at)
        {
            if (CarMotion.Reduced) return;
            at.y = Water+.05f;
            Puffs.Emit(car,Puffs.Kind.Ring,at,Vector3.zero,_now,1.1f,1.8f,7,new Color32(240,250,250,190));
            for (int i = 0; i < 18; i++)
            {
                float angle = (i+Puffs.Chance())*Mathf.PI/9, far = 3+Puffs.Chance()*6;
                Puffs.Emit(car,Puffs.Kind.Puff,at,new Vector3(Mathf.Cos(angle)*far,12-far+Puffs.Chance()*3,Mathf.Sin(angle)*far),_now,.8f,.5f,1.5f,new Color32(232,246,248,190));
            }
        }

        /// <summary>Call once per frame, after every car.</summary>
        public void Flush()
        {
            Marks.Flush();
            Puffs.Flush(_now);
        }

        public void Dispose()
        {
            Marks.Dispose();
            Puffs.Dispose();
        }
    }
}
