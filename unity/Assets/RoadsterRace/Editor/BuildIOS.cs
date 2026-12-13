using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RoadsterRace.EditorTools
{
    /// <summary>
    /// Batch-mode iOS export for U1.2 (ADR-0012 build proof). Exports the Xcode project only; signing never happens here.
    /// Unity -batchmode -nographics -quit -projectPath unity -buildTarget iOS
    ///   -executeMethod RoadsterRace.EditorTools.BuildIOS.Build -buildOutput Builds/ios/xcode -buildSummary Builds/ios/unity-build.json
    /// Exit codes: 0 success, 1 build failed, 2 Editor pin mismatch, 3 iOS module missing, 4 scene list wrong,
    /// 5 active target is not iOS (pass -buildTarget iOS), 6 unexpected exception.
    /// </summary>
    public static class BuildIOS
    {
        public const string DefaultOutput = "Builds/ios/xcode";
        public const string DefaultSummary = "Builds/ios/unity-build.json";
        public const string XcodeProjectName = "Unity-iPhone.xcodeproj";

        /// <summary>Release export of the enabled scenes: no development, debugging or profiler flags.</summary>
        public static BuildPlayerOptions CreateOptions(string outputPath)
        {
            return new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = outputPath,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.None,
            };
        }

        public static void Build()
        {
            int code;
            try
            {
                code = Run(GetArgument("-buildOutput") ?? DefaultOutput, GetArgument("-buildSummary") ?? DefaultSummary);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                code = 6;
            }
            EditorApplication.Exit(code);
        }

        private static int Run(string output, string summaryPath)
        {
            if (Application.unityVersion != ProjectSetup.PinnedEditorVersion)
            {
                Debug.LogError($"[BuildIOS] Editor {Application.unityVersion} != pin {ProjectSetup.PinnedEditorVersion}.");
                return 2;
            }
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            {
                Debug.LogError("[BuildIOS] iOS Build Support is not installed for this Editor.");
                return 3;
            }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            {
                Debug.LogError("[BuildIOS] Active build target is not iOS; start the Editor with -buildTarget iOS.");
                return 5;
            }

            BuildPlayerOptions options = CreateOptions(Path.GetFullPath(output));
            if (options.scenes.Length != 1 || options.scenes[0] != ProjectSetup.BootstrapScenePath)
            {
                Debug.LogError($"[BuildIOS] Expected only {ProjectSetup.BootstrapScenePath}; got [{string.Join(", ", options.scenes)}].");
                return 4;
            }

            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;
            EditorUserBuildSettings.buildWithDeepProfilingSupport = false;

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            bool xcodeProject = Directory.Exists(Path.Combine(options.locationPathName, XcodeProjectName));
            WriteSummary(summaryPath, summary, xcodeProject);

            bool ok = summary.result == BuildResult.Succeeded && summary.totalErrors == 0 && xcodeProject;
            Debug.Log($"[BuildIOS] result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings} "
                + $"xcodeProject={xcodeProject} output={options.locationPathName}");
            return ok ? 0 : 1;
        }

        private static void WriteSummary(string path, BuildSummary summary, bool xcodeProject)
        {
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            var json = new StringBuilder();
            json.Append("{\n");
            Field(json, "unityVersion", Application.unityVersion);
            Field(json, "platform", summary.platform.ToString());
            Field(json, "result", summary.result.ToString());
            Field(json, "totalErrors", summary.totalErrors);
            Field(json, "totalWarnings", summary.totalWarnings);
            Field(json, "totalSizeBytes", (long)summary.totalSize);
            Field(json, "totalTimeSeconds", Math.Round(summary.totalTime.TotalSeconds, 1));
            Field(json, "options", summary.options.ToString());
            Field(json, "bundleIdentifier", PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS));
            Field(json, "minimumIOSVersion", PlayerSettings.iOS.targetOSVersionString);
            json.Append("  \"xcodeProject\": ").Append(xcodeProject ? "true" : "false").Append('\n');
            json.Append("}\n");
            File.WriteAllText(full, json.ToString());
        }

        private static void Field(StringBuilder json, string name, string value)
        {
            string escaped = value.Replace("\\", "\\\\").Replace("\"", "\\\"");
            json.Append("  \"").Append(name).Append("\": \"").Append(escaped).Append("\",\n");
        }

        private static void Field(StringBuilder json, string name, long value)
        {
            json.Append("  \"").Append(name).Append("\": ").Append(value.ToString(CultureInfo.InvariantCulture)).Append(",\n");
        }

        private static void Field(StringBuilder json, string name, double value)
        {
            json.Append("  \"").Append(name).Append("\": ").Append(value.ToString(CultureInfo.InvariantCulture)).Append(",\n");
        }

        private static string GetArgument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
