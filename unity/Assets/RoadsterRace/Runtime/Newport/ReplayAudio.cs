using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    public sealed class ReplayAudio
    {
        private readonly AudioSource _engine, _thrust, _hop;
        private bool _unlocked, _interrupted;
        public bool Muted { get; private set; }

        public ReplayAudio(GameObject host)
        {
            AudioSource Source(string name, float level)
            {
                var source = host.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.clip = Resources.Load<AudioClip>("Newport/" + name);
                source.volume = level;
                return source;
            }
            _engine = Source("electric_motor", .24f);
            _engine.loop = true;
            _thrust = Source("forward_thrust", .55f);
            _hop = Source("hop_thrusters", .55f);
        }

        public void SetInterrupted(bool interrupted)
        {
            _interrupted = interrupted;
            if (_interrupted || Muted)
            {
                _engine.Stop(); _hop.Stop(); _thrust.Stop();
            }
            else if (_unlocked && !_engine.isPlaying) _engine.Play();
        }

        public void Gesture()
        {
            if (_unlocked) return;
            _unlocked = true;
            SetInterrupted(_interrupted);
        }

        public void Press(Control key)
        {
            if (key == Control.Audio)
            {
                Muted = !Muted;
                SetInterrupted(_interrupted);
            }
            if (Muted || _interrupted || !_unlocked) return;
            if (key == Control.Hop) _hop.Play();
            if (key == Control.Thrust) _thrust.Play();
        }

        public void Motor(float speed) => _engine.pitch = .7f + Mathf.Clamp01(speed/43) * 1.1f;
    }
}
