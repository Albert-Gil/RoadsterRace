using System;
using RoadsterRace.Game.Flow;
using UnityEngine;

namespace RoadsterRace.Runtime.Sounds
{
    /// <summary>
    /// U3.2.3: every sound of the game through one mix with the web's levels (GameAudio in src/presentation/audio.ts): cues,
    /// motor, tyres, sand, the venue's ambience and menu music. The mix is in code because its levels are the web's numbers and
    /// Unity cannot create an Audio Mixer from a script. A frame allocates nothing.
    /// </summary>
    public sealed class GameSound : IDisposable
    {
        /// <summary>
        /// The web's master level, and what its compressor adds to sounds below a fifth of full scale: 1.53 as measured in Chrome
        /// (WebAudio/record.mjs). The compressor itself, which holds back the loudest cues by up to 40%, does not exist here.
        /// </summary>
        private const float Master = .65f * 1.53f;
        private const float CueLevel = .6f, MusicLevel = .3f, MotorLevel = .14f, TireLevel = .12f, SandLevel = .16f, AmbienceLevel = .1f;
        private const int MostCues = 24, MostCuesWithImpacts = 12;

        /// <summary>A looping source whose volume moves toward its target like setTargetAtTime in Web Audio.</summary>
        private sealed class Loop
        {
            public readonly AudioSource Source;
            public float Gain, Target, Fade, Volume;

            public Loop(GameObject host, string clip, float gain)
            {
                Source = NewSource(host);
                Source.loop = true;
                Source.volume = 0;
                if (clip != null) Source.clip = Clip(clip);
                Gain = gain;
            }

            public void Aim(float level, float fade)
            {
                Target = level * Gain;
                Fade = fade;
            }

            public void Stop()
            {
                Target = Volume = Source.volume = 0;
                Source.Pause();
            }

            public void Update(float seconds, float master)
            {
                Volume = Approach(Volume, Target, Fade, seconds);
                Source.volume = Volume * master;
                // Silent loops cost no mixing; they go on where they were, as the web's never-ending loops seem to.
                if (Target == 0 && Volume < .0005f)
                {
                    Volume = 0;
                    if (Source.isPlaying) Source.Pause();
                }
                else if (!Source.isPlaying && Source.clip && Source.clip.loadState != AudioDataLoadState.Loading)
                {
                    Source.UnPause();
                    if (!Source.isPlaying) Source.Play();
                }
            }
        }

        private readonly AudioSource _cues;
        private readonly Loop _motor, _tires, _sand, _ambience, _music;
        private readonly AudioClip[] _clips;
        private readonly float[] _gains;
        private readonly double[] _last;
        private readonly int[] _played;
        private readonly double[] _ends = new double[MostCues + 1];
        private double _now;
        private float _master = 1, _pitch = 1;
        private string _venue;

        /// <param name="host">Gets the audio sources. The scene needs one AudioListener.</param>
        public GameSound(GameObject host)
        {
            _cues = NewSource(host);
            _motor = new Loop(host, "electric_motor", 1.3f);
            _tires = new Loop(host, "asphalt_drifting", 1);
            _sand = new Loop(host, "sand_sliding", 1);
            _ambience = new Loop(host, null, 1);
            _music = new Loop(host, "menu_background", 1);
            int cues = Enum.GetValues(typeof(SoundCue)).Length;
            _clips = new AudioClip[cues];
            _gains = new float[cues];
            _last = new double[cues];
            _played = new int[cues];
            for (int i = 0; i < cues; i++) _last[i] = double.NegativeInfinity;
            foreach (var (cue, clip, gain) in SoundCues.Clips)
            {
                _clips[(int)cue] = Clip(clip);
                _gains[(int)cue] = gain;
            }
        }

        /// <summary>The Sound switch. It lasts until the app closes (PAR-052).</summary>
        public bool Muted { get; private set; }

        /// <summary>How often a cue was heard since the start; for tests and diagnostics.</summary>
        public int Played(SoundCue cue) => _played[(int)cue];

        private static AudioClip Clip(string name) => Resources.Load<AudioClip>("Audio/" + name);

        private static AudioSource NewSource(GameObject host)
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            return source;
        }

        private static float Approach(float value, float target, float fade, float seconds) =>
            target + (value - target) * Mathf.Exp(-seconds / fade);

        /// <summary>Switches sound on or off. On is confirmed by the Ready sound, as on the web.</summary>
        public void SetMuted(bool muted)
        {
            if (Muted == muted) return;
            Muted = muted;
            if (muted) StopCues();
            else Cue(SoundCue.Ready);
        }

        /// <summary>Loads the ambience of a circuit and frees the one before.</summary>
        public void SetVenue(string circuitId)
        {
            string clip = circuitId switch
            {
                "coastal-launch" or "san-diego-fleet" => "coastal_launch",
                "orbital-launchyard" => "launchsite",
                "golden-gate" or "la-nights" or "lax" => "golden_gate",
                "santa-monica" => "santa_monica",
                _ => "canyon_wind",
            };
            if (clip == _venue) return;
            _venue = clip;
            var before = _ambience.Source.clip;
            _ambience.Source.Stop();
            _ambience.Volume = 0;
            _ambience.Source.clip = Clip(clip);
            if (before) Resources.UnloadAsset(before);
        }

        /// <summary>Follows the phase machine: silence where the web is silent, music in the menus, driving sounds only in a race.</summary>
        public void Enter(GamePhase phase)
        {
            if (phase != GamePhase.Racing) Drive(false, 0, 0, 0, false, false);
            if (phase is GamePhase.Paused or GamePhase.Welcome or GamePhase.Drawing or GamePhase.Diagnostics or GamePhase.Error) Silence();
            bool music = phase is GamePhase.Welcome or GamePhase.TutorialIntro or GamePhase.Setup or GamePhase.Results or GamePhase.TourIntro
                or GamePhase.TourResume or GamePhase.TourExit or GamePhase.TourReplace or GamePhase.Collection or GamePhase.Challenges;
            _music.Aim(music ? MusicLevel : 0, music ? .18f : .025f);
        }

        /// <summary>Stops everything at once: a pause or an interruption. <see cref="Enter"/> starts music again.</summary>
        public void Silence()
        {
            StopCues();
            _motor.Stop();
            _tires.Stop();
            _sand.Stop();
            _ambience.Stop();
            _music.Stop();
        }

        private void StopCues()
        {
            _cues.Stop();
            Array.Clear(_ends, 0, _ends.Length);
        }

        private int Sounding()
        {
            int count = 0;
            for (int i = 0; i < _ends.Length; i++) if (_ends[i] > _now) count++;
            return count;
        }

        /// <summary>Plays a cue once, unless sound is off or the same cue has only just started.</summary>
        /// <param name="intensity">The intensity of a race event.</param>
        public void Cue(SoundCue cue, double? intensity = null)
        {
            var clip = _clips[(int)cue];
            if (Muted || !clip || _now - _last[(int)cue] < SoundCues.Pause(cue)) return;
            _last[(int)cue] = _now;
            int sounding = Sounding();
            if (sounding > MostCuesWithImpacts && (cue == SoundCue.CarImpact || cue == SoundCue.Scrape)) return;
            if (sounding >= MostCues) StopCues();
            int free = 0;
            while (_ends[free] > _now) free++;
            _ends[free] = _now + clip.length;
            _played[(int)cue]++;
            _cues.PlayOneShot(clip, Master * CueLevel * _gains[(int)cue] * SoundCues.Strength(cue, intensity));
        }

        /// <summary>The driving sounds: the fastest, most sliding and sandiest of the cars that still race.</summary>
        /// <param name="speed">In m/s.</param>
        /// <param name="slip">0 to 1.</param>
        /// <param name="sand">0 to 1.</param>
        /// <param name="dirt">The road is not asphalt, so its tyres never squeal.</param>
        public void Drive(bool active, float speed, float slip, float sand, bool dirt, bool snow)
        {
            float fast = Mathf.Clamp01(speed / 42), moving = Mathf.Clamp01(speed / 5), fade = active ? .08f : .012f;
            slip = Mathf.Clamp01(slip);
            _motor.Aim(active ? MotorLevel * moving * (.25f + fast * .75f) : 0, fade);
            _tires.Aim(active && !dirt ? TireLevel * slip * moving * (1 - sand) : 0, fade);
            _sand.Aim(active ? SandLevel * (dirt ? Mathf.Max(sand, .18f + .18f * slip) : sand) * moving * (snow ? .65f : 1) : 0, fade);
            _ambience.Aim(active ? AmbienceLevel : 0, fade);
            _pitch = .7f + fast * .8f;
        }

        /// <summary>Moves every level on. Call once per frame, also in the menus, with unscaled time.</summary>
        public void Update(float seconds)
        {
            _now += seconds;
            _master = Approach(_master, Muted ? 0 : 1, .015f, seconds);
            if (Muted && _master < .001f) _master = 0;
            _cues.volume = _master;
            _motor.Source.pitch = Approach(_motor.Source.pitch, _pitch, .15f, seconds);
            float master = Master * _master;
            _motor.Update(seconds, master);
            _tires.Update(seconds, master);
            _sand.Update(seconds, master);
            _ambience.Update(seconds, master);
            _music.Update(seconds, master);
        }

        public void Dispose()
        {
            foreach (var source in new[] { _cues, _motor.Source, _tires.Source, _sand.Source, _ambience.Source, _music.Source })
                if (source) UnityEngine.Object.Destroy(source);
        }
    }
}
