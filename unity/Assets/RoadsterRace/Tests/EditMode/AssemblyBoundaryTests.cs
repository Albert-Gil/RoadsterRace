using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core;
using RoadsterRace.EditorTools;
using UnityEditor.Compilation;
using UnityEngine;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>Core stays engine-free; Editor and test code stays out of player assemblies (ADR-0012).</summary>
    public sealed class AssemblyBoundaryTests
    {
        [Serializable]
        private sealed class AssemblyDefinition
        {
            public string name;
            public string[] references;
            public string[] includePlatforms;
            public bool noEngineReferences;
        }

        private static AssemblyDefinition ReadDefinition(string relativePath)
        {
            string path = $"{ProjectSetup.Root}/{relativePath}";
            Assert.IsTrue(File.Exists(path), path);
            return JsonUtility.FromJson<AssemblyDefinition>(File.ReadAllText(path));
        }

        [Test]
        public void CoreDefinitionHasNoEngineOrPackageReferences()
        {
            AssemblyDefinition core = ReadDefinition("Core/RoadsterRace.Core.asmdef");
            Assert.AreEqual(CoreInfo.Name, core.name);
            Assert.IsTrue(core.noEngineReferences);
            Assert.IsEmpty(core.references ?? Array.Empty<string>());
        }

        [Test]
        public void CompiledCoreReferencesNoUnityAssembly()
        {
            string[] references = typeof(CoreInfo).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            Assert.IsFalse(references.Any(n => n.StartsWith("Unity", StringComparison.Ordinal)),
                string.Join(", ", references));

            Assembly core = CompilationPipeline.GetAssemblies(AssembliesType.Player).Single(a => a.name == CoreInfo.Name);
            Assert.IsFalse(core.compiledAssemblyReferences.Any(p =>
                    Path.GetFileName(p).StartsWith("UnityEngine", StringComparison.Ordinal)
                    || Path.GetFileName(p).StartsWith("UnityEditor", StringComparison.Ordinal)),
                string.Join(", ", core.compiledAssemblyReferences.Select(Path.GetFileName)));
        }

        /// <summary>U1.3 adds the Input System (ADR-0012: the only input backend) for the diagnostics buttons; nothing else.</summary>
        [Test]
        public void RuntimeDependsOnCoreAndTheInputSystemOnly()
        {
            AssemblyDefinition runtime = ReadDefinition("Runtime/RoadsterRace.Runtime.asmdef");
            CollectionAssert.AreEqual(new[] { CoreInfo.Name, "Unity.InputSystem" }, runtime.references);
            Assert.IsEmpty(runtime.includePlatforms ?? Array.Empty<string>());
        }

        [Test]
        public void EditorAndTestAssembliesStayOutOfThePlayer()
        {
            string[] player = CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies)
                .Select(a => a.name).ToArray();
            CollectionAssert.Contains(player, "RoadsterRace.Core");
            CollectionAssert.Contains(player, "RoadsterRace.Runtime");
            CollectionAssert.DoesNotContain(player, "RoadsterRace.Editor");
            CollectionAssert.DoesNotContain(player, "RoadsterRace.Tests.EditMode");
            CollectionAssert.DoesNotContain(player, "RoadsterRace.Tests.PlayMode");

            foreach (Assembly assembly in CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies)
                         .Where(a => a.name.StartsWith("RoadsterRace.", StringComparison.Ordinal)))
            {
                string[] names = assembly.assemblyReferences.Select(r => r.name).ToArray();
                Assert.IsFalse(names.Any(n => n.Contains("Editor") || n.Contains("TestRunner")),
                    $"{assembly.name} references {string.Join(", ", names)}");
            }
        }
    }
}
