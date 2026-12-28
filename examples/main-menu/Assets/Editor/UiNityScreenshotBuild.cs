using System.IO;
using UiNity;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Builds a temporary player with the screenshot harness, leaving the reference scene intact.</summary>
public static class UiNityScreenshotBuild
{
    public static void Build()
    {
        const string referenceScene = "Assets/Scenes/MainMenu.unity";
        var scene = EditorSceneManager.OpenScene(referenceScene);
        var controller = Object.FindAnyObjectByType<MainMenuController>();
        if (controller == null) throw new System.Exception("Reference scene has no MainMenuController.");
        var settingsAdapter = Object.FindAnyObjectByType<ReferenceSettingsAdapter>();
        if (settingsAdapter != null)
        {
            var settings = new SerializedObject(settingsAdapter);
            settings.FindProperty("storageNamespace").stringValue = "uinity.screenshot.settings";
            settings.ApplyModifiedProperties();
        }
        controller.gameObject.AddComponent<UiNityScreenshotCapture>();
        if (!EditorSceneManager.SaveScene(scene)) throw new System.Exception("Could not save the screenshot harness into the temporary reference scene.");
        var output = ValueAfter(System.Environment.GetCommandLineArgs(), "--uinity-player-path")
                     ?? "/private/tmp/uinity-render-player/uiNity.app";
        var runInBackground = PlayerSettings.runInBackground;
        var showSplashScreen = PlayerSettings.SplashScreen.show;
        BuildReport report;
        try
        {
            // Batch screenshot players run without taking the foreground window. Keep the
            // runtime loop active so UI Toolkit can lay out and render the capture states.
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { referenceScene },
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development
            });
        }
        finally
        {
            PlayerSettings.runInBackground = runInBackground;
            PlayerSettings.SplashScreen.show = showSplashScreen;
        }

        Debug.Log("UINITY_BUILD_RESULT=" + report.summary.result + " errors=" + report.summary.totalErrors + " warnings=" + report.summary.totalWarnings + " output=" + output);
        if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("uiNity capture player build failed: " + report.summary.result);
    }

    private static string ValueAfter(string[] args, string key)
    {
        for (var i = 0; i + 1 < args.Length; i++) if (args[i] == key) return args[i + 1];
        return null;
    }
}
