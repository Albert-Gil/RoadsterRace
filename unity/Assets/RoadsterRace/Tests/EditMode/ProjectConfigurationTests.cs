using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RoadsterRace.EditorTools;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>Checks the ADR-0012 U1 baseline values that ProjectSetup applies.</summary>
    public sealed class ProjectConfigurationTests
    {
        [Test]
        public void EditorMatchesThePinnedVersion()
        {
            Assert.AreEqual(ProjectSetup.PinnedEditorVersion, Application.unityVersion);
            string projectVersion = File.ReadAllText("ProjectSettings/ProjectVersion.txt");
            StringAssert.Contains($"m_EditorVersion: {ProjectSetup.PinnedEditorVersion}\n", projectVersion.Replace("\r\n", "\n"));
        }

        [Test]
        public void PackagesUseExactReleasedVersionsAndAreLocked()
        {
            string manifest = File.ReadAllText("Packages/manifest.json");
            MatchCollection entries = Regex.Matches(manifest, "\"(com\\.[^\"]+)\"\\s*:\\s*\"([^\"]+)\"");
            Assert.That(entries.Count, Is.GreaterThan(0));
            foreach (Match entry in entries)
            {
                Assert.That(entry.Groups[2].Value, Does.Match(@"^\d+\.\d+\.\d+$"),
                    $"{entry.Groups[1].Value} must be an exact released version");
            }
            StringAssert.Contains("\"com.unity.render-pipelines.universal\"", manifest);
            StringAssert.Contains("\"com.unity.inputsystem\"", manifest);
            Assert.IsTrue(File.Exists("Packages/packages-lock.json"), "packages-lock.json must be committed");
        }

        [Test]
        public void PlayerSettingsMatchTheBaseline()
        {
            Assert.AreEqual(ProjectSetup.BundleId, PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS));
            Assert.AreEqual(ProjectSetup.ProductName, PlayerSettings.productName);
            Assert.AreEqual(ColorSpace.Linear, PlayerSettings.colorSpace);
            // Unity 6 reports iOS as "default APIs" even when set explicitly (Metal is the only iOS API); check the list.
            CollectionAssert.AreEqual(new[] { GraphicsDeviceType.Metal }, PlayerSettings.GetGraphicsAPIs(BuildTarget.iOS));
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(NamedBuildTarget.iOS));
            Assert.AreEqual(ProjectSetup.IOSArm64, PlayerSettings.GetArchitecture(NamedBuildTarget.iOS));
            Assert.AreEqual(ApiCompatibilityLevel.NET_Standard, PlayerSettings.GetApiCompatibilityLevel(NamedBuildTarget.iOS));
            Assert.AreEqual(iOSSdkVersion.DeviceSDK, PlayerSettings.iOS.sdkVersion);
            Assert.AreEqual(iOSTargetDevice.iPhoneAndiPad, PlayerSettings.iOS.targetDevice);
            Assert.AreEqual(ProjectSetup.MinimumIOSVersion, PlayerSettings.iOS.targetOSVersionString);
        }

        [Test]
        public void TheAppHasItsOwnIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(ProjectSetup.AppIconPath);
            Assert.AreEqual((1024, 1024), (icon.width, icon.height));
            CollectionAssert.AreEqual(new[] { icon }, PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any));
            // No size of iOS has a picture of its own that would replace it.
            CollectionAssert.IsEmpty(PlayerSettings.GetIcons(NamedBuildTarget.iOS, IconKind.Any).Where(i => i != null && i != icon));
        }

        [Test]
        public void NoSigningIdentityIsConfigured()
        {
            Assert.IsFalse(PlayerSettings.iOS.appleEnableAutomaticSigning);
            Assert.IsEmpty(PlayerSettings.iOS.appleDeveloperTeamID);
            Assert.IsEmpty(PlayerSettings.iOS.iOSManualProvisioningProfileID);
        }

        [Test]
        public void PortraitAndBothLandscapesAreAllowed()
        {
            Assert.AreEqual(UIOrientation.AutoRotation, PlayerSettings.defaultInterfaceOrientation);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToPortrait);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToLandscapeLeft);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToLandscapeRight);
        }

        [Test]
        public void InputSystemIsTheOnlyActiveInputHandler()
        {
            var player = new SerializedObject(ProjectSetup.LoadProjectSettings("ProjectSettings/ProjectSettings.asset"));
            Assert.AreEqual(ProjectSetup.InputSystemOnly, player.FindProperty("activeInputHandler").intValue);
        }

        [Test]
        public void ProMotionSupportIsOnSoTheDiagnosticRefreshSwitchCanLeaveSixtyHz()
        {
            // U1.7.3: without it Unity writes CADisableMinimumFrameDurationOnPhone=false and iPhone stays at 60 Hz.
            var player = new SerializedObject(ProjectSetup.LoadProjectSettings("ProjectSettings/ProjectSettings.asset"));
            Assert.IsTrue(player.FindProperty("appleEnableProMotion").boolValue);
        }

        [Test]
        public void ReleasePlayersReportFrameTimings()
        {
            // U2.0: FrameTimingManager returns nothing in a release player without this.
            Assert.IsTrue(PlayerSettings.enableFrameTimingStats);
        }

        [Test]
        public void UrpIsAssignedInGraphicsAndEveryQualityLevel()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(ProjectSetup.PipelineAssetPath);
            Assert.IsNotNull(pipeline, ProjectSetup.PipelineAssetPath);
            Assert.AreSame(pipeline, GraphicsSettings.defaultRenderPipeline);
            for (int i = 0; i < QualitySettings.count; i++)
            {
                Assert.AreSame(pipeline, QualitySettings.GetRenderPipelineAssetAt(i), $"quality level {i}");
            }
            Assert.IsFalse(pipeline.supportsHDR, "skeleton renders LDR");

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(ProjectSetup.RendererPath);
            Assert.IsNotNull(renderer, ProjectSetup.RendererPath);
            Assert.AreEqual(RenderingMode.Forward, renderer.renderingMode);
        }

        [Test]
        public void TextSerializationWithVisibleMetaFiles()
        {
            Assert.AreEqual(SerializationMode.ForceText, EditorSettings.serializationMode);
            Assert.AreEqual("Visible Meta Files", VersionControlSettings.mode);
        }

        [Test]
        public void BuildContainsOnlyTheBootstrapScene()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            Assert.AreEqual(1, scenes.Length);
            Assert.AreEqual(ProjectSetup.BootstrapScenePath, scenes[0].path);
            Assert.IsTrue(scenes[0].enabled);
        }

        [Test]
        public void ReleaseExportHasNoDevelopmentDebuggingOrProfilerFlags()
        {
            BuildPlayerOptions options = BuildIOS.CreateOptions("Builds/ios/xcode");
            Assert.AreEqual(BuildTarget.iOS, options.target);
            Assert.AreEqual(BuildOptions.None, options.options);
            CollectionAssert.AreEqual(new[] { ProjectSetup.BootstrapScenePath }, options.scenes);
        }

        [Test]
        public void TemplateLeftoversAreGone()
        {
            foreach (string path in new[]
                     {
                         "Assets/TutorialInfo", "Assets/Readme.asset", "Assets/Scenes", "Assets/Settings",
                         "Assets/InputSystem_Actions.inputactions",
                     })
            {
                Assert.IsFalse(AssetDatabase.IsValidFolder(path) || File.Exists(path), path);
            }
            Assert.IsFalse(EditorBuildSettings.TryGetConfigObject("com.unity.input.settings.actions", out Object _));
            Assert.IsFalse(Directory.EnumerateFiles("Assets", "*.cs", SearchOption.AllDirectories)
                .Any(f => !f.Replace('\\', '/').StartsWith(ProjectSetup.Root + "/")), "all scripts live under Assets/RoadsterRace");
        }
    }
}
