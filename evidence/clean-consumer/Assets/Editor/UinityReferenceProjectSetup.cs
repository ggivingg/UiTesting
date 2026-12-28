using System.IO;
using UiNity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Audio;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

public static class UinityReferenceProjectSetup
{
    public static void LogAssetIdentifiers()
    {
        LogAsset("runtime script", AssetDatabase.LoadAssetAtPath<MonoScript>("Packages/com.uinity/Runtime/MainMenuController.cs"));
        LogAsset("generated main menu", AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/MainMenu.uxml"));
        LogAsset("settings", AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Packages/com.uinity/Runtime/Settings.uxml"));
        LogAsset("gameplay", AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Packages/com.uinity/Runtime/Gameplay.uxml"));
        LogAsset("save screen", AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/SaveGame.uxml"));
        LogAsset("panel", AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/Uinity/ReferencePanelSettings.asset"));
    }

    private static void LogAsset(string label, UnityEngine.Object asset)
    {
        if (asset == null)
        {
            Debug.LogError("uiNity asset missing: " + label);
            return;
        }
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out var guid, out long fileId);
        Debug.Log($"uiNity asset {label}: path={AssetDatabase.GetAssetPath(asset)} guid={guid} fileId={fileId}");
    }

    public static void CreateReferenceScene()
    {
        const string scenePath = "Assets/Scenes/MainMenu.unity";
        const string panelPath = "Assets/Uinity/ReferencePanelSettings.asset";
        const string mixerPath = "Assets/Audio/ReferenceAudio.mixer";
        if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
        var mixer = ReferenceAudioMixerSetup.EnsureMixer(mixerPath);
        var musicGroups = mixer.FindMatchingGroups("Music");
        var sfxGroups = mixer.FindMatchingGroups("SFX");
        var musicClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/ReferenceLoop.wav");
        var interactionClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Interaction.wav");
        var collectibleClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Collectible.wav");
        var audioConfiguration = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Uinity/Generated/audio-settings-config.json");
        if (musicGroups.Length == 0 || sfxGroups.Length == 0 || musicClip == null || interactionClip == null
            || collectibleClip == null || audioConfiguration == null)
            throw new FileNotFoundException("Generate the Audio Settings config and import the reference audio and AudioMixer assets before scene setup.");
        if (panel == null)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 800);
            AssetDatabase.CreateAsset(panel, panelPath);
        }
        panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Packages/com.uinity/Runtime/DefaultRuntimeTheme.tss");

        var generated = "Assets/Uinity/Generated/MainMenu.uxml";
        var main = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(generated);
        var package = "Packages/com.uinity/Runtime/";
        var settings = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/Settings.uxml");
        var gameplay = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(package + "Gameplay.uxml");
        var pause = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/PauseMenu.uxml");
        var save = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/SaveGame.uxml");
        var load = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/LoadGame.uxml");
        var saveSlot = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/SaveSlot.uxml");
        var overwrite = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/OverwriteConfirmation.uxml");
        var hud = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/GameplayHud.uxml");
        if (main == null || settings == null || gameplay == null || pause == null
            || save == null || load == null || saveSlot == null || overwrite == null || hud == null)
            throw new FileNotFoundException("Generate MainMenu/PauseMenu/Save/Load/Settings UI Toolkit assets and verify package Gameplay assets before scene setup.");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cameraObject = new GameObject("Reference Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        var camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 5f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.09f, 0.11f, 0.16f);
        var lightObject = new GameObject("Reference Light");
        lightObject.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
        lightObject.AddComponent<Light>().type = LightType.Directional;
        var inputConfigurationObject = new GameObject("UI Panel Input Configuration");
        var inputConfiguration = inputConfigurationObject.AddComponent<PanelInputConfiguration>();
        inputConfiguration.panelInputRedirection = PanelInputConfiguration.PanelInputRedirection.Always;
        inputConfiguration.autoCreatePanelComponents = true;
        var eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        eventSystemObject.AddComponent<InputSystemUIInputModule>();
        var root = new GameObject("uiNity Main Menu");
        root.SetActive(false);
        var document = root.AddComponent<UIDocument>();
        document.panelSettings = panel;
        document.visualTreeAsset = main;
        root.AddComponent<ReferenceActions>();
        var gameplayObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        gameplayObject.name = "Reference movable object";
        gameplayObject.transform.SetParent(root.transform, false);
        gameplayObject.transform.position = new Vector3(3f, 0f, 0f);
        gameplayObject.GetComponent<Renderer>().material.color = new Color(0.84f, 0.61f, 0.38f);
        Transform PlaceMarker(string markerName, Vector3 position, Color color, PrimitiveType shape = PrimitiveType.Cylinder)
        {
            var marker = GameObject.CreatePrimitive(shape);
            marker.name = markerName;
            marker.transform.position = position;
            marker.transform.localScale = shape == PrimitiveType.Cube ? Vector3.one * 0.65f : new Vector3(1.2f, 0.08f, 1.2f);
            marker.GetComponent<Renderer>().material.color = color;
            var collider = marker.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            return marker.transform;
        }
        var collectible = PlaceMarker("Collectible", new Vector3(-3f, 1.4f, 0f), new Color(0.98f, 0.75f, 0.3f), PrimitiveType.Sphere);
        var hazard = PlaceMarker("Hazard", new Vector3(-1f, -1.4f, 0f), new Color(0.83f, 0.34f, 0.32f));
        var recovery = PlaceMarker("Recovery", new Vector3(1.5f, -1.4f, 0f), new Color(0.3f, 0.72f, 0.58f));
        var beacon = PlaceMarker("Beacon", new Vector3(3f, 1.4f, 0f), new Color(0.42f, 0.65f, 0.9f));
        var debugGrid = new GameObject("Reference debug grid");
        debugGrid.transform.position = new Vector3(0f, 0f, 0.12f);
        for (var x = -4; x <= 4; x++)
        {
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = "Vertical guide"; line.transform.SetParent(debugGrid.transform, false);
            line.transform.localPosition = new Vector3(x, 0f, 0f); line.transform.localScale = new Vector3(0.025f, 5.8f, 0.02f);
            line.GetComponent<Renderer>().material.color = new Color(0.48f, 0.58f, 0.68f, 0.35f);
            UnityEngine.Object.DestroyImmediate(line.GetComponent<Collider>());
        }
        for (var y = -2; y <= 2; y++)
        {
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = "Horizontal guide"; line.transform.SetParent(debugGrid.transform, false);
            line.transform.localPosition = new Vector3(0f, y, 0f); line.transform.localScale = new Vector3(9.7f, 0.025f, 0.02f);
            line.GetComponent<Renderer>().material.color = new Color(0.48f, 0.58f, 0.68f, 0.35f);
            UnityEngine.Object.DestroyImmediate(line.GetComponent<Collider>());
        }
        debugGrid.SetActive(false);
        var pauseAdapter = root.AddComponent<ReferenceGameplay>();
        var gameplaySerialized = new SerializedObject(pauseAdapter);
        gameplaySerialized.FindProperty("movable").objectReferenceValue = gameplayObject.transform;
        gameplaySerialized.FindProperty("collectible").objectReferenceValue = collectible;
        gameplaySerialized.FindProperty("hazard").objectReferenceValue = hazard;
        gameplaySerialized.FindProperty("recovery").objectReferenceValue = recovery;
        gameplaySerialized.FindProperty("beacon").objectReferenceValue = beacon;
        var musicSource = root.AddComponent<AudioSource>();
        musicSource.clip = musicClip;
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;
        musicSource.outputAudioMixerGroup = musicGroups[0];
        var effectsSource = root.AddComponent<AudioSource>();
        effectsSource.playOnAwake = false;
        effectsSource.spatialBlend = 0f;
        effectsSource.outputAudioMixerGroup = sfxGroups[0];
        gameplaySerialized.FindProperty("effectsSource").objectReferenceValue = effectsSource;
        gameplaySerialized.FindProperty("interactionClip").objectReferenceValue = interactionClip;
        gameplaySerialized.FindProperty("collectibleClip").objectReferenceValue = collectibleClip;
        gameplaySerialized.ApplyModifiedProperties();
        var stage = GameObject.CreatePrimitive(PrimitiveType.Cube);
        stage.name = "Reference arena floor";
        stage.transform.position = new Vector3(0f, 0f, 1f);
        stage.transform.localScale = new Vector3(10f, 6f, 0.4f);
        stage.GetComponent<Renderer>().material.color = new Color(0.16f, 0.20f, 0.25f);
        UnityEngine.Object.DestroyImmediate(stage.GetComponent<Collider>());
        stage.transform.SetParent(root.transform, true);
        gameplayObject.transform.SetParent(null, true);
        collectible.SetParent(null, true); hazard.SetParent(null, true); recovery.SetParent(null, true); beacon.SetParent(null, true);
        var saveAdapter = root.AddComponent<ReferenceSaveAdapter>();
        var saveSerialized = new SerializedObject(saveAdapter);
        saveSerialized.FindProperty("gameplay").objectReferenceValue = pauseAdapter;
        saveSerialized.ApplyModifiedProperties();
        var settingsAdapter = root.AddComponent<ReferenceSettingsAdapter>();
        var settingsSerialized = new SerializedObject(settingsAdapter);
        settingsSerialized.FindProperty("gameplay").objectReferenceValue = pauseAdapter;
        settingsSerialized.FindProperty("debugGrid").objectReferenceValue = debugGrid;
        settingsSerialized.FindProperty("audioBackend").objectReferenceValue = root.AddComponent<AudioMixerSettingsBackend>();
        settingsSerialized.FindProperty("audioSettingsConfiguration").objectReferenceValue = audioConfiguration;
        settingsSerialized.FindProperty("musicSource").objectReferenceValue = musicSource;
        settingsSerialized.ApplyModifiedProperties();
        var audioBackend = new SerializedObject(root.GetComponent<AudioMixerSettingsBackend>());
        audioBackend.FindProperty("mixer").objectReferenceValue = mixer;
        audioBackend.ApplyModifiedProperties();
        var controller = root.AddComponent<MainMenuController>();
        var serialized = new SerializedObject(controller);
        serialized.Update();
        serialized.FindProperty("document").objectReferenceValue = document;
        serialized.FindProperty("actionProvider").objectReferenceValue = root.GetComponent<ReferenceActions>();
        serialized.FindProperty("mainMenuScreen").objectReferenceValue = main;
        serialized.FindProperty("settingsScreen").objectReferenceValue = settings;
        serialized.FindProperty("gameplayScreen").objectReferenceValue = gameplay;
        serialized.FindProperty("pauseScreen").objectReferenceValue = pause;
        serialized.FindProperty("gameplayPauseProvider").objectReferenceValue = pauseAdapter;
        serialized.FindProperty("gameSaveProvider").objectReferenceValue = saveAdapter;
        serialized.FindProperty("saveGameScreen").objectReferenceValue = save;
        serialized.FindProperty("loadGameScreen").objectReferenceValue = load;
        serialized.FindProperty("saveSlotTemplate").objectReferenceValue = saveSlot;
        serialized.FindProperty("overwriteConfirmation").objectReferenceValue = overwrite;
        serialized.FindProperty("gameplayHudScreen").objectReferenceValue = hud;
        serialized.FindProperty("gameplayHudProvider").objectReferenceValue = pauseAdapter;
        serialized.FindProperty("settingsProvider").objectReferenceValue = settingsAdapter;
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(document);
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(pauseAdapter);
        EditorUtility.SetDirty(saveAdapter);
        EditorUtility.SetDirty(settingsAdapter);
        root.SetActive(true);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, scenePath);
        var gameplayScript = MonoScript.FromMonoBehaviour(pauseAdapter);
        var gameplayGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(gameplayScript));
        var sceneYaml = File.ReadAllText(scenePath);
        var controllerMarker = "  m_EditorClassIdentifier: UiNity.Runtime::UiNity.MainMenuController";
        var controllerIndex = sceneYaml.IndexOf(controllerMarker, System.StringComparison.Ordinal);
        if (controllerIndex < 0) throw new System.InvalidOperationException("Could not find main menu controller in scene YAML.");
        var controllerScriptLineStart = sceneYaml.LastIndexOf("  m_Script:", controllerIndex, System.StringComparison.Ordinal);
        var controllerScriptLineEnd = sceneYaml.IndexOf('\n', controllerScriptLineStart);
        var controllerScript = MonoScript.FromMonoBehaviour(controller);
        var controllerGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(controllerScript));
        var controllerFileId = 11500000L;
        sceneYaml = sceneYaml.Substring(0, controllerScriptLineStart) +
                    $"  m_Script: {{fileID: {controllerFileId}, guid: {controllerGuid}, type: 3}}" +
                    sceneYaml.Substring(controllerScriptLineEnd);
        var adapterMarker = "  m_EditorClassIdentifier: Assembly-CSharp::ReferenceGameplay";
        var adapterIndex = sceneYaml.IndexOf(adapterMarker, System.StringComparison.Ordinal);
        if (adapterIndex < 0) throw new System.InvalidOperationException("Could not find reference gameplay adapter in scene YAML.");
        var adapterScriptLineStart = sceneYaml.LastIndexOf("  m_Script:", adapterIndex, System.StringComparison.Ordinal);
        var adapterScriptLineEnd = sceneYaml.IndexOf('\n', adapterScriptLineStart);
        sceneYaml = sceneYaml.Substring(0, adapterScriptLineStart) +
                    $"  m_Script: {{fileID: 11500000, guid: {gameplayGuid}, type: 3}}" +
                    sceneYaml.Substring(adapterScriptLineEnd);
        File.WriteAllText(scenePath, sceneYaml);
        AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceUpdate);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
        AssetDatabase.SaveAssets();
        WritePackageReferences(scenePath, main, settings, gameplay, pause, save, load, saveSlot, overwrite, panel, hud);
        Debug.Log("uiNity reference scene created at " + scenePath);
    }

    private static void WritePackageReferences(string scenePath, VisualTreeAsset main, VisualTreeAsset settings,
        VisualTreeAsset gameplay, VisualTreeAsset pause, VisualTreeAsset save, VisualTreeAsset load,
        VisualTreeAsset saveSlot, VisualTreeAsset overwrite, PanelSettings panel, VisualTreeAsset hud)
    {
        var script = AssetDatabase.LoadAssetAtPath<MonoScript>("Packages/com.uinity/Runtime/MainMenuController.cs");
        var yaml = File.ReadAllText(scenePath);
        var marker = "m_EditorClassIdentifier: UiNity.Runtime::UiNity.MainMenuController";
        var markerIndex = yaml.IndexOf(marker, System.StringComparison.Ordinal);
        if (script == null || markerIndex < 0) throw new System.InvalidOperationException("Could not find the serialized main menu controller script in the saved scene.");
        var scriptLineStart = yaml.LastIndexOf("  m_Script:", markerIndex, System.StringComparison.Ordinal);
        var scriptLineEnd = yaml.IndexOf('\n', scriptLineStart);
        yaml = yaml.Substring(0, scriptLineStart) + "  m_Script: " + Reference(script, 3) + yaml.Substring(scriptLineEnd);
        yaml = yaml.Replace("  mainMenuScreen: {fileID: 0}", "  mainMenuScreen: " + Reference(main, 3));
        yaml = yaml.Replace("  settingsScreen: {fileID: 0}", "  settingsScreen: " + Reference(settings, 3));
        yaml = yaml.Replace("  gameplayScreen: {fileID: 0}", "  gameplayScreen: " + Reference(gameplay, 3));
        yaml = yaml.Replace("  pauseScreen: {fileID: 0}", "  pauseScreen: " + Reference(pause, 3));
        yaml = yaml.Replace("  saveGameScreen: {fileID: 0}", "  saveGameScreen: " + Reference(save, 3));
        yaml = yaml.Replace("  loadGameScreen: {fileID: 0}", "  loadGameScreen: " + Reference(load, 3));
        yaml = yaml.Replace("  saveSlotTemplate: {fileID: 0}", "  saveSlotTemplate: " + Reference(saveSlot, 3));
        yaml = yaml.Replace("  overwriteConfirmation: {fileID: 0}", "  overwriteConfirmation: " + Reference(overwrite, 3));
        yaml = yaml.Replace("  gameplayHudScreen: {fileID: 0}", "  gameplayHudScreen: " + Reference(hud, 3));
        yaml = yaml.Replace("  m_PanelSettings: {fileID: 0}", "  m_PanelSettings: " + Reference(panel, 2));
        File.WriteAllText(scenePath, yaml);
        AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceUpdate);
    }

    private static string Reference(Object asset, int type)
    {
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out var guid, out long fileId))
            throw new System.InvalidOperationException("Could not resolve asset identifier for " + asset.name);
        return $"{{fileID: {fileId}, guid: {guid}, type: {type}}}";
    }
}
