using System.IO;
using System.Text.RegularExpressions;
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

        var artCatalog = EnsureUiArtCatalog();
        var sampleReplacement = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UiNityArt/sample-replacement-background.png");

        if (File.Exists(scenePath))
        {
            var existingScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var existingRoot = GameObject.Find("uiNity Main Menu");
            var existingGameplay = existingRoot != null ? existingRoot.GetComponent<ReferenceGameplay>() : null;
            var existingSettings = existingRoot != null ? existingRoot.GetComponent<ReferenceSettingsAdapter>() : null;
            var existingController = existingRoot != null ? existingRoot.GetComponent<MainMenuController>() : null;
            if (existingRoot != null && existingGameplay != null && existingSettings != null && existingController != null)
            {
                EnsureReferenceAudioListener();
                WireAudioIntoExistingScene(existingScene, existingRoot, existingGameplay, existingSettings,
                    audioConfiguration, mixer, musicGroups[0], sfxGroups[0], musicClip, interactionClip, collectibleClip);
                WireArtIntoExistingScene(existingRoot, artCatalog, sampleReplacement);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
                WritePackageReferences(scenePath, main, settings, gameplay, pause, save, load, saveSlot, overwrite, panel, hud, artCatalog, sampleReplacement);
                Debug.Log("uiNity reference scene updated in place at " + scenePath);
                return;
            }
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cameraObject = new GameObject("Reference Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        var camera = cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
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
        var audioBackendComponent = root.AddComponent<AudioMixerSettingsBackend>();
        var displayBackendComponent = root.AddComponent<UnityDisplaySettingsAdapter>();
        var settingsSerialized = new SerializedObject(settingsAdapter);
        settingsSerialized.FindProperty("gameplay").objectReferenceValue = pauseAdapter;
        settingsSerialized.FindProperty("debugGrid").objectReferenceValue = debugGrid;
        settingsSerialized.FindProperty("audioBackend").objectReferenceValue = audioBackendComponent;
        settingsSerialized.FindProperty("displayBackend").objectReferenceValue = displayBackendComponent;
        settingsSerialized.FindProperty("audioSettingsConfiguration").objectReferenceValue = audioConfiguration;
        settingsSerialized.FindProperty("musicSource").objectReferenceValue = musicSource;
        settingsSerialized.ApplyModifiedProperties();
        typeof(ReferenceSettingsAdapter).GetField("audioBackend", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(settingsAdapter, audioBackendComponent);
        typeof(ReferenceSettingsAdapter).GetField("displayBackend", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(settingsAdapter, displayBackendComponent);
        typeof(ReferenceSettingsAdapter).GetField("audioSettingsConfiguration", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(settingsAdapter, audioConfiguration);
        typeof(ReferenceSettingsAdapter).GetField("musicSource", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(settingsAdapter, musicSource);
        var audioBackend = new SerializedObject(audioBackendComponent);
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
        serialized.FindProperty("artCatalog").objectReferenceValue = artCatalog;
        serialized.FindProperty("sampleReplacementBackground").objectReferenceValue = sampleReplacement;
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(document);
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(pauseAdapter);
        EditorUtility.SetDirty(saveAdapter);
        EditorUtility.SetDirty(settingsAdapter);
        EditorUtility.SetDirty(audioBackendComponent);
        EditorUtility.SetDirty(displayBackendComponent);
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
        WritePackageReferences(scenePath, main, settings, gameplay, pause, save, load, saveSlot, overwrite, panel, hud, artCatalog, sampleReplacement);
        var finalYaml = File.ReadAllText(scenePath);
        finalYaml = SetReferenceField(finalYaml, "audioBackend", LocalReference(audioBackendComponent));
        finalYaml = SetReferenceField(finalYaml, "displayBackend", LocalReference(displayBackendComponent));
        finalYaml = SetReferenceField(finalYaml, "audioSettingsConfiguration", Reference(audioConfiguration, 3));
        finalYaml = SetReferenceField(finalYaml, "musicSource", LocalReference(musicSource));
        File.WriteAllText(scenePath, finalYaml);
        AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceUpdate);
        Debug.Log("uiNity reference scene created at " + scenePath);
    }

    private static void EnsureReferenceAudioListener()
    {
        var camera = Camera.main;
        if (camera == null) camera = UnityEngine.Object.FindAnyObjectByType<Camera>();
        if (camera == null) throw new System.InvalidOperationException("Reference audio requires a scene camera with an AudioListener.");
        if (camera.GetComponent<AudioListener>() == null) camera.gameObject.AddComponent<AudioListener>();
        EditorUtility.SetDirty(camera.gameObject);
    }

    private static UiArtCatalog EnsureUiArtCatalog()
    {
        var packageArt = "Packages/com.uinity/Samples~/MainMenu/Art";
        var projectArt = "Assets/UiNityArt";
        Directory.CreateDirectory(projectArt);
        if (Directory.Exists(packageArt))
        {
            foreach (var source in Directory.GetFiles(packageArt, "*.png*"))
            {
                var destination = Path.Combine(projectArt, Path.GetFileName(source));
                if (!File.Exists(destination)) File.Copy(source, destination);
            }
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        const string resourceDirectory = "Assets/Resources/UiNityArt";
        const string catalogPath = resourceDirectory + "/UiNityArtCatalog.asset";
        Directory.CreateDirectory(resourceDirectory);
        var replacementSource = "Assets/UiNityArt/sample-replacement-background.png";
        var replacementResource = resourceDirectory + "/sample-replacement-background.png";
        if (File.Exists(replacementSource) && !File.Exists(replacementResource)) File.Copy(replacementSource, replacementResource);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var catalog = AssetDatabase.LoadAssetAtPath<UiArtCatalog>(catalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<UiArtCatalog>();
            AssetDatabase.CreateAsset(catalog, catalogPath);
        }
        var entries = new (string Key, string File)[]
        {
            ("main_menu.background", "main-menu-background.png"), ("game.logo", "game-logo.png"),
            ("studio.splash_logo", "studio-splash-logo.png"), ("pause.background", "main-menu-background.png"),
            ("settings.background", "main-menu-background.png"), ("save_load.background", "main-menu-background.png"),
            ("save_load.slot_thumbnail", "save-slot-thumbnail.png"), ("shared.panel", "menu-panel.png"),
            ("button.primary", "button-primary.png"), ("button.secondary", "button-secondary.png"),
            ("button.hover", "button-hover.png"), ("button.disabled", "button-disabled.png"),
            ("toggle.off", "toggle-off.png"), ("toggle.on", "toggle-on.png"),
            ("slider.track", "slider-track.png"), ("slider.handle", "slider-handle.png"),
            ("dropdown.background", "dropdown-background.png"), ("focus.indicator", "focus-indicator.png"),
            ("dialog.confirmation", "confirmation-dialog.png"), ("loading.indicator", "loading-indicator.png"),
            ("hud.health_bar", "hud-health-bar.png"), ("hud.resource_bar", "hud-resource-bar.png"),
            ("hud.counter_icon", "hud-counter-icon.png"), ("hud.objective_icon", "hud-objective-icon.png"),
            ("input.interaction_prompt", "interaction-prompt.png"),
            ("input.controller.a", "controller-glyph-a.png"), ("input.controller.b", "controller-glyph-b.png"),
            ("input.controller.x", "controller-glyph-x.png"), ("input.controller.y", "controller-glyph-y.png"),
            ("input.keyboard.enter", "keyboard-glyph-enter.png"), ("input.keyboard.escape", "keyboard-glyph-escape.png"),
            ("input.keyboard.space", "keyboard-glyph-space.png"), ("notification.panel", "notification-panel.png"),
            ("decoration.divider", "decorative-divider.png"), ("decoration.corner", "decorative-corner.png"),
            ("loading.background", "loading-background.png")
        };
        var serialized = new SerializedObject(catalog);
        var array = serialized.FindProperty("entries");
        array.ClearArray();
        foreach (var item in entries)
        {
            var index = array.arraySize;
            array.InsertArrayElementAtIndex(index);
            var entry = array.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("key").stringValue = item.Key;
            entry.FindPropertyRelative("defaultPlaceholder").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UiNityArt/" + item.File);
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        return catalog;
    }

    private static void WireArtIntoExistingScene(GameObject root, UiArtCatalog catalog, Texture2D sampleReplacement)
    {
        var controller = root.GetComponent<MainMenuController>();
        if (controller == null) return;
        var serialized = new SerializedObject(controller);
        serialized.Update();
        serialized.FindProperty("artCatalog").objectReferenceValue = catalog;
        serialized.FindProperty("sampleReplacementBackground").objectReferenceValue = sampleReplacement;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
    }

    private static void WireAudioIntoExistingScene(UnityEngine.SceneManagement.Scene scene, GameObject root,
        ReferenceGameplay gameplay, ReferenceSettingsAdapter settings, TextAsset configuration, AudioMixer mixer,
        AudioMixerGroup musicGroup, AudioMixerGroup effectsGroup, AudioClip musicClip,
        AudioClip interactionClip, AudioClip collectibleClip)
    {
        var settingsSerialized = new SerializedObject(settings);
        var musicSource = settingsSerialized.FindProperty("musicSource").objectReferenceValue as AudioSource;
        if (musicSource == null) musicSource = root.AddComponent<AudioSource>();
        musicSource.clip = musicClip;
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;
        musicSource.outputAudioMixerGroup = musicGroup;

        var gameplaySerialized = new SerializedObject(gameplay);
        var effectsSource = gameplaySerialized.FindProperty("effectsSource").objectReferenceValue as AudioSource;
        if (effectsSource == null) effectsSource = root.AddComponent<AudioSource>();
        effectsSource.playOnAwake = false;
        effectsSource.spatialBlend = 0f;
        effectsSource.outputAudioMixerGroup = effectsGroup;
        gameplaySerialized.FindProperty("effectsSource").objectReferenceValue = effectsSource;
        gameplaySerialized.FindProperty("interactionClip").objectReferenceValue = interactionClip;
        gameplaySerialized.FindProperty("collectibleClip").objectReferenceValue = collectibleClip;
        gameplaySerialized.ApplyModifiedPropertiesWithoutUndo();

        var backend = settingsSerialized.FindProperty("audioBackend").objectReferenceValue as AudioMixerSettingsBackend;
        if (backend == null) backend = root.AddComponent<AudioMixerSettingsBackend>();
        var backendSerialized = new SerializedObject(backend);
        backendSerialized.FindProperty("mixer").objectReferenceValue = mixer;
        backendSerialized.ApplyModifiedPropertiesWithoutUndo();
        settingsSerialized.FindProperty("audioBackend").objectReferenceValue = backend;
        settingsSerialized.FindProperty("audioSettingsConfiguration").objectReferenceValue = configuration;
        settingsSerialized.FindProperty("musicSource").objectReferenceValue = musicSource;
        var displayBackend = root.GetComponent<UnityDisplaySettingsAdapter>();
        if (displayBackend == null) displayBackend = root.AddComponent<UnityDisplaySettingsAdapter>();
        settingsSerialized.FindProperty("displayBackend").objectReferenceValue = displayBackend;
        settingsSerialized.ApplyModifiedPropertiesWithoutUndo();
        typeof(ReferenceSettingsAdapter).GetField("audioBackend", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(settings, backend);
        typeof(ReferenceSettingsAdapter).GetField("displayBackend", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(settings, displayBackend);
        typeof(ReferenceSettingsAdapter).GetField("audioSettingsConfiguration", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(settings, configuration);
        typeof(ReferenceSettingsAdapter).GetField("musicSource", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(settings, musicSource);


        EditorUtility.SetDirty(root);
        EditorUtility.SetDirty(gameplay);
        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(backend);
        EditorUtility.SetDirty(displayBackend);
        root.SetActive(true);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainMenu.unity");
        AssetDatabase.SaveAssets();
    }

    private static void WritePackageReferences(string scenePath, VisualTreeAsset main, VisualTreeAsset settings,
        VisualTreeAsset gameplay, VisualTreeAsset pause, VisualTreeAsset save, VisualTreeAsset load,
        VisualTreeAsset saveSlot, VisualTreeAsset overwrite, PanelSettings panel, VisualTreeAsset hud,
        UiArtCatalog artCatalog, Texture2D sampleReplacement)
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
        yaml = SetReferenceField(yaml, "artCatalog", Reference(artCatalog, 2));
        yaml = SetReferenceField(yaml, "sampleReplacementBackground", Reference(sampleReplacement, 3));
        yaml = yaml.Replace("  m_PanelSettings: {fileID: 0}", "  m_PanelSettings: " + Reference(panel, 2));
        File.WriteAllText(scenePath, yaml);
        AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceUpdate);
    }

    private static string SetReferenceField(string yaml, string field, string reference)
    {
        var line = "  " + field + ": " + reference;
        var pattern = new Regex("(?m)^  " + Regex.Escape(field) + ":.*$");
        if (pattern.IsMatch(yaml)) return pattern.Replace(yaml, line, 1);
        var anchor = "  settingsProvider:";
        var index = yaml.IndexOf(anchor, System.StringComparison.Ordinal);
        if (index < 0) throw new System.InvalidOperationException("Could not locate controller field insertion point for " + field);
        var end = yaml.IndexOf('\n', index);
        return yaml.Insert(end + 1, line + "\n");
    }


    private static string Reference(Object asset, int type)
    {
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out var guid, out long fileId))
            throw new System.InvalidOperationException("Could not resolve asset identifier for " + asset.name);
        return $"{{fileID: {fileId}, guid: {guid}, type: {type}}}";
    }

    private static string LocalReference(Object asset)
    {
        var globalId = GlobalObjectId.GetGlobalObjectIdSlow(asset);
        if (globalId.identifierType == 0 || globalId.targetObjectId == 0)
            throw new System.InvalidOperationException("Could not resolve scene object identifier for " + asset.name);
        return $"{{fileID: {globalId.targetObjectId}}}";
    }
}
