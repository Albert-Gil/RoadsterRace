using RoadsterRace.Runtime.Sounds;
using UnityEngine;

namespace RoadsterRace.Runtime.Newport
{
    /// <summary>The motor, Thrust and Hop of the test scene. The Sound switch is the game's own.</summary>
    public sealed class ReplayAudio
    {
        private readonly GameSound _sound;
        private readonly AudioSource _engine, _thrust, _hop;
        private bool _active, _interrupted;

        public ReplayAudio(GameObject host, GameSound sound)
        {
            _sound = sound;
            AudioSource Source(string name, float level)
            {
                var source = host.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.clip = Resources.Load<AudioClip>("Audio/" + name);
                source.volume = level;
                return source;
            }
            _engine = Source("electric_motor", .24f);
            _engine.loop = true;
            _thrust = Source("forward_thrust", .55f);
            _hop = Source("hop_thrusters", .55f);
        }

        public bool Muted => _sound.Muted;

        /// <summary>The test scene is open.</summary>
        public void SetActive(bool active)
        {
            _active = active;
            Follow();
        }

        public void SetInterrupted(bool interrupted)
        {
            _interrupted = interrupted;
            Follow();
        }

        private void Follow()
        {
            bool on = _active && !_interrupted && !Muted;
            if (!on) { _engine.Stop(); _hop.Stop(); _thrust.Stop(); }
            else if (!_engine.isPlaying) _engine.Play();
        }

        public void Press(Control key)
        {
            if (key == Control.Audio)
            {
                _sound.SetMuted(!Muted);
                Follow();
            }
            if (!_active || _interrupted || Muted) return;
            if (key == Control.Hop) _hop.Play();
            if (key == Control.Thrust) _thrust.Play();
        }

        public void Motor(float speed) => _engine.pitch = .7f + Mathf.Clamp01(speed/43) * 1.1f;
    }
}
