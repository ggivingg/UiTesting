using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Builds the reference scene as a player for a person to exercise interactively.</summary>
public static class UiNityInteractivePlaytestBuild
{
    public static void Build()
    {
        var output = ValueAfter(Environment.GetCommandLineArgs(), "--uinity-player-path");
        if (string.IsNullOrEmpty(output)) throw new ArgumentException("Pass --uinity-player-path <.app path>.");

        var scenes = EditorBuildSettings.scenes;
        if (scenes.Length == 0) throw new InvalidOperationException("No enabled reference scene is configured in Build Settings.");

        if (Array.Exists(Environment.GetCommandLineArgs(), argument => argument == "--uinity-disable-audio-diagnostic"))
            RemoveAudioSceneReferencesForDiagnostic();

        var runInBackground = PlayerSettings.runInBackground;
        BuildReport report;
        try
        {
            // Keep the playable reference responsive when launched by a background test runner.
            PlayerSettings.runInBackground = true;
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Array.ConvertAll(Array.FindAll(scenes, scene => scene.enabled), scene => scene.path),
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development
            });
        }
        finally { PlayerSettings.runInBackground = runInBackground; }

        Debug.Log("UINITY_INTERACTIVE_BUILD_RESULT=" + report.summary.result
                  + " errors=" + report.summary.totalErrors
                  + " warnings=" + report.summary.totalWarnings
                  + " output=" + output);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("uiNity interactive player build failed: " + report.summary.result);
    }

    private static void RemoveAudioSceneReferencesForDiagnostic()
    {
        var settings = UnityEngine.Object.FindAnyObjectByType<ReferenceSettingsAdapter>();
        if (settings != null)
        {
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("audioBackend").objectReferenceValue = null;
            serialized.FindProperty("audioSettingsConfiguration").objectReferenceValue = null;
            serialized.FindProperty("musicSource").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach (var source in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            source.Stop();
            source.clip = null;
            source.outputAudioMixerGroup = null;
        }
        var backend = UnityEngine.Object.FindAnyObjectByType<UiNity.AudioMixerSettingsBackend>();
        if (backend != null) UnityEngine.Object.DestroyImmediate(backend);
        var gameplay = UnityEngine.Object.FindAnyObjectByType<ReferenceGameplay>();
        if (gameplay != null)
        {
            var serialized = new SerializedObject(gameplay);
            serialized.FindProperty("effectsSource").objectReferenceValue = null;
            serialized.FindProperty("interactionClip").objectReferenceValue = null;
            serialized.FindProperty("collectibleClip").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }

    private static string ValueAfter(string[] args, string key)
    {
        for (var i = 0; i + 1 < args.Length; i++)
            if (args[i] == key) return args[i + 1];
        return null;
    }
}
