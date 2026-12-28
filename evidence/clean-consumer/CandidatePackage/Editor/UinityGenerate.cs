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
                AssetDatabase.Refresh();
                EditorApplication.Exit(process.ExitCode);
            }
        }
    }
}
