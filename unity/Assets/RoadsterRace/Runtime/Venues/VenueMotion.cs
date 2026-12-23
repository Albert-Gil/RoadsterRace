using System;
using UnityEngine;

namespace RoadsterRace.Runtime.Venues
{
    /// <summary>
    /// Everything that moves in baked scenery. Water and surf move in the shader, from one shared clock; boats follow the
    /// web game's formula. The bake checks both against the running web game, so change them there first.
    /// </summary>
    public sealed class VenueMotion : MonoBehaviour
    {
#pragma warning disable 0649 // Filled by JsonUtility.
        /// <summary>A lap of an ellipse, in metres and radians, with a slow bob and roll.</summary>
        [Serializable] public sealed class Cruise { public float x, y, z, phase, rate, bob, bobRate, roll, rollRate; }
#pragma warning restore 0649

        /// <summary>Holds all scenery at time zero, as the web game does when the player asks for less motion.</summary>
        public static bool ReducedMotion;

        private static readonly int Clock = Shader.PropertyToID("_VenueTime"), Paint = Shader.PropertyToID("_Paint");
        private VenueScene.Header _data;
        private Transform[] _movers;
        private Material[] _materials;

        public void Begin(VenueScene.Header data, Transform[] movers, Material[] materials)
        {
            _data = data; _movers = movers; _materials = materials;
            Show(ReducedMotion ? 0 : Time.time);
        }

        private void Update() => Show(ReducedMotion ? 0 : Time.time);

        /// <summary>Zero is the still picture: no bob, no roll and the surf's resting opacity.</summary>
        public void Show(float time)
        {
            Shader.SetGlobalFloat(Clock,time);
            for (int i = 0; i < _materials.Length; i++)
            {
                var surface = _data.materials[i];
                if (surface.pulse[1] == 0) continue;
                var paint = new Vector4(surface.color[0],surface.color[1],surface.color[2],surface.alpha);
                if (time > 0) paint.w = surface.pulse[0] + Mathf.Sin(time*surface.pulse[2])*surface.pulse[1];
                _materials[i].SetVector(Paint,paint);
            }
            for (int i = 0; i < _movers.Length; i++)
            {
                At(_data.cruises[i],time,out var position,out var rotation);
                _movers[i].SetLocalPositionAndRotation(position,rotation);
            }
        }

        public static void At(Cruise c, float time, out Vector3 position, out Quaternion rotation)
        {
            float angle = c.phase + time*c.rate, next = angle + .01f;
            float bob = time > 0 ? Mathf.Sin(time*c.bobRate + c.phase)*c.bob : 0;
            float roll = time > 0 ? Mathf.Sin(time*c.rollRate + c.phase*2)*c.roll : 0;
            float yaw = Mathf.Atan2((Mathf.Cos(next)-Mathf.Cos(angle))*c.x,(Mathf.Sin(next)-Mathf.Sin(angle))*c.z);
            position = new Vector3(Mathf.Cos(angle)*c.x,c.y+bob,Mathf.Sin(angle)*c.z);
            rotation = Quaternion.Euler(0,yaw*Mathf.Rad2Deg,roll*Mathf.Rad2Deg);
        }
    }
}
