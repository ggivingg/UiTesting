using System.Collections;
using System.Reflection;
using System.Collections.Generic;
using UiNity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

public class MenuRuntimeTests
{
    private GameObject host;
    private UIDocument document;
    private MainMenuController controller;
    private TestActions actions;
    private TestPauseAdapter pauseAdapter;
    private TestSettingsProvider settingsProvider;

    private sealed class TestActions : MonoBehaviour, IMenuActions
    {
        public int starts, settings, quits;
        public void StartGame() => starts++;
        public void OpenSettings() => settings++;
        public void QuitGame() => quits++;
    }

    private sealed class TestPauseAdapter : MonoBehaviour, IGameplayPauseAdapter
    {
        public bool IsPaused { get; private set; }
        public int resetCount;
        public void SetPaused(bool paused) => IsPaused = paused;
        public void ResetSession() => resetCount++;
    }

    private sealed class TestSettingsStore : ISettingsStore
    {
        public PersistedSettings Data;
        public bool TryLoad(out PersistedSettings settings, out string diagnostic) { settings = Data; diagnostic = null; return true; }
        public bool TrySave(PersistedSettings settings, out string diagnostic) { Data = settings; diagnostic = null; return true; }
    }

    private sealed class TestAudioBackend : IAudioSettingsBackend
    {
        public AudioSettingsValues LastValues;
        public bool SupportsMusic => true;
        public bool SupportsSoundEffects => true;
        public bool ValidateConfiguration(out string diagnostic) { diagnostic = null; return true; }
        public bool TryApply(AudioSettingsValues values, out string diagnostic) { LastValues = values; diagnostic = null; return true; }
    }

    private sealed class TestSettingsProvider : MonoBehaviour, ISettingsAdapter, ISettingsPreviewAdapter, IDisplayTransactionAdapter
    {
        public SettingsRegistry Settings { get; private set; }
        public ISettingsStore Store { get; private set; }
        public string ApplicationVersion => "test-version";
        public IReadOnlyDictionary<string, SettingValue> Applied;
        public readonly TestAudioBackend AudioBackend = new TestAudioBackend();
        public int PreviewCount;
        public DisplayCapabilities Capabilities { get; private set; }
        public DisplaySettingsValues Effective { get; private set; }
        public DisplaySettingsValues SafeDefaults => new DisplaySettingsValues(new DisplayResolution(1280, 800, 60), UiNityDisplayMode.Windowed, false, 60);
        public DisplayTransaction Transaction { get; } = new DisplayTransaction();
        private void Awake()
        {
            Store = new TestSettingsStore();
            Settings = new SettingsRegistry();
            Settings.Register(SettingDefinition.Boolean("test.grid", "Show Debug Grid", false, "Gameplay", "Show guides."));
            Settings.Register(SettingDefinition.Number("test.speed", "Movement Speed", 3, 1, 8, 0.5f, "Gameplay"));
            Settings.Register(SettingDefinition.Choice("test.color", "Cube Color", "Amber", new[] { "Amber", "Azure" }, "Gameplay"));
            Settings.Register(SettingDefinition.ReadOnly("test.version", "Application Version", "test-version", "Info"));
            Assert.That(AudioSettingsModule.TryRegister(Settings, AudioBackend, new AudioSettingsConfiguration
            { musicDefault = 80f, soundEffectsDefault = 80f }, out var diagnostic), Is.True, diagnostic);
            Capabilities = new DisplayCapabilities(new[] { new DisplayResolution(1280, 800, 60), new DisplayResolution(1920, 1080, 60) },
                new[] { UiNityDisplayMode.Windowed, UiNityDisplayMode.Borderless }, true);
            Effective = SafeDefaults;
            Assert.That(DisplaySettingsModule.TryRegister(Settings, this, out diagnostic), Is.True, diagnostic);
        }
        public void ApplyCommittedValues(IReadOnlyDictionary<string, SettingValue> values)
        {
            Applied = values;
            Assert.That(AudioSettingsModule.TryApply(AudioBackend, values, out var diagnostic), Is.True, diagnostic);
            var requested = DisplaySettingsModule.ReadValues(values, this);
            Assert.That(TryApply(requested, out diagnostic), Is.True, diagnostic);
        }
        public bool TryPreviewValues(IReadOnlyDictionary<string, SettingValue> stagedValues, out string diagnostic)
        {
            PreviewCount++;
            return AudioSettingsModule.TryApply(AudioBackend, stagedValues, out diagnostic);
        }
        public bool TryBegin(DisplaySettingsValues requested, out string diagnostic)
        {
            diagnostic = null;
            if (!Transaction.Begin(Effective, requested)) { diagnostic = "A display change is already pending."; return false; }
            Effective = requested; return true;
        }
        public bool MarkApplied(out string diagnostic) { Transaction.MarkPending(Effective); diagnostic = null; return true; }
        public bool Confirm(out string diagnostic) { diagnostic = Transaction.Confirm() ? null : "No pending display change."; return diagnostic == null; }
        public bool Revert(out string diagnostic)
        {
            if (!Transaction.Revert(Transaction.Previous)) { diagnostic = "No pending display change."; return false; }
            Effective = Transaction.Previous; diagnostic = null; return true;
        }
        public void RecoverInterruptedChange() { }
        public bool TryApply(DisplaySettingsValues requested, out string diagnostic) { Effective = requested; diagnostic = null; return true; }
    }

    [UnitySetUp]
    public IEnumerator Setup()
    {
        var panel = ScriptableObject.CreateInstance<PanelSettings>();
        panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("TestRuntimeTheme");
        host = new GameObject("uiNity runtime test");
        host.SetActive(false);
        document = host.AddComponent<UIDocument>();
        document.panelSettings = panel;
        document.visualTreeAsset = Resources.Load<VisualTreeAsset>("TestMainMenu");
        actions = host.AddComponent<TestActions>();
        pauseAdapter = host.AddComponent<TestPauseAdapter>();
        settingsProvider = host.AddComponent<TestSettingsProvider>();
        controller = host.AddComponent<MainMenuController>();
        Set("document", document);
        Set("actionProvider", actions);
        Set("mainMenuScreen", document.visualTreeAsset);
        Set("settingsScreen", Resources.Load<VisualTreeAsset>("TestSettings"));
        Set("gameplayScreen", Resources.Load<VisualTreeAsset>("TestGameplay"));
        Set("pauseScreen", Resources.Load<VisualTreeAsset>("TestPauseMenu"));
        Set("gameplayPauseProvider", pauseAdapter);
        Set("settingsProvider", settingsProvider);
        Set("quitOnRequest", false);
        host.SetActive(true);
        yield return null;
    }

    private void Set(string field, object value) => typeof(MainMenuController).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(controller, value);
    private static void Submit(VisualElement element)
    {
        using (var evt = NavigationSubmitEvent.GetPooled())
        {
            element.SendEvent(evt);
        }
    }

    private static void NavigateNext(VisualElement element)
    {
        using (var evt = NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Next, EventModifiers.None))
            element.SendEvent(evt);
    }

    [UnityTearDown]
    public IEnumerator Teardown()
    {
        if (host != null) Object.Destroy(host);
        yield return null;
    }

    [UnityTest]
    public IEnumerator MainMenuResolvesPlaceholderAndGameReplacementWithoutChangingUxml()
    {
        var placeholder = new Texture2D(4, 4);
        var replacement = new Texture2D(4, 4);
        var catalog = ScriptableObject.CreateInstance<UiArtCatalog>();
        var keys = new[] { "main_menu.background", "shared.panel", "studio.splash_logo", "game.logo", "button.primary", "button.secondary", "button.hover" };
        var entries = new List<UiArtCatalog.Entry>();
        foreach (var key in keys) entries.Add(new UiArtCatalog.Entry { key = key, defaultPlaceholder = placeholder });
        typeof(UiArtCatalog).GetField("entries", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(catalog, entries);
        Set("artCatalog", catalog);
        Set("sampleReplacementBackground", replacement);
        controller.ShowMainMenu();
        var screen = document.rootVisualElement.Q<VisualElement>("screen");
        Assert.That(screen.style.backgroundImage.value.texture, Is.SameAs(placeholder));
        catalog.SetGameOverride("main_menu.background", replacement);
        controller.ShowMainMenu();
        screen = document.rootVisualElement.Q<VisualElement>("screen");
        Assert.That(screen.style.backgroundImage.value.texture, Is.SameAs(replacement));
        Assert.That(document.rootVisualElement.Q<Button>("sample-art-toggle"), Is.Not.Null);
        Object.Destroy(catalog);
        Object.Destroy(placeholder);
        Object.Destroy(replacement);
        yield return null;
    }

    [UnityTest]
    public IEnumerator InitializesWithFocusedStartAndStartTransitionsToGameplay()
    {
        var root = document.rootVisualElement;
        Assert.That(root.Q<Button>("start"), Is.Not.Null);
        Assert.That(root.panel, Is.Not.Null);
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(root.Q<Button>("start")));
        Submit(root.Q<Button>("start"));
        yield return null;
        Assert.That(actions.starts, Is.EqualTo(1));
        Assert.That(pauseAdapter.resetCount, Is.EqualTo(1), "New Game must initialize a fresh gameplay session.");
        Assert.That(root.Q<Label>(null, "game-title")?.text, Is.EqualTo("Demo Gameplay"));
    }

    [UnityTest]
    public IEnumerator SettingsAndBackReturnToMenu()
    {
        var root = document.rootVisualElement;
        root.Q<Button>("settings").Focus();
        Submit(root.Q<Button>("settings"));
        yield return null;
        Assert.That(actions.settings, Is.EqualTo(1));
        Assert.That(document.rootVisualElement.Q<Button>("back"), Is.Not.Null);
        document.rootVisualElement.Q<Button>("back").Focus();
        Submit(document.rootVisualElement.Q<Button>("back"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("start"), Is.Not.Null);
    }

    [UnityTest]
    public IEnumerator KeyboardNavigationMovesFocusAndSubmitOpensSettings()
    {
        var root = document.rootVisualElement;
        var start = root.Q<Button>("start");
        start.Focus();
        NavigateNext(start);
        yield return null;
        Assert.That(root.panel.focusController.focusedElement, Is.EqualTo(root.Q<Button>("settings")));
        root.Q<Button>("settings").Focus();
        Submit(root.Q<Button>("settings"));
        yield return null;
        Assert.That(actions.settings, Is.EqualTo(1));
        Assert.That(document.rootVisualElement.Q<Button>("back"), Is.Not.Null);
    }

    [UnityTest]
    public IEnumerator QuitInvokesAdapterWithoutStoppingEditorDuringTest()
    {
        document.rootVisualElement.Q<Button>("quit").Focus();
        Submit(document.rootVisualElement.Q<Button>("quit"));
        yield return null;
        Assert.That(actions.quits, Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator MissingMainMenuAssetLogsErrorWithoutThrowing()
    {
        Set("mainMenuScreen", null);
        LogAssert.Expect(LogType.Error, "Missing VisualTreeAsset for screen 'main-menu'.");
        LogAssert.Expect(LogType.Error, "Main menu UXML must define buttons named start, settings, and quit.");
        controller.ShowMainMenu();
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("start"), Is.Null);
    }

    [UnityTest]
    public IEnumerator InvalidMainMenuAssetIsRejectedWithDiagnostic()
    {
        Set("mainMenuScreen", Resources.Load<VisualTreeAsset>("TestInvalidMenu"));
        LogAssert.Expect(LogType.Error, "Main menu UXML must define buttons named start, settings, and quit.");
        controller.ShowMainMenu();
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("start"), Is.Null);
    }

    [UnityTest]
    public IEnumerator MissingSettingsAssetIsReportedWithoutCrashing()
    {
        Set("settingsScreen", null);
        Set("settingsAdapter", null);
        LogAssert.Expect(LogType.Error, "Missing VisualTreeAsset for screen 'settings'.");
        LogAssert.Expect(LogType.Error, "Settings UXML must define a button named back.");
        document.rootVisualElement.Q<Button>("settings").Focus();
        document.rootVisualElement.Q<Button>("settings").Focus();
        document.rootVisualElement.Q<Button>("settings").Focus();
        Submit(document.rootVisualElement.Q<Button>("settings"));
        yield return null;
        Assert.That(actions.settings, Is.EqualTo(1));
        Assert.That(document.rootVisualElement.Q<Button>("back"), Is.Null);
    }

    [UnityTest]
    public IEnumerator PauseSettingsBackReturnsToPauseAndResumeRestoresGameplay()
    {
        Submit(document.rootVisualElement.Q<Button>("start"));
        yield return null;
        Assert.That(pauseAdapter.resetCount, Is.EqualTo(1), "New Game starts with a reset session.");
        controller.OpenPauseMenu();
        Assert.That(pauseAdapter.IsPaused, Is.True);
        Assert.That(document.rootVisualElement.Q<Button>("resume"), Is.Not.Null);
        document.rootVisualElement.Q<Button>("settings").Focus();
        Submit(document.rootVisualElement.Q<Button>("settings"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("back"), Is.Not.Null);
        document.rootVisualElement.Q<Button>("back").Focus();
        Submit(document.rootVisualElement.Q<Button>("back"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("resume"), Is.Not.Null);
        Assert.That(pauseAdapter.IsPaused, Is.True);
        document.rootVisualElement.Q<Button>("resume").Focus();
        Submit(document.rootVisualElement.Q<Button>("resume"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<Label>(null, "game-title")?.text, Is.EqualTo("Demo Gameplay"));
        Assert.That(pauseAdapter.IsPaused, Is.False);
    }

    [UnityTest]
    public IEnumerator SettingsControlsStageApplyAndCancelCommittedValues()
    {
        document.rootVisualElement.Q<Button>("settings").Focus();
        Submit(document.rootVisualElement.Q<Button>("settings"));
        yield return null;
        var root = document.rootVisualElement;
        Assert.That(root.Q<Button>("back"), Is.Not.Null, "Settings screen should replace the Main Menu after submit.");
        Assert.That(root.Q<Label>(null, "game-title")?.text, Is.EqualTo("Settings"));
        Assert.That(typeof(MainMenuController).GetField("settingsAdapter", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller), Is.Not.Null, "The controller must bind the serialized settings provider.");
        Assert.That(settingsProvider.Settings.Definitions.Count, Is.EqualTo(12), "The provider should include the foundation, Audio, and Display definitions.");
        Assert.That(root.Q<ScrollView>("settings-categories"), Is.Not.Null, "The generated screen should expose the settings host.");
        Assert.That(root.Q<ScrollView>("settings-categories").childCount, Is.EqualTo(4), "The presenter should create Gameplay, Audio, Display, and Information groups.");
        var toggle = root.Q<Toggle>("setting-test.grid");
        var speed = root.Q<Slider>("setting-test.speed");
        var color = root.Q<DropdownField>("setting-test.color");
        Assert.That(toggle, Is.Not.Null, "Registered boolean setting row should be rendered.");
        Assert.That(speed, Is.Not.Null, "Registered numeric setting row should be rendered.");
        Assert.That(color, Is.Not.Null, "Registered choice setting row should be rendered.");
        toggle.value = true; speed.value = 5f; color.value = "Azure";
        Assert.That(root.Q<Label>("settings-status").text, Does.Contain("Unsaved"));
        root.Q<Button>("settings-apply").Focus(); Submit(root.Q<Button>("settings-apply"));
        Assert.That(root.Q<Label>("settings-status").text, Is.EqualTo("Settings applied."));
        Assert.That(settingsProvider.Applied["test.grid"].Boolean, Is.True);
        Assert.That(settingsProvider.Applied["test.speed"].Number, Is.EqualTo(5f));
        Assert.That(settingsProvider.Applied["test.color"].String, Is.EqualTo("Azure"));
        toggle = root.Q<Toggle>("setting-test.grid"); toggle.value = false;
        root.Q<Button>("settings-cancel").Focus(); Submit(root.Q<Button>("settings-cancel"));
        yield return null;
        document.rootVisualElement.Q<Button>("settings").Focus();
        Submit(document.rootVisualElement.Q<Button>("settings"));
        yield return null;
        Assert.That(document.rootVisualElement.Q<Toggle>("setting-test.grid").value, Is.True);
        Assert.That(settingsProvider.Applied["test.grid"].Boolean, Is.True);
        var reopened = document.rootVisualElement;
        reopened.Q<Button>("settings-defaults").Focus(); Submit(reopened.Q<Button>("settings-defaults"));
        Assert.That(reopened.Q<Label>("settings-status").text, Does.StartWith("Defaults staged"));
        Assert.That(reopened.Q<Toggle>("setting-test.grid").value, Is.False, "Restore Defaults immediately updates staged controls.");
        Assert.That(reopened.Q<Slider>("setting-test.speed").value, Is.EqualTo(3f));
        Assert.That(reopened.Q<DropdownField>("setting-test.color").value, Is.EqualTo("Amber"));
        Assert.That(settingsProvider.Applied["test.grid"].Boolean, Is.True, "Restore Defaults must remain staged until Apply.");
        reopened.Q<Button>("settings-apply").Focus(); Submit(reopened.Q<Button>("settings-apply"));
        Assert.That(settingsProvider.Applied["test.grid"].Boolean, Is.False);
        Assert.That(settingsProvider.Applied["test.speed"].Number, Is.EqualTo(3f));
    }

    [UnityTest]
    public IEnumerator AudioValuesPreviewWithoutSavingAndCancelRestoresCommittedBackendState()
    {
        var menu = document.rootVisualElement;
        menu.Q<Button>("settings").Focus(); Submit(menu.Q<Button>("settings"));
        yield return null;
        var root = document.rootVisualElement;
        var store = (TestSettingsStore)settingsProvider.Store;
        Assert.That(root.Q<Slider>("setting-audio.music-volume"), Is.Not.Null);
        Assert.That(root.Q<Slider>("setting-audio.sfx-volume"), Is.Not.Null);
        Assert.That(root.Q<Toggle>("setting-audio.master-muted"), Is.Not.Null);
        Assert.That(settingsProvider.AudioBackend.LastValues.EffectiveMusicGain, Is.EqualTo(0.8f));
        var previewsBefore = settingsProvider.PreviewCount;
        root.Q<Slider>("setting-audio.music-volume").value = 0f;
        Assert.That(settingsProvider.PreviewCount, Is.GreaterThan(previewsBefore));
        Assert.That(settingsProvider.AudioBackend.LastValues.EffectiveMusicGain, Is.Zero);
        Assert.That(settingsProvider.Applied[AudioSettingsModule.MusicVolumeId].Number, Is.EqualTo(80));
        Assert.That(store.Data, Is.Null, "Preview must not persist staged audio values.");

        root.Q<Button>("settings-cancel").Focus(); Submit(root.Q<Button>("settings-cancel"));
        yield return null;
        Assert.That(settingsProvider.AudioBackend.LastValues.EffectiveMusicGain, Is.EqualTo(0.8f), "Cancel should restore the previously committed audible value.");
        Assert.That(store.Data, Is.Null);

        menu = document.rootVisualElement; menu.Q<Button>("settings").Focus(); Submit(menu.Q<Button>("settings"));
        yield return null;
        root = document.rootVisualElement;
        root.Q<Slider>("setting-audio.sfx-volume").value = 0f;
        root.Q<Button>("settings-apply").Focus(); Submit(root.Q<Button>("settings-apply"));
        Assert.That(store.Data, Is.Not.Null, "Apply should persist audio values through the Settings Foundation store.");
        Assert.That(settingsProvider.Applied[AudioSettingsModule.SoundEffectsVolumeId].Number, Is.Zero);
        Assert.That(settingsProvider.AudioBackend.LastValues.EffectiveSoundEffectsGain, Is.Zero);

        root.Q<Slider>("setting-audio.master-volume").value = 20f;
        root.Q<Toggle>("setting-audio.master-muted").value = true;
        Assert.That(settingsProvider.AudioBackend.LastValues.MasterMuted, Is.True);
        Assert.That(settingsProvider.AudioBackend.LastValues.SoundEffectsPercent, Is.Zero, "Mute preserves the selected SFX slider value.");
        root.Q<Button>("settings-audio-defaults").Focus(); Submit(root.Q<Button>("settings-audio-defaults"));
        Assert.That(settingsProvider.AudioBackend.LastValues.MasterMuted, Is.False);
        Assert.That(settingsProvider.AudioBackend.LastValues.MasterPercent, Is.EqualTo(100f));
        Assert.That(settingsProvider.AudioBackend.LastValues.MusicPercent, Is.EqualTo(80f));
        Assert.That(settingsProvider.AudioBackend.LastValues.SoundEffectsPercent, Is.EqualTo(80f));
        Assert.That(store.Data.values.Find(entry => entry.id == AudioSettingsModule.SoundEffectsVolumeId).value.Number, Is.Zero,
            "Restore Audio Defaults previews a staged change and does not persist it.");
        root.Q<Button>("settings-cancel").Focus(); Submit(root.Q<Button>("settings-cancel"));
        yield return null;
        Assert.That(settingsProvider.AudioBackend.LastValues.MasterMuted, Is.False, "Cancel restores committed mute state.");
        Assert.That(settingsProvider.AudioBackend.LastValues.SoundEffectsPercent, Is.Zero);
    }

    [UnityTest]
    public IEnumerator DisplayChangesRemainUncommittedUntilKeepAndRevertRestoresEffectiveState()
    {
        var menu = document.rootVisualElement;
        menu.Q<Button>("settings").Focus(); Submit(menu.Q<Button>("settings"));
        yield return null;
        var root = document.rootVisualElement;
        var store = (TestSettingsStore)settingsProvider.Store;
        var resolution = root.Q<DropdownField>("setting-" + DisplaySettingsModule.ResolutionId);
        Assert.That(resolution, Is.Not.Null);
        resolution.value = "1920 × 1080 (16:9) @ 60 Hz";
        root.Q<Button>("settings-apply").Focus(); Submit(root.Q<Button>("settings-apply"));
        yield return new WaitForSeconds(0.4f);
        Assert.That(root.Q<VisualElement>("display-confirmation"), Is.Not.Null);
        Assert.That(root.Q<Label>("display-confirmation-countdown")?.text, Is.Not.Empty);
        Assert.That(store.Data, Is.Null, "An unconfirmed display request must not reach the Settings store.");
        root.Q<Button>("display-keep").Focus(); Submit(root.Q<Button>("display-keep"));
        Assert.That(settingsProvider.Effective.Resolution.Width, Is.EqualTo(1920));
        Assert.That(store.Data.values.Exists(value => value.id == DisplaySettingsModule.ResolutionId), Is.True);

        resolution = document.rootVisualElement.Q<DropdownField>("setting-" + DisplaySettingsModule.ResolutionId);
        resolution.value = "1280 × 800 (8:5) @ 60 Hz";
        root = document.rootVisualElement;
        root.Q<Button>("settings-apply").Focus(); Submit(root.Q<Button>("settings-apply"));
        yield return new WaitForSeconds(0.4f);
        Assert.That(root.Q<VisualElement>("display-confirmation"), Is.Not.Null);
        root.Q<Button>("display-revert").Focus(); Submit(root.Q<Button>("display-revert"));
        Assert.That(settingsProvider.Effective.Resolution.Width, Is.EqualTo(1920));
        Assert.That(store.Data.values.Find(value => value.id == DisplaySettingsModule.ResolutionId).value.String,
            Is.EqualTo("1920 × 1080 (16:9) @ 60 Hz"));
    }

    [UnityTest]
    public IEnumerator DisplayConfirmationTimeoutRevertsThroughFakeAdapter()
    {
        var previous = settingsProvider.Effective;
        var requested = new DisplaySettingsValues(new DisplayResolution(1920, 1080, 60), UiNityDisplayMode.Borderless, false, 120);
        Assert.That(settingsProvider.Transaction.Begin(previous, requested), Is.True);
        settingsProvider.Transaction.MarkPending(requested);
        Assert.That(settingsProvider.TryApply(requested, out var error), Is.True, error);
        bool? result = null;
        DisplaySettingsConfirmation.Show(document.rootVisualElement, settingsProvider, kept => result = kept, 0.15f);
        yield return new WaitForSeconds(0.3f);
        Assert.That(result, Is.False);
        Assert.That(settingsProvider.Effective, Is.EqualTo(previous));
        Assert.That(document.rootVisualElement.Q<VisualElement>("display-confirmation"), Is.Null);
    }

    [UnityTest]
    public IEnumerator AudioMixerBackendChangesMusicAndEffectsIndependentlyAndMasterMutePreservesChannels()
    {
        var mixer = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>("Assets/Audio/ReferenceAudio.mixer");
        Assert.That(mixer, Is.Not.Null, "Reference sample must include its AudioMixer asset.");
        var mixerObject = new GameObject("AudioMixer backend PlayMode verification");
        var audioBackend = mixerObject.AddComponent<AudioMixerSettingsBackend>();
        typeof(AudioMixerSettingsBackend).GetField("mixer", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(audioBackend, mixer);
        var values = new AudioSettingsValues(50f, 0f, 50f, false);
        Assert.That(audioBackend.TryApply(values, out var diagnostic), Is.True, diagnostic);
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.That(audioBackend.TryReadDecibels(out var masterDb, out var musicDb, out var sfxDb, out diagnostic), Is.True, diagnostic);
        Assert.That(masterDb, Is.EqualTo(-6.0206f).Within(0.1f));
        Assert.That(musicDb, Is.EqualTo(-80f).Within(0.1f));
        Assert.That(sfxDb, Is.EqualTo(-6.0206f).Within(0.1f));
        Debug.Log($"UINITY_AUDIO_STATE independent-channel-check masterDb={masterDb:F2} musicDb={musicDb:F2} sfxDb={sfxDb:F2}");

        Assert.That(audioBackend.TryApply(new AudioSettingsValues(50f, 50f, 75f, false), out diagnostic), Is.True, diagnostic);
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.That(audioBackend.TryReadDecibels(out masterDb, out musicDb, out sfxDb, out diagnostic), Is.True, diagnostic);
        Assert.That(musicDb, Is.EqualTo(-6.0206f).Within(0.1f));
        Assert.That(sfxDb, Is.EqualTo(-2.4988f).Within(0.1f));
        Debug.Log($"UINITY_AUDIO_STATE channels-raised masterDb={masterDb:F2} musicDb={musicDb:F2} sfxDb={sfxDb:F2}");

        Assert.That(audioBackend.TryApply(new AudioSettingsValues(50f, 50f, 75f, true), out diagnostic), Is.True, diagnostic);
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.That(audioBackend.TryReadDecibels(out masterDb, out musicDb, out sfxDb, out diagnostic), Is.True, diagnostic);
        Assert.That(masterDb, Is.EqualTo(-80f).Within(0.1f));
        Assert.That(audioBackend.TryReadDecibels(out masterDb, out musicDb, out sfxDb, out diagnostic), Is.True, diagnostic);
        Assert.That(musicDb, Is.EqualTo(-6.0206f).Within(0.1f));
        Assert.That(sfxDb, Is.EqualTo(-2.4988f).Within(0.1f));
        Debug.Log($"UINITY_AUDIO_STATE master-muted masterDb={masterDb:F2} retainedMusicDb={musicDb:F2} retainedSfxDb={sfxDb:F2}");
        Assert.That(audioBackend.TryApply(new AudioSettingsValues(50f, 50f, 75f, false), out diagnostic), Is.True, diagnostic);
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.That(audioBackend.TryReadDecibels(out masterDb, out musicDb, out sfxDb, out diagnostic), Is.True, diagnostic);
        Assert.That(masterDb, Is.EqualTo(-6.0206f).Within(0.1f), "Unmute restores the master slider level without changing channel preferences.");
        Assert.That(musicDb, Is.EqualTo(-6.0206f).Within(0.1f));
        Assert.That(sfxDb, Is.EqualTo(-2.4988f).Within(0.1f));
        Debug.Log($"UINITY_AUDIO_STATE unmuted masterDb={masterDb:F2} musicDb={musicDb:F2} sfxDb={sfxDb:F2}");
        Object.Destroy(mixerObject);
    }

    [UnityTest]
    public IEnumerator SettingsFromPauseCancelReturnsToPauseWithoutApplyingStagedChanges()
    {
        Submit(document.rootVisualElement.Q<Button>("start")); yield return null;
        controller.OpenPauseMenu();
        document.rootVisualElement.Q<Button>("settings").Focus();
        Submit(document.rootVisualElement.Q<Button>("settings")); yield return null;
        var root = document.rootVisualElement;
        root.Q<Toggle>("setting-test.grid").value = true;
        root.Q<Button>("settings-cancel").Focus(); Submit(root.Q<Button>("settings-cancel")); yield return null;
        Assert.That(document.rootVisualElement.Q<Button>("resume"), Is.Not.Null);
        Assert.That(pauseAdapter.IsPaused, Is.True);
        Assert.That(settingsProvider.Applied["test.grid"].Boolean, Is.False);
    }

    [UnityTest]
    public IEnumerator RepeatedPauseResumeCyclesAndReturnToMenuResetSession()
    {
        Submit(document.rootVisualElement.Q<Button>("start"));
        yield return null;
        for (var i = 0; i < 5; i++)
        {
            controller.OpenPauseMenu();
            Assert.That(pauseAdapter.IsPaused, Is.True);
            document.rootVisualElement.Q<Button>("resume").Focus();
            document.rootVisualElement.Q<Button>("resume").Focus();
            Submit(document.rootVisualElement.Q<Button>("resume"));
            yield return null;
            Assert.That(pauseAdapter.IsPaused, Is.False);
            Assert.That(document.rootVisualElement.Q<Label>(null, "game-title")?.text, Is.EqualTo("Demo Gameplay"));
        }
        controller.OpenPauseMenu();
        document.rootVisualElement.Q<Button>("main-menu").Focus();
        document.rootVisualElement.Q<Button>("main-menu").Focus();
        Submit(document.rootVisualElement.Q<Button>("main-menu"));
        yield return null;
        Assert.That(pauseAdapter.resetCount, Is.EqualTo(2), "Returning to Main Menu resets the current session after New Game initialized it.");
        Assert.That(document.rootVisualElement.Q<Button>("start"), Is.Not.Null);
        Assert.That(pauseAdapter.IsPaused, Is.False);
    }

}
