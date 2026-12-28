using UiNity;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Audio;

public class MenuAssetTests
{
    [Test]
    public void GeneratedUxmlAndUssLoadAndBindExpectedControls()
    {
        var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/MainMenu.uxml");
        Assert.That(tree, Is.Not.Null, "Generated main menu UXML must import as VisualTreeAsset.");
        var root = tree.Instantiate();
        Assert.That(root.Q<Label>("game-title"), Is.Not.Null);
        Assert.That(root.Q<Button>("start"), Is.Not.Null);
        Assert.That(root.Q<Button>("continue"), Is.Not.Null);
        Assert.That(root.Q<Button>("load"), Is.Not.Null);
        Assert.That(root.Q<Button>("settings"), Is.Not.Null);
        Assert.That(root.Q<Button>("quit"), Is.Not.Null);
        Assert.That(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Uinity/Generated/main-menu.uss"), Is.Not.Null);
        Assert.That(root.styleSheets.count, Is.GreaterThan(0), "USS must be referenced by generated UXML.");
    }

    [Test]
    public void PackageScreensLoad()
    {
        Assert.That(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Packages/com.uinity/Runtime/Settings.uxml"), Is.Not.Null);
        var generatedSettings = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/Settings.uxml");
        Assert.That(generatedSettings, Is.Not.Null);
        Assert.That(generatedSettings.Instantiate().Q<ScrollView>("settings-categories"), Is.Not.Null);
        var gameplay = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Packages/com.uinity/Runtime/Gameplay.uxml");
        Assert.That(gameplay, Is.Not.Null);
        Assert.That(gameplay.Instantiate().Q<Label>("game-status"), Is.Not.Null,
            "Successful loads need a visible status message after returning to gameplay.");
        Assert.That(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/PauseMenu.uxml"), Is.Not.Null);
        Assert.That(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Uinity/Generated/GameplayHud.uxml"), Is.Not.Null);
        Assert.That(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Uinity/Generated/gameplay-hud.uss"), Is.Not.Null);
        foreach (var path in new[] {
            "Assets/Uinity/Generated/SaveGame.uxml",
            "Assets/Uinity/Generated/LoadGame.uxml",
            "Assets/Uinity/Generated/SaveSlot.uxml",
            "Assets/Uinity/Generated/OverwriteConfirmation.uxml"
        })
            Assert.That(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path), Is.Not.Null, path);
        Assert.That(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Uinity/Generated/save-load.uss"), Is.Not.Null);
    }

    [Test]
    public void ReferenceAudioMixerHasExposedIndependentMasterMusicAndEffectsBuses()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Audio/ReferenceAudio.mixer");
        Assert.That(mixer, Is.Not.Null);
        Assert.That(mixer.GetFloat("MasterVolume", out _), Is.True);
        Assert.That(mixer.GetFloat("MusicVolume", out _), Is.True);
        Assert.That(mixer.GetFloat("SfxVolume", out _), Is.True);
        Assert.That(mixer.FindMatchingGroups("Music"), Is.Not.Empty);
        Assert.That(mixer.FindMatchingGroups("SFX"), Is.Not.Empty);
        Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/ReferenceLoop.wav"), Is.Not.Null);
        Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Interaction.wav"), Is.Not.Null);
        Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Collectible.wav"), Is.Not.Null);
        var generatedConfiguration = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Uinity/Generated/audio-settings-config.json");
        Assert.That(generatedConfiguration, Is.Not.Null);
        Assert.That(JsonUtility.FromJson<AudioSettingsConfiguration>(generatedConfiguration.text).Validate(), Is.Null);
    }

    [Test]
    public void RuntimeControllerTypeResolves()
    {
        Assert.That(typeof(MainMenuController).Assembly.GetName().Name, Is.EqualTo("UiNity.Runtime"));
        Assert.That(typeof(IGameSaveAdapter).Assembly.GetName().Name, Is.EqualTo("UiNity.Runtime"));
        Assert.That(typeof(IGameSaveAdapter).IsInterface, Is.True);
    }

    [Test]
    public void ReferenceSceneWiresGeneratedAndPackageAssets()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
        MainMenuController controller = null;
        foreach (var sceneRoot in scene.GetRootGameObjects())
        {
            controller = sceneRoot.GetComponentInChildren<MainMenuController>(true);
            if (controller != null) break;
        }
        Assert.That(controller, Is.Not.Null);
        var serialized = new SerializedObject(controller);
        Assert.That(serialized.FindProperty("document").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("mainMenuScreen").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("settingsScreen").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("gameplayScreen").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("pauseScreen").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("gameplayPauseProvider").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("gameSaveProvider").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("saveGameScreen").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("loadGameScreen").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("saveSlotTemplate").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("overwriteConfirmation").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("actionProvider").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("gameplayHudScreen").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("gameplayHudProvider").objectReferenceValue, Is.Not.Null);
        Assert.That(serialized.FindProperty("settingsProvider").objectReferenceValue, Is.Not.Null);
        var artCatalog = serialized.FindProperty("artCatalog").objectReferenceValue as UiArtCatalog
            ?? Resources.Load<UiArtCatalog>("UiNityArt/UiNityArtCatalog");
        Assert.That(artCatalog, Is.Not.Null, "Reference scene must assign its generated uiNity art catalog.");
        Assert.That(artCatalog.Resolve("main_menu.background"), Is.Not.Null, "Main Menu background must resolve to a placeholder texture.");
        Assert.That(artCatalog.Resolve("game.logo"), Is.Not.Null, "Main Menu logo must resolve to a placeholder texture.");
        Assert.That(controller.GetComponent<IGameplayHudAdapter>(), Is.Not.Null);
        Assert.That(controller.GetComponent<ISettingsAdapter>(), Is.Not.Null);
        Assert.That(controller.GetComponent<ISettingsPreviewAdapter>(), Is.Not.Null);
        var referenceSettings = controller.GetComponent("ReferenceSettingsAdapter") as Component;
        Assert.That(referenceSettings, Is.Not.Null);
        var referenceSettingsSerialized = new SerializedObject(referenceSettings);
        Assert.That(referenceSettingsSerialized.FindProperty("audioBackend").objectReferenceValue, Is.Not.Null,
            "Reference settings must reference its configured AudioMixer backend.");
        Assert.That(referenceSettingsSerialized.FindProperty("displayBackend").objectReferenceValue,
            Is.Not.Null, "Reference settings must register the Unity display adapter through its typed provider.");
        Assert.That(controller.GetComponents<AudioSource>().Length, Is.EqualTo(2));
        Assert.That(Object.FindAnyObjectByType<AudioListener>(), Is.Not.Null,
            "Reference scene must include an AudioListener so mixer output is audible.");
        var referenceGameplay = controller.GetComponent("ReferenceGameplay");
        Assert.That(referenceGameplay, Is.Not.Null);
        var gameplaySerialized = new SerializedObject(referenceGameplay);
        var effectsSource = gameplaySerialized.FindProperty("effectsSource").objectReferenceValue as AudioSource;
        Assert.That(effectsSource, Is.Not.Null, "Reference gameplay must have an SFX AudioSource.");
        Assert.That(effectsSource.outputAudioMixerGroup, Is.Not.Null);
        Assert.That(effectsSource.outputAudioMixerGroup.name, Is.EqualTo("SFX"));
        Assert.That(gameplaySerialized.FindProperty("interactionClip").objectReferenceValue, Is.Not.Null);
        Assert.That(gameplaySerialized.FindProperty("collectibleClip").objectReferenceValue, Is.Not.Null);
        Assert.That(controller.GetComponent<UIDocument>().panelSettings, Is.Not.Null);
    }
}
