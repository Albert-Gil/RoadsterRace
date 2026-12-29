using RoadsterRace.Core;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Runtime.Effects;
using RoadsterRace.Runtime.Vehicles;
using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    /// <summary>One car: its place on the ground, its wheels, its lean, its brake lamps, and the effects it makes.</summary>
    public sealed class VehicleView
    {
        private static readonly int PaintId = Shader.PropertyToID("_Paint"), FinishId = Shader.PropertyToID("_Finish"), Spin = Shader.PropertyToID("_Spin"),
            Travel = Shader.PropertyToID("_Travel"), LeanId = Shader.PropertyToID("_Lean"), Brake = Shader.PropertyToID("_Brake");
        private const float ImpactSeconds = .22f;
        private readonly Transform _root;
        private readonly Material _material;
        private readonly RaceEffects _effects;
        private readonly Vector4 _radii;
        private readonly Vector3[] _tyres = new Vector3[4];
        private readonly float _lift, _scale;
        private readonly int _seat;
        // Pitch, roll, dip and steering, eased so that a change of input does not snap.
        private Vector4 _lean;
        private float _brake, _time, _impactAt = -9, _impact;
        private bool _airborne;
        private int _contacts;
        public Color Paint { get; private set; }
        /// <summary>Where the car is drawn.</summary>
        public Vector3 Position => _root.position;

        public VehicleView(Transform parent, Course course, int seat, SceneMeshes meshes, SceneMeshes.Part[] parts, Mesh car, RaceEffects effects)
        {
            _seat = seat;
            _effects = effects;
            _material = meshes.Own(new Material(Resources.Load<Shader>("Newport/Car")));
            Dress(course);
            _root = new GameObject("Roadster " + (seat+1)).transform;
            _root.SetParent(parent, false);
            _root.localScale = Vector3.one * course.scale;
            _scale = course.scale;
            _lift = course.lift;
            meshes.Attach(_root, car, _material, cast: true);
            for (int i = 0; i < 4; i++)
            {
                var part = parts[i+2];
                _radii[i] = part.Radius * course.scale;
                _tyres[i] = new Vector3(part.Pivot.x,part.Pivot.y-part.Radius,part.Pivot.z) * course.scale;
            }
        }

        /// <summary>The paint of a driver. Bare steel is the first one; the others are metallic paint under a clear coat (paintFinishes in themes.ts).</summary>
        public void Dress(Color paint, bool steel)
        {
            Paint = paint;
            _material.SetVector(PaintId,paint.linear);
            _material.SetVector(FinishId,steel ? new Vector4(.86f,.32f,.28f) : new Vector4(.5f,.23f,1));
        }

        /// <summary>The paint of this seat in the recorded replays.</summary>
        public void Dress(Course course)
        {
            ColorUtility.TryParseHtmlString(course.paints[_seat],out var paint);
            Dress(paint,course.paints[_seat] == "#aeb4b8");
        }

        public bool Shown => _root.gameObject.activeSelf;

        public void Show(bool visible)
        {
            _root.gameObject.SetActive(visible);
            if (!visible) _effects.Hide(_seat);
        }

        /// <summary>Forgets the last car position: a new race or replay starts level.</summary>
        public void Rest()
        {
            _lean = Vector4.zero;
            _brake = _time = 0;
            _impactAt = -9;
            _airborne = false;
            _contacts = 0;
        }

        /// <summary>A replayed car.</summary>
        public void Present(CarPose pose, Course course, int seat, double seconds, CarMotion motion = default)
        {
            if (!course.Tahoe)
            {
                Place(pose,motion,Quaternion.Euler(0, pose.Heading * Mathf.Rad2Deg, 0),_lift,Vector4.zero,motion.Ground+.117f);
                return;
            }
            // The four tyre contacts were fitted to the snow triangles at each trace sample.
            float frame = (float)(seconds*60/course.every);
            int count = course.cars[seat].x.Length;
            int index = Mathf.Min((int)frame,count-2);
            int a = seat*count+index;
            Present(pose,motion,new SurfaceFit(Vector4.Lerp(course.fits[a],course.fits[a+1],frame-index),
                Vector4.Lerp(course.suspension[a],course.suspension[a+1],frame-index)));
        }

        /// <summary>A simulated car, rested on the simulation's own ground.</summary>
        public void Present(CarPose pose, Course course, TrackQueries ground, CarMotion motion = default) =>
            Present(pose,motion,SurfaceFit.On(ground,pose.X,pose.Y,pose.Z,pose.Heading,_tyres,_lift));

        private void Present(CarPose pose, CarMotion motion, SurfaceFit fit)
        {
            var body = fit.Body;
            Place(pose,motion,Quaternion.Euler(0, pose.Heading * Mathf.Rad2Deg, 0)
                * Quaternion.Euler(body.x*Mathf.Rad2Deg,0,body.z*Mathf.Rad2Deg),body.y,fit.Wheels,body.w+.025f);
        }

        private void Place(CarPose pose, CarMotion motion, Quaternion rotation, float lift, Vector4 travel, float ground)
        {
            Settle(pose,motion);
            var nose = motion.Pitch == 0 ? rotation : rotation*Quaternion.Euler(-motion.Pitch*Mathf.Rad2Deg,0,0);
            _root.SetPositionAndRotation(new Vector3(pose.X,pose.Y+lift,pose.Z),nose);
            // On flat ground the car's height is its clearance. On terrain only a car in flight is above it.
            float clearance = Mathf.Max(0,pose.Y+lift-ground-.02f);
            var below = new Vector3(pose.X,ground,pose.Z);
            // The rear tires, on the ground below the car.
            Vector3 left = _tyres[2], right = _tyres[3];
            left.y = right.y = .02f;
            _effects.Present(_seat,pose,motion,new Vector3(pose.X,pose.Y+lift,pose.Z),nose,below,clearance > .3f ? clearance : 0,below+rotation*left,below+rotation*right);
            Vector4 spin = default;
            for (int i = 0; i < 4; i++) spin[i] = pose.Distance / _radii[i] % (2*Mathf.PI);
            _material.SetVector(Spin,spin);
            _material.SetVector(Travel,travel/_scale);
            _material.SetVector(LeanId,_lean);
            _material.SetFloat(Brake,_brake);
        }

        // The same limits as the web game: 2.6 degrees of roll, 2 of pitch and 25 of steering.
        private void Settle(CarPose pose, CarMotion motion)
        {
            float step = motion.Time-_time;
            if (step < 0) Rest();
            _time = motion.Time;
            float ease = step > .5f ? 1 : 1-Mathf.Exp(-12*Mathf.Max(0,step));
            if (motion.Contacts > _contacts) { _impactAt = motion.Time; _impact = .05f; }
            if (_airborne && !motion.Airborne) { _impactAt = motion.Time; _impact = .09f; }
            _contacts = motion.Contacts;
            _airborne = motion.Airborne;
            float since = (motion.Time-_impactAt)/ImpactSeconds;
            // Speeding up lowers the tail: a negative turn about the car's right side lifts the nose.
            var to = new Vector4(Mathf.Clamp(-motion.Acceleration*.004f,-.035f,.035f),Mathf.Clamp(motion.Steering*pose.Speed*.0016f,-.045f,.045f),0,
                Mathf.Clamp(motion.Steering*2.8f/Mathf.Max(5,pose.Speed),-.43f,.43f));
            if (CarMotion.Reduced) to.x = to.y = 0;
            _lean = Vector4.Lerp(_lean,to,ease);
            _lean.z = since >= 0 && since < 1 && !CarMotion.Reduced ? _impact*Mathf.Sin(since*Mathf.PI) : 0;
            _brake = Mathf.Lerp(_brake,motion.Acceleration < -.8f ? 1 : 0,ease);
        }
    }
}
