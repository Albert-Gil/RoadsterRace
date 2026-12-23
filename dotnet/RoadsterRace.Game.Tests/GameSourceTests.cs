using System;
using System.IO;
using RoadsterRace.Game.Flow;
using Xunit;

namespace RoadsterRace.Game.Tests
{
    // U3.1.2: mirrors noEngineReferences in RoadsterRace.Game.asmdef. Game must stay buildable without Unity.
    public sealed class GameSourceTests
    {
        private static string Root()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                string path = Path.Combine(dir.FullName, "unity", "Assets", "RoadsterRace", "Game");
                if (Directory.Exists(path)) return path;
            }
            throw new DirectoryNotFoundException("unity/Assets/RoadsterRace/Game not found above " + AppContext.BaseDirectory);
        }

        [Fact]
        public void SourcesAndDefinitionUseNoUnityApi()
        {
            string definition = File.ReadAllText(Path.Combine(Root(), "RoadsterRace.Game.asmdef"));
            Assert.Contains("\"noEngineReferences\": true", definition);
            Assert.Contains($"\"name\": \"{typeof(PhaseMachine).Assembly.GetName().Name}\"", definition);
            var files = Directory.GetFiles(Root(), "*.cs", SearchOption.AllDirectories);
            Assert.NotEmpty(files);
            Assert.DoesNotContain(files, f => File.ReadAllText(f) is var text && (text.Contains("UnityEngine") || text.Contains("UnityEditor")));
        }
    }
}
