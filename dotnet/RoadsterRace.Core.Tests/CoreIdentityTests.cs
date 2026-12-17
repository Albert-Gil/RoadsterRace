using System;
using System.IO;
using System.Linq;
using Xunit;

namespace RoadsterRace.Core.Tests
{
    public class CoreIdentityTests
    {
        [Fact]
        public void AssemblyNameMatchesCoreInfo()
        {
            Assert.Equal(CoreInfo.Name, typeof(CoreInfo).Assembly.GetName().Name);
        }

        // Mirrors noEngineReferences in RoadsterRace.Core.asmdef: Core must stay buildable without Unity.
        [Fact]
        public void CoreSourcesDoNotReferenceUnityEngine()
        {
            var offenders = Directory.EnumerateFiles(CoreSourceTree.Root(), "*.cs", SearchOption.AllDirectories)
                .SelectMany(path => File.ReadLines(path).Select((line, index) => (path, line, number: index + 1)))
                .Where(item => !item.line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .Where(item => item.line.Contains("UnityEngine") || item.line.Contains("UnityEditor"))
                .Select(item => $"{Path.GetFileName(item.path)}:{item.number}")
                .ToArray();
            Assert.True(offenders.Length == 0, "Unity references in Core: " + string.Join(", ", offenders));
        }

        [Fact]
        public void AsmdefDeclaresNoEngineReferences()
        {
            string asmdef = File.ReadAllText(Path.Combine(CoreSourceTree.Root(), "RoadsterRace.Core.asmdef"));
            Assert.Contains("\"noEngineReferences\": true", asmdef);
        }
    }
}
