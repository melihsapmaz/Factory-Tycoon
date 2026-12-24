using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FactoryTycoon.Editor
{
    /// <summary>
    /// One-click &amp; scriptable Windows x64 (.exe) standalone build pipeline for Factory Tycoon (KARO GAMES).
    /// </summary>
    public static class BuildWindowsPlayer
    {
        public const string GameplayScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        public const string DefaultOutputExePath = "Builds/Windows/FactoryTycoon.exe";

        [MenuItem("Factory Tycoon/Build Windows x64 (.exe)")]
        public static void BuildFromMenu()
        {
            string summary = BuildWindows64Release();
            Debug.Log($"[FactoryTycoon Build] {summary}");
        }

        public static string BuildWindows64Release(string outputExeRelativePath = DefaultOutputExePath)
        {
            // Configure PlayerSettings cleanly
            PlayerSettings.companyName = "KARO GAMES";
            PlayerSettings.productName = "Factory Tycoon";
            PlayerSettings.bundleVersion = "0.5.0";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            // Ensure Gameplay.unity is registered as the active build scene
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(GameplayScenePath, true)
            };

            string fullExePath = Path.GetFullPath(outputExeRelativePath);
            string outDir = Path.GetDirectoryName(fullExePath);
            if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
            {
                Directory.CreateDirectory(outDir);
            }

            var options = new BuildPlayerOptions
            {
                scenes = new[] { GameplayScenePath },
                locationPathName = fullExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"Windows x64 build failed: {summary.result} (errors={summary.totalErrors}, warnings={summary.totalWarnings})");
            }

            double mb = summary.totalSize / (1024.0 * 1024.0);
            return $"SUCCEEDED | Path={fullExePath} | Size={mb:0.1} MB | Time={summary.totalTime.TotalSeconds:0.1}s | Warnings={summary.totalWarnings}";
        }
    }
}
