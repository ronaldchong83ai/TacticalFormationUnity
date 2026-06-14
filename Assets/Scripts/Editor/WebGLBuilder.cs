using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System;
using System.IO;

/// <summary>
/// CLI build script for WebGL export.
/// Usage (batch mode):
///   Unity.exe -batchmode -nographics -quit
///     -projectPath "path/to/project"
///     -executeMethod WebGLBuilder.Build
///     -buildOutput "path/to/output"
///     -logFile -
/// </summary>
public static class WebGLBuilder
{
    private const string DefaultOutput = "Builds/WebGL";

    public static void Build()
    {
        string outputPath = GetArg("-buildOutput") ?? DefaultOutput;

        // Ensure output directory exists
        Directory.CreateDirectory(outputPath);

        // Collect all scenes from Build Settings, or fall back to all scenes in the project
        string[] scenes = GetScenesFromBuildSettings();
        if (scenes.Length == 0)
        {
            scenes = GetAllScenesInProject();
            if (scenes.Length == 0) {
                // Create an empty scene so the build doesn't fail
                string dummyScenePath = "Assets/Scenes/Main.unity";
                System.IO.Directory.CreateDirectory("Assets/Scenes");
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects, UnityEditor.SceneManagement.NewSceneMode.Single), dummyScenePath);
                scenes = new string[] { dummyScenePath };
            }
            Debug.Log($"[WebGLBuilder] No scenes in Build Settings; using {scenes.Length} scene(s).");
        }

        Debug.Log($"[WebGLBuilder] Building {scenes.Length} scene(s) → {outputPath}");

        bool isDevBuild = GetArg("-devBuild") != null;

        var buildOptions = new BuildPlayerOptions
        {
            scenes       = scenes,
            locationPathName = outputPath,
            target       = BuildTarget.WebGL,
            options      = isDevBuild ? BuildOptions.Development : BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[WebGLBuilder] ✅ Build succeeded in {summary.totalTime.TotalSeconds:0.0}s at '{outputPath}'");
            
            // Calculate total size of build files (.data, .framework.js, .wasm, with or without .gz or .br)
            long totalSizeInBytes = 0;
            string buildPath = Path.Combine(outputPath, "Build");
            if (Directory.Exists(buildPath))
            {
                foreach (string file in Directory.GetFiles(buildPath))
                {
                    string name = Path.GetFileName(file);
                    if (name.Contains(".data") || name.Contains(".framework.js") || name.Contains(".wasm"))
                    {
                        totalSizeInBytes += new FileInfo(file).Length;
                    }
                }
            }
            Debug.Log($"[WebGLBuilder] Total binary size calculated: {totalSizeInBytes} bytes");

            // Post-build: Make canvas full screen in index.html and prevent any layout offsets
            string indexPath = Path.Combine(outputPath, "index.html");
            if (File.Exists(indexPath))
            {
                string html = File.ReadAllText(indexPath);
                
                // Inject full-screen CSS overrides right before </head> to override style.css defaults
                string styleOverrides = 
                    "  <style>\n" +
                    "    html, body {\n" +
                    "      width: 100% !important;\n" +
                    "      height: 100% !important;\n" +
                    "      margin: 0 !important;\n" +
                    "      padding: 0 !important;\n" +
                    "      overflow: hidden !important;\n" +
                    "      background: #1F1F20 !important;\n" +
                    "    }\n" +
                    "    #unity-container {\n" +
                    "      width: 100% !important;\n" +
                    "      height: 100% !important;\n" +
                    "      position: absolute !important;\n" +
                    "      left: 0 !important;\n" +
                    "      top: 0 !important;\n" +
                    "      transform: none !important;\n" +
                    "    }\n" +
                    "    #unity-canvas {\n" +
                    "      width: 100% !important;\n" +
                    "      height: 100% !important;\n" +
                    "      display: block !important;\n" +
                    "    }\n" +
                    "    #unity-footer {\n" +
                    "      display: none !important;\n" +
                    "    }\n" +
                    "    #orientation-warning {\n" +
                    "      display: none;\n" +
                    "      position: fixed;\n" +
                    "      top: 0; left: 0; width: 100%; height: 100%;\n" +
                    "      background: #0d0620 !important;\n" +
                    "      color: #ffd700 !important;\n" +
                    "      font-family: sans-serif !important;\n" +
                    "      font-size: 20px !important;\n" +
                    "      font-weight: bold !important;\n" +
                    "      text-align: center !important;\n" +
                    "      z-index: 999999 !important;\n" +
                    "      align-items: center !important;\n" +
                    "      justify-content: center !important;\n" +
                    "      flex-direction: column !important;\n" +
                    "      padding: 20px !important;\n" +
                    "      box-sizing: border-box !important;\n" +
                    "    }\n" +
                    "    @media screen and (orientation: portrait) {\n" +
                    "      .mobile-device #orientation-warning {\n" +
                    "        display: flex !important;\n" +
                    "      }\n" +
                    "      .mobile-device #unity-container {\n" +
                    "        display: none !important;\n" +
                    "      }\n" +
                    "    }\n" +
                    "  </style>\n" +
                    "</head>";
                
                html = html.Replace("</head>", styleOverrides);
                
                // Inject orientation warning HTML overlay right after <body>
                html = html.Replace("  <body>", "  <body>\n    <div id=\"orientation-warning\">\n      <div style=\"font-size: 50px; margin-bottom: 15px;\">🔄</div>\n      <div>Please rotate your device to landscape mode to play!</div>\n    </div>");

                // Inject loading progress label inside loading bar
                html = html.Replace(
                    "        <div id=\"unity-logo\"></div>",
                    "        <div id=\"unity-logo\"></div>\n        <div id=\"unity-loading-text\" style=\"color: #a5a5b5; font-family: sans-serif; font-size: 14px; text-align: center; margin-bottom: 10px;\">Downloading... (0%)</div>"
                );

                // Inject TOTAL_BUILD_SIZE_BYTES variable and mobile-device body class
                html = html.Replace(
                    "      var canvas = document.querySelector(\"#unity-canvas\");",
                    "      var TOTAL_BUILD_SIZE_BYTES = " + totalSizeInBytes + ";\n      if (/iPhone|iPad|iPod|Android/i.test(navigator.userAgent) || (navigator.maxTouchPoints > 0 && /Macintosh/i.test(navigator.userAgent))) {\n        document.body.classList.add(\"mobile-device\");\n      }\n      var canvas = document.querySelector(\"#unity-canvas\");"
                );

                // Update progress callback logic in JavaScript
                html = html.Replace(
                    "createUnityInstance(canvas, config, (progress) => {",
                    "createUnityInstance(canvas, config, (progress) => {\n          var totalKB = Math.round(TOTAL_BUILD_SIZE_BYTES / 1024);\n          var loadedKB = Math.round(TOTAL_BUILD_SIZE_BYTES * progress / 1024);\n          var percent = Math.round(progress * 100);\n          var progressText = document.querySelector(\"#unity-loading-text\");\n          if (progressText) {\n            progressText.innerText = \"Downloading... (\" + loadedKB + \" / \" + totalKB + \" KB) \" + percent + \"%\";\n          }"
                );

                // Clean up the default desktop script overrides
                html = html.Replace("canvas.style.width = \"960px\";", "canvas.style.width = \"100%\";");
                html = html.Replace("canvas.style.height = \"600px\";", "canvas.style.height = \"100%\";");
                html = html.Replace("canvas.style.width = \"100vw\";", "canvas.style.width = \"100%\";");
                html = html.Replace("canvas.style.height = \"100vh\";", "canvas.style.height = \"100%\";");
                
                File.WriteAllText(indexPath, html);
                Debug.Log("[WebGLBuilder] Modified index.html with CSS overrides, loading progress text, and orientation warning.");
            }
        }
        else
        {
            Debug.LogError($"[WebGLBuilder] ❌ Build FAILED: {summary.result}  (errors: {summary.totalErrors})");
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

    /// <summary>Reads a named argument from the command line, e.g. -buildOutput "path"</summary>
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
