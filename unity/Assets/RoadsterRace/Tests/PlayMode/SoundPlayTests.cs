using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Game.Flow;
using RoadsterRace.Runtime.Sounds;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace RoadsterRace.Tests.PlayMode
{
    /// <summary>U3.2.3: played races and menus through the game's sound mix. What it sounds like is a question for a device.</summary>
    public sealed class SoundPlayTests
    {
        // The web's levels, its master volume and its compressor's gain for quiet sounds.
        private const float Master = .65f * 1.53f;

        private GameObject _host;
        private GameSound _sound;

        [SetUp]
        public void Open()
        {
            // The scene of an earlier test may still be open with its own listener. Alone, these tests have none.
            _host = new GameObject("Sound");
            if (Listeners() == 0) _host.AddComponent<AudioListener>();
            Assert.AreEqual(1, Listeners(), "active listeners");
            _sound = new GameSound(_host);
        }

        private static int Listeners() => UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled);

        [TearDown]
        public void Close() => UnityEngine.Object.DestroyImmediate(_host);

        private AudioSource Source(string clip) => _host.GetComponents<AudioSource>().Single(s => s.clip && s.clip.name == clip);

        private void Settle()
        {
            for (int i = 0; i < 120; i++) _sound.Update(1 / 60f);
        }

        private static RaceScript Read(string circuit)
        {
            using var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Corpus/" + circuit).bytes), CompressionMode.Decompress);
            return RaceScript.Read(stream);
        }

        private static RaceSession Session(RaceScript script, ScriptedRace race)
        {
            var session = new RaceSession(new RacePlan(script.Track, script.Queries, RaceHost.Plan(script, race), race.Lines.Count, race.Laps, race.GridRotation));
            foreach (var press in race.Presses) session.Press((int)press.Tick, press.Seat, press.Ability == "hop" ? Ability.Hop : Ability.Thrust);
            return session;
        }

        /// <summary>At 60 and at 20 frames per second, where a frame runs three ticks. A repeat within the web's pause is one sound.</summary>
        [UnityTest]
        public IEnumerator EachRaceEventPlaysItsCueOnce()
        {
            var total = new SortedDictionary<string, int>();
            int repeats = 0;
            foreach (string circuit in new[] { "coastal-launch", "santa-monica", "san-diego-fleet", "lax", "snowy-tahoe", "capitan-yosemite" })
            {
                var script = Read(circuit);
                foreach (var race in script.Races.Where(r => r.Set == "solo-u2").Take(2).Concat(script.Races.Where(r => r.Laps > 1).Take(1)))
                    foreach (double frame in new[] { 1 / 60.0, 1 / 20.0 })
                    {
                        Close();
                        Open();
                        _sound.SetVenue(circuit);
                        _sound.Enter(GamePhase.Countdown);
                        var session = Session(script, race);
                        var sound = new RaceSound(_sound);
                        var expected = new Dictionary<SoundCue, int>();
                        var last = new Dictionary<SoundCue, double>();
                        double now = 0;
                        int thrusts = 0;
                        session.Happened += e =>
                        {
                            total[e.Event.Type] = total.TryGetValue(e.Event.Type, out int n) ? n + 1 : 1;
                            if (e.Event.Type == "thrust") thrusts++;
                            var cue = SoundCues.For(e.Event.Type);
                            double pause = e.Event.Type == "thrust" ? .055 : e.Event.Type == "drift" ? .6 : .12;
                            if (last.TryGetValue(cue, out double before) && now - before < pause - 1e-6) { repeats++; return; }
                            last[cue] = now;
                            expected[cue] = expected.TryGetValue(cue, out n) ? n + 1 : 1;
                        };
                        sound.Present(session);
                        while (session.Phase != RacePhase.Results)
                        {
                            _sound.Update((float)frame);
                            now += (float)frame;
                            session.Advance(frame);
                            sound.Present(session);
                        }
                        string label = $"{race.Id} at {1 / frame:F0} fps: ";
                        foreach (var cue in expected) Assert.AreEqual(cue.Value, _sound.Played(cue.Key), label + cue.Key);
                        foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
                            if (!expected.ContainsKey(cue)) Assert.AreEqual(cue == SoundCue.Countdown ? 3 : cue == SoundCue.Start ? 1 : 0, cue == SoundCue.Ready ? 0 : _sound.Played(cue), label + cue);
                        Assert.AreEqual(expected.ContainsKey(SoundCue.Thrust), _sound.Played(SoundCue.Ready) > 0, label + "a used Thrust recharges");
                        Assert.LessOrEqual(_sound.Played(SoundCue.Ready), thrusts, label + "and says so once");
                        yield return null;
                    }
            }
            Debug.Log($"[U3.2.3] events: {string.Join(", ", total.Select(t => t.Key + " " + t.Value))}; {repeats} repeats within the pause");
            string[] types = { "thrust", "hop", "drift", "lap", "finish", "collision", "car-impact", "scrape", "recovery", "takeoff", "landing", "splash" };
            CollectionAssert.IsEmpty(types.Where(t => !total.ContainsKey(t)), "events in none of the races");
        }

        [Test]
        public void EveryCountdownHasThreeBeatsAndAStart()
        {
            var script = Read("coastal-launch");
            var race = script.Races.First(r => r.Set == "solo-u2");
            var session = Session(script, race);
            var sound = new RaceSound(_sound);
            void Run(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    session.Advance(1 / 60.0);
                    sound.Present(session);
                    _sound.Update(1 / 60f);
                }
            }

            Run(90);
            Assert.AreEqual((2, 0), (_sound.Played(SoundCue.Countdown), _sound.Played(SoundCue.Start)));
            session.Pause();
            Run(30);
            session.Resume();
            Run(200);
            Assert.AreEqual((5, 1), (_sound.Played(SoundCue.Countdown), _sound.Played(SoundCue.Start)));
            session.Pause();
            Run(5);
            session.Resume();
            Run(200);
            Assert.AreEqual((8, 2), (_sound.Played(SoundCue.Countdown), _sound.Played(SoundCue.Start)));

            // A restart is another session; the old one is no longer heard.
            var old = session;
            session = Session(script, race);
            Run(200);
            Assert.AreEqual((11, 3), (_sound.Played(SoundCue.Countdown), _sound.Played(SoundCue.Start)));
            sound.Present(null);
            int heard = Enum.GetValues(typeof(SoundCue)).Cast<SoundCue>().Sum(_sound.Played);
            while (old.Phase != RacePhase.Results) old.Advance(1 / 60.0);
            while (session.Phase != RacePhase.Results) session.Advance(1 / 60.0);
            Assert.AreEqual(heard, Enum.GetValues(typeof(SoundCue)).Cast<SoundCue>().Sum(_sound.Played));
        }

        [Test]
        public void DrivingSoundsHaveTheLevelsOfTheWeb()
        {
            _sound.SetVenue("coastal-launch");
            _sound.Enter(GamePhase.Racing);
            _sound.Drive(true, 21, .5f, .25f, false, false);
            Settle();
            Assert.AreEqual(.14f * .625f * 1.3f * Master, Source("electric_motor").volume, 1e-4f);
            Assert.AreEqual(.12f * .5f * .75f * Master, Source("asphalt_drifting").volume, 1e-4f);
            Assert.AreEqual(.16f * .25f * Master, Source("sand_sliding").volume, 1e-4f);
            Assert.AreEqual(.1f * Master, Source("coastal_launch").volume, 1e-4f);
            Assert.AreEqual(1.1f, Source("electric_motor").pitch, 1e-3f);

            // On dirt nothing squeals and the surface is always heard; snow is softer.
            _sound.Drive(true, 42, .5f, 0, true, false);
            Settle();
            Assert.AreEqual(0, Source("asphalt_drifting").volume);
            Assert.AreEqual(.16f * .27f * Master, Source("sand_sliding").volume, 1e-4f);
            _sound.Drive(true, 42, .5f, 0, true, true);
            Settle();
            Assert.AreEqual(.16f * .27f * .65f * Master, Source("sand_sliding").volume, 1e-4f);
            _sound.Drive(true, 0, 1, 1, false, false);
            Settle();
            Assert.AreEqual(0, Source("electric_motor").volume, "a standing car is silent");

            foreach (var (circuit, clip) in new[] { ("santa-monica", "santa_monica"), ("lax", "golden_gate"), ("snowy-tahoe", "canyon_wind"), ("orbital-launchyard", "launchsite") })
            {
                _sound.SetVenue(circuit);
                Settle();
                Assert.AreEqual(.1f * Master, Source(clip).volume, 1e-4f);
            }
        }

        [UnityTest]
        public IEnumerator MusicPlaysInMenusOnlyAndSoundCanBeOff()
        {
            // The music file streams, so give it real frames.
            IEnumerator Frames(int count)
            {
                for (int i = 0; i < count; i++) { _sound.Update(1 / 60f); yield return null; }
            }

            _sound.SetVenue("coastal-launch");
            var music = Source("menu_background");
            _sound.Enter(GamePhase.Welcome);
            yield return Frames(90);
            Assert.AreEqual(.3f * Master, music.volume, 3e-3f);
            Assert.IsTrue(music.isPlaying);
            _sound.Enter(GamePhase.Setup);
            yield return Frames(5);
            Assert.AreEqual(.3f * Master, music.volume, 3e-3f, "no restart between menus");
            _sound.Enter(GamePhase.Drawing);
            Assert.IsFalse(music.isPlaying);
            _sound.Enter(GamePhase.Racing);
            _sound.Drive(true, 42, 0, 0, false, false);
            yield return Frames(60);
            Assert.IsFalse(music.isPlaying);
            Assert.IsTrue(Source("electric_motor").isPlaying && Source("coastal_launch").isPlaying);
            _sound.Enter(GamePhase.Paused);
            Assert.IsFalse(_host.GetComponents<AudioSource>().Any(s => s.isPlaying), "a pause is silent at once");
            _sound.Enter(GamePhase.Results);
            yield return Frames(60);
            Assert.IsTrue(music.isPlaying);

            _sound.SetMuted(true);
            yield return Frames(20);
            _sound.Cue(SoundCue.UiSelect);
            Assert.AreEqual(0, _sound.Played(SoundCue.UiSelect));
            Assert.IsTrue(_host.GetComponents<AudioSource>().All(s => s.volume == 0));
            Assert.AreEqual(0, _sound.Played(SoundCue.Ready));
            _sound.SetMuted(false);
            yield return Frames(20);
            Assert.AreEqual(1, _sound.Played(SoundCue.Ready));
            Assert.AreEqual(.3f * Master, music.volume, 3e-3f);
        }

        [Test]
        public void SwitchingSoundOffOrPausingCutsACueShort()
        {
            bool Heard() => _host.GetComponents<AudioSource>().Any(s => s.isPlaying);
            _sound.Cue(SoundCue.Finish);
            Assert.IsTrue(Heard());
            _sound.SetMuted(true);
            Assert.IsFalse(Heard());
            _sound.SetMuted(false);
            Settle();
            _sound.Cue(SoundCue.Finish);
            Assert.IsTrue(Heard());
            _sound.Enter(GamePhase.Paused);
            Assert.IsFalse(Heard());
        }

        [Test]
        public void ARacingFrameAllocatesNothing()
        {
            var script = Read("coastal-launch");
            var race = script.Races.First(r => r.Set == "solo-u2");
            var recorder = Recorder.Get("GC.Alloc");
            int Allocations(Action action)
            {
                recorder.enabled = false;
                recorder.FilterToCurrentThread();
                recorder.enabled = true;
                action();
                recorder.enabled = false;
                int count = recorder.sampleBlockCount;
                recorder.CollectFromAllThreads();
                return count;
            }

            _sound.SetVenue("coastal-launch");
            _sound.Enter(GamePhase.Racing);
            var sound = new RaceSound(_sound);
            RaceSession session = null;
            Action frame = () =>
            {
                session.Advance(1 / 60.0);
                sound.Present(session);
                _sound.Update(1 / 60f);
            };
            Assert.Greater(Allocations(() => GC.KeepAlive(new byte[64])), 0, "a deliberate allocation is counted");
            for (int run = 0; run < 2; run++)
            {
                session = Session(script, race);
                sound.Present(session);
                int frames = 0;
                for (; session.Phase != RacePhase.Results; frames++)
                {
                    int count = Allocations(frame);
                    if (run > 0) Assert.AreEqual(0, count, "frame " + frames);
                }
                Assert.Greater(frames, 600);
            }
        }
    }
}
