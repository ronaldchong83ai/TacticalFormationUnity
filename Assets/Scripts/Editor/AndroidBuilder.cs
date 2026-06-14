using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System;
using System.IO;

/// <summary>
/// CLI build script for Android APK export.
/// Usage (batch mode):
///   Unity.exe -batchmode -nographics -quit
///     -projectPath "path/to/project"
///     -executeMethod AndroidBuilder.Build
///     -buildOutput "path/to/output/TacticalFormation.apk"
///     -logFile build_android_latest.log
/// </summary>
public static class AndroidBuilder
{
    private const string DefaultOutput = "Builds/Android/TacticalFormation.apk";

    public static void Build()
    {
        string outputPath = GetArg("-buildOutput") ?? DefaultOutput;

        // Ensure output directory exists
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        // Collect scenes
        string[] scenes = GetScenesFromBuildSettings();
        if (scenes.Length == 0)
        {
            scenes = GetAllScenesInProject();
            Debug.Log($"[AndroidBuilder] No scenes in Build Settings; using {scenes.Length} scene(s).");
        }

        Debug.Log($"[AndroidBuilder] Building {scenes.Length} scene(s) → {outputPath}");

        // Configure Android player settings
        PlayerSettings.Android.minSdkVersion    = AndroidSdkVersions.AndroidApiLevel25;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;

        // Use APK output
        EditorUserBuildSettings.buildAppBundle = false;

        var buildOptions = new BuildPlayerOptions
        {
            scenes           = scenes,
            locationPathName = outputPath,
            target           = BuildTarget.Android,
            options          = BuildOptions.None,
        };

        BuildReport  report  = BuildPipeline.BuildPlayer(buildOptions);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[AndroidBuilder] ✅ Build succeeded in {summary.totalTime.TotalSeconds:0.0}s → '{outputPath}'");
        }
        else
        {
            Debug.LogError($"[AndroidBuilder] ❌ Build FAILED: {summary.result}  (errors: {summary.totalErrors})");
            EditorApplication.Exit(1);
        }
    }

    // ── helpers ──────────────────────────────────────────────────────────────

    private static string[] GetScenesFromBuildSettings()
    {
        var list = new System.Collections.Generic.List<string>();
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                list.Add(scene.path);
        }
        return list.ToArray();
    }

    private static string[] GetAllScenesInProject()
    {
        string[] guids = AssetDatabase.FindAssets("t:Scene");
        var list = new System.Collections.Generic.List<string>();
        foreach (string guid in guids)
            list.Add(AssetDatabase.GUIDToAssetPath(guid));
        return list.ToArray();
    }

    private static string GetArg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return null;
    }
}
