using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using RoadsterRace.Core.Computer;
using RoadsterRace.Game.Drawings;
using RoadsterRace.Game.Saves;
using Xunit;

namespace RoadsterRace.Game.Tests
{
    /// <summary>U3.2.3: preferences as the web reads and writes them (fixtures/native/saves.json.gz), in files that are never half written.</summary>
    public sealed class SaveTests : IDisposable
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), "roadster-saves-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_path)) Directory.Delete(_path, true);
        }

        private static void Same(JsonElement expected, RacePreferences actual, string id)
        {
            Assert.True(expected.GetProperty("laps").GetInt32() == actual.Laps, id);
            Assert.True(expected.GetProperty("ghost").GetBoolean() == actual.Ghost, id);
            Assert.True(expected.GetProperty("circuitId").GetString() == actual.CircuitId, id);
            string mode = expected.TryGetProperty("drawingMode", out var m) ? m.GetString() : "auto";
            Assert.True(mode == actual.DrawingMode.ToString().ToLowerInvariant(), id);
            var drivers = expected.GetProperty("drivers").EnumerateArray().ToArray();
            Assert.True(drivers.Length == actual.Drivers.Count, id);
            for (int i = 0; i < drivers.Length; i++)
            {
                Assert.True(drivers[i].GetProperty("name").GetString() == actual.Drivers[i].Name, id);
                Assert.True(drivers[i].GetProperty("paint").GetString() == actual.Drivers[i].Paint, id);
                Assert.True((drivers[i].TryGetProperty("badge", out var badge) ? badge.GetString() : null) == actual.Drivers[i].Badge, id);
            }
        }

        [Fact]
        public void EveryRecordedPreferenceIsReadAsOnTheWeb()
        {
            var cases = NativeVectors.Load("saves").Cases;
            int preferences = 0, names = 0, graphics = 0, cameras = 0, zooms = 0, writes = 0;
            foreach (var c in cases)
            {
                // Null also stands for the cases whose storage throws: SaveFolder.Read gives null for them.
                string text = c.Input.TryGetProperty("text", out var t) ? t.GetString() : null;
                switch (c.Function)
                {
                    case "parsePreferences":
                    case "loadPreferences":
                        Same(c.Expected, RacePreferences.Parse(text), c.Id);
                        Same(c.Expected, RacePreferences.Parse(RacePreferences.Parse(text).ToJson()), c.Id + " again");
                        preferences++;
                        break;
                    case "savePreferences":
                        Assert.Equal(c.Expected.GetString(), RacePreferences.Parse(c.Input.GetProperty("preferences").GetRawText()).ToJson());
                        writes++;
                        break;
                    case "cleanDriverName":
                        Assert.True(c.Expected.GetString() == DriverNames.Clean(c.Input.GetProperty("value").GetString(), c.Input.GetProperty("index").GetInt32()), c.Id);
                        names++;
                        break;
                    case "loadGraphicsPreference":
                        // The renderer in these cases is the web's own switch (PAR-118).
                        Assert.True(c.Expected.GetProperty("choice").GetString() == DevicePreferences.ParseGraphics(text).ToString().ToLowerInvariant(), c.Id);
                        graphics++;
                        break;
                    case "saveGraphicsPreference":
                        Assert.Equal("{\"choice\":\"high\"}", DevicePreferences.GraphicsToJson(GraphicsChoice.High));
                        writes++;
                        break;
                    case "raceCameraChoice":
                        Assert.True(c.Expected.GetString() == DevicePreferences.FollowToText(DevicePreferences.ParseFollow(text)), c.Id);
                        cameras++;
                        break;
                    case "raceZoomFactor":
                        Assert.True(c.Expected.GetDouble() == DevicePreferences.ParseZoom(text), c.Id);
                        zooms++;
                        break;
                    case "parseProgression":
                    case "parseChallenges":
                        break; // TournamentTests
                    default:
                        Assert.Fail("Unknown function " + c.Function);
                        break;
                }
            }
            Assert.Equal((36, 20, 15, 6, 15, 2), (preferences, names, graphics, cameras, zooms, writes));
        }

        [Fact]
        public void TheReaderAgreesWithJsonParse()
        {
            foreach (string good in new[] { "{}", " [ ] ", "[1,-0.5e+2,\"a\\u00e9\\n\\/\",true,false,null,{\"a\":[{}]}]", "\"\"", "0", "-0", "1E3" })
                Assert.True(JsonText.TryParse(good, out _), good);
            foreach (string bad in new[]
            {
                null, "", " ", "{", "[", "[1,]", "[,1]", "{\"a\"}", "{\"a\":}", "{\"a\":1,}", "{a:1}", "01", "-", "1.", ".5", "+1", "1e", "0x1", "tru", "True",
                "\"", "\"\n\"", "\"\\x\"", "\"\\u12\"", "1 2", "{}}", "/**/1", "\u00a01", new string('[', 100000),
            })
                Assert.False(JsonText.TryParse(bad, out _), bad);
            Assert.True(JsonText.TryParse("[-1e999]", out object list));
            Assert.Equal(double.NegativeInfinity, ((System.Collections.Generic.List<object>)list)[0]);

            // Every kind of character survives a round trip and matches JSON.stringify.
            string name = "\"\\\b\f\n\r\t\u0001/é\u2028🚗\ud800x\udc00";
            string text = new StringBuilder().AppendQuoted(name).ToString();
            Assert.Equal("\"\\\"\\\\\\b\\f\\n\\r\\t\\u0001/é\u2028🚗\\ud800x\\udc00\"", text);
            Assert.True(JsonText.TryParse(text, out object same));
            Assert.Equal(name, same);
        }

        [Fact]
        public void ChoicesSurviveAColdStartButDifficultyDoesNot()
        {
            var settings = new GameSettings(new SaveFolder(_path));
            Assert.Equal((GraphicsChoice.Auto, true, 1.0, Difficulty.Normal), (settings.Graphics, settings.FollowCamera, settings.ZoomFactor, settings.Difficulty));
            Assert.False(Directory.Exists(_path), "reading creates nothing");
            settings.Race.Laps = 5;
            settings.Race.CircuitId = "lax";
            settings.Race.Ghost = false;
            settings.Race.DrawingMode = DrawingMode.Sectors;
            settings.Race.Drivers[0].Name = "José 🚗";
            settings.Race.Drivers[0].Paint = "reward-copper";
            settings.Race.Drivers[3].Badge = "cup-pacific";
            Assert.True(settings.SaveRace());
            settings.Graphics = GraphicsChoice.Low;
            settings.FollowCamera = false;
            settings.ZoomFactor = 1.23456;
            settings.Difficulty = Difficulty.Hard;

            var next = new GameSettings(new SaveFolder(_path));
            Assert.Equal(settings.Race.ToJson(), next.Race.ToJson());
            Assert.Equal("José 🚗", next.Race.Drivers[0].Name);
            Assert.Equal((GraphicsChoice.Low, false, 1.235, Difficulty.Normal), (next.Graphics, next.FollowCamera, next.ZoomFactor, next.Difficulty));
            Assert.Equal(4, Directory.GetFiles(_path).Length);
        }

        private void Put(string name, string text) => File.WriteAllText(Path.Combine(_path, name), text);
        private string[] Names() => Directory.GetFiles(_path).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray();

        /// <summary>U3.2.8.a.3: "2" is the start of "2.75", and a valid zoom of its own.</summary>
        [Fact]
        public void APartlyWrittenFirstSaveIsNeverRead()
        {
            Directory.CreateDirectory(_path);
            Put("race-zoom.txt.new", "2");
            var settings = new GameSettings(new SaveFolder(_path));
            Assert.Equal(1, settings.ZoomFactor);
            settings.ZoomFactor = 2.75;
            Assert.Equal(2.75, new GameSettings(new SaveFolder(_path)).ZoomFactor);
            Assert.Equal(new[] { "race-zoom.txt" }, Names());
        }

        /// <summary>Every state in which closing the app can leave the folder, in the order of a write; "" is a missing file.</summary>
        [Theory]
        [InlineData("old", "", "", "old")]
        [InlineData("old", "ne", "", "old")]
        [InlineData("old", "new", "", "old")]
        [InlineData("", "new", "old", "old")]
        [InlineData("new", "", "old", "new")]
        [InlineData("new", "", "", "new")]
        [InlineData("", "ne", "old", "old")]
        [InlineData("", "ne", "", null)]
        public void AnInterruptedWriteLeavesTheOldOrTheNewText(string file, string next, string old, string kept)
        {
            Directory.CreateDirectory(_path);
            foreach (var (name, text) in new[] { ("a", file), ("a.new", next), ("a.old", old) })
                if (text != "") Put(name, text);
            var folder = new SaveFolder(_path);
            Assert.Equal(kept, folder.Read("a"));
            Assert.True(folder.Write("a", "later"));
            Assert.Equal("later", folder.Read("a"));
            Assert.Equal(new[] { "a" }, Names());
        }

        /// <summary>
        /// Each step of a write fails once: a folder with the name of a file stops it on every system. The last good text stays,
        /// also when only its second copy is left from an earlier interruption, and the next write works again.
        /// </summary>
        [Theory]
        [InlineData("a", "a.new")]
        [InlineData("a", "a.old")]
        [InlineData("a.old", "a.new")]
        [InlineData("a.old", "a")]
        public void AFailedWriteKeepsTheLastGoodText(string kept, string blocked)
        {
            Directory.CreateDirectory(_path);
            Put(kept, "good");
            string obstacle = Path.Combine(_path, blocked);
            Directory.CreateDirectory(obstacle);
            var folder = new SaveFolder(_path);
            Assert.False(folder.Write("a", "never"));
            Assert.Equal("good", folder.Read("a"));
            Assert.False(folder.Write("a", "never"));
            Assert.Equal("good", folder.Read("a"));
            Directory.Delete(obstacle);
            Assert.True(folder.Write("a", "better"));
            Assert.Equal("better", folder.Read("a"));
            Assert.Equal(new[] { "a" }, Names());
        }

        [Fact]
        public void WithoutStorageTheChoicesHoldInMemory()
        {
            // A file where the folder should be: nothing below it can be read or written.
            File.WriteAllText(_path, "x");
            try
            {
                var settings = new GameSettings(new SaveFolder(_path));
                settings.Race.Laps = 6;
                Assert.False(settings.SaveRace());
                settings.Graphics = GraphicsChoice.High;
                settings.FollowCamera = false;
                Assert.Equal((6, GraphicsChoice.High, false), (settings.Race.Laps, settings.Graphics, settings.FollowCamera));
            }
            finally { File.Delete(_path); }
        }

        private static void Run(GraphicsTier tier, double frameMs, double seconds)
        {
            for (double t = 0; t < seconds * 1000; t += frameMs) tier.Sample(frameMs);
        }

        /// <summary>The cases of tests/unit/graphics.test.ts, and the wait for a moment without a race.</summary>
        [Fact]
        public void AutoOnlyStepsDownAndWaitsForASafeMoment()
        {
            Assert.Equal(GraphicsLevel.High, new GraphicsTier(GraphicsChoice.Auto, true).Level);
            var tier = new GraphicsTier(GraphicsChoice.Auto, false);
            Assert.Equal(GraphicsLevel.Medium, tier.Level);
            Run(tier, 16.7, 30);
            Run(tier, 1000, 60);
            Assert.False(tier.StepDownPending, "a good frame rate and long gaps change nothing");
            tier.Restart();
            Run(tier, 40, 6.9);
            Assert.False(tier.StepDownPending);
            Run(tier, 40, .6);
            Assert.True(tier.StepDownPending);
            Assert.Equal(GraphicsLevel.Medium, tier.Level);
            Assert.True(tier.StepDown());
            Assert.Equal(GraphicsLevel.Low, tier.Level);
            Assert.False(tier.StepDown());
            Run(tier, 40, 30);
            Assert.False(tier.StepDownPending, "nothing is below Low");
            Run(tier, 8, 60);
            Assert.Equal(GraphicsLevel.Low, tier.Level);
        }

        [Fact]
        public void AFixedTierIsKeptAndDropsAWaitingStep()
        {
            var tier = new GraphicsTier(GraphicsChoice.Auto, true);
            Run(tier, 40, 7.1);
            Assert.True(tier.StepDown());
            Run(tier, 40, 6.5);
            Assert.False(tier.StepDownPending, "a step starts with a new warm-up");
            Assert.Equal(GraphicsLevel.Medium, tier.Level);

            tier = new GraphicsTier(GraphicsChoice.Auto, true);
            Run(tier, 40, 8);
            Assert.True(tier.StepDownPending);
            tier.Choose(GraphicsChoice.Medium);
            Run(tier, 40, 30);
            Assert.False(tier.StepDown());
            Assert.Equal(GraphicsLevel.Medium, tier.Level);
            tier.Choose(GraphicsChoice.Auto);
            Assert.Equal(GraphicsLevel.High, tier.Level);
            tier.Choose(GraphicsChoice.Ultra);
            Assert.Equal(GraphicsLevel.High, tier.Level);
            long before = GC.GetAllocatedBytesForCurrentThread();
            tier.Choose(GraphicsChoice.Auto);
            Run(tier, 40, 30);
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
