using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UiNity.Editor
{
    public static class UinityGenerate
    {
        public static void GenerateFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            string config = null;
            string output = null;
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-uinityConfig") config = args[i + 1];
                if (args[i] == "-uinityOutput") output = args[i + 1];
            }
            if (string.IsNullOrEmpty(config) || string.IsNullOrEmpty(output))
            {
                UnityEngine.Debug.LogError("Required: -uinityConfig <file> -uinityOutput <directory>");
                EditorApplication.Exit(2);
                return;
            }
            var projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            var packageRoot = Path.GetFullPath(Path.Combine(projectRoot, "Packages/com.uinity"));
            var tool = Path.GetFullPath(Path.Combine(packageRoot, "Editor/uinity_generate.py"));
            var start = new ProcessStartInfo("python3")
            {
                Arguments = $"\"{tool}\" --config \"{config}\" --output \"{output}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (var process = Process.Start(start))
            {
                var stdout = process.StandardOutput.ReadToEnd();
                var stderr = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (!string.IsNullOrWhiteSpace(stdout)) UnityEngine.Debug.Log(stdout);
                if (process.ExitCode != 0) UnityEngine.Debug.LogError(stderr);
                var generatorExitCode = process.ExitCode;
                if (generatorExitCode == 0)
                {
                    var artTool = Path.GetFullPath(Path.Combine(packageRoot, "Editor/uinity_art.py"));
                    var artStart = new ProcessStartInfo("python3")
                    {
                        Arguments = $"\"{artTool}\" --manifest \"{Path.Combine(packageRoot, "Editor/art/ui-art-manifest.json")}\" --assets \"{Path.Combine(projectRoot, "Assets/UiNityArt")}\" --report \"{Path.Combine(projectRoot, "Assets/UiNityArt/asset-inventory.json")}\" --contact-sheet \"{Path.Combine(projectRoot, "Assets/UiNityArt/contact-sheet.html")}\" --generate --reports",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    };
                    using (var artProcess = Process.Start(artStart))
                    {
                        var artOutput = artProcess.StandardOutput.ReadToEnd();
                        var artError = artProcess.StandardError.ReadToEnd();
                        artProcess.WaitForExit();
                        if (!string.IsNullOrWhiteSpace(artOutput)) UnityEngine.Debug.Log(artOutput);
                        if (artProcess.ExitCode != 0) UnityEngine.Debug.LogError(artError);
                        generatorExitCode = artProcess.ExitCode;
                    }
                }
                AssetDatabase.Refresh();
                EditorApplication.Exit(generatorExitCode);
            }
        }
    }
}
