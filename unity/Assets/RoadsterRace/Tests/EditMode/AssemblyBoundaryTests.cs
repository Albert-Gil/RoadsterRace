using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadsterRace.Core;
using RoadsterRace.EditorTools;
using RoadsterRace.Game.Flow;
using UnityEditor.Compilation;
using UnityEngine;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>Core and Game stay engine-free; Editor and test code stays out of player assemblies (ADR-0012).</summary>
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
            AssertNoUnityReference(typeof(CoreInfo).Assembly);
        }

        // U3.1.2: Game holds the offline logic between Core and Runtime.
        [Test]
        public void GameReferencesOnlyCoreAndNoUnityAssembly()
        {
            AssemblyDefinition game = ReadDefinition("Game/RoadsterRace.Game.asmdef");
            Assert.AreEqual("RoadsterRace.Game", game.name);
            Assert.IsTrue(game.noEngineReferences);
            CollectionAssert.AreEqual(new[] { CoreInfo.Name }, game.references);
            Assert.IsEmpty(game.includePlatforms ?? Array.Empty<string>());
            Assert.AreEqual(game.name, typeof(PhaseMachine).Assembly.GetName().Name);
            AssertNoUnityReference(typeof(PhaseMachine).Assembly);
        }

        private static void AssertNoUnityReference(System.Reflection.Assembly compiled)
        {
            string[] references = compiled.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            Assert.IsFalse(references.Any(n => n.StartsWith("Unity", StringComparison.Ordinal)),
                string.Join(", ", references));

            Assembly player = CompilationPipeline.GetAssemblies(AssembliesType.Player).Single(a => a.name == compiled.GetName().Name);
            Assert.IsFalse(player.compiledAssemblyReferences.Any(p =>
                    Path.GetFileName(p).StartsWith("UnityEngine", StringComparison.Ordinal)
                    || Path.GetFileName(p).StartsWith("UnityEditor", StringComparison.Ordinal)),
                string.Join(", ", player.compiledAssemblyReferences.Select(Path.GetFileName)));
        }

        // U3.1.5: the last two are for the uGUI half of the UI framework test; ADR-0013 decides which framework stays.
        [Test]
        public void RuntimeUsesOnlyCoreGameInputThePinnedRendererAndTheUiFrameworks()
        {
            AssemblyDefinition runtime = ReadDefinition("Runtime/RoadsterRace.Runtime.asmdef");
            CollectionAssert.AreEqual(new[] { CoreInfo.Name, "RoadsterRace.Game", "Unity.InputSystem", "Unity.RenderPipelines.Universal.Runtime", "Unity.TextMeshPro", "UnityEngine.UI" }, runtime.references);
            Assert.IsEmpty(runtime.includePlatforms ?? Array.Empty<string>());
        }

        [Test]
        public void EditorAndTestAssembliesStayOutOfThePlayer()
        {
            string[] player = CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies)
                .Select(a => a.name).ToArray();
            CollectionAssert.Contains(player, "RoadsterRace.Core");
            CollectionAssert.Contains(player, "RoadsterRace.Game");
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
