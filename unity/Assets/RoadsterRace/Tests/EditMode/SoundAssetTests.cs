using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Game.Saves;
using RoadsterRace.Runtime.Sounds;
using UnityEditor;
using UnityEngine;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>U3.2.3: the imported sounds and, on Unity's own runtime, the save files.</summary>
    public sealed class SoundAssetTests
    {
        private const string Folder = "Assets/RoadsterRace/Art/Audio/Resources/Audio";
        private static readonly string[] Long = { "coastal_launch", "golden_gate", "launchsite", "santa_monica" };

        private static IEnumerable<AudioClip> Clips => AssetDatabase.FindAssets("t:AudioClip", new[] { Folder })
            .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)));

        [Test]
        public void EveryRecordingOfTheWebIsHereWithItsExactLength()
        {
            var clips = Clips.ToDictionary(c => c.name);
            // Seconds, as ffprobe reads them from public/audio. MP3 files would add 33 ms of silence before a sound and a gap to a loop.
            var seconds = new Dictionary<string, double>
            {
                ["asphalt_drifting"] = 3.8, ["back_cancel"] = .473107, ["barrier_impact"] = .420816, ["car_recovery"] = .439932, ["car_to_car_impact"] = .486508,
                ["coastal_launch"] = 11.75, ["countdown_tick"] = .114626, ["electric_motor"] = 6, ["forward_thrust"] = 1.2, ["golden_gate"] = 11.75,
                ["heavy_landing"] = .425261, ["hop_thrusters"] = .486508, ["launchsite"] = 11.75, ["menu_background"] = 64, ["menu_confirmation"] = .84059,
                ["menu_selection"] = .070862, ["race_finished"] = 1.348639, ["race_start"] = .486508, ["sand_sliding"] = 3.8, ["santa_monica"] = 11.75, ["water_splash"] = 1.218549,
            };
            foreach (var (name, length) in seconds) Assert.AreEqual(length, (double)clips[name].samples / clips[name].frequency, 1e-4, name);
            Assert.AreEqual(seconds.Count + 8, clips.Count, "and the eight sounds that the web synthesizes");
            Assert.IsEmpty(Directory.GetFiles(Folder, "*.mp3"));
        }

        [Test]
        public void ShortSoundsStartAtOnceAndLongOnesStayCompressed()
        {
            long decoded = 0;
            foreach (var clip in Clips)
            {
                var expected = clip.name == "menu_background" ? AudioClipLoadType.Streaming : Long.Contains(clip.name) ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                Assert.AreEqual(expected, clip.loadType, clip.name);
                Assert.AreEqual(Long.Contains(clip.name), clip.loadInBackground, clip.name);
                Assert.AreEqual(expected != AudioClipLoadType.Streaming, clip.preloadAudioData, clip.name);
                if (expected == AudioClipLoadType.DecompressOnLoad) decoded += clip.samples * clip.channels * 2;
            }
            Assert.Less(decoded, 3 * 1024 * 1024);
            Debug.Log($"[U3.2.3] sounds kept decoded: {decoded / 1024} KiB");
        }

        [TestCase("electric_motor")]
        [TestCase("asphalt_drifting")]
        [TestCase("sand_sliding")]
        [TestCase("canyon_wind")]
        public void ShortLoopsHaveNoGap(string name)
        {
            var clip = Clips.Single(c => c.name == name);
            var data = new float[clip.samples];
            Assert.IsTrue(clip.LoadAudioData() && clip.GetData(data, 0));
            float Loudness(int from) => Mathf.Sqrt(Enumerable.Range(from, 400).Average(i => data[(i + data.Length) % data.Length] * data[(i + data.Length) % data.Length]));
            float usual = Mathf.Sqrt(data.Average(v => v * v));
            Assert.Greater(Loudness(-400), usual * .3f, "before the seam");
            Assert.Greater(Loudness(0), usual * .3f, "after the seam");
            Assert.Less(Mathf.Abs(data[0] - data[data.Length - 1]), .5f);
        }

        [Test]
        public void EveryCueHasASoundAndEveryRaceEventACue()
        {
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
                if (cue != SoundCue.None) Assert.IsTrue(Resources.Load<AudioClip>("Audio/" + ClipOf(cue)), cue.ToString());
            // RaceEvent in src/core/types.ts.
            foreach (string type in new[] { "thrust", "hop", "drift", "lap", "finish", "collision", "car-impact", "scrape", "recovery", "takeoff", "landing", "splash" })
                Assert.AreEqual(type.Replace("-", ""), SoundCues.For(type).ToString().ToLowerInvariant());
            Assert.AreEqual(SoundCue.None, SoundCues.For("something new"));

            Assert.AreEqual(1, SoundCues.Strength(SoundCue.Landing, null));
            Assert.AreEqual(.5f, SoundCues.Strength(SoundCue.Landing, 6), 1e-6f);
            Assert.AreEqual(.12f, SoundCues.Strength(SoundCue.Collision, .1), 1e-6f);
            Assert.AreEqual(1, SoundCues.Strength(SoundCue.CarImpact, 40));
            Assert.AreEqual(.4f, SoundCues.Strength(SoundCue.Scrape, .25), 1e-6f);
        }

        // The web's roles and files, written out again so that a wrong clip in the table fails.
        private static string ClipOf(SoundCue cue) => cue switch
        {
            SoundCue.Countdown => "countdown_tick", SoundCue.Start => "race_start", SoundCue.Thrust => "forward_thrust", SoundCue.Hop => "hop_thrusters",
            SoundCue.Drift => "drift", SoundCue.Lap => "lap", SoundCue.Finish => "race_finished", SoundCue.Ready => "ready", SoundCue.Collision => "barrier_impact",
            SoundCue.CarImpact => "car_to_car_impact", SoundCue.Scrape => "scrape", SoundCue.Recovery => "car_recovery", SoundCue.Takeoff => "takeoff",
            SoundCue.Landing => "heavy_landing", SoundCue.Splash => "water_splash", SoundCue.UiSelect => "menu_selection", SoundCue.UiConfirm => "menu_confirmation",
            SoundCue.UiBack => "back_cancel", SoundCue.ClockTick => "clock_tick", SoundCue.ClockFinal => "clock_final", _ => null,
        };

        /// <summary>Mono parses numbers and replaces files with its own code, so the engine-free tests are not enough.</summary>
        [Test]
        public void ChoicesSurviveAColdStartOnMonoToo()
        {
            string path = Path.Combine(Application.temporaryCachePath, "roadster-saves-" + Guid.NewGuid().ToString("N"));
            try
            {
                for (int start = 0; start < 3; start++)
                {
                    var settings = new GameSettings(new SaveFolder(path));
                    if (start > 0)
                    {
                        Assert.AreEqual(start + 2, settings.Race.Laps);
                        Assert.AreEqual("José 🚗 " + start, settings.Race.Drivers[1].Name);
                        Assert.AreEqual(1.235 + start, settings.ZoomFactor, 1e-12);
                        Assert.AreEqual((GraphicsChoice)start, settings.Graphics);
                    }
                    settings.Race.Laps = start + 3;
                    settings.Race.Drivers[1].Name = "José 🚗 " + (start + 1);
                    Assert.IsTrue(settings.SaveRace());
                    settings.ZoomFactor = 1.2349 + start + 1;
                    settings.Graphics = (GraphicsChoice)(start + 1);
                    Assert.IsEmpty(Directory.GetFiles(path, "*.new").Concat(Directory.GetFiles(path, "*.old")));
                }
                // U3.2.8.a.3: closed while the zoom was being replaced, and before that while it was being written.
                string zoom = Path.Combine(path, "race-zoom.txt");
                File.Move(zoom, zoom + ".old");
                File.WriteAllText(zoom + ".new", "2");
                var again = new GameSettings(new SaveFolder(path));
                Assert.AreEqual(4.235, again.ZoomFactor, 1e-12);
                again.ZoomFactor = 1.5;
                Assert.AreEqual(1.5, new GameSettings(new SaveFolder(path)).ZoomFactor);
                Assert.IsEmpty(Directory.GetFiles(path, "*.new").Concat(Directory.GetFiles(path, "*.old")));
                File.Delete(zoom);
                File.WriteAllText(zoom + ".new", "2");
                Assert.AreEqual(1, new GameSettings(new SaveFolder(path)).ZoomFactor);
            }
            finally { Directory.Delete(path, true); }
            Assert.AreEqual(2, RacePreferences.Parse("{\"version\":1,\"laps\":1e999}").Laps);
            Assert.AreEqual(1, DevicePreferences.ParseZoom("1e999"));
            Assert.AreEqual(5e-324, DevicePreferences.ParseZoom("5e-324"));
        }
    }
}
