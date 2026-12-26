using System;
using System.IO;
using RoadsterRace.Runtime;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RoadsterRace.EditorTools
{
    /// <summary>
    /// Applies the ADR-0012 U1 baseline to the project and prunes the Universal 3D template. Idempotent.
    /// Batch use: Unity -batchmode -quit -projectPath unity -executeMethod RoadsterRace.EditorTools.ProjectSetup.Apply
    /// The EditMode tests check every value set here.
    /// </summary>
    public static class ProjectSetup
    {
        public const string PinnedEditorVersion = "6000.3.30f1";
        public const string BundleId = "com.albertgil.roadsterrace.u1";
        public const string ProductName = "Roadster Race U1";
        public const string CompanyName = "Albert Gil";
        public const string MinimumIOSVersion = "26.0";

        public const string Root = "Assets/RoadsterRace";
        public const string SettingsFolder = Root + "/Settings";
        public const string PipelineAssetPath = SettingsFolder + "/RoadsterRace_URP.asset";
        public const string RendererPath = SettingsFolder + "/RoadsterRace_Renderer.asset";
        public const string GlobalSettingsPath = SettingsFolder + "/UniversalRenderPipelineGlobalSettings.asset";
        public const string DefaultVolumeProfilePath = SettingsFolder + "/DefaultVolumeProfile.asset";
        public const string BootstrapScenePath = Root + "/Scenes/Bootstrap.unity";
        public const string AppIconPath = Root + "/Art/UI/AppIcon.png";

        /// <summary>Active input handling: 0 = Input Manager (old), 1 = Input System (new), 2 = both.</summary>
        public const int InputSystemOnly = 1;

        /// <summary>PlayerSettings iOS architecture value for ARM64.</summary>
        public const int IOSArm64 = 1;

        private const string InputActionsConfigKey = "com.unity.input.settings.actions";

        public static void Apply()
        {
            if (Application.unityVersion != PinnedEditorVersion)
            {
                throw new InvalidOperationException(
                    $"Editor {Application.unityVersion} does not match the ADR-0012 pin {PinnedEditorVersion}.");
            }

            EnsureFolder(Root, "Scenes");
            EnsureFolder(Root, "Settings");
            EnsureFolder(Root, "Art");

            Move("Assets/Settings/Mobile_RPAsset.asset", PipelineAssetPath);
            Move("Assets/Settings/Mobile_Renderer.asset", RendererPath);
            Move("Assets/Settings/UniversalRenderPipelineGlobalSettings.asset", GlobalSettingsPath);
            Move("Assets/Settings/DefaultVolumeProfile.asset", DefaultVolumeProfilePath);

            EditorBuildSettings.RemoveConfigObject(InputActionsConfigKey);
            foreach (string path in new[]
                     {
                         "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/PC_Renderer.asset",
                         "Assets/Settings/SampleSceneProfile.asset", "Assets/Settings",
                         "Assets/Scenes/SampleScene.unity", "Assets/Scenes", "Assets/TutorialInfo",
                         "Assets/Readme.asset", "Assets/InputSystem_Actions.inputactions",
                     })
            {
                if (AssetDatabase.IsValidFolder(path) || File.Exists(path))
                {
                    if (!AssetDatabase.DeleteAsset(path))
                    {
                        throw new InvalidOperationException($"Could not delete {path}.");
                    }
                }
            }

            UniversalRenderPipelineAsset pipeline = ConfigurePipeline();
            ConfigurePlayer();
            ConfigureEditor();
            CreateBootstrapScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootstrapScenePath, true) };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ProjectSetup] ADR-0012 baseline applied; pipeline {AssetDatabase.GetAssetPath(pipeline)}.");
        }

        private static UniversalRenderPipelineAsset ConfigurePipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (pipeline == null || renderer == null)
            {
                throw new InvalidOperationException("URP pipeline asset or renderer data is missing.");
            }

            // LDR, no post effects and no scene volume profile for the skeleton. U1.5 tunes the rest.
            pipeline.supportsHDR = false;
            var pipelineObject = new SerializedObject(pipeline);
            SerializedProperty volumeProfile = pipelineObject.FindProperty("m_VolumeProfile");
            if (volumeProfile != null)
            {
                volumeProfile.objectReferenceValue = null;
            }
            pipelineObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            renderer.renderingMode = RenderingMode.Forward;
            EditorUtility.SetDirty(renderer);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);
            return pipeline;
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.colorSpace = ColorSpace.Linear;
            // The default icon of every platform; Unity makes each iOS size from it.
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath) }, IconKind.Any);

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(NamedBuildTarget.iOS, IOSArm64);
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.iOS, ApiCompatibilityLevel.NET_Standard);

            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.targetOSVersionString = MinimumIOSVersion;
            PlayerSettings.iOS.appleEnableAutomaticSigning = false;
            PlayerSettings.iOS.appleDeveloperTeamID = string.Empty;
            PlayerSettings.iOS.iOSManualProvisioningProfileID = string.Empty;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.useAnimatedAutorotation = true;
            // U2.0: release players report CPU and GPU frame times only with Frame Timing Stats on.
            PlayerSettings.enableFrameTimingStats = true;

            var player = new SerializedObject(LoadProjectSettings("ProjectSettings/ProjectSettings.asset"));
            player.FindProperty("activeInputHandler").intValue = InputSystemOnly;
            // U1.7.3: without ProMotion support Unity writes CADisableMinimumFrameDurationOnPhone=false and iPhone stays at 60 Hz
            // whatever the target. The default target is still 60 (BootstrapInfo.Awake); only the diagnostic Rate switch asks for more.
            player.FindProperty("appleEnableProMotion").boolValue = true;
            player.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureEditor()
        {
            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";
        }

        private static void CreateBootstrapScene()
        {
            if (File.Exists(BootstrapScenePath))
            {
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 14f, -18f), Quaternion.Euler(38f, 0f, 0f));
            var camera = cameraObject.AddComponent<Camera>();
            camera.allowHDR = false;
            cameraObject.AddComponent<AudioListener>();
            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = false;
            cameraData.antialiasing = AntialiasingMode.None;

            var lightObject = new GameObject("Directional Light");
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(4f, 1f, 4f);

            new GameObject("Bootstrap").AddComponent<BootstrapInfo>();

            if (!EditorSceneManager.SaveScene(scene, BootstrapScenePath))
            {
                throw new InvalidOperationException($"Could not save {BootstrapScenePath}.");
            }
        }

        public static UnityEngine.Object LoadProjectSettings(string path)
        {
            UnityEngine.Object[] objects = AssetDatabase.LoadAllAssetsAtPath(path);
            if (objects == null || objects.Length == 0)
            {
                throw new InvalidOperationException($"Could not load {path}.");
            }
            return objects[0];
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static void Move(string from, string to)
        {
            if (!File.Exists(from))
            {
                return;
            }
            string error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error))
            {
                throw new InvalidOperationException($"Could not move {from} to {to}: {error}");
            }
        }
    }
}
